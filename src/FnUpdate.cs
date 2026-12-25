// "After a Fortnite update", in every edition: what an update of the game can change on this PC, and what to do about it.
// It only looks: at the date of the game's program file, at the game's own settings file and at our own settings. It never
// opens the game's process and never writes to a file of the game. The one action is clearing the shader caches of Windows
// and the graphics driver. Source: Epic Games support, "Fortnite stutters heavily and has below expected performance on
// DirectX 12" (close the game and the launcher, empty the DXCache folders of NVIDIA or AMD, the first match may stutter).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

class FnFacts {
    public bool Found, IniFound, ReadOnly;
    public DateTime Updated;                                               // when the launcher wrote the game's program file
    public Dictionary<string, string> Set = new Dictionary<string, string>();  // the game's own settings, in words
    public int Own;                                                        // our settings that are on
    public List<string> Lost = new List<string>();                         // ... and that Windows no longer has
}
class FnLine {
    public string Id, Title, Text, Full, Act = ""; public int Level;       // Level as in Finding; Act: clear, file, undo
    public FnLine(string id, int level, string title, string text, string full, string act) { Id = id; Level = level; Title = title; Text = text; Full = full ?? text; Act = act ?? ""; }
}

static class FnUpdate {
    const int Fresh = 2, Known = 14;  // days: new shaders are still being built; an update is still worth naming
    public static Func<FnFacts> Read = ReadHere;

    static FnFacts ReadHere() {
        FnFacts f = new FnFacts();
        try {
            string exe = Sys.FnExe(); if (exe == null || !File.Exists(exe)) return f;
            f.Found = true; f.Updated = File.GetLastWriteTime(exe);
            if (FnConfig.Found) {
                f.ReadOnly = (File.GetAttributes(FnConfig.IniPath) & FileAttributes.ReadOnly) != 0;
                foreach (string[] kv in FnConfig.Describe(FnConfig.Read())) if (kv.Length > 1) f.Set[kv[0]] = kv[1];
                f.IniFound = f.Set.Count > 0;
            }
        } catch { }  // a file that is being written right now: the next look gets it
        foreach (Tweak t in Tweaks.Everything) { try { if (!t.IsOn()) continue; f.Own++; if (t.Holds() == false) f.Lost.Add(t.Title); } catch { } }
        return f;
    }

    // ------------------------------------------------------------ what the settings were before the update
    static string Pack(FnFacts f) { return f.Updated.Ticks + "|" + string.Join(";", f.Set.Select(k => k.Key + ":" + k.Value).ToArray()); }
    static Dictionary<string, string> Open(string s, out long ticks) {
        ticks = 0; int i = (s ?? "").IndexOf('|'); if (i <= 0 || !long.TryParse(s.Substring(0, i), NumberStyles.None, CultureInfo.InvariantCulture, out ticks)) return null;
        Dictionary<string, string> d = new Dictionary<string, string>();
        foreach (string p in s.Substring(i + 1).Split(';')) { int c = p.IndexOf(':'); if (c > 0) d[p.Substring(0, c)] = p.Substring(c + 1); }
        return d;
    }
    // now = the settings of this version of the game, old = the last ones of the version before. Null = not known yet.
    internal static Dictionary<string, string> Before(FnFacts f, ref string now, ref string old) {
        if (!f.Found || !f.IniFound) return null;
        long t; if (Open(now, out t) == null) old = ""; else if (f.Updated.Ticks != t) old = now;
        now = Pack(f); return Open(old, out t);
    }
    public static Dictionary<string, string> Remember(FnFacts f) {
        string now = Settings.Get("fn_now", ""), old = Settings.Get("fn_old", ""), n = now, o = old; Dictionary<string, string> d = Before(f, ref n, ref o);
        if (!SignInTask.DevRun) { if (o != old) Settings.Set("fn_old", o); if (n != now) Settings.Set("fn_now", n); }
        return d;
    }
    internal static List<string> Changed(Dictionary<string, string> was, Dictionary<string, string> now) {
        List<string> r = new List<string>(); if (was == null) return r;
        foreach (KeyValuePair<string, string> k in now) { string w; if (was.TryGetValue(k.Key, out w) && w != k.Value && w != "-" && k.Value != "-") r.Add(k.Key + " was " + w + ", is " + k.Value); }
        return r;
    }

    // ------------------------------------------------------------ the answer (pure, for the self-test)
    static int Age(FnFacts f, DateTime today) { return (today.Date - f.Updated.Date).Days; }
    static string Day(DateTime d) { return d.ToString("d MMMM", CultureInfo.InvariantCulture); }
    internal static string When(FnFacts f, DateTime today) { int a = Age(f, today); return (a <= 0 ? "today" : a == 1 ? "yesterday" : a + " days ago") + ", " + Day(f.Updated); }
    // Home speaks about an update for three days, until the page was opened.
    internal static bool Due(FnFacts f, string shown, DateTime today) { int a = Age(f, today); return f.Found && a >= 0 && a <= 3 && shown != f.Updated.Ticks.ToString(); }

    internal static List<FnLine> Judge(FnFacts f, Dictionary<string, string> before, DateTime today) {
        List<FnLine> r = new List<FnLine>(); if (!f.Found) return r; int age = Age(f, today); string mode; f.Set.TryGetValue("Rendering mode", out mode);
        r.Add(new FnLine("update", age <= Fresh ? Finding.Info : Finding.Ok, "Fortnite was updated " + When(f, today),
            age <= Fresh ? "Hitches in the first two or three matches are normal: new shaders are built." : age <= Known ? "New shaders are built after a few matches. What stutters later has another cause." : "No newer update on this PC.",
            age <= Fresh ? "Hitches in the first two or three matches are normal: the game builds new shaders. Play them before you change anything." : null, null));
        if (mode == "DirectX 12") r.Add(new FnLine("shader", Finding.Info, "DirectX 12 and its shader cache", "Hitches in every match, not only the first ones? Clear the cache.",
            "Hitches in every match, not only in the first ones? Epic suggests clearing the shader cache then. Close Fortnite and the Epic Games Launcher first. The first match afterwards may stutter.", "clear"));
        else if (mode != null && mode != "Game default") r.Add(new FnLine("shader", Finding.Ok, "Shader cache", "You play in " + (mode == "Performance" ? "Performance mode" : mode) + ". Epic suggests clearing it only for DirectX 12.", null, null));
        if (f.IniFound) {
            List<string> c = age <= Known ? Changed(before, f.Set) : new List<string>();
            if (c.Count > 0) r.Add(new FnLine("settings", Finding.Warn, c.Count == 1 ? "1 game setting is different now" : c.Count + " game settings are different now", string.Join("; ", c.ToArray()),
                "Different from before the update: " + string.Join("; ", c.ToArray()) + ". If that was not you, change it back in the game.", null));
            else r.Add(new FnLine("settings", Finding.Ok, "Game settings", before == null ? "Remembered now. After the next update you see here what it changed." : "The same as before the update.", null, null));
            if (f.ReadOnly) r.Add(new FnLine("file", Finding.Warn, "Fortnite can't save its settings", "Its settings file is read-only, so changes in the game are lost.",
                "The settings file of the game is read-only, so what you change in the game is lost at the next start. Right-click the file, choose Properties and untick Read-only. If you set this on purpose, leave it.", "file"));
        }
        if (f.Lost.Count > 0) r.Add(new FnLine("own", Finding.Warn, f.Lost.Count == 1 ? "1 setting of Believer Tweaks was undone" : f.Lost.Count + " settings of Believer Tweaks were undone", string.Join("; ", f.Lost.Take(3).ToArray()) + (f.Lost.Count > 3 ? " and " + (f.Lost.Count - 3) + " more" : ""),
            "Something changed them back: " + string.Join("; ", f.Lost.ToArray()) + ". Switch them off and on again.", "undo"));
        else if (f.Own > 0) r.Add(new FnLine("own", Finding.Ok, "Settings of Believer Tweaks", f.Own == 1 ? "The one that is on is still in place." : "All " + f.Own + " that are on are still in place.", null, null));
        return r;
    }

    // ------------------------------------------------------------ the shader caches
    // Windows' own, NVIDIA's (some drivers use the folder PerDriverVersion), AMD's and Intel's. The drivers use Local or LocalLow.
    internal static List<string> ShaderPlaces(string local) {
        List<string> all = new List<string> { Path.Combine(local, "D3DSCache") };
        foreach (string root in new[] { local, Path.Combine(Path.GetDirectoryName(local), "LocalLow") })
            foreach (string p in new[] { @"NVIDIA\DXCache", @"NVIDIA\GLCache", @"NVIDIA\PerDriverVersion\DXCache", @"NVIDIA\PerDriverVersion\GLCache", @"AMD\DxCache", @"AMD\DxcCache", @"Intel\ShaderCache" }) all.Add(Path.Combine(root, p));
        return all.Where((p, i) => i == 0 || Directory.Exists(p)).ToList();
    }
    internal static List<string> ShaderPlaces() { return ShaderPlaces(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)); }
    // The same words as the other repairs: what was done, or "!" and why not. Files in use are skipped.
    public static string ClearShaders(Action<string> say) {
        if (SignInTask.DevRun) return "!Test run: nothing is deleted.";
        if (FnConfig.Running()) return "!Close Fortnite and the Epic Games Launcher first, then try again.";
        say("Deleting the shader cache..."); long n = 0; foreach (string p in ShaderPlaces()) try { n += Sys.DeleteContents(p); } catch { }
        return "Cleared: " + Sys.Mb(n) + ". The first match may stutter.";
    }
    public static void ShowFile() { using (Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "/select,\"" + FnConfig.IniPath + "\"")) { } }
}

partial class MainForm {
    RoundPanel fnCard; RowList fnList; Label fnState; FnFacts fnFacts;

    void BuildFnCard(Panel p) {
        fnCard = Card(24, 92, 742, 76); p.Controls.Add(fnCard);
        IconBox ib = new IconBox("gamemode"); ib.Tint = Theme.Accent; ib.BackColor = Color.Transparent; ib.SetBounds(20, 18, 36, 36); fnCard.Controls.Add(ib);
        Lbl(fnCard, "After a Fortnite update", Theme.Head, Theme.Text, 69, 14, 420, 24);
        fnState = Lbl(fnCard, "Checking...", Theme.Small, Theme.Dim, 70, 40, 600, 18); Fluid.Set(fnState, "W");
        fnList = new RowList(); fnList.SetBounds(2, 70, 738, 60); Fluid.Set(fnList, "W"); fnCard.Controls.Add(fnList);
    }
    // Reads in the background; part of "Check again" on the page.
    void FnLook() { try { fnFacts = FnUpdate.Read(); } catch { fnFacts = new FnFacts(); } }
    void FnShow() {
        if (fnFacts == null) { fnList.Visible = false; fnCard.Height = 76; return; }
        List<FnLine> lines = FnUpdate.Judge(fnFacts, FnUpdate.Remember(fnFacts), DateTime.Now); int warn = lines.Count(l => l.Level >= Finding.Warn);
        fnState.Text = !fnFacts.Found ? "Fortnite was not found on this PC." : warn == 0 ? "FPS still lower than before? Nothing here stands out: measure it with Benchmark." : warn == 1 ? "1 thing to look at." : warn + " things to look at."; fnState.ForeColor = warn > 0 ? Theme.Warn : Theme.Dim;
        List<RowList.Row> rows = new List<RowList.Row>();
        foreach (FnLine x in lines) {
            FnLine l = x; RowList.Row r = new RowList.Row(); r.Icon = l.Level >= Finding.Warn ? "alert" : l.Level == Finding.Info ? "news" : "check"; r.Tint = l.Level >= Finding.Warn ? Theme.Warn : l.Level == Finding.Info ? Theme.Ice : Theme.Good; r.Title = l.Title; r.Sub = l.Text; r.Right = "";
            if (l.Act.Length > 0) { r.Acts = new[] { l.Act == "clear" ? "Clear" : l.Act == "file" ? "Show file" : "Open Undo" }; r.Do = delegate { FnAct(l.Act); }; }
            if (l.Full != l.Text) r.Click = delegate { Msg.Show(this, l.Full, l.Title, MessageBoxButtons.OK, MessageBoxIcon.Information); };
            rows.Add(r);
        }
        fnList.Visible = rows.Count > 0; if (rows.Count > 0) fnList.Set(rows); fnCard.Height = rows.Count > 0 ? fnList.Bottom + 8 : 76;
    }
    void FnAct(string act) {
        if (act == "clear") { FixItem f = fixes.FirstOrDefault(x => x.Id == "shader"); if (f != null) FixRun(f); }
        else if (act == "file") { try { FnUpdate.ShowFile(); } catch (Exception ex) { SetStatus("Error: " + ex.Message); } }
        else GoTo(Array.IndexOf(PageKeys, "backups"));
    }
}
