// Believer Tweaks - Windows tweaks for Fortnite (every change can be reverted). Main file; other parts: Journal.cs, Account.cs, Profiles.cs, Pages.cs, SelfTest.cs
// Compatible with the C# 5 compiler that ships with Windows (csc.exe).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

// The look since 3.5: deep blue-black surfaces with thin frames and round corners, Poppins everywhere, mint for the main button and for what is on, blue icons.
static class Theme {
    public static Color Bg, Side, Card, CardHi, Border, Accent, Accent2, Text, Dim, Good, Warn, Bad, Ice, Sel, OnAccent;
    static Theme() { Colors(true); }  // usable before Init has read the settings
    public static Color On { get { return Good; } }  // switches that are on, live dots
    static Font F(string fam, string fallback, float size, FontStyle st) {
        try { Font f = new Font(fam, size, st); if (f.Name == fam) return f; f.Dispose(); } catch { }
        return new Font(fallback, size, st);
    }
    static readonly bool even = FontBox.Even = true;  // before the first font below
    // Large text (Settings): one point more everywhere and lighter small print. Read once at the start, so it needs a restart like the theme.
    public static readonly bool Large = AskLarge(); static readonly float More = Large ? 1f : 0f;
    static bool AskLarge() { try { return Environment.GetEnvironmentVariable("BT_SHOTS_LARGE") == "1" || Settings.Get("large_text", "0") == "1"; } catch { return false; } }
    public static readonly Font Logo = Fonts.Poppins("SemiBold", 12f),
        Title = Fonts.Poppins("SemiBold", 19f),
        Head = Fonts.Poppins("SemiBold", 11f + More),
        Huge = Fonts.Poppins("SemiBold", 27f),
        Page = Fonts.Poppins("SemiBold", 19.5f),  // page headers
        Big = Fonts.Poppins("SemiBold", 16f),     // numbers on the stat tiles and the clock
        Body = Fonts.Poppins("", 9f + More), Link = Fonts.Underlined(8.25f + More), Small = Fonts.Poppins("", 8.25f + More), Bold = Fonts.Poppins("Medium", 9.25f + More),
        Nav = Fonts.Poppins("Medium", 9f + More), Caps = Fonts.Poppins("Medium", 8f + More);  // captions, see G.Say
    public static Color Hover(bool accent) { return accent ? Anim.Mix(Accent, Bg, 0.16f) : Anim.Mix(CardHi, Text, 0.08f); }
    public static float Lum(Color c) { return (0.2126f * c.R + 0.7152f * c.G + 0.0722f * c.B) / 255f; }
    public static Color Contrast(Color c) { return Lum(c) > 0.55f ? Color.FromArgb(6, 18, 13) : Color.White; }
    static void Colors(bool dark) {
        if (dark) {
            Bg = Color.FromArgb(12, 12, 18); Side = Color.FromArgb(14, 14, 21); Card = Color.FromArgb(16, 16, 24); CardHi = Color.FromArgb(31, 32, 43); Border = Color.FromArgb(25, 26, 36);
            Text = Color.FromArgb(252, 252, 254); Dim = Color.FromArgb(134, 137, 150); Sel = Color.FromArgb(25, 26, 36); Accent = Color.FromArgb(52, 230, 160); Accent2 = Color.FromArgb(178, 186, 202);
            Good = Color.FromArgb(52, 230, 160); Warn = Color.FromArgb(246, 189, 84); Bad = Color.FromArgb(244, 98, 116); Ice = Color.FromArgb(108, 126, 255);
        } else {
            Bg = Color.FromArgb(243, 245, 249); Side = Color.FromArgb(250, 251, 253); Card = Color.FromArgb(255, 255, 255); CardHi = Color.FromArgb(233, 237, 243); Border = Color.FromArgb(219, 225, 234);
            Text = Color.FromArgb(16, 22, 33); Dim = Color.FromArgb(94, 104, 122); Sel = Color.FromArgb(226, 232, 241); Accent = Color.FromArgb(16, 122, 80); Accent2 = Color.FromArgb(70, 82, 104);
            Good = Color.FromArgb(18, 138, 90); Warn = Color.FromArgb(176, 112, 12); Bad = Color.FromArgb(204, 62, 62); Ice = Color.FromArgb(56, 100, 208);
        }
        if (Large) Dim = Anim.Mix(Dim, Text, 0.4f);
        OnAccent = Contrast(Accent);
    }
    public static void Init(bool dark) {
        Colors(dark);
        try {  // optional colour accent (Settings); empty = mint
            string hex = Settings.Get("accent_v2", "");
            if (hex.Length == 6) { Accent = Color.FromArgb(Convert.ToInt32(hex.Substring(0, 2), 16), Convert.ToInt32(hex.Substring(2, 2), 16), Convert.ToInt32(hex.Substring(4, 2), 16)); Accent2 = Anim.Mix(Accent, Text, 0.35f); }
        } catch { }
        OnAccent = Contrast(Accent);
    }
}

static class G {
    public static GraphicsPath RR(Rectangle r, int rad) {
        int d = Math.Max(1, Math.Min(rad, Math.Min(r.Width, r.Height) / 2)) * 2; GraphicsPath p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    // The surface of a banner: one flat tone a step lighter than a card.
    public static void HeroFill(Graphics g, GraphicsPath clip, Rectangle r) { HeroFill(g, clip, r, Color.Empty); }
    public static void HeroFill(Graphics g, GraphicsPath clip, Rectangle r, Color tint) {
        bool dark = Theme.Lum(Theme.Bg) < 0.5f;
        using (SolidBrush lb = new SolidBrush(Anim.Mix(Theme.Card, Theme.CardHi, dark ? 0.35f : 0.3f))) g.FillPath(lb, clip);
    }

    public static bool Dark { get { return Theme.Lum(Theme.Bg) < 0.5f; } }

    // Captions are kept in capitals in the code and shown in normal writing: "AVERAGE FPS" -> "Average FPS", "STALLS > 1 MS" -> "Stalls > 1 ms".
    static readonly HashSet<string> asIs = new HashSet<string> { "FPS", "GPU", "CPU", "RAM", "VRAM", "PC", "BIOS", "DNS", "USB", "SSD", "HDD", "ID", "ISP", "TCP", "UDP", "NIC", "P99", "NVIDIA", "AMD", "AM", "PM", "OK", "GB", "TB", "MB", "P", "E", "3D", "XMP" };
    static readonly HashSet<string> names = new HashSet<string> { "FORTNITE", "WINDOWS", "INTEL", "DISCORD", "PREMIUM", "PLUS", "PRO", "REALTEK", "MARVELL", "KILLER", "QUALCOMM", "BROADCOM" };
    public static string Say(string s) {
        if (string.IsNullOrEmpty(s) || s != s.ToUpperInvariant()) return s;
        string[] w = s.Split(' ');
        for (int i = 0; i < w.Length; i++) {
            if (w[i].Length == 0 || asIs.Contains(w[i].Trim('(', ')', ',', ':'))) continue;
            string low = w[i].ToLowerInvariant(); w[i] = low == "hz" ? "Hz" : low == "v-cache" ? "V-Cache" : low == "mediatek" ? "MediaTek" : (i == 0 && low != "ms") || names.Contains(w[i]) ? char.ToUpperInvariant(low[0]) + low.Substring(1) : low;
        }
        return string.Join(" ", w);
    }
}

class RoundPanel : Panel {
    public bool Hero, Glow; public Color Lit = Color.Empty;  // Lit: the colour of a card whose switch is on
    public Color Tint = Color.Empty; Bitmap cache;  // a hero panel: its colour
    public bool Selected { get; set; } float glow; bool hot;
    void Check() {
        if (!Glow || !IsHandleCreated) return;
        bool inside = ClientRectangle.Contains(PointToClient(Cursor.Position));
        if (inside == hot) return;
        hot = inside; float from = glow, target = inside ? 1f : 0f;
        Anim.Run(this, "g", 180, delegate(float t) { glow = from + (target - from) * t; Invalidate(); }, null);
    }
    protected override void OnControlAdded(ControlEventArgs e) {
        base.OnControlAdded(e);
        if (!Glow) return;
        e.Control.MouseEnter += delegate { Check(); }; e.Control.MouseLeave += delegate { Check(); };
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Check(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Check(); }
    protected override void Dispose(bool d) { if (d && cache != null) { cache.Dispose(); cache = null; } base.Dispose(d); }
    public RoundPanel() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; if (Plain) { g.Clear(BackColor); return; }
        g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), Radius)) {
            if (Hero) {  // drawn once per size: its texts are see-through and ask for it again and again
                if (cache == null || cache.Size != ClientSize) {
                    if (cache != null) cache.Dispose(); cache = new Bitmap(Math.Max(1, Width), Math.Max(1, Height));
                    using (Graphics c = Graphics.FromImage(cache)) {
                        c.Clear(Parent != null ? Parent.BackColor : Theme.Bg); c.SmoothingMode = SmoothingMode.AntiAlias; G.HeroFill(c, gp, ClientRectangle, Tint);
                    }
                }
                g.DrawImage(cache, ClientRectangle);
            }
            else using (SolidBrush b = new SolidBrush(BackColor)) g.FillPath(b, gp);
            Color edge = Hero ? (Tint.IsEmpty ? Anim.Mix(Theme.Border, Theme.Text, 0.12f) : Anim.Mix(Theme.Border, Tint, 0.08f)) : Lit.IsEmpty ? Theme.Border : Anim.Mix(Theme.Border, Lit, 0.26f);
            edge = Anim.Mix(edge, Theme.Text, glow * 0.22f);
            using (Pen bp = new Pen(edge)) g.DrawPath(bp, gp);
        }
        if (Selected) using (GraphicsPath sp = G.RR(new Rectangle(1, 1, Width - 3, Height - 3), Radius - 1)) using (Pen sel = new Pen(Theme.Accent, 2f)) g.DrawPath(sel, sp);
    }
    public int Radius = 10; public bool Plain;  // Plain: a row of a list, the card around it has the frame
}

class Toggle : Control {
    bool on; float pos; public event EventHandler Toggled; public event Action Changed;  // Toggled: the user clicked; Changed: also when the app sets it
    void Slide() { float from = pos, target = on ? 1f : 0f; Anim.Run(this, "p", 240, delegate(float t) { pos = from + (target - from) * t; Invalidate(); }, null); }
    public Toggle() { Size = new Size(46, 24); Cursor = Cursors.Hand; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
    public bool On { get { return on; } set { if (on == value) return; on = value; if (IsHandleCreated && Visible) Slide(); else { pos = on ? 1f : 0f; Invalidate(); } if (Changed != null) Changed(); } }
    protected override void OnClick(EventArgs e) { on = !on; Slide(); if (Changed != null) Changed(); if (Toggled != null) Toggled(this, EventArgs.Empty); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); Keyb.Reveal(this); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Space) { e.Handled = true; OnClick(EventArgs.Empty); } }
    protected override AccessibleObject CreateAccessibilityInstance() { return new Seen(this); }
    // What a screen reader is told: a check box, with its name and whether it is on.
    class Seen : ControlAccessibleObject {
        readonly Toggle t; public Seen(Toggle t) : base(t) { this.t = t; }
        public override AccessibleRole Role { get { return AccessibleRole.CheckButton; } }
        public override AccessibleStates State { get { return base.State | (t.on ? AccessibleStates.Checked : 0); } }
        public override string DefaultAction { get { return t.on ? "Turn off" : "Turn on"; } }
        public override void DoDefaultAction() { if (t.Enabled) t.OnClick(EventArgs.Empty); }
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        // A pill at the right end of the control: grey when off, mint when on; the round knob slides across.
        Color track = Anim.Mix(Anim.Mix(Theme.CardHi, Theme.Text, 0.06f), Theme.On, pos), knob = Anim.Mix(Anim.Mix(Theme.Dim, Color.White, G.Dark ? 0.75f : 1f), Color.White, pos);
        if (!Enabled) { track = Anim.Mix(track, Theme.Card, 0.6f); knob = Anim.Mix(knob, Theme.Card, 0.65f); }
        const int w = 40, h = 20; int x0 = Width - w - 1, y0 = (Height - h) / 2;
        using (GraphicsPath p = G.RR(new Rectangle(x0, y0, w, h), h / 2)) using (SolidBrush b = new SolidBrush(track)) g.FillPath(b, p);
        using (SolidBrush b = new SolidBrush(knob)) {  // the knob gets longer on its way across
            float d = h - 4, more = 6f * (float)Math.Sin(Math.PI * pos), at = x0 + 2 + (w - h) * pos - more * pos;
            using (GraphicsPath k = new GraphicsPath()) { k.AddArc(at, y0 + 2f, d, d, 90, 180); k.AddArc(at + more, y0 + 2f, d, d, 270, 180); k.CloseFigure(); g.FillPath(b, k); }
        }
        if (Focused && ShowFocusCues) Keyb.Ring(g, new Rectangle(Width - w - 4, 0, w + 3, Height - 1), 11);
    }
}

class Gauge : Control {
    public string Caption = ""; public bool Compact = false, NoPct, HighGood; float val, target;
    public Gauge() { Size = new Size(160, 160); DoubleBuffered = true; SetStyle(ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; }
    public float Val {
        get { return target; }
        set {
            target = Math.Max(0, Math.Min(100, value)); float from = val;
            if (Math.Abs(target - from) < 0.5f) { val = target; Invalidate(); return; }
            Anim.Run(this, "v", 500, delegate(float t) { val = from + (target - from) * t; Invalidate(); }, null);
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        if (BackColor != Color.Transparent) g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        int pad = Compact ? 6 : 14; float w = Compact ? 5f : 12f;
        Rectangle r = new Rectangle(pad, pad, Width - 2 * pad, Height - 2 * pad);
        using (Pen bg = new Pen(Theme.CardHi, w)) g.DrawArc(bg, r, Compact ? 0 : 135, Compact ? 360 : 270);
        if (val > 0.5f) using (Pen fg = new Pen(HighGood ? (val >= 45 ? Theme.Accent : Theme.Warn) : (val > 85 ? Theme.Warn : Theme.Accent), w)) {
            fg.StartCap = LineCap.Round; fg.EndCap = LineCap.Round;
            if (Compact) g.DrawArc(fg, r, -90, 360f * val / 100f); else g.DrawArc(fg, r, 135, 270f * val / 100f);
        }
        if (Compact) { TextRenderer.DrawText(g, ((int)val) + "%", Theme.Small, new Rectangle(0, 0, Width, Height), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); return; }
        TextRenderer.DrawText(g, Caption == "NOT TESTED" ? "\u2014" : ((int)val) + (NoPct ? "" : "%"), Theme.Title, new Rectangle(0, Height / 2 - 30, Width, 40), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, G.Say(Caption), Theme.Small, new Rectangle(0, Height / 2 + 8, Width, 20), Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

// ---------- Backup and state storage ----------
static class Store {
    public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BelieverTweaks");
    public static string BackupFile = Path.Combine(Dir, "backup.txt"), StateFile = Path.Combine(Dir, "state.txt");
    // The names of the switched-on settings that came from the pack, so undo without the pack can still say which one it is.
    public static string NamesFile { get { return Path.Combine(Dir, "undo_names.txt"); } }
    public static Dictionary<string, string> Load(string f) {
        Dictionary<string, string> d = new Dictionary<string, string>();
        lock (Gate) {
            string src = File.Exists(f) ? f : (f == BackupFile || f == StateFile) && File.Exists(f + ".bak") ? f + ".bak" : null;
            if (src != null) foreach (string l in File.ReadAllLines(src)) { int i = l.IndexOf('\t'); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); }
        }
        return d;
    }
    public static void Save(string f, Dictionary<string, string> d) {
        Directory.CreateDirectory(Dir);
        // Written to a new file first and swapped in whole, with the last version kept as .bak: these files hold the original
        // settings, and a crash or a power cut in the middle of a write must never lose them.
        lock (Gate) {
            byte[] data = new UTF8Encoding(false).GetBytes(string.Concat(d.Select(kv => kv.Key + "\t" + kv.Value + "\r\n").ToArray()));
            string tmp = f + ".new";
            using (FileStream s = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None)) { s.Write(data, 0, data.Length); s.Flush(true); }
            if (!File.Exists(f)) { File.Move(tmp, f); return; }
            try { File.Replace(tmp, f, f + ".bak", true); } catch (IOException) { File.Copy(f, f + ".bak", true); File.Copy(tmp, f, true); File.Delete(tmp); }
        }
    }
    static readonly object Gate = new object();
}

// ---------- Registry with backup ----------
static class Reg {
    public static RegistryKey Base(string hive) { return RegistryKey.OpenBaseKey(hive == "HKLM" ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, RegistryView.Registry64); }
    public static string Read(string hive, string path, string name) {
        using (RegistryKey b = Base(hive)) using (RegistryKey k = b.OpenSubKey(path)) {
            if (k == null) return null;
            return Text(k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames));
        }
    }
    // A value as text, for comparing and saving: binary as hex, a list of strings joined with zero characters, %variables% left as they are.
    static string Text(object o) {
        if (o == null) return null;
        byte[] d = o as byte[]; if (d != null) return BitConverter.ToString(d);
        string[] m = o as string[]; if (m != null) return string.Join("\0", m);
        return Convert.ToString(o);
    }
    static object Parse(string s, RegistryValueKind kind) {
        switch (kind) {
            case RegistryValueKind.DWord: return Convert.ToInt32(s);
            case RegistryValueKind.QWord: return Convert.ToInt64(s);
            case RegistryValueKind.Binary: return s.Length == 0 ? new byte[0] : s.Split('-').Select(x => Convert.ToByte(x, 16)).ToArray();
            case RegistryValueKind.MultiString: return s.Length == 0 ? new string[0] : s.Split('\0');
            default: return s;
        }
    }
    public static void Set(string hive, string path, string name, object val, RegistryValueKind kind) {
        using (RegistryKey b = Base(hive)) using (RegistryKey k = b.CreateSubKey(path)) k.SetValue(name, val, kind);
    }
    public static void Save(string hive, string path, string name) {
        Dictionary<string, string> map = Store.Load(Store.BackupFile); string key = hive + "|" + path + "|" + name;
        if (map.ContainsKey(key)) return;
        string v = "0\t\t";
        using (RegistryKey b = Base(hive)) using (RegistryKey k = b.OpenSubKey(path)) {
            if (k != null) { object o = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames); if (o != null) v = "1\t" + k.GetValueKind(name) + "\t" + Convert.ToBase64String(Encoding.UTF8.GetBytes(Text(o))); }
        }
        UndoSeals.Seal(key, v); map[key] = v; Store.Save(Store.BackupFile, map);
    }
    public static void Restore(string hive, string path, string name, bool keepBackup = false) {
        Dictionary<string, string> map = Store.Load(Store.BackupFile); string key = hive + "|" + path + "|" + name;
        if (!map.ContainsKey(key)) return;
        UndoSeals.Need(key, map[key]);  // the file can be changed by any program: only what the app saved is written back without a question
        string[] p = map[key].Split('\t');
        if (p[0] == "1") {
            string s = Encoding.UTF8.GetString(Convert.FromBase64String(p[2]));
            RegistryValueKind kind = (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), p[1]);
            Set(hive, path, name, Parse(s, kind), kind);
            if (Read(hive, path, name) != s) throw new Exception("Restore verification failed for " + name + ": expected " + s);
        } else {
            using (RegistryKey b = Base(hive)) using (RegistryKey k = b.OpenSubKey(path, true)) { if (k != null) k.DeleteValue(name, false); }
            if (Read(hive, path, name) != null) throw new Exception("Restore verification failed for " + name + ": the value is still present");
            if (path.IndexOf(@"\Policies\", StringComparison.OrdinalIgnoreCase) >= 0) try { DropIfEmpty(hive, path); } catch { }  // a policy key only the app needed
        }
        if (!keepBackup) { map.Remove(key); Store.Save(Store.BackupFile, map); }
    }
    public static void Delete(string hive, string path, string name) { using (RegistryKey b = Base(hive)) using (RegistryKey k = b.OpenSubKey(path, true)) if (k != null) k.DeleteValue(name, false); }
    // Deletes a key the app made once nothing is left in it.
    public static void DropIfEmpty(string hive, string path) {
        using (RegistryKey b = Base(hive)) {
            using (RegistryKey k = b.OpenSubKey(path)) if (k == null || k.ValueCount > 0 || k.SubKeyCount > 0) return;
            b.DeleteSubKey(path, false);
        }
    }
}

class CleanItem {
    public string Name, Svc; public string[] Paths; public bool Sel, Bin; public readonly bool Safe; public long Size;  // Sel: ticked; Safe: ticked by itself, so Maintenance may clean it
    public CleanItem(string n, bool def, string[] paths) { Name = n; Sel = Safe = def; Paths = paths; }
}

// ---------- System helpers ----------
// The server's pack names these methods as text ("Sys.UsbOn" ...). Since 3.3.2 the app finds them in a fixed table
// (Pack.Table), not by reflection, so the obfuscator renames this class like the rest of the paid app.
static class Sys {
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, int[] c, uint d);
    [DllImport("shell32.dll")] static extern int SHEmptyRecycleBin(IntPtr h, string root, uint flags);
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";  // + Run, Run32 or StartupFolder

    public static string Run(string file, string args) {
        // Never search the app directory, working directory or PATH for elevated tools.
        if (!Path.IsPathRooted(file)) {
            if (Path.GetFileName(file) != file) throw new ArgumentException("Expected a system tool name.");
            if (!Path.HasExtension(file)) file += ".exe";
            if (file.Equals("powershell.exe", StringComparison.OrdinalIgnoreCase))
                file = @"WindowsPowerShell\v1.0\powershell.exe";
            if (file.Equals("cmd.exe", StringComparison.OrdinalIgnoreCase)) args = "/d " + args;
            file = Path.Combine(Environment.SystemDirectory, file);
        }
        ProcessStartInfo psi = new ProcessStartInfo(file, args);
        psi.WorkingDirectory = Environment.SystemDirectory;
        psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
        using (Process p = Process.Start(psi)) { string o = p.StandardOutput.ReadToEnd(); o += p.StandardError.ReadToEnd(); p.WaitForExit(); return o; }
    }
    // Creates a Windows restore point through the documented SystemRestore WMI class. Returns null on success, otherwise the reason.
    public static string CreateRestorePoint() {
        try {
            using (ManagementClass mc = new ManagementClass(@"\\.\root\default:SystemRestore")) {
                object r = mc.InvokeMethod("CreateRestorePoint", new object[] { "Believer Tweaks", 12, 100 });
                if (r == null) return "Windows did not return a restore point status.";
                return Convert.ToInt32(r) == 0 ? null : "Windows returned code " + r + "; System Protection may be off or a point was made recently";
            }
        } catch (Exception ex) { return ex.Message; }
    }

    public static void ApplyMouse() {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Mouse")) {
            int t1 = Convert.ToInt32(k.GetValue("MouseThreshold1", "6")), t2 = Convert.ToInt32(k.GetValue("MouseThreshold2", "10")), sp = Convert.ToInt32(k.GetValue("MouseSpeed", "1"));
            if (!SystemParametersInfo(4, 0, new int[] { t1, t2, sp }, 3)) throw new Exception("Windows could not apply the mouse settings.");
        }
    }
    public static void Svc(string name, bool enable) {
        Run("sc.exe", "config " + name + " start= " + (enable ? "auto" : "disabled"));
        Run("sc.exe", (enable ? "start " : "stop ") + name);
    }
    // Ryzen 9 X3D CPUs with two dies: AMD's driver keeps games on the 3D V-Cache die by parking the other one, which only works on Balanced.
    public static bool TwoDieX3D(string cpu) { return Regex.IsMatch(cpu ?? "", @"Ryzen 9 \d9\d\dH?X3D", RegexOptions.IgnoreCase); }
    public static string NeedPlan() {
        bool two = TwoDieX3D(Reg.Read("HKLM", @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString"));
        return two ? "Your Ryzen X3D has two core dies: AMD's driver needs the Balanced plan to keep games on the one with 3D V-Cache" : null;
    }

    // Generic power-plan setting with the originals saved, so reverting restores exactly what the user had.
    [DllImport("powrprof.dll")]
    static extern uint PowerReadACValueIndex(IntPtr root, ref Guid plan, ref Guid sub, ref Guid setting, out uint value);
    [DllImport("powrprof.dll")]
    static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid plan, ref Guid sub, ref Guid setting, out uint value);
    [DllImport("powrprof.dll")]
    static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr plan);
    [DllImport("powrprof.dll")]
    static extern uint PowerSetActiveScheme(IntPtr root, ref Guid plan);
    [DllImport("kernel32.dll")]
    static extern IntPtr LocalFree(IntPtr memory);

    public static string ActiveScheme() {
        IntPtr ptr;
        if (PowerGetActiveScheme(IntPtr.Zero, out ptr) != 0 || ptr == IntPtr.Zero) return "";
        try { return Marshal.PtrToStructure(ptr, typeof(Guid)).ToString(); }
        finally { LocalFree(ptr); }
    }

    internal static string ReadPower(string scheme, string sub, string set, bool battery) {
        Guid plan, group, setting;
        if (!Guid.TryParse(scheme, out plan) || !Guid.TryParse(sub, out group) || !Guid.TryParse(set, out setting)) return null;
        uint value;
        uint error = battery ? PowerReadDCValueIndex(IntPtr.Zero, ref plan, ref group, ref setting, out value)
                             : PowerReadACValueIndex(IntPtr.Zero, ref plan, ref group, ref setting, out value);
        return error == 0 ? value.ToString() : null;
    }

    public static string PwrQuery(string sub, string set, string which) {
        return ReadPower(ActiveScheme(), sub, set, which == "Current DC");
    }

    internal static void WritePower(string scheme, string sub, string set, string ac, string dc) {
        Guid plan = Guid.Parse(scheme);
        string target = plan + " " + Guid.Parse(sub) + " " + Guid.Parse(set) + " ";
        Run("powercfg", "/setacvalueindex " + target + uint.Parse(ac));
        if (!string.IsNullOrEmpty(dc)) Run("powercfg", "/setdcvalueindex " + target + uint.Parse(dc));
        if (scheme.Equals(ActiveScheme(), StringComparison.OrdinalIgnoreCase) && PowerSetActiveScheme(IntPtr.Zero, ref plan) != 0)
            throw new Exception("Windows could not activate the power settings.");
        if (ReadPower(scheme, sub, set, false) != ac || (!string.IsNullOrEmpty(dc) && ReadPower(scheme, sub, set, true) != dc))
            throw new Exception("Windows did not accept the power setting.");
    }

    public static void PwrOn(string key, string sub, string set, int v, bool includeBattery = true) {
        Dictionary<string, string> b = Store.Load(Store.BackupFile);
        string scheme = ActiveScheme();
        string ac = ReadPower(scheme, sub, set, false);
        string dc = includeBattery ? ReadPower(scheme, sub, set, true) : null;
        if (ac == null) throw new Exception("This power setting does not exist on this PC");
        string old; if (b.TryGetValue(key + "_scheme", out old) && PowerPlan.WentWithCopy(old)) { b.Remove(key + "_ac"); b.Remove(key + "_dc"); b.Remove(key + "_scheme"); }
        if (!b.ContainsKey(key + "_ac")) {
            b[key + "_ac"] = ac;
            b[key + "_dc"] = dc ?? "";
            b[key + "_scheme"] = scheme;
            Store.Save(Store.BackupFile, b);
        } else if (b.ContainsKey(key + "_scheme") && !scheme.Equals(b[key + "_scheme"], StringComparison.OrdinalIgnoreCase)) {
            throw new Exception("Revert this setting before applying it to a different power plan.");
        }
        try {
            WritePower(scheme, sub, set, v.ToString(), dc == null ? null : v.ToString());
        } catch {
            WritePower(scheme, sub, set, ac, dc);
            throw;
        }
    }

    public static bool PwrHolds(string sub, string set, int v) {
        string scheme = ActiveScheme();
        string ac = ReadPower(scheme, sub, set, false), dc = ReadPower(scheme, sub, set, true);
        if (ac == null) throw new Exception("no such power setting");
        return ac == v.ToString() && (dc == null || dc == v.ToString());
    }
    const string WifiSub = "19cbb8fa-5279-450e-9fac-8a3d5fedd0c1", WifiSet = "12bbebe6-58d6-4636-95bb-3217ef867c1a";
    public static void WifiOn() { PwrOn("wifi", WifiSub, WifiSet, 0); }
    public static void WifiOff() { PwrOff("wifi", WifiSub, WifiSet); }
    public static bool WifiHolds() { return PwrHolds(WifiSub, WifiSet, 0); }
    public static void PwrOff(string key, string sub, string set) {
        RestorePlan(key, sub, set, WritePower);
    }
    internal static void RestorePlan(string key, string sub, string set, Action<string,string,string,string,string> write, bool keepBackup = false) {
        Dictionary<string, string> b = Store.Load(Store.BackupFile);
        string scheme, ac, dc; Guid plan; uint acValue, dcValue = 0;
        if (!b.TryGetValue(key + "_scheme", out scheme) || !Guid.TryParse(scheme, out plan) ||
            !b.TryGetValue(key + "_ac", out ac) || !uint.TryParse(ac, out acValue) ||
            !b.TryGetValue(key + "_dc", out dc) || (dc.Length > 0 && !uint.TryParse(dc, out dcValue)))
            throw new Exception("Undo incomplete. The original power plan or its saved values are missing. No plan was changed.");
        if (!PowerPlan.WentWithCopy(scheme)) write(plan.ToString("D"), sub, set, acValue.ToString(), dc.Length == 0 ? "" : dcValue.ToString());
        if (!keepBackup) {
            b.Remove(key + "_ac"); b.Remove(key + "_dc"); b.Remove(key + "_scheme");
            Store.Save(Store.BackupFile, b);
        }
    }
    // The NVIDIA and AMD graphics cards (the Fixes page uses this list in Free too).
    static List<string> dgpus;
    public static List<string> DedicatedGpus() {
        if (dgpus != null) return dgpus;
        List<string> r = new List<string>();
        try {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\cimv2", "SELECT PNPDeviceID FROM Win32_VideoController"))
                foreach (ManagementBaseObject o in s.Get()) {
                    string id = Convert.ToString(o["PNPDeviceID"] ?? "").ToUpperInvariant();
                    if (id.StartsWith(@"PCI\VEN_10DE") || id.StartsWith(@"PCI\VEN_1002")) r.Add(id);
                }
        } catch { }
        dgpus = r; return r;
    }

    // Per-app GPU choice (Windows Settings > Graphics): the documented UserGpuPreferences value for the Fortnite exe.
    const string GpuKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
    public static void GpuOn() {
        string exe = FnExe(); if (exe == null) throw new Exception("Fortnite not found (check the installation in Epic Games Launcher)");
        Reg.Save("HKCU", GpuKey, exe); Reg.Set("HKCU", GpuKey, exe, WithDxSetting(Reg.Read("HKCU", GpuKey, exe), "GpuPreference", "2"), RegistryValueKind.String);
    }
    public static void GpuOff() { FnBack(GpuKey); }
    public static bool GpuHolds() { string exe = FnExe(); return exe == null || (Reg.Read("HKCU", GpuKey, exe) ?? "").Contains("GpuPreference=2"); }
    public static string NeedFortnite() { return FnExe() == null ? "Fortnite is not installed on this PC (Epic Games Launcher)" : null; }
    // The GPU choice only matters with two or more graphics adapters (e.g. laptop iGPU + dGPU). 0 = unknown: allow.
    static int gpuCount = -1;
    public static int GpuCount() {
        if (gpuCount >= 0) return gpuCount;
        int n = 0;
        try {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\cimv2", "SELECT PNPDeviceID FROM Win32_VideoController"))
                foreach (ManagementBaseObject o in s.Get()) { string id = Convert.ToString(o["PNPDeviceID"] ?? ""); if (id.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase)) n++; }
        } catch { n = 0; }
        gpuCount = n; return n;
    }
    public static string NeedGpuChoice() { return GpuCount() == 1 ? "This PC has one graphics card, nothing to choose" : NeedFortnite(); }

// "Optimizations for windowed games" (Windows 11): SwapEffectUpgradeEnable=1 inside the DirectXUserGlobalSettings string. Other settings in it are kept.
    const string DxKey = @"Software\Microsoft\DirectX\UserGpuPreferences", DxVal = "DirectXUserGlobalSettings";
    public static int WinBuild() { int b; return int.TryParse(Reg.Read("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber"), out b) ? b : 0; }
    public static string NeedWin11_24H2() { return WinBuild() < 26100 ? "Requires Windows 11 24H2 or newer" : null; }
    public static string NeedNotHome() { return (Reg.Read("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID") ?? "").StartsWith("Core") ? "Windows Home doesn't have this setting (Pro, Education and Enterprise do)" : null; }
    public static string NeedWin11() { return WinBuild() < 22000 ? "This setting is part of Windows 11; this PC runs an older Windows" : null; }
    public static string WithDxSetting(string cur, string name, string val) {
        List<string> parts = new List<string>();
        foreach (string p in (cur ?? "").Split(';')) { string q = p.Trim(); if (q.Length == 0 || q.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase)) continue; parts.Add(q); }
        parts.Add(name + "=" + val);
        return string.Join(";", parts.ToArray()) + ";";
    }
    public static void WinOptOn() {
        Reg.Save("HKCU", DxKey, DxVal);
        string want = WithDxSetting(Reg.Read("HKCU", DxKey, DxVal), "SwapEffectUpgradeEnable", "1");
        Reg.Set("HKCU", DxKey, DxVal, want, RegistryValueKind.String);
        if (Reg.Read("HKCU", DxKey, DxVal) != want) throw new Exception("Verification failed for " + DxVal);
    }
    public static void WinOptOff() { Reg.Restore("HKCU", DxKey, DxVal); }
    public static bool WinOptHolds() { return (Reg.Read("HKCU", DxKey, DxVal) ?? "").Contains("SwapEffectUpgradeEnable=1"); }

    [DllImport("ntdll.dll")] static extern int NtSetSystemInformation(int cls, IntPtr info, int len);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr h, uint acc, out IntPtr tok);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool LookupPrivilegeValue(string sys, string name, out long luid);
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct TOKPRIV { public int Count; public long Luid; public int Attr; }
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool AdjustTokenPrivileges(IntPtr tok, bool dis, ref TOKPRIV np, int len, IntPtr prev, IntPtr ret);
    // Empties the standby list (cached file data). Returns null on success, otherwise the reason.
    public static string PurgeStandby() {
        try {
            IntPtr tok; if (!OpenProcessToken(Process.GetCurrentProcess().Handle, 0x28, out tok)) return "could not open the process token";
            long luid; if (!LookupPrivilegeValue(null, "SeProfileSingleProcessPrivilege", out luid)) return "privilege lookup failed";
            TOKPRIV tp = new TOKPRIV(); tp.Count = 1; tp.Luid = luid; tp.Attr = 2;
            AdjustTokenPrivileges(tok, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
            IntPtr mem = Marshal.AllocHGlobal(4); Marshal.WriteInt32(mem, 4);
            int st = NtSetSystemInformation(80, mem, 4); Marshal.FreeHGlobal(mem);
            return st == 0 ? null : "Windows returned status 0x" + st.ToString("X") + " (run the app as administrator)";
        } catch (Exception ex) { return ex.Message; }
    }
    // Where Fortnite is. First what the launcher tells Windows: one that is installed for a single user keeps no list in ProgramData.
    // Then the list of the older launcher, then the usual folder.
    public static string FnExe() {
        List<string> p = new List<string>();
        foreach (string hive in new[] { "HKCU", "HKLM" }) try { p.Add(Reg.Read(hive, @"Software\Microsoft\Windows\CurrentVersion\Uninstall\EpicGames-Fortnite", "InstallLocation")); } catch { }
        try {
            string dat = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\UnrealEngineLauncher\LauncherInstalled.dat");
            if (File.Exists(dat)) p.Add(FnInList(File.ReadAllText(dat)));
        } catch { }
        p.Add(@"C:\Program Files\Epic Games\Fortnite"); return FnIn(p);
    }
    internal static string FnInList(string text) {
        Match m = Regex.Match(text, "\"InstallLocation\"\\s*:\\s*\"([^\"]+)\"[^{}]*?\"AppName\"\\s*:\\s*\"Fortnite\""); return m.Success ? m.Groups[1].Value.Replace("\\\\", "\\") : null;
    }
    // The first folder that really has the game in it.
    internal static string FnIn(IEnumerable<string> folders) {
        foreach (string f in folders) {
            if (string.IsNullOrEmpty(f)) continue;
            try { string p = Path.Combine(f.Trim(), @"FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe"); if (File.Exists(p)) return p; } catch (ArgumentException) { }  // not a path
        }
        return null;
    }
    // Undo goes by what was saved, not by where the game is now: it can have moved, or be gone.
    internal static void FnBack(string path) {
        string head = "HKCU|" + path + "|";
        foreach (string k in Store.Load(Store.BackupFile).Keys.Where(k => k.StartsWith(head, StringComparison.OrdinalIgnoreCase) && k.EndsWith(@"\FortniteClient-Win64-Shipping.exe", StringComparison.OrdinalIgnoreCase)).ToList())
            Reg.Restore("HKCU", path, k.Substring(head.Length));
    }
    const string Layers = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
    // A program's compatibility flags ("~ RUNASADMIN HIGHDPIAWARE") with one flag added; the others stay.
    public static string WithLayer(string cur, string flag) {
        List<string> p = (cur ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Where(x => x != "~" && !x.Equals(flag, StringComparison.OrdinalIgnoreCase)).ToList();
        p.Add(flag); return "~ " + string.Join(" ", p.ToArray());
    }
    public static void FsoOn() {
        string exe = FnExe(); if (exe == null) throw new Exception("Fortnite not found (check the installation in Epic Games Launcher)");
        Reg.Save("HKCU", Layers, exe); Reg.Set("HKCU", Layers, exe, WithLayer(Reg.Read("HKCU", Layers, exe), "DISABLEDXMAXIMIZEDWINDOWEDMODE"), RegistryValueKind.String);
    }
    public static void FsoOff() { FnBack(Layers); }
    public static bool FsoHolds() { string exe = FnExe(); return exe == null || (Reg.Read("HKCU", Layers, exe) ?? "").Contains("DISABLEDXMAXIMIZEDWINDOWEDMODE"); }

    public static string Gateway() {
        foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces()) {
            if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            foreach (GatewayIPAddressInformation g in ni.GetIPProperties().GatewayAddresses)
                if (g.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && g.Address.ToString() != "0.0.0.0") return g.Address.ToString();
        }
        return null;
    }
    public static string PingStat(string host, string gw) {
        List<long> t = new List<long>(); int lost = 0;
        using (Ping p = new Ping()) {
            for (int i = 0; i < 10; i++) {
                try { PingReply r = p.Send(host, 1000); if (r.Status == IPStatus.Success) t.Add(r.RoundtripTime); else lost++; } catch { lost++; }
                System.Threading.Thread.Sleep(150);
            }
        }
        string name = host == gw ? "Router (" + host + ")" : host;
        if (t.Count == 0) return name + ": no reply";
        return string.Format("{0}: avg {1:0} ms, min {2} / max {3} ms, loss {4}%", name, t.Average(), t.Min(), t.Max(), lost * 10);
    }

    public static string Mb(long b) {
        double m = b / 1048576.0; System.Globalization.CultureInfo c = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        return m >= 1024 ? string.Format(c, "{0:0.0} GB", m / 1024) : string.Format(c, m >= 10 || m == 0 ? "{0:0} MB" : "{0:0.0} MB", m);
    }
    // A folder that is only a link to another place (a junction or symbolic link).
    static bool IsLink(string d) { try { return (File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0; } catch { return true; } }
    public static long DirSize(string p) {
        long s = 0;
        try {
            if (!Directory.Exists(p)) return 0;
            foreach (string f in Directory.GetFiles(p)) { try { s += new FileInfo(f).Length; } catch { } }
            foreach (string d in Directory.GetDirectories(p)) if (!IsLink(d)) s += DirSize(d);
        } catch { }
        return s;
    }
    // Never goes into links: what they point to can be anywhere, such as the user's own documents.
    public static long DeleteContents(string p) {
        long freed = 0; if (!Directory.Exists(p)) return 0;
        try {
            foreach (string f in Directory.GetFiles(p)) { try { long l = new FileInfo(f).Length; File.Delete(f); freed += l; } catch { } }
            foreach (string d in Directory.GetDirectories(p)) { if (IsLink(d)) continue; freed += DeleteContents(d); try { Directory.Delete(d); } catch { } }
        } catch { }
        return freed;
    }
    public static void EmptyBin() { SHEmptyRecycleBin(IntPtr.Zero, null, 7); }
    [StructLayout(LayoutKind.Sequential)] struct BinInfo { public int Size; public long Bytes, Items; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref BinInfo i);
    public static long BinSize() { try { BinInfo i = new BinInfo(); i.Size = Marshal.SizeOf(typeof(BinInfo)); return SHQueryRecycleBin(null, ref i) == 0 ? i.Bytes : 0; } catch { return 0; } }

    public static List<StartItem> Startup() {
        List<StartItem> r = new List<StartItem>();
        foreach (string[] w in new[] { new[] { "HKCU", RunKey, "Run" }, new[] { "HKLM", RunKey, "Run" }, new[] { "HKLM", @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Run32" } }) {
            using (RegistryKey b = Reg.Base(w[0])) using (RegistryKey k = b.OpenSubKey(w[1])) {
                if (k == null) continue;
                foreach (string n in k.GetValueNames()) { string cmd = Convert.ToString(k.GetValue(n)); if (n.Length > 0 && cmd.Trim().Length > 0) r.Add(new StartItem(w[0], n, cmd, w[2])); }
            }
        }
        foreach (string[] w in new[] { new[] { "HKCU", Environment.GetFolderPath(Environment.SpecialFolder.Startup) }, new[] { "HKLM", Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup) } })
            try { if (w[1].Length > 0 && Directory.Exists(w[1])) foreach (string f in Directory.GetFiles(w[1])) if (!Path.GetFileName(f).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) r.Add(new StartItem(w[0], Path.GetFileName(f), f, "StartupFolder")); } catch { }
        return r;
    }
    public static bool StartupOff(StartItem s) {
        using (RegistryKey b = Reg.Base(s.Hive)) using (RegistryKey k = b.OpenSubKey(ApprovedKey + s.Mark)) {
            if (k == null) return false;
            byte[] d = k.GetValue(s.Name) as byte[];
            return d != null && d.Length > 0 && (d[0] & 1) == 1;
        }
    }
    public static void SetStartup(StartItem s, bool enable) {
        byte[] d = new byte[12]; d[0] = (byte)(enable ? 2 : 3);
        using (RegistryKey b = Reg.Base(s.Hive)) using (RegistryKey k = b.CreateSubKey(ApprovedKey + s.Mark)) k.SetValue(s.Name, d, RegistryValueKind.Binary);
    }
}

static class Ini {
    public static string Get(string file, string section, string key) {
        if (!File.Exists(file)) return null; string cur = "";
        foreach (string raw in File.ReadAllLines(file)) {
            string l = raw.Trim();
            if (l.StartsWith("[")) cur = l;
            else if (cur.Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase) && l.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)) return l.Substring(key.Length + 1);
        }
        return null;
    }
    public static void Set(string file, string section, string key, string val) {
        List<string> lines = new List<string>(File.Exists(file) ? File.ReadAllLines(file) : new string[0]);
        string hdr = "[" + section + "]"; int s = -1;
        for (int i = 0; i < lines.Count; i++) if (lines[i].Trim().Equals(hdr, StringComparison.OrdinalIgnoreCase)) { s = i; break; }
        if (s < 0) { lines.Add(""); lines.Add(hdr); lines.Add(key + "=" + val); }
        else {
            bool done = false;
            for (int j = s + 1; j < lines.Count && !lines[j].Trim().StartsWith("["); j++)
                if (lines[j].TrimStart().StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)) { lines[j] = key + "=" + val; done = true; break; }
            if (!done) lines.Insert(s + 1, key + "=" + val);
        }
        File.WriteAllLines(file, lines.ToArray());
    }
}

// ---------- Tweak definitions ----------
class RegOp {
    public string Hive, Path, Name; public object Val; public RegistryValueKind Kind;
    public RegOp(string h, string p, string n, object v, RegistryValueKind k) { Hive = h; Path = p; Name = n; Val = v; Kind = k; }
}

class Tweak {
    public string Id, Group, Title, Desc; public bool Exp, Reboot;
    public List<RegOp> Regs = new List<RegOp>();
    public Action Apply, Revert;
    public Tweak(string id, string group, string title, string desc, bool exp, bool reboot) {
        Id = id; Group = group; Title = title; Desc = desc; Exp = exp; Reboot = reboot;
    }
    // 3.3 (Pack.cs): FromPack = the definition comes from the server's pack, not from this app's code. Spec = how a library
    // helper (Svc, Task, Pwr) makes it again from data: its kind and arguments.
    public bool FromPack; public string[] Spec;
    public Tweak Dw(string hive, string path, string name, int v) { Regs.Add(new RegOp(hive, path, name, v, RegistryValueKind.DWord)); return this; }
    public Tweak Sz(string hive, string path, string name, string v) { Regs.Add(new RegOp(hive, path, name, v, RegistryValueKind.String)); return this; }
    public Tweak With(Action a, Action r) { Apply = a; Revert = r; return this; }
    public string Note = "";
    public Tweak Does(string s) { Note = s; return this; }
    // A line for the details that depends on this PC, such as the device a setting is about (null = nothing to say).
    Func<string> about;
    public Tweak About(Func<string> f) { about = f; return this; }
    public string Here() { try { return about == null ? null : about(); } catch { return null; } }
    // Library items (Catalog.cs): their category, tier (0 Free, 1 Plus, 2 Premium), whether "Apply recommended" includes them,
    // a short honest tag of what they do (PRIVACY, NO ADS...) and when to leave them off.
    public string Cat, Tag, Avoid; public int Tier; public bool Rec;
    public Tweak Tagged(string tag) { Tag = tag; return this; }
    public Tweak Skip(string why) { Avoid = why; return this; }
    // Big marks settings worth benchmarking on this PC.
    // Hidden = removed from the catalog because it did not help games: not shown or offered, but still reverted when it is on.
    // Deep = changes something Windows hides from its Settings app (scheduler, power-plan internals, drivers); shown in the DEEP section of a page.
    public bool Big, Hidden, Deep;
    public Tweak Strong() { Big = true; return this; }
    public Tweak Deeper() { Deep = true; return this; }
    public Tweak Retired() { Hidden = true; return this; }
    // Risky = a strong effect with a real cost (security, other features, heat). Shown in a RISKY section, only switched on by hand
    // after the user reads Risk and confirms; never part of a profile, Optimize now or Apply recommended.
    // Insecure = lowers a Windows security protection: Settings Guard never turns such a tweak back on by itself.
    public string Risk; public bool Insecure;
    public Tweak Risky(string why) { Risk = why; return this; }
    public Tweak LowersSecurity() { Insecure = true; return this; }
    // Why this tweak cannot or need not be applied on this PC (null = it can). Such tweaks are left out of Optimize.
    public Func<string> Blocker;
    public Tweak Needs(Func<string> f) { Blocker = f; return this; }
    public string WhyNot() {
        if (Hidden) return "This setting is retired. You can still undo it.";
        try {
            if (Id == "winopt" && Sys.WinBuild() < 22621) return "Requires Windows 11 22H2 or newer";
            string reason = Blocker == null ? null : Blocker();
            if (reason != null) return reason;
            if (Apply == null && Regs.Count > 0 && Holds() == true) return "These values are already set.";
            return null;
        } catch { return "Windows could not confirm that this setting is available."; }
    }
    // Accessibility Flags contain several independent preferences. Only clear HOTKEYACTIVE.
    internal static object Desired(RegOp op, string current) {
        if (op.Name != "Flags" || !op.Path.StartsWith(@"Control Panel\Accessibility\", StringComparison.OrdinalIgnoreCase)) return op.Val;
        uint flags;
        if (current == null) return op.Val;
        if (!uint.TryParse(current, out flags)) throw new Exception("Cannot read accessibility flags.");
        return (flags & ~4u).ToString();
    }

    public string Details() {
        StringBuilder sb = new StringBuilder();
        foreach (RegOp ro in Regs) {
            string value = ro.Name == "Flags" && ro.Path.StartsWith(@"Control Panel\Accessibility\", StringComparison.OrdinalIgnoreCase)
                ? "clear the shortcut bit (0x04)" : Convert.ToString(ro.Val);
            sb.AppendLine(ro.Hive + "\\" + ro.Path + "\\" + ro.Name + " = " + value + "  (" + ro.Kind + ")");
        }
        if (Note.Length > 0) { if (sb.Length > 0) sb.AppendLine(); sb.AppendLine(Note); }
        sb.AppendLine(); sb.Append("Check the Undo page after switching this tweak off. Keep your backups until you confirm the result.");
        return sb.ToString();
    }
    // Is the change still in place? Registry tweaks compare their values; tweaks that act through other tools (powercfg, NVAPI)
    // bring their own check. null = cannot tell on this PC. Used by Settings Guard to notice what an update put back.
    public Func<bool> Check;
    public Tweak Watch(Func<bool> f) { Check = f; return this; }
    public bool? Holds() {
        try {
            if (Check != null) return Check();
            if (Regs.Count == 0) return null;
            foreach (RegOp r in Regs) {
                string current = Reg.Read(r.Hive, r.Path, r.Name);
                if (current != Convert.ToString(Desired(r, current))) return false;
            }
            return true;
        } catch { return null; }
    }
    public bool IsOn() { return Store.Load(Store.StateFile).ContainsKey(Id); }
    internal string UndoError;
    internal bool RecoveryOnly;
    internal string[] RecoveryBackupKeys;
    // State survives history cleanup. Keep only the registry addresses, never commands or method names.
    internal static string UndoInfo(IEnumerable<string> keys) {
        string[] list = keys.Distinct().ToArray();
        if (list.Length == 0 || list.Any(x => !(x.StartsWith("HKLM|") || x.StartsWith("HKCU|")))) return "action";
        return "reg:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("\n", list)));
    }
    internal static void PreserveUndoInfo() {
        var state = Store.Load(Store.StateFile);
        var history = Journal.All();
        foreach (string id in state.Keys.Where(k => state[k] == "1").ToList())
            state[id] = UndoInfo(history.Where(e => e.Tweak == id).Select(e => e.Key));
        if (state.Count > 0) Store.Save(Store.StateFile, state);
    }
    public void Enable() { Enable(Guid.NewGuid().ToString("N")); }
    static readonly object Turn = new object();  // one change at a time: a switch works in the background while another page may change something too
    internal void Enable(string operation) { lock (Turn) { bool was = IsOn(); EnableNow(operation); if (Reboot && !was) RestartNote.Changed(Id, true); } }  // RestartBar.cs
    // A saved value without the app's mark stops the undo. The question comes outside the lock: the window may be waiting for it.
    internal void Disable(Action<RegOp, bool> restoreRegistry) {
        for (int asked = 0; ; asked++) {
            try { lock (Turn) { bool was = IsOn(); DisableNow(restoreRegistry); if (Reboot && was) RestartNote.Changed(Id, false); } return; }
            catch (UndoDoubt d) { if (asked >= 40 || !UndoSeals.Allow(Title, d)) throw; }
        }
    }
    internal const string OldDelivery = @"SOFTWARE\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Config";
    void EnableNow(string operation) {
        if (RecoveryOnly) throw new InvalidOperationException("This setting is available only for recovery.");
        if (!MainForm.CanApply(this)) throw new InvalidOperationException("Your plan does not include this setting.");
        // A repair must not claim ownership of an earlier change.
        if (IsOn()) operation = "repair";
        if (Settings.ReadOnly) throw new Exception("Read-only mode is on. Turn it off in Settings to change the system.");
        string why = WhyNot(); if (why != null) throw new Exception(why);
        // 4.0: noted before the first change, so a switch-on cut short by a crash is finished at the next start (Interrupted)
        bool mark = operation != "repair";
        if (mark) Interrupted.Begin(Id, operation);
        List<RegOp> done = new List<RegOp>(); string aid = null;
        try {
            foreach (RegOp r in Regs) {
                string current = Reg.Read(r.Hive, r.Path, r.Name);
                object value = Desired(r, current);
                string key = r.Hive + "|" + r.Path + "|" + r.Name, want = Convert.ToString(value);
                string id = Journal.Add(Id, key, current, want, "pending", operation);
                Reg.Save(r.Hive, r.Path, r.Name); done.Add(r);
                Reg.Set(r.Hive, r.Path, r.Name, value, r.Kind);
                string got = Reg.Read(r.Hive, r.Path, r.Name);
                if (got != want) { Journal.SetState(id, "failed"); throw new Exception("Verification failed for " + r.Name + ": expected " + want + ", found " + (got ?? "nothing")); }
                Journal.SetState(id, "ok");
            }
            if (Apply != null) { aid = Journal.Add(Id, "action|" + Id + "|", null, "applied", "pending", operation); Apply(); Journal.SetState(aid, "ok"); }
        } catch {
            // Every step of this switch-on is settled, also a registry value Windows refused: an entry left "pending" stops RestoreGate for good.
            try { foreach (JournalEntry e in Journal.All()) if (e.Tweak == Id && e.Operation == operation && e.State == "pending") Journal.SetState(e.Id, "failed"); } catch { }
            bool clean = true;
            foreach (RegOp r in done) { try { Reg.Restore(r.Hive, r.Path, r.Name); } catch { clean = false; } }
            if (mark && clean) { try { Interrupted.End(Id); } catch { } }  // else the next start tries the restore again
            throw;
        }
        Dictionary<string, string> s = Store.Load(Store.StateFile);
        s[Id] = Apply != null || Revert != null ? "action" : UndoInfo(Regs.Select(r => r.Hive + "|" + r.Path + "|" + r.Name));
        Store.Save(Store.StateFile, s);
        if (mark) { try { Interrupted.End(Id); } catch { } }
        if (FromPack) {
            try { var n = Store.Load(Store.NamesFile); if (!n.ContainsKey(Id) || n[Id] != Title) { n[Id] = Title; Store.Save(Store.NamesFile, n); } } catch { }
        }
    }
    public void Disable() {
        Disable(delegate(RegOp r, bool keepBackup) {
            string key = r.Hive + "|" + r.Path + "|" + r.Name, cur = Reg.Read(r.Hive, r.Path, r.Name);
            Reg.Restore(r.Hive, r.Path, r.Name, keepBackup);
            Journal.Add(Id, key, cur, Reg.Read(r.Hive, r.Path, r.Name), "reverted");
        });
    }
    void DisableNow(Action<RegOp, bool> restoreRegistry) {
        if (UndoError != null) throw new Exception(UndoError);
        string[] keys = null;
        if (RecoveryOnly) {
            keys = RecoveryBackupKeys ?? Regs.Select(r => r.Hive + "|" + r.Path + "|" + r.Name).ToArray();
            var saved = Store.Load(Store.BackupFile);
            if (keys.Length == 0 || keys.Any(key => !saved.ContainsKey(key)))
                throw new Exception("Undo incomplete. The original settings are missing. Keep your remaining backups.");
        }
        UndoSeals.Need(Store.Load(Store.BackupFile), Regs.Select(r => r.Hive + "|" + r.Path + "|" + r.Name).Concat(Id == "delivery" ? new[] { "HKLM|" + OldDelivery + "|DODownloadMode" } : new string[0]));
        foreach (RegOp r in Regs) restoreRegistry(r, RecoveryOnly);
        // Earlier releases wrote the local Delivery Optimization configuration.
        if (Id == "delivery") {
            const string path = OldDelivery;
            Reg.Restore("HKLM", path, "DODownloadMode", RecoveryOnly);
            if (RecoveryOnly) keys = keys.Concat(new[] { "HKLM|" + path + "|DODownloadMode" }).ToArray();
        }
        if (Revert != null) { Revert(); Journal.Add(Id, "action|" + Id + "|", "applied", null, "reverted"); }
        Dictionary<string, string> s = Store.Load(Store.StateFile); s.Remove(Id); Store.Save(Store.StateFile, s);
        try { var n = Store.Load(Store.NamesFile); if (n.Remove(Id)) Store.Save(Store.NamesFile, n); } catch { }
        // Keep every original value until the whole recovery has been verified and recorded.
        if (keys != null) {
            var saved = Store.Load(Store.BackupFile);
            foreach (string key in keys) saved.Remove(key);
            Store.Save(Store.BackupFile, saved);
        }
    }
}

// ---------- A switch-on cut short ----------
// Tweak.Enable notes the setting here before it changes anything and drops the note once the setting is recorded as on, or
// once a failed switch-on has been put back. A note still here at the next start means the app was closed in the middle
// (a crash, a power cut, ended in Task Manager). Finish() then makes it whole:
// - only registry values had changed: they go back to the originals saved before the change, as after a failed switch-on;
// - the setting's own action had already started: it is recorded as on, so it shows on its page and can be switched off.
// Values another switched-on setting also changed keep their original for that setting. Nothing here runs in a test switch.
static class Interrupted {
    static readonly object L = new object();
    public static string MarkFile { get { return Path.Combine(Store.Dir, "applying.txt"); } }
    public static string Report;  // a line for the status bar after the start, null = nothing was cut short
    internal static void Begin(string id, string operation) {
        lock (L) { Dictionary<string, string> m = Store.Load(MarkFile); m[id] = operation ?? ""; Store.Save(MarkFile, m); }
    }
    internal static void End(string id) {
        lock (L) {
            Dictionary<string, string> m = Store.Load(MarkFile);
            if (!m.Remove(id)) return;
            if (m.Count > 0) { Store.Save(MarkFile, m); return; }
            try { File.Delete(MarkFile); File.Delete(MarkFile + ".bak"); } catch { }
        }
    }
    internal static List<string> Open() { lock (L) return Store.Load(MarkFile).Keys.ToList(); }

    // Up to 4.0.1 a registry value Windows refused stayed "pending" in the journal, and RestoreGate then stopped every later change.
    // An entry without a note belongs to no open switch-on: it is only marked as failed. No Windows setting and no saved original is touched.
    internal static int Settle() {
        List<string> open = Open(); int n = 0;
        foreach (JournalEntry e in Journal.All()) {
            if (e.State != "pending" || open.Contains(e.Tweak)) continue;
            Journal.SetState(e.Id, "failed"); n++;
        }
        return n;
    }

    internal static void Finish() {
        Dictionary<string, string> m;
        lock (L) m = Store.Load(MarkFile);
        if (m.Count == 0) return;
        if (Settings.ReadOnly) { Report = "A change was cut short when the app closed. Turn off read-only mode in Settings to finish it."; return; }
        Dictionary<string, string> state = Store.Load(Store.StateFile), saved = Store.Load(Store.BackupFile);
        List<JournalEntry> journal = Journal.All();
        HashSet<string> owned = Owned(state);
        List<string> back = new List<string>(), adopted = new List<string>(), kept = new List<string>();
        foreach (KeyValuePair<string, string> kv in m) {
            string id = kv.Key, op = kv.Value;
            if (state.ContainsKey(id)) { End(id); continue; }  // it was recorded as on: nothing was cut short
            List<JournalEntry> mine = journal.Where(e => e.Tweak == id && e.Operation == op).ToList();
            Tweak t = Tweaks.Get(id);
            string name = t != null ? t.Title : id;
            if (mine.Any(e => e.Key.StartsWith("action|"))) {
                if (t == null) { kept.Add(name); continue; }  // its definition is not here (no pack yet): tried again at the next start
                state[id] = "action"; Store.Save(Store.StateFile, state);
                foreach (JournalEntry e in mine) if (e.State == "pending") Journal.SetState(e.Id, "failed");
                End(id); adopted.Add(name); continue;
            }
            bool clean = true;
            foreach (JournalEntry e in mine) {
                if (!(e.Key.StartsWith("HKLM|") || e.Key.StartsWith("HKCU|"))) continue;
                if (owned.Contains(e.Key) || !saved.ContainsKey(e.Key)) continue;  // kept for the setting that is on / never changed
                string[] p = e.Key.Split(new[] { '|' }, 3);
                if (p.Length != 3) { clean = false; continue; }
                try {
                    string cur = Reg.Read(p[0], p[1], p[2]);
                    Reg.Restore(p[0], p[1], p[2]); saved.Remove(e.Key);
                    Journal.Add(id, e.Key, cur, Reg.Read(p[0], p[1], p[2]), "reverted", op);
                } catch { clean = false; }
            }
            foreach (JournalEntry e in mine) if (e.State == "pending") Journal.SetState(e.Id, "failed");
            if (clean) { End(id); back.Add(name); } else kept.Add(name);
        }
        if (kept.Count > 0) Report = "A change was cut short when the app closed and could not be finished yet. Open the Undo page to review it.";
        else if (adopted.Count > 0) Report = Quote(adopted) + " being switched on when the app closed. It is shown as on now: switch it off if you don't want it.";
        else if (back.Count > 0) Report = Quote(back) + " being switched on when the app closed. What had changed is back as it was.";
    }
    static string Quote(List<string> names) { return names.Count == 1 ? "\"" + names[0] + "\" was" : names.Count + " settings were"; }
    // The registry values the switched-on settings changed: from their definitions, or from the addresses kept in the state file.
    static HashSet<string> Owned(Dictionary<string, string> state) {
        HashSet<string> keys = new HashSet<string>();
        foreach (KeyValuePair<string, string> kv in state) {
            Tweak t = Tweaks.Get(kv.Key);
            if (t != null) foreach (RegOp r in t.Regs) keys.Add(r.Hive + "|" + r.Path + "|" + r.Name);
            if (kv.Value.StartsWith("reg:"))
                try { foreach (string k in Encoding.UTF8.GetString(Convert.FromBase64String(kv.Value.Substring(4))).Split('\n')) keys.Add(k); } catch { }
        }
        return keys;
    }
}

static class Tweaks {
    public static List<Tweak> All = new List<Tweak>();
    // The tweaks the app offers: All without the retired ones.
    public static List<Tweak> Live { get { return All.Where(t => !t.Hidden).ToList(); } }
    // Tweaks that change what Windows hides from its Settings app: drivers, power-plan internals, the scheduler, security virtualization.
    static readonly string[] DeepIds = { "vbs", "throttle", "park", "msi", "usb", "fso", "ifeo", "mmcss", "pcie", "memcomp", "wifi", "netthrottle", "nicpower", "intmod", "nvpower", "nvlatency", "nvshader", "nvrefresh" };
    public static Tweak Get(string id) { return All.FirstOrDefault(t => t.Id == id) ?? Catalog.Items.FirstOrDefault(t => t.Id == id) ?? More.FirstOrDefault(t => t.Id == id); }
    // Switches outside the tweak pages and the library: one set per game, and the repairs of the Fixes page.
    static IEnumerable<Tweak> More {
        get {
            foreach (Tweak t in Leftovers.Fixes) yield return t;
            yield return DnsPick.Switch;  // the page DNS
        }
    }
    // Every switch of the app together: for reverting everything.
    public static IEnumerable<Tweak> Everything { get { return All.Concat(Catalog.Items).Concat(More); } }
    static Tweaks() {
        // --- Input ---
        All.Add(new Tweak("mouse", "input", "Disable mouse acceleration", "Turns off “Enhance pointer precision”: changes Windows pointer motion. Games using raw mouse input bypass this setting.", false, false)
            .Sz("HKCU", @"Control Panel\Mouse", "MouseSpeed", "0").Sz("HKCU", @"Control Panel\Mouse", "MouseThreshold1", "0").Sz("HKCU", @"Control Panel\Mouse", "MouseThreshold2", "0")
            .With(Sys.ApplyMouse, Sys.ApplyMouse).Does("The new values are also applied immediately with SystemParametersInfo, no log-off needed."));
        All.Add(new Tweak("keys", "input", "Disable Sticky Keys pop-ups", "Disables the Sticky/Filter/Toggle Keys pop-ups that minimize the game when you tap Shift repeatedly.", false, false)
            .Sz("HKCU", @"Control Panel\Accessibility\StickyKeys", "Flags", "506").Sz("HKCU", @"Control Panel\Accessibility\Keyboard Response", "Flags", "122").Sz("HKCU", @"Control Panel\Accessibility\ToggleKeys", "Flags", "58"));
        // --- System ---
        All.Add(new Tweak("power", "system", "Believer power plan", "A copy of your own power plan with the processor at full speed while plugged in. Switching it off brings your plan back and deletes the copy.", false, false)
            .With(PowerPlan.On, PowerPlan.Off).Watch(PowerPlan.Holds).Needs(Sys.NeedPlan).Strong().Does("Makes a copy of the power plan in use with powercfg, names it Believer Basic, Believer Performance or Believer My CPU and switches to it. In the copy, for the plugged-in state only: maximum processor state 100, energy performance preference 0, active cooling, and on desktops minimum processor state 100, each for every kind of core the processor has. Your own plan is not changed."));
        All.Add(new Tweak("gamemode", "system", "Windows Game Mode", "Enables Windows Game Mode for supported games. Results depend on the game and background workload.", false, false)
            .Dw("HKCU", @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1).Dw("HKCU", @"Software\Microsoft\GameBar", "AllowAutoGameMode", 1));
        All.Add(new Tweak("dvr", "system", "Disable Xbox Game Bar and background recording", "Disables Windows game capture and background recording. This may free resources while recording would otherwise be active.", false, false)
            .Dw("HKCU", @"System\GameConfigStore", "GameDVR_Enabled", 0).Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0)
            .Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 0).Dw("HKCU", @"Software\Microsoft\GameBar", "ShowStartupPanel", 0).Dw("HKCU", @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0));
        All.Add(new Tweak("bgapps", "system", "Block apps from running in the background", "Restricts background activity for Windows apps covered by the policy. Desktop applications and exempt services can still run.", false, false)
            .Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1).Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 2));
        // 3.5: in Free too (network preset). The pack still carries both for older versions, see Pack.Shared.
        All.Add(new Tweak("delivery", "net", "Don't share Windows updates with other PCs", "Sets the Windows Delivery Optimization policy to HTTP only. Windows can download updates without peer sharing.", false, false)
            .Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0));
        // 3.3.2: in Free too (a documented compatibility flag, fully reversible)
        All.Add(new Tweak("fso", "fn", "Fortnite: no fullscreen optimizations", "Sometimes lowers frame output latency; test it on your own PC. It is a compatibility flag on the game's exe.", true, false)
            .With(Sys.FsoOn, Sys.FsoOff).Watch(Sys.FsoHolds).Needs(Sys.NeedFortnite).Does("Adds the DISABLEDXMAXIMIZEDWINDOWEDMODE compatibility flag for the Fortnite executable under HKCU AppCompatFlags\\Layers. The previous value is restored on revert."));

        // --- Input (more) ---
        // --- System (more) ---
        // --- Network (more) ---
        All.Add(new Tweak("wifi", "net", "Wi-Fi adapter: maximum performance", "Requests maximum performance for Wi-Fi in the active power plan. Driver support varies.", false, false)
            .With(Sys.WifiOn, Sys.WifiOff).Watch(Sys.WifiHolds).Does("powercfg: sets Wireless Adapter Settings to Maximum Performance on the current plan. Original values are saved and restored. A cable is still better than Wi-Fi."));
        // --- Fortnite (more) ---
        // 3.3.2: in Free too (the same switch as Settings > Display > Graphics)
        All.Add(new Tweak("gpupref", "fn", "Make Fortnite use the high-performance GPU", "Requests the high performance GPU for Fortnite. The game and graphics driver can override this preference.", false, false)
            .With(Sys.GpuOn, Sys.GpuOff).Watch(Sys.GpuHolds).Needs(Sys.NeedGpuChoice).Strong().Does("Writes GpuPreference=2 for the Fortnite exe under HKCU\\Software\\Microsoft\\DirectX\\UserGpuPreferences. The previous value is restored on revert."));
        // --- Added in 2.3: the settings with the clearest effect on FPS and input delay ---
        // 3.3.2: these two Windows Settings switches are in Free too
        All.Add(new Tweak("winopt", "system", "Optimizations for windowed games", "Requests flip presentation for eligible windowed DirectX 10 and 11 games on supported Windows 11 builds.", false, false)
            .With(Sys.WinOptOn, Sys.WinOptOff).Watch(Sys.WinOptHolds).Needs(Sys.NeedWin11).Strong()
            .Does("Adds SwapEffectUpgradeEnable=1 to DirectXUserGlobalSettings under HKCU\\Software\\Microsoft\\DirectX\\UserGpuPreferences: the same switch as Settings > Display > Graphics > Optimizations for windowed games. Your other graphics settings in that value are kept; the original value is restored on revert. Restart the game after changing it."));
        All.Add(new Tweak("hags", "system", "Hardware-accelerated GPU scheduling", "Requests hardware GPU scheduling on supported systems. Restart and compare frame times with your graphics driver.", false, true)
            .Dw("HKLM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2)
            .Does("The same switch as Settings > Display > Graphics > Hardware-accelerated GPU scheduling. Needs a GPU and driver that support it (NVIDIA GTX 10 series or newer, AMD RX 5000 or newer); Windows ignores it otherwise. Takes effect after a reboot."));
        foreach (Tweak t in All) if (Array.IndexOf(DeepIds, t.Id) >= 0) t.Deeper();

    }
    public static string AvoidText(string id) {
        switch (id) {
            case "mouse": return "You are used to Windows pointer acceleration, or your aim is tuned around it. The feel changes at first: give it a few days.";
            case "keys": return "You rely on Sticky Keys, Filter Keys or Toggle Keys for accessibility. Keep them on in that case.";
            case "power": return "You are on a laptop and want long battery life, or the PC already runs hot or loud.";
            case "gamemode": return "Rarely, Game Mode makes one specific program misbehave. If that happens, turn it off.";
            case "dvr": return "You use the Xbox Game Bar or the built-in Windows game clip recording.";
            case "bgapps": return "You need Microsoft Store apps (mail, calendar, messaging) to update in the background.";
            case "fso": return "You rely on overlays or quick alt-tab: the game then uses the older fullscreen behaviour.";
            case "gpupref": return "You have a single graphics card (nothing changes), or you want Windows to decide which GPU runs the game.";
            case "winopt": return "A specific older game shows black screens or flickers in borderless mode after it. Switch it off again in that case.";
            case "hags": return "You see new stutters or crashes after the reboot (rare, mostly with old drivers). Update the graphics driver or switch it off.";
            default: return "No specific downsides are known. If you are unsure, leave it off.";
        }
    }
}

// ---------- measurements (PC Boost system test) ----------
class Meas {
    public bool Game, Ok; public string Error;
    public double Fps, Low1, Low01, P99, Lost, MaxGapMs; public int Stutters, Frames, Over1ms;
    public string Summary() {
        if (!Ok) return "FAILED: " + Error;
        if (Game) return string.Format("{0} frames | avg {1:0.0} FPS | 1% low {2:0.0} | 0.1% low {3:0.0} | p99 frame time {4:0.00} ms | stutters {5}", Frames, Fps, Low1, Low01, P99, Stutters);
        return string.Format("lost CPU time {0:0.0000}% | stalls over 1 ms: {1} | longest stall {2:0.00} ms", Lost, Over1ms, MaxGapMs);
    }
}

static class Lab {
    // Built-in system test: a pinned, high-priority thread spins and measures how often the CPU core is taken away from it.
    // Only the measuring thread is pinned (not the whole app), so the window stays responsive during the test.
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
    [DllImport("kernel32.dll")] static extern UIntPtr SetThreadAffinityMask(IntPtr h, UIntPtr mask);
    public static Meas SysTest(int seconds) {
        Meas m = new Meas();
        Process proc = Process.GetCurrentProcess();
        ProcessPriorityClass oldPri = proc.PriorityClass;
        System.Threading.ThreadPriority oldTp = System.Threading.Thread.CurrentThread.Priority;
        System.Threading.Thread.BeginThreadAffinity();
        UIntPtr oldAff = UIntPtr.Zero;
        try {
            oldAff = SetThreadAffinityMask(GetCurrentThread(), (UIntPtr)(1UL << (Math.Min(Environment.ProcessorCount, 63) - 1)));
            proc.PriorityClass = ProcessPriorityClass.High;
            System.Threading.Thread.CurrentThread.Priority = System.Threading.ThreadPriority.Highest;
            long freq = Stopwatch.Frequency, start = Stopwatch.GetTimestamp(), end = start + freq * seconds, prev = start, now = start;
            double lostUs = 0, maxUs = 0; int over1ms = 0;
            while (now < end) {
                now = Stopwatch.GetTimestamp();
                double gap = (now - prev) * 1000000.0 / freq;
                if (gap > 50) { lostUs += gap; if (gap > 1000) over1ms++; }
                if (gap > maxUs) maxUs = gap;
                prev = now;
            }
            double totalUs = (now - start) * 1000000.0 / freq;
            m.Lost = lostUs / totalUs * 100.0; m.Over1ms = over1ms; m.MaxGapMs = maxUs / 1000.0; m.Ok = true;
        } catch (Exception ex) { m.Error = ex.Message; }
        finally {
            try { proc.PriorityClass = oldPri; if (oldAff != UIntPtr.Zero) SetThreadAffinityMask(GetCurrentThread(), oldAff); } catch { }
            System.Threading.Thread.CurrentThread.Priority = oldTp;
            System.Threading.Thread.EndThreadAffinity();
        }
        return m;
    }

    // Statistics from frame times in ms: average FPS, 1 % and 0.1 % lows (average of the slowest frames), p99, stutters.
    public static Meas FromFrames(List<double> frames) {
        Meas m = new Meas(); m.Game = true;
        if (frames.Count < 200) { m.Error = "only " + frames.Count + " frames captured: be in a match, replay or Creative island while capturing"; return m; }
        List<double> ft = new List<double>(frames); ft.Sort();
        int n = ft.Count; double sum = 0; foreach (double x in ft) sum += x;
        int k1 = Math.Max(1, (int)Math.Ceiling(n * 0.01)), k01 = Math.Max(1, (int)Math.Ceiling(n * 0.001));
        double s1 = 0, s01 = 0;
        for (int a = 0; a < k1; a++) s1 += ft[n - 1 - a];
        for (int b = 0; b < k01; b++) s01 += ft[n - 1 - b];
        double median = ft[n / 2]; int stutters = 0;
        foreach (double x2 in ft) if (x2 > 2.5 * median) stutters++;
        m.Frames = n; m.Fps = 1000.0 * n / sum; m.Low1 = 1000.0 / (s1 / k1); m.Low01 = 1000.0 / (s01 / k01);
        // Nearest rank, converted to a zero-based index.
        m.P99 = ft[(int)Math.Ceiling(n * 0.99) - 1]; m.Stutters = stutters; m.Ok = true;
        return m;
    }

    // returns 1 = helps, 0 = no measurable change, -1 = hurts
    public static int Compare(Meas a, Meas b, double noise, out string text) {
        if (a.Game) {
            double dAvg = (b.Fps - a.Fps) / a.Fps * 100, dLow = (b.Low1 - a.Low1) / a.Low1 * 100;
            text = string.Format("avg FPS {0:0.0} -> {1:0.0} ({2:+0.0;-0.0}%), 1% low {3:0.0} -> {4:0.0} ({5:+0.0;-0.0}%), stutters {6} -> {7}", a.Fps, b.Fps, dAvg, a.Low1, b.Low1, dLow, a.Stutters, b.Stutters);
            if (dLow <= -3 || dAvg <= -3) return -1;
            if (dLow >= 3 && dAvg >= -2) return 1;
            return 0;
        }
        double th = Math.Max(0.15 * a.Lost, 1.5 * noise), d = a.Lost - b.Lost;
        text = string.Format("lost CPU time {0:0.0000}% -> {1:0.0000}% (noise {2:0.0000}%), stalls over 1 ms {3} -> {4}", a.Lost, b.Lost, noise, a.Over1ms, b.Over1ms);
        if (d > th) return 1;
        if (-d > th) return -1;
        return 0;
    }
}

// ---------- Main window ----------
partial class MainForm : Form {
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, int w, int l);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int a, int b, int c, int d, int e, int f);
    [StructLayout(LayoutKind.Sequential)] struct MEMSTAT { public uint dwLength, dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMSTAT m);

    List<Panel> pages = new List<Panel>(); List<NavBtn> navs = new List<NavBtn>();
    List<KeyValuePair<Tweak, Toggle>> pairs = new List<KeyValuePair<Tweak, Toggle>>();
    Label status; Timer timer; bool restoreMade;

    // --- window frame ---
    void Drag(object s, MouseEventArgs ev) {
        if (ev.Button != MouseButtons.Left) return;
        if (ev.Clicks >= 2) { SetFull(!full, false); return; }  // FullScreen.cs
        if (full) return;  // a full-screen window stays put
        ReleaseCapture(); SendMessage(Handle, 0xA1, 2, 0);
    }
    internal static void DragWindow(Form f) { ReleaseCapture(); SendMessage(f.Handle, 0xA1, 2, 0); }
    ToastView toast;
    void SetStatus(string t) { status.Text = t; Notify(t); }
    void Notify(string t) {
        if (!Prefs.Notify || t == null || t.Length == 0) return;
        if (toast == null) { toast = new ToastView(); toast.Place(ClientSize.Width - 360 - 16, ClientSize.Height - 54 - 40); Controls.Add(toast); }
        Color c;
        if (t.StartsWith("Error") || t.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0) c = Theme.Bad;
        else if (t.StartsWith("Enabled") || t.StartsWith("Reverted") || t.StartsWith("Profile ") || t.StartsWith("PC Boost") || t.StartsWith("Game session") || t.StartsWith("Boost undone") || t.StartsWith("DNS") || t.StartsWith("Results copied") || t.StartsWith("PC optimized") || t.StartsWith("Freed") || t.StartsWith("RAM") || t.StartsWith("Settings Guard put back") || t.StartsWith("Settings Guard on")) c = Theme.Good;
        else if (t.StartsWith("Saved") || t.StartsWith("Theme") || t.StartsWith("Accent") || t.StartsWith("Settings")) c = Theme.Accent;
        else return;
        toast.ShowMsg(t, c);
    }
    Label Lbl(Control parent, string text, Font f, Color col, int x, int y, int w, int h) {
        if (Theme.Large) { int line = f.Height; h = h < line + 1 ? line + 1 : h * 10 >= line * 16 && h < 2 * line + 2 ? 2 * line + 2 : h; }  // the heights below are written for the normal text size: one line or two
        if (f == Theme.Caps) text = G.Say(text);
        Label l = new Label(); l.AutoSize = false; l.Text = text; l.Font = f; l.ForeColor = col; l.SetBounds(x, y, w, h); parent.Controls.Add(l); return l;
    }
    internal static Button MkBtn(string text, bool accent) {
        AButton b = new AButton(); b.Text = text; b.Font = Theme.Bold; b.ForeColor = Theme.Contrast(accent ? Theme.Accent : Theme.CardHi); b.Cursor = Cursors.Hand;
        b.SetBase(accent ? Theme.Accent : Theme.CardHi, Theme.Hover(accent));
        return b;
    }
    Button Btn(Control parent, string text, bool accent, int x, int y, int w, EventHandler h) {
        Button b = MkBtn(text, accent); b.SetBounds(x, y, w, 38); b.Click += h; parent.Controls.Add(b); return b;
    }
    RoundPanel Card(int x, int y, int w, int h) { RoundPanel c = new RoundPanel(); c.Glow = true; c.SetBounds(x, y, w, h); return c; }
    ComboBox Combo(Control parent, int x, int y, int w, string[] items) {
        FlatCombo c = new FlatCombo();
        c.SetBounds(x, y - 2, w, 32); c.Items.AddRange(items); c.SelectedIndex = 0; parent.Controls.Add(c); return c;
    }
    CheckBox Chk(Control parent, string text, int x, int y, int w) {
        FlatCheck c = new FlatCheck(); c.Text = text; c.SetBounds(x, y - 2, w, 28); parent.Controls.Add(c); return c;
    }
    internal static NumBox Num(Control parent, int x, int y, int w, decimal min, decimal max, decimal val) {
        NumBox n = new NumBox(); n.SetBounds(x, y, w, 34); n.Minimum = min; n.Maximum = max; n.Value = val; parent.Controls.Add(n); return n;
    }
    Label TopBtn(string text, int x, EventHandler h) {
        Label l = new Label(); l.Text = text; l.Font = Theme.Head; l.ForeColor = Theme.Dim; l.TextAlign = ContentAlignment.MiddleCenter; l.Cursor = Cursors.Hand; l.SetBounds(x, 6, 34, 28);
        l.Click += h; l.MouseEnter += delegate { l.ForeColor = Theme.Text; }; l.MouseLeave += delegate { l.ForeColor = Theme.Dim; }; return l;
    }
    void MakeRestore() {
        if (restoreMade) return; restoreMade = true; SetStatus("Creating a restore point..."); Application.DoEvents();
        string rp = ActiveForm != null ? RestoreWindow(ActiveForm) : Sys.CreateRestorePoint();  // no window over a game: a boost-up can start on its own
        if (rp != null) SetStatus("Restore point not created (" + rp + "). Check the Undo page before continuing.");
    }
    // Windows needs a few seconds for a restore point: say so, so the app does not look frozen.
    static string RestoreWindow(Form owner) {
        string rp = null;
        using (Form f = WaitForm("Creating a restore point", "Requesting a Windows restore point. This may take a few seconds.")) {
            bool done = false;
            f.FormClosing += delegate(object s, FormClosingEventArgs e) { if (!done) e.Cancel = true; };
            f.Shown += delegate {
                System.Threading.Thread th = new System.Threading.Thread(delegate() {
                    try { rp = Sys.CreateRestorePoint(); } catch (Exception ex) { rp = ex.Message; }
                    done = true; try { f.BeginInvoke((MethodInvoker)delegate { f.Close(); }); } catch { }
                });
                th.IsBackground = true; th.Start();
            };
            f.ShowDialog(owner);
        }
        return rp;
    }
    internal static Form WaitForm(string title, string text) {
        Form f = new Form(); f.FormBorderStyle = FormBorderStyle.None; f.StartPosition = FormStartPosition.CenterParent; f.ShowInTaskbar = false; f.Text = title; f.Font = Theme.Body;
        f.BackColor = Anim.Mix(Theme.Border, Theme.Text, 0.12f); f.ClientSize = new Size(442, 134);
        Panel b = new Panel(); b.BackColor = Theme.Card; b.SetBounds(1, 1, 440, 132); f.Controls.Add(b);
        IconBox ib = new IconBox("backups"); ib.Tint = Tints.Page("backups"); ib.Location = new Point(24, 24); b.Controls.Add(ib);
        Label h = new Label(); h.Text = title; h.Font = Theme.Head; h.ForeColor = Theme.Text; h.SetBounds(76, 22, 340, 26); b.Controls.Add(h);
        Label l = new Label(); l.Text = text; l.Font = Theme.Small; l.ForeColor = Theme.Dim; l.SetBounds(77, 50, 340, 52); b.Controls.Add(l);
        ProgBar p = new ProgBar(); p.Busy = true; p.SetBounds(77, 108, 338, 6); b.Controls.Add(p);
        f.HandleCreated += delegate { RoundCorners(f); };
        return f;
    }
    void RefreshToggles() {
        foreach (KeyValuePair<Tweak, Toggle> kv in pairs) if (!flipping.Contains(kv.Key)) kv.Value.On = kv.Key.IsOn();  // one that is being switched keeps its place
        UpdateCount();
    }
    void UpdateCount() {
        UpdateHeroes();
        UpdateHomeStatus(); UpdateLibHead();
    }

    void RevertAll() {
        if (profBusy) { SetStatus("Wait a moment: other changes are still running."); return; }
        if (Msg.Show(this, "Revert all changes made by this program?", "Believer Tweaks", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        int n = 0; List<string> errors = new List<string>();
        foreach (Tweak t in Tweaks.Everything) {
            if (!t.IsOn()) continue;
            try { t.Disable(); n++; } catch (Exception ex) { errors.Add(t.Id + " — " + ex.Message); }
        }
        bool fn = false;
        if (FnConfig.HasBackup) { try { FnConfig.Restore(); fn = true; } catch (Exception ex) { SetStatus("Revert error: Fortnite settings — " + ex.Message); RefreshToggles(); return; } }
        RefreshToggles();
        int pending = Store.Load(Store.StateFile).Count;
        if (pending > 0 || errors.Count > 0) {
            SetStatus("Undo incomplete. Still active: " + pending + ". Keep your backups.");
            Msg.Show(this, errors.Count == 0 ? "Some settings are unavailable in this edition. Keep your backups and retry in the original app." :
                string.Join("\r\n", errors.Take(5).ToArray()), "Undo incomplete", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        SetStatus("Tweaks reverted: " + n + (fn ? " and Fortnite settings restored" : ""));
    }

    // Same as "Revert all", without a window: for the uninstaller. Writes a short report.
    static int HeadlessRevert(string report) {
        StringBuilder sb = new StringBuilder(); int ok = 0, fail = 0;
        foreach (Tweak t in Tweaks.Everything) {
            bool on; try { on = t.IsOn(); } catch (Exception ex) { fail++; sb.AppendLine("FAILED    " + t.Id + " - " + ex.Message); continue; }
            if (!on) continue;
            try { t.Disable(); ok++; sb.AppendLine("reverted  " + t.Title); }
            catch (Exception ex) { fail++; sb.AppendLine("FAILED    " + t.Title + " - " + ex.Message); }
        }
        if (AutoStart.On) { string ae = AutoStart.Set(false); if (ae != null) fail++; sb.AppendLine(ae == null ? "removed   Start with Windows" : "FAILED    Start with Windows - " + ae); }
        if (SignInTask.Exists(UpdWatch.TaskName)) { string ue = SignInTask.Set(UpdWatch.TaskName, null); if (ue == null) Settings.Set("upd_note_exe", ""); else fail++; sb.AppendLine(ue == null ? "removed   Notice about new versions" : "FAILED    Notice about new versions - " + ue); }
        if (FnConfig.HasBackup) {
            try { FnConfig.Restore(); ok++; sb.AppendLine("reverted  Fortnite settings"); }
            catch (Exception ex) { fail++; sb.AppendLine("FAILED    Fortnite settings - " + ex.Message); }
        }
        foreach (string id in Store.Load(Store.StateFile).Keys.Where(x => Tweaks.Get(x) == null)) {
            fail++; sb.AppendLine("FAILED    " + id + " - missing setting definition. Keep your backups and retry in the original app.");
        }
        try { if (fail == 0 && Store.Load(Store.BackupFile).Count == 0) UndoSeals.Clear(); } catch (Exception ex) { sb.AppendLine("note      the marks of the saved values are still there - " + ex.Message); }
        sb.Insert(0, "Believer Tweaks " + AppInfo.Version + " revert at " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ": " + ok + " reverted, " + fail + " failed\r\n");
        try { File.WriteAllText(report, sb.ToString()); } catch { }
        return fail;
    }

    // --- entry point ---
    // Windows notes which methods a start needs and prepares them on another core at the next one: about a third faster from the
    // second start on. The file holds only that list, no code; another version of the app starts a new one.
    static void FastStart() {
        if (SignInTask.DevRun || Settings.ReadOnly) return;
        try { if (Directory.Exists(Store.Dir)) { System.Runtime.ProfileOptimization.SetProfileRoot(Store.Dir); System.Runtime.ProfileOptimization.StartProfile("start.jit"); } } catch { }
    }
    [STAThread]
    static void Main(string[] args) {
        SignInTask.DevRun = args.Length > 0 && Array.IndexOf(new[] { "--selftest", "--shots", "--gmtest", "--gatetest", "--catalog", "--pack" }, args[0]) >= 0;
        if (args.Length > 0 && args[0] == "--selftest") {
            License.RunningSelfTest = true;
            try { Theme.Init(true); SelfTest.Run(); }
            finally { License.RunningSelfTest = false; }
            return;
        }
        if (args.Length > 2 && args[0] == "--gatetest") { RunGateTest(args[1], args[2]); Environment.Exit(0); }
        if (args.Length > 1 && args[0] == "--gmtest") { RunGmTest(args[1]); Environment.Exit(0); }
        if (args.Length > 1 && args[0] == "--shots") { RunShots(args[1]); Environment.Exit(0); }
        if (args.Length > 1 && args[0] == "--catalog") { WriteSiteCatalog(args[1]); Environment.Exit(0); }
        if (SignInTask.DevRun) Environment.Exit(2);  // a developer switch without its parameters must not open the app
        
        bool admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
        if (args.Length > 0 && args[0] == "--news") Environment.Exit(admin ? UpdWatch.Headless() : 0);  // the sign-in task for new versions (UpdateNote.cs): never a UAC prompt
        if (admin && (args.Length == 0 || args[0] == "--tray" || args[0] == "--update")) FastStart();
        if (admin) { try { UndoSeals.First(); } catch { } }  // before anything is changed or put back; if it fails, the next start tries again
        if (args.Length > 0 && args[0] == "--guard") {  // the Settings Guard sign-in task: no window, never a UAC prompt
            Environment.Exit(0);
        }
        if (!(args.Length > 1 && args[0] == "--revert-all") && OneCopy.Taken()) return;  // already open: that window comes to the front
        if (!admin) {
            OneCopy.Release();  // the copy started below takes over
            try {
                ProcessStartInfo psi = new ProcessStartInfo(Application.ExecutablePath); psi.UseShellExecute = true; psi.Verb = "runas";
                psi.Arguments = string.Join(" ", args.Select(a => "\"" + a.Replace("\"", "") + "\"").ToArray());
                Process p = Process.Start(psi);
                if (args.Length > 0 && args[0] == "--revert-all" && p != null) { p.WaitForExit(); Environment.Exit(p.ExitCode); }
            }
            catch { if (args.Length == 0) MessageBox.Show("This program needs administrator rights."); else Environment.Exit(1000); }
            return;
        }
        // 4.0: a switch-on cut short when the app was closed is finished first, before anything lists or reverts the settings
        try { Interrupted.Finish(); } catch { }
        if (!SignInTask.DevRun) { try { Interrupted.Settle(); } catch { } }
        if (!SignInTask.DevRun && !Settings.ReadOnly) { try { PowerPlan.TopUp(); } catch { } }  // a plan made by 3.5.0 gets the values for P-cores, and NVMe drives the right ones
        // used by the uninstaller: undo every tweak without showing a window; exit code = number of tweaks that failed
        if (args.Length > 1 && args[0] == "--revert-all") { Environment.Exit(HeadlessRevert(args[1])); }
        Theme.Init(Settings.Dark); Prefs.Load(); DarkNative.Init(); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        { MainForm mf = new MainForm(); UndoSeals.Ask = mf.AskUndo; if (args.Length > 0 && args[0] == "--tray") mf.StartInTray(); if (args.Length > 0 && args[0] == "--update") mf.OpenUpdate(); Application.Run(mf); }
    }
}
