// Larger building blocks of the pages: the round Game Mode switch, the choice bar, the line of PC parts on Home, settings rows,
// small number tiles, a light table and removable name chips.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

// A thin progress bar in the app's colours. Busy: a light runs along it while nobody knows how long the step takes.
class ProgBar : Control {
    int val, max = 1; bool busy; float at; readonly Timer t = new Timer();
    public ProgBar() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); AccessibleRole = AccessibleRole.ProgressBar;
        t.Interval = 30; t.Tick += delegate { at += 0.018f; if (at > 1.35f) at = -0.35f; Invalidate(); };
    }
    public int Maximum { get { return max; } set { max = Math.Max(1, value); Invalidate(); } }
    public int Value { get { return val; } set { val = value; Invalidate(); } }
    public bool Busy { get { return busy; } set { busy = value; at = 0; t.Enabled = value; Invalidate(); } }
    protected override void Dispose(bool d) { if (d) t.Dispose(); base.Dispose(d); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1); if (r.Width < 8 || r.Height < 2) return;
        float from = busy ? at : 0, to = busy ? at + 0.35f : Math.Min(1f, val / (float)max);
        using (GraphicsPath track = G.RR(r, r.Height / 2)) {
            using (SolidBrush b = new SolidBrush(Anim.Mix(Theme.Card, Theme.Border, 0.9f))) g.FillPath(b, track);
            if (to <= from) return; g.SetClip(track);
            using (GraphicsPath f = G.RR(new Rectangle((int)(from * r.Width), 0, Math.Max(r.Height + 1, (int)((to - from) * r.Width)), r.Height), r.Height / 2)) using (SolidBrush b = new SolidBrush(Theme.On)) g.FillPath(b, f);
            g.ResetClip();
        }
    }
}

// A choice of two to four options in one rounded bar. The filled part slides to the chosen one.
class SegBar : Control {
    readonly string[] opts; int sel; float pos, hov = -1; public event Action<int> Picked;
    public SegBar(params string[] options) {
        opts = options; Cursor = Cursors.Hand; Height = 36; Font = Theme.Bold;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true); BackColor = Color.Transparent; TabStop = true;
        Width = opts.Max(o => TextRenderer.MeasureText(o, Font).Width + 26) * opts.Length + 6;
    }
    public int Sel { get { return sel; } set { if (value == sel) return; sel = value; float from = pos; Anim.Run(this, "p", 170, delegate(float t) { pos = from + (sel - from) * t; Invalidate(); }, null); } }
    // The keyboard: Tab reaches it, the arrow keys choose.
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e); int i = sel + (e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Left ? -1 : 0);
        if (i != sel && i >= 0 && i < opts.Length) { e.Handled = true; Sel = i; if (Picked != null) Picked(i); }
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); Keyb.Reveal(this); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override AccessibleObject CreateAccessibilityInstance() { return new Seen(this); }
    class Seen : ControlAccessibleObject {
        readonly SegBar s; public Seen(SegBar s) : base(s) { this.s = s; }
        public override AccessibleRole Role { get { return AccessibleRole.ComboBox; } }
        public override string Value { get { return s.opts[s.sel]; } set { } }
    }
    int At(int x) { return Math.Max(0, Math.Min(opts.Length - 1, (x - 3) * opts.Length / Math.Max(1, Width - 6))); }
    protected override void OnMouseMove(MouseEventArgs e) { int i = At(e.X); if (hov != i) { hov = i; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hov = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button != MouseButtons.Left) return; int i = At(e.X); if (i == sel) return; Sel = i; if (Picked != null) Picked(i); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; float w = (Width - 6f) / opts.Length;
        using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), 10)) { using (SolidBrush b = new SolidBrush(Anim.Mix(Theme.Bg, Theme.CardHi, 0.55f))) g.FillPath(b, gp); using (Pen p = new Pen(Theme.Border)) g.DrawPath(p, gp); }
        using (GraphicsPath gp = G.RR(new Rectangle((int)(3 + w * pos), 3, (int)w - 1, Height - 7), 8)) { using (SolidBrush b = new SolidBrush(Anim.Mix(Theme.CardHi, Theme.Text, 0.10f))) g.FillPath(b, gp); using (Pen p = new Pen(Anim.Mix(Theme.Border, Theme.Text, 0.25f))) g.DrawPath(p, gp); }
        for (int i = 0; i < opts.Length; i++) TextRenderer.DrawText(g, opts[i], Font, new Rectangle((int)(3 + w * i), 0, (int)w, Height - 1), Enabled && (i == sel || i == hov) ? Theme.Text : Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues) Keyb.Ring(g, new Rectangle(1, 1, Width - 3, Height - 3), 5);
    }
}

// The big round switch on the Game Mode page: a dark disc with a mint ring and a soft light around it. Off it says "Activate"; on, the disc
// fills with mint and says what Game Mode does now. Live (the game runs): a bright piece of the ring turns slowly. As wide as it is told to be, the disc stays in the middle.
class PowerBtn : Control {
    static readonly Font WordF = Fonts.Poppins("SemiBold", 15f);
    bool on; float lit, hov; public bool Live; float turn; string word = "Activate"; readonly Timer spin = new Timer();
    public PowerBtn() {
        Size = new Size(344, 344); Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.CheckButton; Keyb.Act(this, delegate { OnClick(EventArgs.Empty); });
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent;
        spin.Interval = 40; spin.Tick += delegate { if (!Visible || !Live) return; turn = (turn + 3) % 360; Invalidate(); };
    }
    public string Word { get { return word; } set { if (word == value) return; word = value; AccessibleName = "Game Mode: " + value; Invalidate(); } }
    public bool On { get { return on; } set { if (on == value) return; on = value; float f = lit, to = on ? 1f : 0f; Anim.Run(this, "l", 320, delegate(float t) { lit = f + (to - f) * t; Invalidate(); }, null); } }
    public void SetLive(bool live) { Live = live && Prefs.Anim; if (Live) spin.Start(); else spin.Stop(); Invalidate(); }
    void To(float target) { float f = hov; Anim.Run(this, "h", 150, delegate(float t) { hov = f + (target - f) * t; Invalidate(); }, null); }
    Rectangle Round { get { int d = Math.Min(Width, Height); return new Rectangle((Width - d) / 2, (Height - d) / 2, d, d); } }
    const int Disc = 208;
    protected override void WndProc(ref Message m) {  // only the disc takes the mouse, the light around it does not
        base.WndProc(ref m); if (m.Msg != 0x84) return;
        long at = m.LParam.ToInt64(); Point p = PointToClient(new Point((short)(at & 0xFFFF), (short)((at >> 16) & 0xFFFF))); double dx = p.X - Width / 2.0, dy = p.Y - Height / 2.0;
        if (dx * dx + dy * dy > (Disc / 2.0 + 3) * (Disc / 2.0 + 3)) m.Result = (IntPtr)(-1);
    }
    protected override void OnMouseEnter(EventArgs e) { To(1f); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { To(0f); base.OnMouseLeave(e); }
    protected override void Dispose(bool d) { if (d) spin.Dispose(); base.Dispose(d); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; Rectangle all = Round; float edge = (all.Width - Disc) / 2f;
        RectangleF r = RectangleF.Inflate(all, -edge, -edge); float half = all.Width / 2f, inner = r.Width / 2f / half, power = 0.36f + 0.1f * hov + 0.08f * lit;
        using (GraphicsPath gp = new GraphicsPath()) {  // the light: strongest at the ring, gone before the edge
            gp.AddEllipse(all);
            using (PathGradientBrush b = new PathGradientBrush(gp)) {
                b.CenterPoint = new PointF(all.X + half, all.Y + half);
                ColorBlend cb = new ColorBlend(); float at = 1f - inner;  // 0 = the outer edge, 1 = the middle
                const int n = 14; cb.Positions = new float[n + 2]; cb.Colors = new Color[n + 2];
                for (int i = 0; i <= n; i++) {
                    float d = 1f - i / (float)n; double fall = Math.Exp(-5.2 * d * d - 0.9 * d) * (1 - d * d * d * d);  // d: 0 at the ring, 1 at the outer edge
                    cb.Positions[i] = at * i / n; cb.Colors[i] = Color.FromArgb((int)Math.Round(255 * power * fall), Theme.On);
                }
                cb.Positions[n + 1] = 1f; cb.Colors[n + 1] = cb.Colors[n];
                b.InterpolationColors = cb; g.FillPath(b, gp);
            }
        }
        using (SolidBrush b = new SolidBrush(Anim.Mix(Anim.Mix(Theme.Card, Theme.CardHi, 0.15f + 0.35f * hov), Theme.On, 0.07f * lit))) g.FillEllipse(b, r);
        using (Pen p = new Pen(Theme.On, 2f)) g.DrawEllipse(p, r);
        if (Live) using (Pen p = new Pen(Anim.Mix(Theme.On, Color.White, 0.65f), 3.4f)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; g.DrawArc(p, r, turn, 70); }
        int cy = Height / 2; TextFormatFlags mid = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(g, word, WordF, new Rectangle(0, cy - 18 - (on ? 10 : 0), Width, 36), Theme.On, mid);
        if (on) TextRenderer.DrawText(g, "Click to turn off", Theme.Small, new Rectangle(0, cy + 10, Width, 20), Anim.Mix(Theme.Dim, Theme.Text, 0.3f), mid);
        if (Focused && ShowFocusCues) Keyb.Ring(g, Rectangle.Round(RectangleF.Inflate(r, 6, 6)), (int)r.Width / 2);
    }
}

// Rows with an icon, a name and a value at the right end.
class FactRows : Control {
    public class Row { public string Icon, Name, Value = "", Side = "", Under = ""; public Image Pic; public Color Tint = Color.Empty; }
    static readonly Font NameF = Fonts.Poppins("", Theme.Large ? 10.75f : 10f), ValueF = Fonts.Poppins("Medium", Theme.Large ? 10.75f : 10f);
    public const int RowH = 61; public readonly List<Row> Rows = new List<Row>();
    public FactRows() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); TabStop = false; }
    public Row Add(string icon, string name) { Row r = new Row(); r.Icon = icon; r.Name = name; Rows.Add(r); Height = Rows.Count * RowH; return r; }
    // Draws again only when something changed.
    string said; public void Show2() { string s = string.Join("|", Rows.Select(r => r.Name + " " + r.Value + " " + r.Side + " " + r.Under + (r.Pic != null)).ToArray()); if (s == said) return; said = s; AccessibleName = s.Replace("|", ", "); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        const TextFormatFlags one = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        for (int i = 0; i < Rows.Count; i++) {
            Row r = Rows[i]; int y = i * RowH, right = (Parent == null ? Width : Math.Min(Width, Parent.ClientSize.Width - Left)) - 1; Color soft = Anim.Mix(Theme.Dim, Theme.Text, 0.35f);
            using (Pen p = new Pen(soft, 1.8f)) { GraphicsState st = g.Save(); p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; g.TranslateTransform(0, y + (RowH - 20) / 2f); g.ScaleTransform(20 / 24f, 20 / 24f); Icons.Draw(g, p, r.Icon); g.Restore(st); }
            TextRenderer.DrawText(g, r.Name, NameF, new Rectangle(34, y, 130, RowH), soft, one);
            int up = r.Under.Length > 0 ? 9 : 0;
            if (r.Side.Length > 0) { int w = TextRenderer.MeasureText(r.Side, NameF, Size.Empty, TextFormatFlags.NoPadding).Width + 2; TextRenderer.DrawText(g, r.Side, NameF, new Rectangle(right - w, y, w, RowH), soft, one | TextFormatFlags.Right); right -= w + 18; }
            int room = Math.Max(10, right - 150), vw = Math.Min(room, Math.Max(TextRenderer.MeasureText(r.Value, ValueF, Size.Empty, TextFormatFlags.NoPadding).Width, up == 0 ? 0 : TextRenderer.MeasureText(r.Under, Theme.Small, Size.Empty, TextFormatFlags.NoPadding).Width) + 2);
            if (up > 0) TextRenderer.DrawText(g, r.Under, Theme.Small, new Rectangle(right - vw, y + up, vw, RowH), soft, one | TextFormatFlags.Right);
            TextRenderer.DrawText(g, r.Value, ValueF, new Rectangle(right - vw, y - up, vw, RowH), r.Tint.IsEmpty ? Theme.Text : r.Tint, one | TextFormatFlags.Right);
            if (r.Pic != null) {
                Rectangle t = new Rectangle(right - vw - 12 - 38, y + (RowH - 38) / 2, 38, 38); using (GraphicsPath b = G.RR(t, 8)) using (SolidBrush f = new SolidBrush(Theme.CardHi)) g.FillPath(f, b);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(r.Pic, Rectangle.Inflate(t, -4, -4));
            }
        }
    }
}

// A light table: text columns with their share of the width, thin lines between the rows, the last column can carry a colour.
class MiniTable : Control {
    public class Row { public string[] T; public Color Tint = Color.Empty; public Action Click; }
    public const int RowH = 36, HeadH = 26; readonly string[] head; readonly int[] share; List<Row> rows = new List<Row>(); int hov = -1; public string EmptyText = "";
    public MiniTable(string[] head, int[] share) { this.head = head; this.share = share; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); Height = HeadH; }
    public List<Row> Rows { get { return rows; } }
    public void Set(List<Row> r) { rows = r; Height = HeadH + Math.Max(1, r.Count) * RowH; Invalidate(); }
    int At(int y) { int i = (y - HeadH) / RowH; return y >= HeadH && i < rows.Count && rows[i].Click != null ? i : -1; }
    protected override void OnMouseMove(MouseEventArgs e) { int i = At(e.Y); if (i != hov) { hov = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hov = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e) { int i = At(e.Y); if (i >= 0 && e.Button == MouseButtons.Left) rows[i].Click(); base.OnMouseClick(e); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card); float sum = share.Sum();
        if (rows.Count == 0) { TextRenderer.DrawText(g, EmptyText, Theme.Body, ClientRectangle, Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); return; }
        for (int r = -1; r < rows.Count; r++) {
            int y = r < 0 ? 0 : HeadH + r * RowH; float x = 0;
            if (r == hov && r >= 0) using (GraphicsPath gp = G.RR(new Rectangle(0, y + 1, Width - 1, RowH - 2), 8)) using (SolidBrush b = new SolidBrush(Theme.Sel)) g.FillPath(b, gp);
            for (int c = 0; c < share.Length; c++) {
                float w = Width * share[c] / sum; string t = r < 0 ? head[c] : c < rows[r].T.Length ? rows[r].T[c] : ""; bool last = c == share.Length - 1;
                Color col = r < 0 ? Theme.Dim : last && !rows[r].Tint.IsEmpty ? rows[r].Tint : c == 0 ? Theme.Text : Anim.Mix(Theme.Dim, Theme.Text, 0.3f);
                TextRenderer.DrawText(g, r < 0 ? G.Say(t) : t, r < 0 ? Theme.Caps : c == 0 ? Theme.Bold : Theme.Small, new Rectangle((int)x + 10, y, (int)w - 14, r < 0 ? HeadH - 4 : RowH), col, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                x += w;
            }
            if (r < rows.Count - 1) using (Pen p = new Pen(Theme.Border)) g.DrawLine(p, 10, y + (r < 0 ? HeadH : RowH) - 1, Width - 10, y + (r < 0 ? HeadH : RowH) - 1);
        }
    }
}

// Rows of things to do: an icon, a name, a line about it, a short text at the right and up to three small buttons.
class RowList : Control {
    public class Row { public string Icon, Title, Sub, Right; public Image Pic; public Color Tint = Color.Empty, RightTint = Color.Empty; public string[] Acts = new string[0]; public Action<int> Do; public Action Click; }
    public const int RowH = 60; List<Row> rows = new List<Row>(); int hov = -1, hovAct = -1; public string EmptyText = ""; public bool FirstActMain;
    public RowList() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); Height = RowH; }
    public List<Row> Rows { get { return rows; } }
    public void Set(List<Row> r) { rows = r; hov = hovAct = -1; Height = Math.Max(1, r.Count) * RowH; Invalidate(); }
    static int ActW(string t) { return TextRenderer.MeasureText(t, Theme.Small).Width + 24; }
    // The buttons of a row, from left to right, ending at the right edge.
    List<Rectangle> ActRects(int i) {
        List<Rectangle> r = new List<Rectangle>(); int x = Width - 18;
        for (int a = rows[i].Acts.Length - 1; a >= 0; a--) { int w = ActW(rows[i].Acts[a]); x -= w; r.Insert(0, new Rectangle(x, i * RowH + 14, w, RowH - 28)); x -= 8; }
        return r;
    }
    void Find(Point p, out int row, out int act) { row = p.Y / RowH; act = -1; if (p.Y < 0 || row >= rows.Count || !ClientRectangle.Contains(p)) { row = -1; return; } List<Rectangle> r = ActRects(row); for (int i = 0; i < r.Count; i++) if (r[i].Contains(p)) act = i; }
    protected override void OnMouseMove(MouseEventArgs e) { int r, a; Find(e.Location, out r, out a); if (r != hov || a != hovAct) { hov = r; hovAct = a; Cursor = a >= 0 || (r >= 0 && rows[r].Click != null) ? Cursors.Hand : Cursors.Default; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hov = hovAct = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e) {
        base.OnMouseClick(e); int r, a; Find(e.Location, out r, out a); if (r < 0 || e.Button != MouseButtons.Left) return;
        Row x = rows[r]; if (a >= 0) { if (x.Do != null) x.Do(a); } else if (x.Click != null) x.Click();
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; Color bg = Parent != null ? Parent.BackColor : Theme.Card; g.Clear(bg);
        const TextFormatFlags tf = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        if (rows.Count == 0) { TextRenderer.DrawText(g, EmptyText, Theme.Body, new Rectangle(20, 0, Width - 40, Height), Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak); return; }
        int first = Math.Max(0, e.ClipRectangle.Top / RowH), last = Math.Min(rows.Count - 1, e.ClipRectangle.Bottom / RowH);
        for (int i = first; i <= last; i++) {
            Row r = rows[i]; int y = i * RowH, x = 18;
            if (i == hov && r.Click != null) using (GraphicsPath gp = G.RR(new Rectangle(6, y + 3, Width - 13, RowH - 7), 9)) using (SolidBrush b = new SolidBrush(Theme.Sel)) g.FillPath(b, gp);
            if (r.Pic != null) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(r.Pic, new Rectangle(x, y + 13, 34, 34)); x += 48; }
            else if (r.Icon != null) {
                Color t = r.Tint.IsEmpty ? Theme.Accent2 : r.Tint;
                using (Pen p = new Pen(r.Tint.IsEmpty ? Theme.Text : t, 1.9f)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; GraphicsState st = g.Save(); g.TranslateTransform(x + 7.5f, y + 20.5f); g.ScaleTransform(18f / 24f, 18f / 24f); Icons.Draw(g, p, r.Icon); g.Restore(st); }
                x += 48;
            }
            List<Rectangle> acts = ActRects(i); int right = (acts.Count > 0 ? acts[0].X : Width - 8) - 14;
            if (!string.IsNullOrEmpty(r.Right)) { int rw = TextRenderer.MeasureText(r.Right, Theme.Small).Width + 2; TextRenderer.DrawText(g, r.Right, Theme.Small, new Rectangle(right - rw, y, rw, RowH), r.RightTint.IsEmpty ? Theme.Dim : r.RightTint, tf | TextFormatFlags.Right); right -= rw + 14; }
            bool sub = !string.IsNullOrEmpty(r.Sub);
            TextRenderer.DrawText(g, r.Title, Theme.Bold, new Rectangle(x, y + (sub ? 10 : 0), right - x, sub ? 20 : RowH), Theme.Text, tf);
            if (sub) TextRenderer.DrawText(g, r.Sub, Theme.Small, new Rectangle(x, y + 31, right - x, 18), Theme.Dim, tf);
            for (int a = 0; a < acts.Count; a++) {
                bool h = i == hov && a == hovAct, main = FirstActMain && a == 0; Rectangle q = acts[a]; Color fill = main ? (h ? Theme.Hover(true) : Theme.Accent) : h ? Anim.Mix(Theme.CardHi, Theme.Text, 0.10f) : Theme.CardHi;
                using (GraphicsPath gp = G.RR(new Rectangle(q.X, q.Y, q.Width - 1, q.Height - 1), 8)) { using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, gp); using (Pen p = new Pen(main ? fill : Anim.Mix(Theme.Border, Theme.Text, h ? 0.25f : 0.12f))) g.DrawPath(p, gp); }
                TextRenderer.DrawText(g, r.Acts[a], Theme.Small, q, main ? Theme.Contrast(fill) : Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            if (i < rows.Count - 1) using (Pen p = new Pen(Theme.Border)) g.DrawLine(p, 18, y + RowH - 1, Width - 18, y + RowH - 1);
        }
    }
}

// A small tile with a caption, a number and a line under it.
class StatBox : RoundPanel {
    readonly CapsLabel cap; readonly Label val, sub;
    public StatBox(string caption, int x, int y, int w, int h) {
        BackColor = Anim.Mix(Theme.Card, Theme.CardHi, 0.7f); SetBounds(x, y, w, h);
        cap = new CapsLabel(caption); cap.SetBounds(16, 11, w - 22, 16); Controls.Add(cap);
        val = new Label(); val.UseMnemonic = false; val.Font = Theme.Big; val.ForeColor = Theme.Text; val.Text = "—"; val.SetBounds(11, 27, w - 16, 32); Controls.Add(val);
        sub = new Label(); sub.UseMnemonic = false; sub.Font = Theme.Small; sub.ForeColor = Theme.Dim; sub.AutoEllipsis = true; sub.SetBounds(14, 60, w - 20, 18); Controls.Add(sub);
    }
    public void Set(string v, string s, Color tint) { val.Text = v; val.ForeColor = tint.IsEmpty ? Theme.Text : tint; sub.Text = s ?? ""; }
    protected override void OnResize(EventArgs e) { base.OnResize(e); if (cap == null || val == null || sub == null) return; cap.Width = Width - 22; val.Width = Width - 16; sub.Width = Width - 20; }
}

// Names as small chips, each with a cross that removes it. Wraps to its width.
class NameChips : Panel {
    public event Action<string> Removed; public string EmptyText = "";
    readonly List<string> names = new List<string>();
    public NameChips() { DoubleBuffered = true; BackColor = Theme.Card; ResizeRedraw = true; }
    public List<string> Items { get { return names; } }
    public void Refill() { Invalidate(); }
    IEnumerable<KeyValuePair<string, Rectangle>> Lay() {
        int x = 0, y = 0;
        foreach (string n in names) { int w = TextRenderer.MeasureText(n, Theme.Body).Width + 38; if (x > 0 && x + w > Width) { x = 0; y += 36; } yield return new KeyValuePair<string, Rectangle>(n, new Rectangle(x, y, w, 30)); x += w + 8; }
    }
    Point mouse = new Point(-1, -1);
    protected override void OnMouseMove(MouseEventArgs e) { mouse = e.Location; Cursor = Lay().Any(k => k.Value.Contains(mouse)) ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { mouse = new Point(-1, -1); Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e) {
        string hit = Lay().Where(k => k.Value.Contains(e.Location)).Select(k => k.Key).FirstOrDefault(); if (hit == null) return;
        names.Remove(hit); Invalidate(); if (Removed != null) Removed(hit);
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        if (names.Count == 0) { TextRenderer.DrawText(g, EmptyText, Theme.Small, new Rectangle(0, 0, Width, 30), Theme.Dim, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); return; }
        foreach (KeyValuePair<string, Rectangle> k in Lay()) {
            bool h = k.Value.Contains(mouse); Rectangle r = k.Value;
            using (GraphicsPath gp = G.RR(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), 14)) { using (SolidBrush b = new SolidBrush(h ? Theme.Sel : Theme.CardHi)) g.FillPath(b, gp); using (Pen p = new Pen(h ? Anim.Mix(Theme.Border, Theme.Bad, 0.6f) : Theme.Border)) g.DrawPath(p, gp); }
            TextRenderer.DrawText(g, k.Key, Theme.Body, new Rectangle(r.X + 12, r.Y, r.Width - 34, r.Height), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            using (Pen p = new Pen(h ? Theme.Bad : Theme.Dim, 1.5f)) { int cx = r.Right - 16, cy = r.Y + 15; g.DrawLine(p, cx - 4, cy - 4, cx + 4, cy + 4); g.DrawLine(p, cx + 4, cy - 4, cx - 4, cy + 4); }
        }
    }
}

partial class MainForm {
    // One line of a settings card: a name, what it does, and a control at the right edge. Returns the y of the next line.
    const int RowStep = 64;
    int SetRow(RoundPanel c, int y, string title, string sub, Control right) { Label s; return SetRow(c, y, title, sub, right, out s); }
    int SetRow(RoundPanel c, int y, string title, string sub, Control right, out Label subLabel) {
        if (y > 10) { Panel line = new Panel(); line.BackColor = Theme.Border; line.SetBounds(20, y - 1, 702, 1); c.Controls.Add(line); }
        int tw = 702 - (right == null ? 0 : right.Width + 24);
        Lbl(c, title, Theme.Bold, Theme.Text, 20, y + 12, tw, 20);
        subLabel = Lbl(c, sub, Theme.Small, Theme.Dim, 20, y + 33, tw, 18); subLabel.AutoEllipsis = true;
        Fluid.Set(c.Controls[c.Controls.Count - 2], "W"); Fluid.Set(subLabel, "W");
        if (right != null) { if (right is Toggle) right.AccessibleName = title; right.Location = new Point(722 - right.Width, y + (RowStep - right.Height) / 2); c.Controls.Add(right); Fluid.Set(right, "R"); }
        return y + RowStep;
    }
    Toggle Tgl(bool on, Action<bool> changed) { Toggle t = new Toggle(); t.On = on; t.Toggled += delegate { changed(t.On); }; return t; }
    void Caption(Panel p, string text, int x, int y) { CapsLabel cl = new CapsLabel(text); cl.SetBounds(x, y, CapsLabel.TextWidth(text, Theme.Caps) + 2, 16); p.Controls.Add(cl); Fluid.Set(cl, "L"); }
}
