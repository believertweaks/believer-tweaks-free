// Free app only: what the Freeze Detective of Premium shows after a Benchmark, as an example with made-up freezes. It says so on the card.
// Nothing is recorded here and none of the paid code is in this app: only a drawing and a few texts.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

// The example minute as a line, every freeze a bar: second, length, and which of the three causes below it belongs to.
class ExampleStrip : Control {
    static readonly int[,] bars = { { 4, 38, 0 }, { 10, 71, 1 }, { 11, 30, 0 }, { 17, 30, 0 }, { 21, 27, 2 }, { 22, 74, 1 }, { 23, 45, 0 }, { 29, 34, 0 }, { 35, 43, 0 }, { 36, 46, 1 }, { 42, 29, 0 }, { 45, 28, 2 }, { 47, 45, 0 }, { 50, 66, 1 }, { 53, 44, 0 } };
    public static Color Of(int cause) { return cause == 0 ? Theme.Warn : cause == 1 ? Theme.Ice : Theme.Bad; }
    public static int Count(int cause) { int n = 0; for (int i = 0; i < bars.GetLength(0); i++) if (bars[i, 2] == cause) n++; return n; }
    public static int Longest(int cause) { int n = 0; for (int i = 0; i < bars.GetLength(0); i++) if (bars[i, 2] == cause) n = Math.Max(n, bars[i, 1]); return n; }
    public static int All { get { return bars.GetLength(0); } }
    public ExampleStrip() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); AccessibleRole = AccessibleRole.Chart; AccessibleName = "Example: " + All + " freezes in 60 seconds"; }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card); int y = Height - 20;
        using (Pen p = new Pen(Theme.Border, 2f)) g.DrawLine(p, 4, y, Width - 4, y);
        TextRenderer.DrawText(g, "0 s", Theme.Small, new Rectangle(0, y + 3, 60, 17), Theme.Dim, TextFormatFlags.Left | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, "60 s", Theme.Small, new Rectangle(Width - 60, y + 3, 60, 17), Theme.Dim, TextFormatFlags.Right | TextFormatFlags.NoPadding);
        for (int i = 0; i < bars.GetLength(0); i++) {
            int h = 6 + bars[i, 1] * (y - 10) / 74, x = 4 + bars[i, 0] * (Width - 8) / 60;
            using (GraphicsPath gp = G.RR(new Rectangle(x - 2, y - h, 4, h), 2)) using (SolidBrush b = new SolidBrush(Of(bars[i, 2]))) g.FillPath(b, gp);
        }
    }
}

partial class MainForm {
    // Benchmark, under the report. Every line is part of the example.
    int AddFreezeExample(Panel p, int y) {
        const int top = 156, row = 78; RoundPanel c = Card(24, y, 742, top + row * 3 + 6); p.Controls.Add(c);
        IconBox ib = new IconBox("lock"); ib.Tint = Theme.Ice; ib.BackColor = Color.Transparent; ib.SetBounds(20, 18, 36, 36); c.Controls.Add(ib);
        Lbl(c, "Freeze Detective, an example", Theme.Head, Theme.Text, 69, 14, 430, 24);
        Lbl(c, "Made-up freezes, not your PC. With Premium, Benchmark also looks for the cause of every freeze and says what to do about it.", Theme.Small, Theme.Dim, 70, 40, 450, 34);
        Button un = Btn(c, "Unlock with Premium", true, 742 - 20 - 180, 18, 180, delegate { OpenPlans("Freeze Detective", 2); }); Fluid.Set(un, "R");
        ExampleStrip s = new ExampleStrip(); s.SetBounds(20, 82, 702, 64); Fluid.Set(s, "W"); c.Controls.Add(s);
        string[] head = { "OneDrive took the processor", "The game waited for the drive", "Windows network driver held the game up" },
            what = { "The game was ready to go on but had to wait for OneDrive", "It needed data from the hard disk and stood still until it came", "Windows gave the processor to this driver in the middle of a frame" },
            tip = { "Close OneDrive before you play, or turn on Game Mode so it gets less of the processor.", "This is a hard disk. Move Fortnite to an SSD: that is the real fix.", "Update the driver of your network card. On Wi-Fi, try a cable for one match." };
        for (int i = 0; i < 3; i++) {
            Panel r = new Panel(); r.BackColor = Color.Transparent; r.SetBounds(20, top + row * i, 702, row); Fluid.Set(r, "W"); c.Controls.Add(r);
            Panel line = new Panel(); line.BackColor = Theme.Border; line.SetBounds(0, 0, 702, 1); line.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right; r.Controls.Add(line);
            Panel d = new Panel(); d.BackColor = ExampleStrip.Of(i); d.SetBounds(0, 14, 4, 52); r.Controls.Add(d); int n = ExampleStrip.Count(i); string times = n == 2 ? "twice" : n + " times";
            foreach (Label l in new[] { Lbl(r, head[i] + ", " + n + " freezes", Theme.Bold, Theme.Text, 16, 10, 680, 20), Lbl(r, what[i] + ", " + times + ", for up to " + ExampleStrip.Longest(i) + " ms.", Theme.Small, Theme.Dim, 16, 32, 680, 18), Lbl(r, tip[i], Theme.Small, Theme.Text, 16, 51, 680, 18) }) {
                l.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right; l.AutoEllipsis = true;
            }
        }
        return y + c.Height;
    }
}
