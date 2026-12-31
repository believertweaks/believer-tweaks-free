// Undo, made harder to lose (3.1), on the Backups page:
// - Undo last changes: switches off what was turned on in the last sitting, not everything.
// - Rescue file: a plain .reg file with every original registry value. It works by a double click, even without this app.
// - A check that every switched-on setting still has its original value saved.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

static class Rescue {
    static string Esc(string s) { return s.Replace("\\", "\\\\").Replace("\"", "\\\""); }
    static string Hex(byte[] b) { return string.Join(",", b.Select(x => x.ToString("x2")).ToArray()); }

    // The saved originals (Store.BackupFile) as a .reg file. Only registry values: the rest is named in a comment.
    public static string RegFile(Dictionary<string, string> backup, out int values, out int other) {
        values = 0; other = 0;
        SortedDictionary<string, List<string>> keys = new SortedDictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, string> kv in backup) {
            string[] k = kv.Key.Split(new[] { '|' }, 3);
            if (k.Length != 3 || (k[0] != "HKLM" && k[0] != "HKCU")) { other++; continue; }
            string name = k[2].Length == 0 ? "@" : "\"" + Esc(k[2]) + "\"", line; string[] p = kv.Value.Split('\t');
            if (p[0] != "1") line = name + "=-";  // was not there before: delete it
            else {
                if (p.Length < 3) { other++; continue; }
                string v; try { v = Encoding.UTF8.GetString(Convert.FromBase64String(p[2])); } catch { other++; continue; }
                int n; long q;
                if (p[1] == "DWord" && int.TryParse(v, out n)) line = name + "=dword:" + n.ToString("x8");
                else if (p[1] == "QWord" && long.TryParse(v, out q)) line = name + "=hex(b):" + Hex(BitConverter.GetBytes(q));
                else if (p[1] == "ExpandString") line = name + "=hex(2):" + Hex(Encoding.Unicode.GetBytes(v + "\0"));
                else if (p[1] == "Binary") line = name + "=hex:" + v.Replace('-', ',').ToLowerInvariant();
                else if (p[1] == "MultiString") line = name + "=hex(7):" + Hex(Encoding.Unicode.GetBytes(v.Length == 0 ? "\0" : v + "\0\0"));
                else if (p[1] == "String") line = name + "=\"" + Esc(v) + "\"";
                else { other++; continue; }
            }
            string key = (k[0] == "HKLM" ? "HKEY_LOCAL_MACHINE\\" : "HKEY_CURRENT_USER\\") + k[1];
            if (!keys.ContainsKey(key)) keys[key] = new List<string>();
            keys[key].Add(line); values++;
        }
        StringBuilder sb = new StringBuilder("Windows Registry Editor Version 5.00\r\n\r\n");
        sb.Append("; Believer Tweaks rescue file, ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append("\r\n");
        sb.Append("; Double-click it to put back the ").Append(values).Append(" registry values your PC had before the tweaks, then restart.\r\n");
        if (other > 0) sb.Append("; Not in this file: power plan, driver and boot settings. The app puts those back: open Undo and press Revert everything.\r\n");
        foreach (KeyValuePair<string, List<string>> kv in keys) { sb.Append("\r\n[").Append(kv.Key).Append("]\r\n"); foreach (string l in kv.Value) sb.Append(l).Append("\r\n"); }
        return sb.ToString();
    }

    // Legacy entries lack boundaries. Offer one setting at a time instead of guessing by time.
    public static List<string> LastBatch(List<JournalEntry> all, Func<string, bool> isOn) {
        var result = new List<string>();
        var seen = new HashSet<string>();
        string operation = null;
        for (int i = all.Count - 1; i >= 0; i--) {
            JournalEntry e = all[i];
            if (e.Operation == "repair" || (e.State != "ok" && e.State != "drifted" && e.State != "reverted")) continue;
            if (!seen.Add(e.Tweak) || e.State == "reverted" || !isOn(e.Tweak)) continue;
            if (operation == null) operation = e.Operation;
            if (operation != e.Operation) continue;
            result.Add(e.Tweak);
            if (string.IsNullOrEmpty(operation)) break;
        }
        return result;
    }

    // Switched-on registry tweaks whose original value is missing from the backup (should always be none).
    public static List<Tweak> Unsaved(IEnumerable<Tweak> tweaks) {
        Dictionary<string, string> b = Store.Load(Store.BackupFile);
        return tweaks.Where(t => t.IsOn() && t.Regs.Any(r => !b.ContainsKey(r.Hive + "|" + r.Path + "|" + r.Name))).ToList();
    }
}

partial class MainForm {
    Label rescueLine;
    void RescueShow() {
        if (rescueLine == null) return;
        List<Tweak> on = Tweaks.Everything.Where(t => t.IsOn()).ToList(); int bad = Rescue.Unsaved(on).Count;
        rescueLine.Text = on.Count == 0 ? "Nothing is switched on, so there is nothing to undo."
            : bad == 0 ? "Switched on: " + on.Count + ". Check each result after undo."
            : "Switched on: " + on.Count + ". No saved original for " + bad + " of them.";
        rescueLine.ForeColor = on.Count == 0 ? Theme.Dim : bad == 0 ? Theme.Good : Theme.Warn;
    }

    void UndoLast() {
        if (profBusy) return;
        List<Tweak> list = Rescue.LastBatch(Journal.All(), delegate(string id) { Tweak t = Tweaks.Get(id); return t != null && t.IsOn(); }).Select(id => Tweaks.Get(id)).ToList();
        if (list.Count == 0) { SetStatus("No recorded operation to undo. Check individual settings on the Undo page."); return; }
        string names = string.Join("\r\n", list.Take(20).Select(t => "• " + t.Title).ToArray()) + (list.Count > 20 ? "\r\nand " + (list.Count - 20) + " more" : "");
        if (Msg.Show(this, "Undo your last changes?\r\n\r\n" + names + "\r\n\r\nOnly the listed settings will be selected for undo. Check the results afterwards.", "Believer Tweaks", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        profBusy = true; Cursor = Cursors.WaitCursor; int n = 0; bool reboot = false; string err = null;
        foreach (Tweak t in list) { try { t.Disable(); n++; reboot |= t.Reboot; } catch (Exception ex) { err = t.Title + " — " + ex.Message; } Application.DoEvents(); }
        profBusy = false; Cursor = Cursors.Default; RefreshToggles(); LoadBackups();
        SetStatus(err != null ? "Revert error: " + err : "Tweaks reverted: " + n + (reboot ? ". Reboot to finish." : ""));
    }

    void SaveRescue() {
        // a double click writes the whole file, so a value the app has no note of stays out
        Dictionary<string, string> all = Store.Load(Store.BackupFile), own = all.Where(k => UndoSeals.Fine(k.Key, k.Value)).ToDictionary(k => k.Key, k => k.Value); int left = all.Count - own.Count;
        int n, other; string text = Rescue.RegFile(own, out n, out other);
        if (n == 0) { SetStatus(left > 0 ? "Nothing to save: the app has no note of the " + left + " saved value(s). Undo them one by one." : "Nothing to save yet: no registry value was changed."); return; }
        using (SaveFileDialog d = new SaveFileDialog()) {
            d.Filter = "Registry file (*.reg)|*.reg"; d.FileName = "Believer_rescue_" + DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".reg";
            d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try { File.WriteAllText(d.FileName, text, Encoding.Unicode); SetStatus("Saved: rescue file with " + n + " original value(s)." + (left > 0 ? " Left out: " + left + " the app has no note of. Undo them one by one." : "")); } catch (Exception ex) { SetStatus("Error: " + ex.Message); }
        }
    }
}
