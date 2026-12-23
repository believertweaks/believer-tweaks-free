// What a setting would stop on THIS PC: a printer that is installed, a second keyboard language, WSL. Asked before a switch goes on, and
// such settings are left out when many are switched on at once. Only reads: registry, services, the device list, names of files. Nothing
// leaves the PC. A fact that can't be read says nothing: then only the general "Leave it off if" of the setting is there.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

class UseFact {
    public readonly string Here, Stops;  // what is on this PC, and what would stop
    public UseFact(string here, string stops) { Here = here; Stops = stops; }
    public override string ToString() { return Here + " " + Stops; }
}

static class InUse {
    internal static Func<string, UseFact> Fake;  // self-tests and pictures: never the real PC there
    static readonly Dictionary<string, KeyValuePair<DateTime, UseFact>> seen = new Dictionary<string, KeyValuePair<DateTime, UseFact>>();

    // null = nothing known. Kept for half a minute, because lists ask for many settings at once.
    public static UseFact Of(Tweak t) {
        if (t == null) return null;
        if (Fake != null) return Fake(t.Id);
        if (SignInTask.DevRun || !Known.Contains(t.Id)) return null;
        lock (seen) { KeyValuePair<DateTime, UseFact> k; if (seen.TryGetValue(t.Id, out k) && Math.Abs((DateTime.UtcNow - k.Key).TotalSeconds) < 30) return k.Value; }
        UseFact f; try { f = Look(t.Id); } catch (Exception) { f = null; }
        lock (seen) seen[t.Id] = new KeyValuePair<DateTime, UseFact>(DateTime.UtcNow, f);
        return f;
    }
    // For the cards, which are made while the window opens: without the one question that takes long.
    public static bool Quick(Tweak t) { return t != null && t.Id != "svc_sysmain" && Of(t) != null && !(t.Apply == null && t.Regs.Count > 0 && t.Holds() == true); }  // what is already set can't stop anything any more

    // The settings of a list that this PC does not need for anything. left: the others, as lines for a question, or "".
    public static List<Tweak> Split(List<Tweak> todo, out string left) {
        List<Tweak> go = new List<Tweak>(); List<string> l = new List<string>();
        foreach (Tweak t in todo) { UseFact f = Of(t); if (f == null) go.Add(t); else l.Add("\u2022 " + t.Title + ": " + f.Here); }
        left = l.Count == 0 ? "" : "\r\n\r\nLeft out, because this PC uses it:\r\n" + string.Join("\r\n", l.Take(8).ToArray()) + (l.Count > 8 ? "\r\nand " + (l.Count - 8) + " more" : "");
        return go;
    }

    internal static readonly HashSet<string> Known = new HashSet<string> {
        "keys", "g_contrast", "g_mousekeys", "g_narrator", "g_lang", "g_rgb", "dvr", "app_microsoft_microsoftstickynotes",
    };

    static UseFact Look(string id) {
        switch (id) {
            case "keys": return Keys_(Bit(@"Control Panel\Accessibility\StickyKeys"), Bit(@"Control Panel\Accessibility\Keyboard Response"), Bit(@"Control Panel\Accessibility\ToggleKeys"));
            case "g_contrast": return Bit(@"Control Panel\Accessibility\HighContrast") ? new UseFact("High Contrast is on right now.", "Its keyboard shortcut would stop working.") : null;
            case "g_mousekeys": return Bit(@"Control Panel\Accessibility\MouseKeys") ? new UseFact("Mouse Keys is on right now.", "Its keyboard shortcut would stop working.") : null;
            case "g_narrator": return Runs("Narrator") ? new UseFact("Narrator is reading right now.", "Its keyboard shortcut would stop working.") : null;
            case "g_lang": return Languages(InputLanguage.InstalledInputLanguages.Count);
            case "g_rgb": return Reg.Read("HKCU", @"Software\Microsoft\Lighting", "AmbientLightingEnabled") == "1" ? Lights(SubKeys(Registry.CurrentUser, @"Software\Microsoft\Lighting\Devices").Length) : null;
            case "dvr": return Clips(LastClip(), Reg.Read("HKCU", @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled") == "1", DateTime.Now);
            case "app_microsoft_microsoftstickynotes": return HasNotes() ? new UseFact("Sticky Notes has been used on this PC.", "Notes that are not synced to your account would be deleted with the app, and Undo can't bring them back.") : null;
        }
        return null;
    }

    // --- from a fact to a sentence: no reading here, so the self-test can ask for every case ---
    internal static UseFact Keys_(bool sticky, bool filter, bool toggle) {
        List<string> on = new List<string>(); if (sticky) on.Add("Sticky Keys"); if (filter) on.Add("Filter Keys"); if (toggle) on.Add("Toggle Keys");
        return on.Count == 0 ? null : new UseFact(And(on) + (on.Count == 1 ? " is" : " are") + " on right now.", on.Count == 1 ? "The keyboard shortcut for it would stop working." : "The keyboard shortcuts for them would stop working.");
    }
    internal static UseFact Languages(int n) { return n < 2 ? null : new UseFact("You have " + n + " keyboard layouts.", "Alt+Shift and Ctrl+Shift would no longer switch between them. Win+Space still does."); }
    internal static UseFact Lights(int n) { return n < 1 ? null : new UseFact("Windows controls the lights of " + (n == 1 ? "a device" : n + " devices") + ".", "The colors you chose in the Windows settings would go away."); }
    internal static UseFact Clips(DateTime? last, bool always, DateTime now) {
        if (always) return new UseFact("Game Bar records in the background.", "You could no longer save what just happened.");
        return last == null || (now - last.Value).TotalDays > 60 ? null : new UseFact("Your last Game Bar clip is from " + Day(last.Value) + ".", "Game Bar would no longer record.");
    }
    internal static string Day(DateTime d) { return d.ToString("d MMMM", CultureInfo.InvariantCulture); }
    internal static string And(List<string> l) { return l.Count < 2 ? string.Join("", l.ToArray()) : string.Join(", ", l.Take(l.Count - 1).ToArray()) + " and " + l[l.Count - 1]; }

    // --- reading ---
    static bool Bit(string path) { int n; return int.TryParse(Reg.Read("HKCU", path, "Flags"), out n) && (n & 1) != 0; }  // bit 1 of these Flags: the feature is on (winuser.h)
    static bool Runs(string process) { System.Diagnostics.Process[] p = System.Diagnostics.Process.GetProcessesByName(process); foreach (System.Diagnostics.Process x in p) x.Dispose(); return p.Length > 0; }
    static string[] SubKeys(RegistryKey root, string path) { using (RegistryKey k = root.OpenSubKey(path)) return k == null ? new string[0] : k.GetSubKeyNames(); }
    static bool HasNotes() { string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Packages\Microsoft.MicrosoftStickyNotes_8wekyb3d8bbwe\LocalState"); return File.Exists(Path.Combine(d, "plum.sqlite")); }

    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);
    // The folder of the Game Bar clips, wherever the person moved it. Only names and dates are read.
    static DateTime? LastClip() {
        IntPtr p = IntPtr.Zero; string dir;
        try { if (SHGetKnownFolderPath(new Guid("edc0fe71-98d8-4f4a-b920-c8dc133cb165"), 0, IntPtr.Zero, out p) != 0) return null; dir = Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); }
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
        DateTime best = DateTime.MinValue; foreach (FileInfo f in new DirectoryInfo(dir).EnumerateFiles("*.mp4")) if (f.LastWriteTime > best) best = f.LastWriteTime;
        return best == DateTime.MinValue ? (DateTime?)null : best;
    }
}

partial class MainForm {
    // Pictures and a check of the question with made-up facts: BT_SHOTS_PAGES=inuse. Nothing is switched on: the answer is always "Leave it as it is".
    internal static UseFact SampleUse(string id) {
        if (id == "g_lang") return InUse.Languages(2); if (id == "dvr") return InUse.Clips(DateTime.Now.AddDays(-3), false, DateTime.Now); if (id == "keys") return InUse.Keys_(true, false, false);
        return id == "zz_inuse" ? new UseFact("Made-up fact.", "Made-up effect.") : null;
    }
    internal string DevUse() {
        Tweak z = new Tweak("zz_inuse", "x", "Made-up setting", "Test.", false, false).Dw("HKCU", @"Software\BelieverTweaksSelfTest", "MadeUp", 1); Toggle tg = new Toggle(); int asked = 0; string said = "";
        System.Windows.Forms.Timer k = new System.Windows.Forms.Timer(); k.Interval = 200;
        k.Tick += delegate { foreach (Form o in Application.OpenForms.Cast<Form>().ToList()) if (o.Text == z.Title) { asked++; foreach (Button b in o.Controls[0].Controls.OfType<Button>().ToList()) said += b.Text + "|"; o.Controls[0].Controls.OfType<Button>().First(b => b.Text == "Leave it as it is").PerformClick(); return; } };
        bool self = License.RunningSelfTest; License.RunningSelfTest = true; k.Start(); tg.On = true; try { OnToggle(z, tg); } finally { License.RunningSelfTest = self; } k.Stop(); k.Dispose();
        bool yes = false; using (Form f = UseForm(z, SampleUse(z.Id), delegate { yes = true; })) { f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-4000, -4000); f.Show(); f.Controls[0].Controls.OfType<Button>().First(b => b.Text == "Apply anyway").PerformClick(); }
        return (asked == 1 && !tg.On && !z.IsOn() && yes ? "OK" : "FAILED") + ": asked " + asked + ", switch " + (tg.On ? "on" : "off") + ", setting " + (z.IsOn() ? "on" : "off") + ", the other button says yes: " + yes + ", buttons " + said;
    }
    // True = go ahead.
    bool ConfirmUse(Tweak t) {
        UseFact u = InUse.Of(t); if (u == null || t.WhyNot() != null) return true;  // does not fit this PC or is set already: Enable says why
        bool yes = false; using (Form f = UseForm(t, u, delegate { yes = true; })) f.ShowDialog(this);
        return yes;
    }
    internal Form UseForm(Tweak t, UseFact u, Action onYes) {
        Form f = new Form(); f.FormBorderStyle = FormBorderStyle.None; f.StartPosition = FormStartPosition.CenterParent; f.ShowInTaskbar = false; f.Text = t.Title; f.BackColor = Theme.Border; f.KeyPreview = true;
        f.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) f.Close(); };
        Panel body = new Panel(); body.BackColor = Theme.Bg; f.Controls.Add(body);
        CapsLabel cap = new CapsLabel("THIS PC USES IT"); cap.ForeColor = Theme.Warn; cap.SetBounds(24, 22, 300, 16); body.Controls.Add(cap);
        Label ti = Lbl(body, t.Title, Theme.Head, Theme.Text, 24, 42, 470, 10); ti.Height = Measure(ti) + 2; int y = ti.Bottom + 12;
        Label here = Lbl(body, u.Here, Theme.Body, Theme.Text, 24, y, 470, 10); here.UseMnemonic = false; here.Height = Measure(here) + 4; y = here.Bottom + 6;
        Label stops = Lbl(body, u.Stops, Theme.Body, Theme.Text, 24, y, 470, 10); stops.UseMnemonic = false; stops.Height = Measure(stops) + 4; y = stops.Bottom + 14;
        Label undo = Lbl(body, (t.Cat == "apps" ? "Undo installs the app again, without what was saved in it." : "You can undo it any time: your original setting is saved.") + (t.Reboot ? " Takes effect after a restart." : ""), Theme.Small, Theme.Dim, 24, y, 470, 10); undo.Height = Measure(undo) + 4; y = undo.Bottom + 18;
        Button leave = Btn(body, "Leave it as it is", true, 494 - 160, y, 160, delegate { f.Close(); });
        Btn(body, "Apply anyway", false, 494 - 160 - 10 - 140, y, 140, delegate { if (onYes != null) onYes(); f.Close(); });
        y += 38 + 22; body.SetBounds(1, 1, 520, y); f.ClientSize = new Size(522, y + 2); f.Shown += delegate { leave.Focus(); };
        Polish(f); return f;
    }
    static string WrapTip(string text) {
        StringBuilder sb = new StringBuilder(); int n = 0;
        foreach (string w in text.Split(' ')) { if (n > 0 && n + w.Length > 70) { sb.Append("\r\n"); n = 0; } else if (n > 0) { sb.Append(' '); n++; } sb.Append(w); n += w.Length; }
        return sb.ToString();
    }
    // One line under a card's switch, before the click.
    internal static string OffWhen(Tweak t) { string a = t.Cat != null ? t.Avoid : Tweaks.AvoidText(t.Id); return string.IsNullOrEmpty(a) || a.StartsWith("No specific") ? null : "Leave it off if: " + a; }
}
