// Free app only: the pages of the full app that Free does not have. They are in the same menu and look like the real ones, but hold only
// public names: no code, values or texts of the paid pages. Every button on them opens the plans on the website.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// A list at the left and cards at the right that keep their places at any width.
class SideHost : Panel, IFlow {
    public const int SideW = 214; public readonly List<SideRow> Rows = new List<SideRow>(); public readonly TweakGrid Grid = new TweakGrid();
    public SideHost() { BackColor = Theme.Bg; DoubleBuffered = true; Grid.All = true; Controls.Add(Grid); }
    public void Add(SideRow r) { Rows.Add(r); Controls.Add(r); }
    public int Flow(int width) {
        int y = 0; foreach (SideRow r in Rows) { r.SetBounds(0, y, SideW, 60); y += 68; }
        int w = width - SideW - 16, h = Grid.Flow(w); Grid.SetBounds(SideW + 16, 0, w, h); return Math.Max(y, h);
    }
}
// One entry of that list: an icon, a name and a line under it.
class SideRow : RoundPanel {
    readonly string icon, name, sub; bool sel; public bool Sel { get { return sel; } set { sel = value; Invalidate(); } }
    public SideRow(string icon, string name, string sub, Action click) {
        this.icon = icon; this.name = name; this.sub = sub; Glow = true; Cursor = Cursors.Hand; AccessibleName = name + ", " + sub; AccessibleRole = AccessibleRole.PushButton; SetStyle(ControlStyles.Selectable, true); Keyb.Act(this, click); Click += delegate { click(); };
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e); Graphics g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        if (sel || Focused) Keyb.Ring(g, new Rectangle(1, 1, Width - 3, Height - 3), 9);
        System.Drawing.Drawing2D.GraphicsState st = g.Save();
        using (Pen p = new Pen(sel ? Theme.Accent : Theme.Ice, 2f)) { p.StartCap = p.EndCap = System.Drawing.Drawing2D.LineCap.Round; p.LineJoin = System.Drawing.Drawing2D.LineJoin.Round; g.TranslateTransform(16, 20); g.ScaleTransform(20 / 24f, 20 / 24f); Icons.Draw(g, p, icon); }
        g.Restore(st); const TextFormatFlags tf = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(g, name, Theme.Bold, new Rectangle(48, 10, Width - 56, 21), Theme.Text, tf); TextRenderer.DrawText(g, sub, Theme.Small, new Rectangle(48, 31, Width - 56, 20), Theme.Dim, tf);
    }
}

partial class MainForm {
    LockCard ShutCard(string icon, string name, int tier) { return new LockCard(icon, name, tier, null, delegate { OpenPlans(name, tier); }); }

    void BuildClosed(string key) {
        if (key == "bios") { BuildClosedBios(); return; }
        string title = navNames[Array.IndexOf(navKeys, key)]; Panel p; TweakGrid g = new TweakGrid(); g.All = true;
        if (key == "games") { p = NewPage(title, "A tile for each of your games, with its own settings."); foreach (string n in new[] { "Fortnite", "VALORANT", "Counter-Strike 2" }) g.Controls.Add(ShutCard("games", n, 1)); }
        else if (key == "lab") { p = NewPage(title, "Finds the setting that costs you FPS, one by one."); g.Controls.Add(ShutCard("lab", "Test what is on now", 1)); g.Controls.Add(ShutCard("check", "Find the one that costs FPS", 2)); g.Controls.Add(ShutCard("bench", "Freeze Detective", 2)); }
        else { p = NewPage(title, "Measures how late your PC answers."); g.Controls.Add(ShutCard("latency", "System delay", 1)); g.Controls.Add(ShutCard("input", "Mouse check", 1)); g.Controls.Add(ShutCard("system", "Interrupt map", 2)); }
        int h = g.Flow(Fluid.W0); g.SetBounds(24, 88, Fluid.W0, h); p.Controls.Add(g); p.AutoScrollMinSize = new Size(0, 88 + h + 14);
    }

    // The groups at the left, the names of a group at the right.
    void BuildClosedBios() {
        Panel p = NewPage("BIOS", "What to set in the BIOS of this PC, and what to leave alone.");
        string[][] all = {
            new[] { "memory", "Memory", "Speed and timings", "Memory profile", "Tighter memory timings", "Memory channels" }, new[] { "system", "Processor", "Boost, heat and cores", "Precision Boost Overdrive", "Curve Optimizer", "Temperature limit" },
            new[] { "battery", "Power saving", "What may sleep", "Global C-states", "PCIe power saving" }, new[] { "gpu", "Graphics card", "Resizable BAR, slot", "Resizable BAR", "PCIe slot speed" },
            new[] { "lock", "Start and security", "Version, Secure Boot", "BIOS version", "Secure Boot" }, new[] { "bios", "Board and fans", "Fans, unused parts", "Fan curve", "Unused ports" } };
        SideHost s = new SideHost(); int at = -1; Action<int> show = delegate(int n) {  // the same group again shows all of them
            at = at == n ? -1 : n; for (int i = 0; i < s.Rows.Count; i++) s.Rows[i].Sel = i == at;
            foreach (Control c in s.Grid.Controls.Cast<Control>().ToList()) { s.Grid.Controls.Remove(c); c.Dispose(); }
            for (int i = 0; i < all.Length; i++) if (at < 0 || i == at) foreach (string name in all[i].Skip(3)) s.Grid.Controls.Add(ShutCard(all[i][0], name, 2));
        };
        for (int i = 0; i < all.Length; i++) { int n = i; s.Add(new SideRow(all[i][0], all[i][1], all[i][2], delegate { Design(p, delegate { show(n); }); })); }
        show(-1); int h = s.Flow(Fluid.W0); s.SetBounds(24, 88, Fluid.W0, h); p.Controls.Add(s); p.AutoScrollMinSize = new Size(0, 88 + h + 14);
    }

}
