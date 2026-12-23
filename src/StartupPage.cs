// The Startup page: every program that starts with Windows, with its icon, its real name and a switch.
// It reads the same places as Task Manager: the Run keys (64-bit and 32-bit) and the two Startup folders. Switching one off only sets
// the mark Task Manager uses (StartupApproved), so the entry itself stays and can be switched on again here or there.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

class StartItem {
    public string Hive, Name, Cmd, Mark = "Run";  // Mark: which StartupApproved list holds its on/off state
    public StartItem(string h, string n, string c) { Hive = h; Name = n; Cmd = c; }
    public StartItem(string h, string n, string c, string mark) : this(h, n, c) { Mark = mark; }
    public bool Everyone { get { return Hive == "HKLM"; } }
    // The program file inside a launch command: quoted, or up to the first ".exe".
    public static string ExeOf(string cmd) {
        string c = Environment.ExpandEnvironmentVariables(cmd ?? "").Trim();
        if (c.StartsWith("\"")) { int q = c.IndexOf('"', 1); return q > 1 ? c.Substring(1, q - 1) : c.Trim('"'); }
        Match m = Regex.Match(c, @"^(.+?\.(exe|lnk|bat|cmd|com))(\s|$)", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value : c;
    }
    public string Exe { get { return Mark == "StartupFolder" ? Cmd : ExeOf(Cmd); } }
    public string Title {
        get {
            string n = Mark == "StartupFolder" ? Path.GetFileNameWithoutExtension(Name) : Name;
            try { if (File.Exists(Exe) && Exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) { string d = (FileVersionInfo.GetVersionInfo(Exe).FileDescription ?? "").Trim(); if (d.Length > 2 && d.Length < 60) return d; } } catch { }
            return n;
        }
    }
    // Only certain when the command names a full path.
    public bool Missing { get { try { return Path.IsPathRooted(Exe) && !File.Exists(Exe); } catch { return false; } } }
}

partial class MainForm {
    Panel startPage; MeterBar startBar; int startTop; Label startHead, startLine; List<Control> startDyn = new List<Control>();

    void BuildStartup() {
        Panel p = NewPage("Startup", "Programs that start with Windows. Turn off what you don't need."); startPage = p;
        Banner h = p.Controls.OfType<Banner>().First(); h.Room(150); startTop = MeterLine(p, 84, out startBar, out startHead, out startLine) + 18; startBar.Tint = Theme.Ice;
        Btn(h, "Refresh", false, 742 - 130, 14, 130, delegate { LoadStartup(); }).Height = 40;
    }

    void LoadStartup() { Design(startPage, LoadStartupNow); }
    void LoadStartupNow() {
        Panel p = startPage; p.SuspendLayout(); p.AutoScrollPosition = Point.Empty;
        foreach (Control c in startDyn) { p.Controls.Remove(c); c.Dispose(); } startDyn.Clear();
        List<KeyValuePair<StartItem, bool>> all = Sys.Startup().Select(s => new KeyValuePair<StartItem, bool>(s, !Sys.StartupOff(s))).OrderByDescending(k => k.Value).ThenBy(k => k.Key.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        int y = startTop;
        foreach (KeyValuePair<StartItem, bool> kv in all) {
            StartItem s = kv.Key; bool missing = s.Missing;
            RoundPanel r = new RoundPanel(); r.Glow = true; r.SetBounds(LibX, y, 742, 60); p.Controls.Add(r); startDyn.Add(r); y += 68;
            ExeIcon ic = new ExeIcon(s.Exe); ic.SetBounds(18, 14, 32, 32); r.Controls.Add(ic);
            string title = s.Title; int tw = Math.Min(430, TextRenderer.MeasureText(title, Theme.Bold).Width + 4);
            Label tl = Lbl(r, title, Theme.Bold, Theme.Text, 66, 11, tw, 20); tl.AutoEllipsis = true; tl.Tag = "data";
            if (s.Everyone) {
                PillLabel pl = new PillLabel(); pl.Text = "ALL USERS"; pl.Font = Theme.Caps; pl.ForeColor = Theme.Dim;
                pl.SetBounds(tl.Right + 8, 11, TextRenderer.MeasureText(pl.Text, Theme.Caps).Width + 14, 19); r.Controls.Add(pl);
            }
            Label cl = Lbl(r, missing ? "The file is gone: left over from a removed program." : s.Exe, Theme.Small, missing ? Theme.Warn : Theme.Dim, 66, 32, 580, 18); cl.AutoEllipsis = true;
            Toggle tg = new Toggle(); tg.On = kv.Value; tg.AccessibleName = title; tg.Location = new Point(742 - 18 - 46, 18); r.Controls.Add(tg); Toggle tc = tg;
            tg.Toggled += delegate {
                if (Settings.ReadOnly) { tc.On = !tc.On; SetStatus("Read-only mode is on: turn it off in Settings to change the system."); return; }
                try { Sys.SetStartup(s, tc.On); SetStatus(tc.On ? "Enabled in startup." : "Disabled in startup."); } catch (Exception ex) { tc.On = !tc.On; SetStatus("Error: " + ex.Message); }
                StartCount();
            };
        }
        if (all.Count == 0) { startDyn.Add(Lbl(p, "No programs start with Windows.", Theme.Body, Theme.Good, LibX + 4, y, 700, 22)); y += 30; }
        else { startDyn.Add(Lbl(p, "Keep your mouse, keyboard, audio and antivirus programs on. Launchers and chats can start when you open them.", Theme.Small, Theme.Dim, LibX + 4, y + 2, 730, 34)); y += 40; }
        p.AutoScrollMinSize = new Size(0, y + 8); p.ResumeLayout(); StartCount(); Polish(p);
    }

    void StartCount() {
        List<bool> on = Sys.Startup().Select(s => !Sys.StartupOff(s)).ToList(); int n = on.Count(x => x), off = on.Count - n; startBar.Set(n, on.Count);
        startHead.Text = n == 1 ? "1 program starts with Windows" : n + " programs start with Windows";
        startLine.Text = off == 0 ? "None are switched off." : off + " switched off";
    }
}

// The icon stored in a program file; a plain tile when there is none.
class ExeIcon : Control {
    readonly Bitmap bmp;
    public ExeIcon(string path) {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        try { if (File.Exists(path)) using (Icon i = Icon.ExtractAssociatedIcon(path)) if (i != null) bmp = i.ToBitmap(); } catch { }
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        if (bmp != null) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(bmp, 0, 0, Width, Height); return; }
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (System.Drawing.Drawing2D.GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), 8)) using (SolidBrush b = new SolidBrush(Theme.CardHi)) g.FillPath(b, gp);
        TextRenderer.DrawText(g, "?", Theme.Bold, ClientRectangle, Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
    protected override void Dispose(bool d) { if (d && bmp != null) bmp.Dispose(); base.Dispose(d); }
}
