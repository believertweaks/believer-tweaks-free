// Pages that fit any window size.
// Every page is drawn up for one width (742 px of content, 40 px from the left). Fluid remembers those positions and works out
// where everything goes for the real width: cards share the row, text gets longer lines, switches and buttons stay at the right
// edge, and a grid of tweak cards gets a third column when there is room. Nothing in the page code has to know about it.
// A page that changes its own controls later does it inside MainForm.Design(page, ...), in the same 742 px coordinates.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A part of a page with its own cards (signed in / signed out on Account): laid out like the page itself, starting 24 px further left.
class SubPage : Panel { }

// A control whose height depends on its width (a grid of cards, a row of chips): everything below it moves along.
interface IFlow { int Flow(int width); }

static class Fluid {
    public const int X0 = 40, W0 = 742, Gap = 12, MaxW = 3 * 365 + 2 * Gap;
    class Box { public Rectangle R, Last; public string How; }
    static readonly ConditionalWeakTable<Control, Box> boxes = new ConditionalWeakTable<Control, Box>();

    // How a control follows its card: L stays, R keeps its distance to the right edge, W grows, P moves and grows in proportion.
    public static void Set(Control c, string how) { boxes.GetOrCreateValue(c).How = how; }

    static Box Of(Control c, int scroll) {
        Box b = boxes.GetOrCreateValue(c); Rectangle now = c.Bounds; now.Y += scroll;
        if (b.Last.IsEmpty && b.R.IsEmpty) { b.R = now; b.Last = now; }
        else if (now != b.Last) {  // moved or resized by the page itself since the last layout: keep that change
            b.R = new Rectangle(b.R.X + now.X - b.Last.X, b.R.Y + now.Y - b.Last.Y, b.R.Width + now.Width - b.Last.Width, b.R.Height + now.Height - b.Last.Height);
            b.Last = now;
        }
        return b;
    }
    static void Put(Control c, Box b, Rectangle r, int scroll) {
        b.Last = r; Rectangle real = r; real.Y -= scroll;
        if (c.Bounds != real) c.Bounds = real;
        Rectangle got = c.Bounds; got.Y += scroll; b.Last = got;  // some controls (a drop-down list) pick their own height
    }

    // Puts a page back to the coordinates it was written in.
    public static void Restore(Control page, int scroll) {
        foreach (Control c in page.Controls) { Box b = Of(c, scroll); Put(c, b, b.R, scroll); if (!(c is IFlow)) RestoreIn(c); else { int h = ((IFlow)c).Flow(b.R.Width); b.R = new Rectangle(b.R.X, b.R.Y, b.R.Width, h); Put(c, b, b.R, scroll); } }
    }
    static void RestoreIn(Control card) { if (!Deep(card)) return; foreach (Control c in card.Controls) { Box b = Of(c, 0); Put(c, b, b.R, 0); RestoreIn(c); } }
    static bool Deep(Control c) { return (c is RoundPanel && !(c is TweakCard) && !(c is StatBox)) || c is SubPage; }

    // Lays a page out for a content width and returns how much taller it became than it was drawn.
    public static int Layout(Control page, int left, int width, int scroll, int x0 = X0) {
        List<KeyValuePair<Control, Box>> all = page.Controls.Cast<Control>().Select(c => new KeyValuePair<Control, Box>(c, Of(c, scroll))).OrderBy(k => k.Value.R.Y).ToList();
        List<KeyValuePair<int, int>> grown = new List<KeyValuePair<int, int>>();  // bottom of a flowing control -> how much it grew
        foreach (KeyValuePair<Control, Box> k in all) {
            Control c = k.Key; Box b = k.Value; Rectangle r = b.R; int x = r.X - x0, w = r.Width, h = r.Height, nx, nw;
            int shift = grown.Where(g => g.Key <= r.Y + 2).Sum(g => g.Value);
            if (c is IFlow) { nx = 0; nw = width; h = ((IFlow)c).Flow(width); grown.Add(new KeyValuePair<int, int>(r.Bottom, h - r.Height)); }
            else if (c is SubPage) { nx = x; nw = width - 2 * x; }
            else if (c is RoundPanel) { double f = (width + Gap) / (double)(W0 + Gap); nx = (int)Math.Round(x * f); nw = (int)Math.Round((x + w + Gap) * f) - Gap - nx; }
            else { Rectangle n = Child(c, b, new Rectangle(x, r.Y, w, h), W0, width, page); nx = n.X; nw = n.Width; }
            Put(c, b, new Rectangle(left + nx, r.Y + shift, nw, h), scroll);
            if (!(c is IFlow)) Inside(c, w, nw);
        }
        return grown.Sum(g => g.Value);
    }

    static void Inside(Control card, int w0, int w1) {
        if (!Deep(card)) return;
        if (card is SubPage) { Layout(card, 24, w1 - 48, 0, 24); return; }
        foreach (Control c in card.Controls) {
            Box b = Of(c, 0); Rectangle n = Child(c, b, b.R, w0, w1, card);
            Put(c, b, n, 0); Inside(c, b.R.Width, n.Width);
        }
    }

    static bool IsText(Control c) { return (c is Label && !(c is PillLabel)) || c is CapsLabel; }
    static bool RightText(Control c) { Label l = c as Label; return l != null && (l.TextAlign == ContentAlignment.MiddleRight || l.TextAlign == ContentAlignment.TopRight || l.TextAlign == ContentAlignment.BottomRight); }
    static Rectangle Child(Control c, Box b, Rectangle r, int w0, int w1, Control parent) {
        string how = b.How ?? Guess(c, r, w0, parent); int d = w1 - w0;
        switch (how) {
            case "R": return new Rectangle(r.X + d, r.Y, r.Width, r.Height);
            case "W": return new Rectangle(r.X, r.Y, Math.Max(10, r.Width + d), r.Height);
            case "P": { const int pad = 18; double f = (w1 - 2 * pad) / (double)(w0 - 2 * pad); int nx = pad + (int)Math.Round((r.X - pad) * f); return new Rectangle(nx, r.Y, (int)Math.Round(r.Width * f), r.Height); }
            default: return r;
        }
    }
    static string Guess(Control c, Rectangle r, int w0, Control parent) {
        if (IsText(c)) {
            // a row of three or more texts is a table row or a row of numbers: its columns spread out
            int row = 0, cols = 0; foreach (Control s in parent.Controls) if (IsText(s) && Math.Abs(s.Top - c.Top) <= 1) { row++; if (s.Width >= 60 && !RightText(s)) cols++; }
            if (row >= 3 || (cols >= 2 && r.Width >= 60 && !RightText(c))) return "P";
            Label l = c as Label; ContentAlignment al = l == null ? ContentAlignment.TopLeft : l.TextAlign;
            if (RightText(c)) return r.X > w0 * 0.35 ? "R" : "W";
            if (al == ContentAlignment.MiddleCenter && r.Width < w0 * 0.8) return r.X > w0 * 0.5 ? "R" : "L";
            if (r.X >= w0 * 0.5) return "P";
            return r.Width >= w0 * 0.4 ? "W" : "L";
        }
        if (c is RoundPanel) { int row = 0; foreach (Control s in parent.Controls) if (s is RoundPanel && s.Top == c.Top) row++; if (row >= 2) return "P"; }
        if (c is ButtonBase || c is Toggle || c is PillLabel || c is IconBox || c is ChipBtn || c is FrameCtl || c is ComboBox) {
            if ((c is FlatCheck && r.Width >= w0 * 0.55) || r.Width >= w0 * 0.75) return "W";
            return r.X >= w0 * 0.5 ? "R" : "L";
        }
        if (r.Width >= w0 * 0.55) return "W";
        return r.X >= w0 * 0.5 ? "R" : "L";
    }
}

// A page: scrolls smoothly with the wheel. Its Windows scroll bar sits outside the visible area; SlimBar shows the position.
class PageView : Panel {
    public event Action Moved; int target; bool gliding; public int DrawnH = -1, SetH = -1; public bool Dirty = true;
    public PageView() { AutoScroll = true; BackColor = Theme.Bg; DoubleBuffered = true; }
    public int Range { get { return Math.Max(0, DisplayRectangle.Height - ClientSize.Height); } }
    public int Pos { get { return -AutoScrollPosition.Y; } set { AutoScrollPosition = new Point(0, Math.Max(0, Math.Min(Range, value))); Tell(); } }
    public void Tell() { if (Moved != null) Moved(); }
    protected override Point ScrollToControl(Control active) { return DisplayRectangle.Location; }  // focus never makes the page jump
    protected override void OnMouseWheel(MouseEventArgs e) {
        HandledMouseEventArgs h = e as HandledMouseEventArgs; if (h != null) h.Handled = true;
        if (Range == 0) return;
        int from = Pos; target = Math.Max(0, Math.Min(Range, (gliding ? target : from) - e.Delta * 100 / 120)); gliding = true;
        Anim.Run(this, "scroll", 170, delegate(float t) { Pos = from + (int)Math.Round((target - from) * t); }, delegate { gliding = false; });
    }
    protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Tell(); }
    protected override void OnClientSizeChanged(EventArgs e) { base.OnClientSizeChanged(e); Tell(); }
}

// Thin scroll bar at the right edge of the window: a small rounded thumb, wider under the mouse. Hidden when the page fits.
class SlimBar : Control {
    PageView view; float hov; int grab = -1, grabPos;
    public SlimBar() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); }
    public void Attach(PageView v) { if (view != null) view.Moved -= Sync; view = v; if (view != null) view.Moved += Sync; Sync(); }
    void Sync() { bool show = view != null && view.Range > 0; if (Visible != show) Visible = show; if (show) { Invalidate(); Update(); } }
    Rectangle Thumb() {
        int full = Math.Max(1, view.DisplayRectangle.Height), th = Math.Max(44, (int)((long)Height * view.ClientSize.Height / full)), top = view.Range == 0 ? 0 : (int)((long)(Height - th) * view.Pos / view.Range);
        int w = 4 + (int)(3 * hov); return new Rectangle(Width - w - 4, top, w, th);
    }
    void To(float t1) { float f = hov; Anim.Run(this, "h", 130, delegate(float t) { hov = f + (t1 - f) * t; Invalidate(); }, null); }
    protected override void OnMouseEnter(EventArgs e) { To(1f); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { if (grab < 0) To(0f); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) {
        if (view == null || e.Button != MouseButtons.Left) return;
        Rectangle t = Thumb(); if (e.Y < t.Top || e.Y > t.Bottom) view.Pos = (int)((long)(e.Y - t.Height / 2) * view.Range / Math.Max(1, Height - t.Height));
        grab = e.Y; grabPos = view.Pos; Capture = true;
    }
    protected override void OnMouseMove(MouseEventArgs e) { if (grab >= 0 && view != null) view.Pos = grabPos + (int)((long)(e.Y - grab) * view.Range / Math.Max(1, Height - Thumb().Height)); }
    protected override void OnMouseUp(MouseEventArgs e) { grab = -1; Capture = false; if (!ClientRectangle.Contains(e.Location)) To(0f); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Theme.Bg); if (view == null || view.Range == 0) return;
        Rectangle t = Thumb(); using (GraphicsPath gp = G.RR(t, Math.Max(1, t.Width / 2))) using (SolidBrush b = new SolidBrush(Anim.Mix(Anim.Mix(Theme.Bg, Theme.Text, 0.20f), Theme.Dim, hov))) g.FillPath(b, gp);
    }
}

// An edge of the window that resizes it (the window has no Windows frame of its own).
class EdgeGrip : Control {
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, int w, int l);
    readonly int hit;
    public EdgeGrip(int hit, Cursor c, Color col) { this.hit = hit; Cursor = c; BackColor = col; SetStyle(ControlStyles.Selectable, false); }
    protected override void OnMouseDown(MouseEventArgs e) { Form f = FindForm(); if (f == null || e.Button != MouseButtons.Left) return; ReleaseCapture(); SendMessage(f.Handle, 0xA1, hit, 0); }
}

partial class MainForm {
    [DllImport("user32.dll", EntryPoint = "SendMessageW")] static extern IntPtr RedrawMsg(IntPtr h, int msg, IntPtr w, IntPtr l);
    Panel pageHost; PageView designing; SlimBar slim; List<EdgeGrip> grips = new List<EdgeGrip>();

    // Content width and its left edge for the current window.
    int ContentW { get { return Math.Max(Fluid.W0, Math.Min(Fluid.MaxW, (pageHost == null ? WinW - SideW : pageHost.Width) - 2 * Fluid.X0)); } }
    int ContentX { get { int host = pageHost == null ? WinW - SideW : pageHost.Width; return Math.Max(Fluid.X0, (host - ContentW) / 2); } }

    // Changes a page in the coordinates it was drawn in, then lays it out again for the window.
    void Design(Panel page, Action change) {
        PageView p = page as PageView; if (p == null || !started || p == designing) { change(); return; }
        int pos = p.Pos; designing = p; bool live = p.IsHandleCreated && p.Visible;
        if (live) RedrawMsg(p.Handle, 11, IntPtr.Zero, IntPtr.Zero);  // WM_SETREDRAW off: no half-built page on screen
        try {
            p.AutoScrollPosition = Point.Empty; if (p.DrawnH >= 0) p.AutoScrollMinSize = new Size(0, p.DrawnH); p.SetH = p.DrawnH;
            Fluid.Restore(p, 0);
            change();
            Reflow(p); p.Pos = pos;
        } finally { designing = null; if (live) { RedrawMsg(p.Handle, 11, (IntPtr)1, IntPtr.Zero); p.Invalidate(true); } }
    }

    void Reflow(PageView p) {
        int pos = p.Pos;
        if (p.AutoScrollMinSize.Height != p.SetH) p.DrawnH = p.AutoScrollMinSize.Height;  // the page set a new height itself
        p.SuspendLayout();
        int grown = Fluid.Layout(p, ContentX, ContentW, pos);
        p.SetH = p.DrawnH > 0 ? Math.Max(1, p.DrawnH + grown) : p.DrawnH; p.AutoScrollMinSize = new Size(0, Math.Max(0, p.SetH));
        p.ResumeLayout(); p.Dirty = false; p.Tell();
    }
}
