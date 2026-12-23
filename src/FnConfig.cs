// Fortnite settings: reads and changes the game's own settings file (GameUserSettings.ini, the same file the in-game
// menu writes). Only documented menu settings are touched: rendering mode, frame rate limit, V-Sync, motion blur and the
// quality levels. The game, its files and anti-cheat are not touched. Before the first change the whole file is copied
// to the app's folder; "Restore" (and Revert all) puts that copy back.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

class FnPreset {
    public string Id, Name, Desc;
    public List<string[]> Values = new List<string[]>();  // section, key, value
    public FnPreset(string id, string name, string desc) { Id = id; Name = name; Desc = desc; }
    public FnPreset V(string section, string key, string value) { Values.Add(new[] { section, key, value }); return this; }
}

static class FnConfig {
    public const string Gus = "/Script/FortniteGame.FortGameUserSettings", Scal = "ScalabilityGroups", Rhi = "D3DRHIPreference";
    public static string IniPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini");
    public static string BackupPath { get { return Path.Combine(Store.Dir, @"fortnite\GameUserSettings.before.ini"); } }
    public static bool Found { get { return File.Exists(IniPath); } }
    public static bool HasBackup { get { return File.Exists(BackupPath); } }
    public static bool Running() {
        foreach (string n in new[] { "FortniteClient-Win64-Shipping", "FortniteLauncher" })
            try { if (Process.GetProcessesByName(n).Length > 0) return true; } catch { }
        return false;
    }

    // ------------------------------------------------------------ ini text (pure, for the self-test)
    static bool IsSection(string line, string section) { string t = line.Trim(); return t.StartsWith("[") && t.EndsWith("]") && string.Equals(t.Substring(1, t.Length - 2), section, StringComparison.OrdinalIgnoreCase); }
    static bool IsKey(string line, string key) { string t = line.TrimStart(); return t.Length > key.Length && t[key.Length] == '=' && t.StartsWith(key, StringComparison.OrdinalIgnoreCase); }

    public static string Get(string text, string section, string key) {
        bool inSec = false;
        foreach (string raw in text.Split('\n')) {
            string line = raw.TrimEnd('\r');
            if (line.TrimStart().StartsWith("[")) { inSec = IsSection(line, section); continue; }
            if (inSec && IsKey(line, key)) return line.Substring(line.IndexOf('=') + 1).Trim();
        }
        return null;
    }

    // Sets one value; adds the key at the end of its section, or the section at the end of the file, when they are missing.
    public static string Set(string text, string section, string key, string value) {
        string nl = text.Contains("\r\n") ? "\r\n" : "\n";
        List<string> lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        int sec = -1, end = lines.Count;
        for (int i = 0; i < lines.Count; i++) {
            if (lines[i].TrimStart().StartsWith("[")) {
                if (sec >= 0) { end = i; break; }
                if (IsSection(lines[i], section)) sec = i;
                continue;
            }
            if (sec >= 0 && IsKey(lines[i], key)) { lines[i] = key + "=" + value; return string.Join(nl, lines.ToArray()); }
        }
        if (sec >= 0) {
            int at = end; while (at - 1 > sec && lines[at - 1].Trim().Length == 0) at--;  // before the blank lines that end the section
            lines.Insert(at, key + "=" + value);
        } else {
            while (lines.Count > 0 && lines[lines.Count - 1].Trim().Length == 0) lines.RemoveAt(lines.Count - 1);
            lines.Add(""); lines.Add("[" + section + "]"); lines.Add(key + "=" + value); lines.Add("");
        }
        return string.Join(nl, lines.ToArray());
    }

    public static string ApplyText(string text, FnPreset p, out int changed) {
        changed = 0;
        foreach (string[] v in p.Values) {
            string cur = Get(text, v[0], v[1]);
            if (cur != null && string.Equals(cur, v[2], StringComparison.OrdinalIgnoreCase)) continue;
            text = Set(text, v[0], v[1], v[2]); changed++;
        }
        return text;
    }

    // ------------------------------------------------------------ presets
    static readonly int[] Caps = { 30, 45, 50, 60, 75, 90, 100, 120, 144, 160, 165, 180, 200, 240, 360 };  // the in-game choices
    // FPS cap for a monitor: its refresh rate (the highest menu choice not above it); over 360 Hz: unlimited (0).
    public static int CapFor(int hz) {
        if (hz <= 0) return 0;
        if (hz > 360) return 0;
        int best = 30; foreach (int c in Caps) if (c <= hz + 1) best = c;
        return best;
    }
    public static int[] CapChoices { get { return Caps; } }

    static string F(int v) { return v.ToString(CultureInfo.InvariantCulture) + ".000000"; }

    public static FnPreset MaxFps(int cap) {
        return new FnPreset("maxfps", "Max FPS", "Performance rendering mode with everything that costs FPS turned off and a far view distance. The most frames and the lowest input delay; the game looks simpler.")
            .V(Rhi, "PreferredRHI", "dx11").V(Rhi, "PreferredFeatureLevel", "es31")
            .V(Gus, "FrameRateLimit", F(cap)).V(Gus, "bUseVSync", "False").V(Gus, "bMotionBlur", "False").V(Gus, "bShowGrass", "False")
            .V(Scal, "sg.ResolutionQuality", F(100)).V(Scal, "sg.ViewDistanceQuality", "2").V(Scal, "sg.AntiAliasingQuality", "0").V(Scal, "sg.ShadowQuality", "0")
            .V(Scal, "sg.GlobalIlluminationQuality", "0").V(Scal, "sg.ReflectionQuality", "0").V(Scal, "sg.PostProcessQuality", "0").V(Scal, "sg.TextureQuality", "0")
            .V(Scal, "sg.EffectsQuality", "0").V(Scal, "sg.FoliageQuality", "0").V(Scal, "sg.ShadingQuality", "0");
    }
    public static FnPreset Balanced(int cap) {
        return new FnPreset("balanced", "Balanced (DirectX 12)", "DirectX 12 with shadows, global illumination and reflections off: a clear picture at high FPS on a strong graphics card. The first matches after a game update can stutter while shaders compile.")
            .V(Rhi, "PreferredRHI", "dx12").V(Rhi, "PreferredFeatureLevel", "sm6")
            .V(Gus, "FrameRateLimit", F(cap)).V(Gus, "bUseVSync", "False").V(Gus, "bMotionBlur", "False").V(Gus, "bShowGrass", "False")
            .V(Scal, "sg.ResolutionQuality", F(100)).V(Scal, "sg.ViewDistanceQuality", "3").V(Scal, "sg.AntiAliasingQuality", "1").V(Scal, "sg.ShadowQuality", "0")
            .V(Scal, "sg.GlobalIlluminationQuality", "0").V(Scal, "sg.ReflectionQuality", "0").V(Scal, "sg.PostProcessQuality", "0").V(Scal, "sg.TextureQuality", "2")
            .V(Scal, "sg.EffectsQuality", "1").V(Scal, "sg.FoliageQuality", "0").V(Scal, "sg.ShadingQuality", "1");
    }

    // Balanced only for clearly strong desktop cards (GeForce RTX xx70 and up, Radeon RX x800 / 9070 and up); otherwise Max FPS.
    public static string Recommend(string gpu, bool laptop) {
        if (laptop || string.IsNullOrEmpty(gpu)) return "maxfps";
        string u = gpu.ToUpperInvariant();
        Match m = Regex.Match(u, @"RTX\s*(\d{2})(\d)0");
        if (m.Success) return int.Parse(m.Groups[2].Value) >= 7 && int.Parse(m.Groups[1].Value) >= 20 ? "balanced" : "maxfps";
        m = Regex.Match(u, @"RX\s*(\d)(\d)(\d)0");
        if (m.Success) {
            int tier = m.Groups[1].Value == "9" ? int.Parse(m.Groups[3].Value) : int.Parse(m.Groups[2].Value);
            return tier >= 7 && m.Groups[1].Value != "5" ? "balanced" : "maxfps";
        }
        return "maxfps";
    }

    // What the file says now, in words, for the page.
    public static List<string[]> Describe(string text) {
        List<string[]> r = new List<string[]>();
        string fl = (Get(text, Rhi, "PreferredFeatureLevel") ?? "").ToLowerInvariant(), rhi = (Get(text, Rhi, "PreferredRHI") ?? "").ToLowerInvariant();
        string mode = fl == "es31" ? "Performance" : (fl == "sm6" || rhi == "dx12" ? "DirectX 12" : (fl == "sm5" || rhi == "dx11" ? "DirectX 11" : "Game default"));
        r.Add(new[] { "Rendering mode", mode });
        r.Add(new[] { "FPS limit", Cap(Get(text, Gus, "FrameRateLimit")) });
        r.Add(new[] { "V-Sync", OnOff(Get(text, Gus, "bUseVSync")) });
        r.Add(new[] { "Motion blur", OnOff(Get(text, Gus, "bMotionBlur")) });
        r.Add(new[] { "3D resolution", Pct(Get(text, Scal, "sg.ResolutionQuality")) });
        r.Add(new[] { "View distance", Level(Get(text, Scal, "sg.ViewDistanceQuality"), new[] { "Near", "Medium", "Far", "Epic", "Epic" }) });
        r.Add(new[] { "Shadows", Level(Get(text, Scal, "sg.ShadowQuality"), new[] { "Off", "Medium", "High", "Epic", "Epic" }) });
        r.Add(new[] { "Textures", Level(Get(text, Scal, "sg.TextureQuality"), new[] { "Low", "Medium", "High", "Epic", "Epic" }) });
        return r;
    }
    static string Cap(string v) { double d; if (v == null || !double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return "-"; return d <= 0 ? "Unlimited" : ((int)Math.Round(d)) + " FPS"; }
    static string OnOff(string v) { return v == null ? "-" : (v.Equals("True", StringComparison.OrdinalIgnoreCase) ? "On" : "Off"); }
    static string Pct(string v) { double d; if (v == null || !double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return "-"; return ((int)Math.Round(d)) + "%"; }
    static string Level(string v, string[] names) { int i; if (v == null || !int.TryParse(v, out i) || i < 0) return "-"; return names[Math.Min(i, names.Length - 1)]; }

    // ------------------------------------------------------------ the file
    // Keeps the file's own encoding (UTF-16 with a BOM, UTF-8 with or without one) and its read-only flag.
    static Encoding Detect(byte[] b) {
        if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return new UnicodeEncoding(false, true);
        if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return new UTF8Encoding(true);
        return new UTF8Encoding(false);
    }
    public static string Read() {
        byte[] b = File.ReadAllBytes(IniPath); Encoding e = Detect(b);
        int skip = e.GetPreamble().Length; return e.GetString(b, skip, b.Length - skip);
    }
    static void Write(string text) {
        Encoding e = Detect(File.ReadAllBytes(IniPath));
        FileAttributes a = File.GetAttributes(IniPath);
        if ((a & FileAttributes.ReadOnly) != 0) File.SetAttributes(IniPath, a & ~FileAttributes.ReadOnly);
        try {
            byte[] pre = e.GetPreamble(), body = e.GetBytes(text), all = new byte[pre.Length + body.Length];
            Buffer.BlockCopy(pre, 0, all, 0, pre.Length); Buffer.BlockCopy(body, 0, all, pre.Length, body.Length);
            string tmp = IniPath + ".bt-new"; File.WriteAllBytes(tmp, all);
            File.Copy(tmp, IniPath, true); File.Delete(tmp);
        } finally { try { File.SetAttributes(IniPath, a); } catch { } }
    }

    // Applies a preset. Returns how many settings changed. The original file is kept until Restore.
    public static int Apply(FnPreset p) {
        if (Settings.ReadOnly) throw new Exception("Read-only mode is on. Turn it off in Settings to change settings.");
        if (!Found) throw new Exception("Fortnite's settings file was not found. Start Fortnite once, close it, then try again.");
        if (Running()) throw new Exception("Close Fortnite first: it rewrites its settings file when it exits.");
        string before = Read(); int n;
        string after = ApplyText(before, p, out n);
        if (n == 0) return 0;
        if (!HasBackup) { Directory.CreateDirectory(Path.GetDirectoryName(BackupPath)); File.Copy(IniPath, BackupPath, false); File.SetAttributes(BackupPath, FileAttributes.Normal); }  // the copy keeps a read-only flag otherwise
        string id = Journal.Add("fortnite", "file|Fortnite|GameUserSettings.ini", Words(before), p.Name + ": " + Words(after), "pending");
        try { Write(after); }
        catch { Journal.SetState(id, "failed"); throw; }
        int left; ApplyText(Read(), p, out left);
        if (left != 0) { Journal.SetState(id, "failed"); throw new Exception("The game's settings file did not keep the new values."); }
        Journal.SetState(id, "ok");
        return n;
    }

    // Puts back the file exactly as it was before the first change.
    public static void Restore() {
        if (!HasBackup) return;
        if (Running()) throw new Exception("Close Fortnite first: it rewrites its settings file when it exits.");
        bool had = Found;
        string now = had ? Words(Read()) : null;
        FileAttributes a = had ? File.GetAttributes(IniPath) : FileAttributes.Normal;
        if (had && (a & FileAttributes.ReadOnly) != 0) File.SetAttributes(IniPath, a & ~FileAttributes.ReadOnly);
        try { Directory.CreateDirectory(Path.GetDirectoryName(IniPath)); File.Copy(BackupPath, IniPath, true); }
        finally { if (had) try { File.SetAttributes(IniPath, a); } catch { } }
        string was = Words(Read());
        File.SetAttributes(BackupPath, FileAttributes.Normal); File.Delete(BackupPath);
        Journal.Add("fortnite", "file|Fortnite|GameUserSettings.ini", now, was, "reverted");
    }

    static string Words(string text) { return string.Join(", ", Describe(text).Select(x => x[0] + " " + x[1]).ToArray()); }
}
