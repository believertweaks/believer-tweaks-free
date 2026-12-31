// The files for undo lie in %APPDATA%, where every program of the user can write, but the app puts their values back as administrator.
// So every old value the app saves also gets a mark in a registry key only administrators can write to. A value without its mark was
// put into the file by something else: it is not written back by itself, the user sees it and decides.
// - 1: saved by this app on this PC.
// - 2: was in the file when this version ran for the first time (saved by an older version). Put back without a question only where the
//   app itself has a setting for it.
// - Values any program of the user could write anyway (HKCU outside the policies) need no mark.
// A mark is the hash of address and value. It says nothing about the PC, and an old one does no harm: it only allows what the PC really had.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

class UndoDoubt : Exception {
    public readonly List<KeyValuePair<string, string>> Lines;
    public UndoDoubt(IEnumerable<KeyValuePair<string, string>> lines)
        : base("The saved old value was not written by this app on this PC, so it was not put back. Switch this setting off by itself on the Undo page to see the value and decide.") { Lines = lines.ToList(); }
}

static class UndoSeals {
    internal static RegistryHive Hive = RegistryHive.LocalMachine;             // the self-test works in a key of its own
    internal static string Root = @"SOFTWARE\BelieverTweaks";
    internal static bool Real = true;                                          // a test switch or a start without administrator rights keeps the marks only in memory (InRegistry)
    internal static Func<string, bool> Ask;                                    // set by the window. Without one (start, uninstaller) nothing doubtful is put back
    static readonly Dictionary<string, int> memory = new Dictionary<string, int>();
    static readonly object L = new object();
    const string Started = "first";
    static bool InRegistry { get { return Real && (Hive != RegistryHive.LocalMachine || (!SignInTask.DevRun && AdminFolder.Elevated)); } }
    static string Place { get { using (WindowsIdentity me = WindowsIdentity.GetCurrent()) return Root + "\\Undo\\" + me.User.Value; } }

    // Administrators and Windows itself, nothing taken over from the key above.
    internal static RegistrySecurity Rules() {
        RegistrySecurity s = new RegistrySecurity(); s.SetAccessRuleProtection(true, false);
        SecurityIdentifier admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null); s.SetOwner(admins);
        foreach (SecurityIdentifier who in new[] { admins, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null) })
            s.AddAccessRule(new RegistryAccessRule(who, RegistryRights.FullControl, InheritanceFlags.ContainerInherit, PropagationFlags.None, AccessControlType.Allow));
        return s;
    }
    static int Get(string name) {
        lock (L) {
            if (!InRegistry) { int m; return memory.TryGetValue(name, out m) ? m : 0; }
            using (RegistryKey b = RegistryKey.OpenBaseKey(Hive, RegistryView.Registry64)) using (RegistryKey k = b.OpenSubKey(Place)) {
                object v = k == null ? null : k.GetValue(name); return v is int ? (int)v : 0;
            }
        }
    }
    static void Put(string name, int mark) {
        lock (L) {
            if (!InRegistry) { memory[name] = mark; return; }
            using (RegistryKey b = RegistryKey.OpenBaseKey(Hive, RegistryView.Registry64)) {
                string at = "";
                foreach (string part in Place.Split('\\')) {  // one level after the other, so each new one has the rules from its first moment
                    at += (at.Length == 0 ? "" : "\\") + part;
                    using (RegistryKey k = b.OpenSubKey(at)) if (k != null) continue;
                    using (AdminFolder.Elevated ? b.CreateSubKey(at, RegistryKeyPermissionCheck.Default, Rules()) : b.CreateSubKey(at)) { }
                }
                using (RegistryKey k = b.OpenSubKey(at, true)) k.SetValue(name, mark, RegistryValueKind.DWord);
            }
        }
    }

    const string NicHead = @"HKLM|SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}\";
    static bool OfNic(string key) { return key.Length > NicHead.Length + 5 && key.StartsWith(NicHead, StringComparison.OrdinalIgnoreCase) && key[NicHead.Length + 4] == '|'; }
    static string Name(string key, string value) {
        if (OfNic(key)) key = NicHead + key.Substring(NicHead.Length + 4);  // the number of a card can change, its saved values move along
        using (SHA256 h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(key.ToLowerInvariant() + "\n" + value))).Replace("-", "");
    }
    // What only an administrator could change without the app.
    internal static bool Guarded(string key) {
        if (key.StartsWith("HKLM|", StringComparison.Ordinal)) return true;
        if (key.StartsWith("HKCU|", StringComparison.Ordinal)) return ("\\" + key.Split('|')[1] + "\\").IndexOf(@"\Policies\", StringComparison.OrdinalIgnoreCase) >= 0;
        return key == "hyperv" || key.StartsWith("boot_", StringComparison.Ordinal) || key.StartsWith("dns_", StringComparison.Ordinal);
    }

    // Called with every old value the app saves, before it goes into the file. A mark that can't be written only means a question later.
    public static void Seal(string key, string value) {
        if (!Guarded(key)) return;
        try { Put(Name(key, value), 1); } catch (Exception) { }
    }
    public static bool Fine(string key, string value) {
        if (!Guarded(key)) return true;
        int mark = Get(Name(key, value)); return mark == 1 || (mark == 2 && Known(key, value));
    }
    public static void Need(string key, string value) { if (!Fine(key, value)) throw new UndoDoubt(new[] { new KeyValuePair<string, string>(key, value) }); }
    // All of a setting at once, before the first value is put back.
    public static void Need(Dictionary<string, string> saved, IEnumerable<string> keys) {
        List<KeyValuePair<string, string>> bad = keys.Distinct().Where(k => saved.ContainsKey(k) && !Fine(k, saved[k])).Select(k => new KeyValuePair<string, string>(k, saved[k])).ToList();
        if (bad.Count > 0) throw new UndoDoubt(bad);
    }

    // Once per user, before this version changes anything: what older versions saved is noted as theirs.
    public static void First() {
        if (Get(Started) != 0) return;
        List<KeyValuePair<string, string>> old = Store.Load(Store.BackupFile).ToList();
        foreach (KeyValuePair<string, string> o in old) if (Guarded(o.Key)) { string n = Name(o.Key, o.Value); if (Get(n) == 0) Put(n, 2); }
        Put(Started, 1);
    }
    // The uninstaller put everything back: no mark is needed any more.
    public static void Clear() {
        lock (L) {
            memory.Clear(); if (!InRegistry) return;
            using (RegistryKey b = RegistryKey.OpenBaseKey(Hive, RegistryView.Registry64)) {
                b.DeleteSubKeyTree(Place, false);
                foreach (string at in new[] { Root + "\\Undo", Root }) {
                    using (RegistryKey k = b.OpenSubKey(at)) if (k == null || k.SubKeyCount > 0 || k.ValueCount > 0) return;
                    b.DeleteSubKey(at, false);
                }
            }
        }
    }

    // ---- does the app itself have a setting for this address?
    static string Text(string value) {  // the saved value as text, null = there was none
        string[] v = value.Split('\t'); if (v[0] != "1" || v.Length < 3) return null;
        try { return Encoding.UTF8.GetString(Convert.FromBase64String(v[2])); } catch (FormatException) { return "?"; }
    }
    static bool Known(string key, string value) {
        string[] k = key.Split('|'), v = value.Split('\t'); if (k.Length != 3) return key.IndexOf('|') < 0;  // the start options and DNS: checked again where they are used
        string text = Text(value); bool number = text == null || Regex.IsMatch(text, @"^-?\d{1,20}\z");
        const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        if (k[2] == "NameServer" && Regex.IsMatch(k[1], @"^SYSTEM\\CurrentControlSet\\Services\\Tcpip6?\\Parameters\\Interfaces\\\{[0-9a-f-]{36}\}\z", I)) return true;
        if (k[2] == "DODownloadMode" && k[1].Equals(Tweak.OldDelivery, StringComparison.OrdinalIgnoreCase)) return number;
        foreach (Tweak t in Tweaks.Everything) {
            if (t.RecoveryOnly) continue;  // made from the same files
            foreach (RegOp r in t.Regs) if (Same(key, r.Hive, r.Path, r.Name)) return number || v[1] == r.Kind.ToString();
        }
        foreach (Leftover l in Leftovers.All) if (l.Name != null && Same(key, l.Hive, l.Path, l.Name)) return number || v[1] == l.Kind.ToString();
        return false;
    }
    static bool Same(string key, string hive, string path, string name) { return key.Equals(hive + "|" + path + "|" + name, StringComparison.OrdinalIgnoreCase); }

    // ---- the question
    internal static string Question(string title, List<KeyValuePair<string, string>> lines) {
        StringBuilder sb = new StringBuilder("Put this old value back?\r\n\r\nThe app has no note that it saved the old value of \"" + title + "\" on this PC. An older version may have saved it, or another program changed the file. Choose No if you are not sure: nothing is changed then.\r\n\r\n");
        foreach (KeyValuePair<string, string> l in lines) {
            string[] k = l.Key.Split('|'); string t = k.Length == 3 ? Text(l.Value) : l.Value; if (t != null) t = Regex.Replace(t, @"[\x00-\x1F]+", " ");
            sb.Append("• ").Append(k.Length == 3 ? k[0] + "\\" + k[1] + "\\" + k[2] : l.Key).Append(": ").Append(t == null ? "removed" : t.Length == 0 ? "empty" : t.Length > 300 ? t.Substring(0, 300) + "..." : t).Append("\r\n");
        }
        return sb.ToString().TrimEnd();
    }
    // Yes makes the shown values the app's own. Only exactly these: a file that is changed again is asked about again.
    internal static bool Allow(string title, UndoDoubt d) {
        Func<string, bool> ask = Ask; if (ask == null || !ask(Question(title, d.Lines))) return false;
        foreach (KeyValuePair<string, string> l in d.Lines) Seal(l.Key, l.Value);
        return d.Lines.All(l => Fine(l.Key, l.Value));
    }
}

partial class MainForm {
    // From any thread. No is the answer of the Enter key, and of a window that is closed.
    internal bool AskUndo(string text) {
        Func<bool> show = delegate {
            using (Form f = Msg.Build(text, "Undo", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)) { f.AcceptButton = f.CancelButton; f.ActiveControl = f.CancelButton as Control; return f.ShowDialog(this) == DialogResult.Yes; }
        };
        try { return InvokeRequired ? (bool)Invoke(show) : show(); } catch (ObjectDisposedException) { return false; } catch (InvalidOperationException) { return false; }
    }
}
