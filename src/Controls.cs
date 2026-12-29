// Own input controls drawn in the app style instead of the stock Windows ones:
// rounded text fields, number fields with -/+ buttons, a flat drop-down list, check boxes,
// radio buttons, a list of check boxes and a plain list.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Rounded dark frame. The border lights up on hover and while the inner control has focus.
abstract class FrameCtl : Control {
    protected float foc, hov; protected int RightPad, LeftPad;
    protected FrameCtl() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        base.Font = Theme.Body; ForeColor = Theme.Text; Size = new Size(200, 34);
    }
    protected void Track(Control c) {
        c.GotFocus += delegate { Fade("f", 1f); }; c.LostFocus += delegate { Fade("f", 0f); };
        c.MouseEnter += delegate { Fade("h", 1f); }; c.MouseLeave += delegate { if (!ClientRectangle.Contains(PointToClient(MousePosition))) Fade("h", 0f); };
    }
    void Fade(string which, float target) {
        float from = which == "f" ? foc : hov;
        Anim.Run(this, which, 140, delegate(float t) { float v = from + (target - from) * t; if (which == "f") foc = v; else hov = v; Invalidate(); }, null);
    }
    protected override void OnMouseEnter(EventArgs e) { Fade("h", 1f); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { if (!ClientRectangle.Contains(PointToClient(MousePosition))) Fade("h", 0f); base.OnMouseLeave(e); }
    protected static Color ParentBg(Control c) {
        for (Control p = c.Parent; p != null; p = p.Parent) if (p.BackColor.A == 255) return p.BackColor;
        return Theme.Bg;
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(ParentBg(this));
        Color border = Anim.Mix(Anim.Mix(Theme.Border, Theme.Dim, hov * 0.45f), Anim.Mix(Theme.Accent, Theme.Border, 0.25f), foc);
        using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), 9)) {
            using (SolidBrush b = new SolidBrush(Enabled ? Theme.CardHi : Anim.Mix(Theme.CardHi, Theme.Card, 0.6f))) g.FillPath(b, gp);
            using (Pen p = new Pen(border, foc > 0.5f ? 1.5f : 1f)) g.DrawPath(p, gp);
        }
    }
}

// Text field. Behaves like a TextBox for the members the app uses.
class Field : FrameCtl {
    public readonly TextBox Box = new TextBox();
    public Field() {
        Cursor = Cursors.IBeam;
        Box.BorderStyle = BorderStyle.None; Box.BackColor = Theme.CardHi; Box.ForeColor = Theme.Text; Box.Font = Theme.Body;
        Controls.Add(Box); Track(Box);
        Box.TextChanged += delegate(object s, EventArgs e) { OnTextChanged(e); };
        Box.KeyDown += delegate(object s, KeyEventArgs e) { OnKeyDown(e); };
        Box.KeyPress += delegate(object s, KeyPressEventArgs e) { OnKeyPress(e); };
    }
    public override string Text { get { return Box.Text; } set { Box.Text = value; } }
    public int MaxLength { get { return Box.MaxLength; } set { Box.MaxLength = value; } }
    public bool UseSystemPasswordChar { get { return Box.UseSystemPasswordChar; } set { Box.UseSystemPasswordChar = value; } }
    public bool ReadOnly { get { return Box.ReadOnly; } set { Box.ReadOnly = value; } }
    public HorizontalAlignment TextAlign { get { return Box.TextAlign; } set { Box.TextAlign = value; } }
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "SendMessageW")] static extern IntPtr CueMsg(IntPtr h, int msg, IntPtr w, string text);
    // Grey example text while the field is empty.
    public string Cue { set { string v = value; if (Box.IsHandleCreated) CueMsg(Box.Handle, 0x1501, (IntPtr)1, v); Box.HandleCreated += delegate { CueMsg(Box.Handle, 0x1501, (IntPtr)1, v); }; } }
    public void SelectAll() { Box.SelectAll(); }
    public new bool Focus() { return Box.Focus(); }
    protected override void OnFontChanged(EventArgs e) { Box.Font = Font; PerformLayout(); base.OnFontChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Box.Focus(); base.OnGotFocus(e); }
    protected override void OnMouseDown(MouseEventArgs e) { Box.Focus(); base.OnMouseDown(e); }
    protected override void OnEnabledChanged(EventArgs e) { Box.BackColor = Enabled ? Theme.CardHi : Anim.Mix(Theme.CardHi, Theme.Card, 0.6f); base.OnEnabledChanged(e); }
    protected override void OnLayout(LayoutEventArgs e) {
        int h = Box.PreferredHeight; Box.SetBounds(12 + LeftPad, (Height - h) / 2, Math.Max(10, Width - 24 - RightPad - LeftPad), h); base.OnLayout(e);
    }
}

// Number field: the Windows spin arrows are hidden, two round -/+ buttons sit on the right.
class NumBox : FrameCtl {
    public readonly NumericUpDown Nud = new NumericUpDown();
    public event EventHandler ValueChanged;
    public NumBox() {
        Cursor = Cursors.IBeam; RightPad = 50;
        Nud.BorderStyle = BorderStyle.None; Nud.BackColor = Theme.CardHi; Nud.ForeColor = Theme.Text; Nud.Font = Theme.Body;
        if (Nud.Controls.Count > 0) Nud.Controls[0].Visible = false;
        Controls.Add(Nud); Track(Nud); foreach (Control k in Nud.Controls) Track(k);
        Nud.ValueChanged += delegate { if (ValueChanged != null) ValueChanged(this, EventArgs.Empty); };
        Controls.Add(new SpinBtn(this, -1)); Controls.Add(new SpinBtn(this, 1));
    }
    public decimal Value { get { return Nud.Value; } set { Nud.Value = value; } }
    public decimal Minimum { get { return Nud.Minimum; } set { Nud.Minimum = value; } }
    public decimal Maximum { get { return Nud.Maximum; } set { Nud.Maximum = value; } }
    public decimal Increment { get { return Nud.Increment; } set { Nud.Increment = value; } }
    public void Step(int dir) {
        decimal v = Nud.Value + dir * Nud.Increment;
        Nud.Value = Math.Max(Nud.Minimum, Math.Min(Nud.Maximum, v));
    }
    protected override void OnFontChanged(EventArgs e) { Nud.Font = Font; PerformLayout(); base.OnFontChanged(e); }
    protected override void OnMouseDown(MouseEventArgs e) { Nud.Focus(); base.OnMouseDown(e); }
    protected override void OnLayout(LayoutEventArgs e) {
        int bs = Height - 10, h = Nud.PreferredHeight;
        // The hidden Windows arrows leave a dark strip at the right end of the box: let it end under the - button.
        Nud.SetBounds(10, (Height - h) / 2, Math.Max(10, Width - 6 - bs * 2 - 2 - 10 + 18), h); Nud.SendToBack();
        foreach (Control c in Controls) {
            SpinBtn s = c as SpinBtn; if (s == null) continue;
            s.SetBounds(s.Dir < 0 ? Width - 6 - bs * 2 - 2 : Width - 6 - bs, 5, bs, bs);
        }
        base.OnLayout(e);
    }

    // Holding the button repeats the step.
    class SpinBtn : Control {
        public readonly int Dir; NumBox owner; float hov; Timer rep;
        public SpinBtn(NumBox owner, int dir) {
            this.owner = owner; Dir = dir; Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.Selectable, false);
            rep = new Timer(); rep.Tick += delegate { rep.Interval = 60; owner.Step(Dir); };
        }
        protected override void OnMouseEnter(EventArgs e) { hov = 1f; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hov = 0f; rep.Stop(); Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) {
            if (e.Button == MouseButtons.Left) { owner.Step(Dir); rep.Interval = 420; rep.Start(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { rep.Stop(); base.OnMouseUp(e); }
        protected override void Dispose(bool disposing) { if (disposing) rep.Dispose(); base.Dispose(disposing); }
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Theme.CardHi);
            using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), 7))
            using (SolidBrush b = new SolidBrush(hov > 0 ? Theme.Sel : Anim.Mix(Theme.CardHi, Theme.Sel, 0.55f))) g.FillPath(b, gp);
            float cx = Width / 2f, cy = Height / 2f, r = Math.Min(Width, Height) * 0.2f;
            using (Pen p = new Pen(hov > 0 ? Theme.Text : Theme.Dim, 1.6f)) {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                g.DrawLine(p, cx - r, cy, cx + r, cy); if (Dir > 0) g.DrawLine(p, cx, cy - r, cx, cy + r);
            }
        }
    }
}

// Drop-down list painted in the app style: rounded box with a chevron, dark list items.
class FlatCombo : ComboBox {
    [StructLayout(LayoutKind.Sequential)]
    struct PAINTSTRUCT { public IntPtr hdc; public int fErase; public int l, t, r, b; public int fRestore, fIncUpdate; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] rgb; }
    [DllImport("user32.dll")] static extern IntPtr BeginPaint(IntPtr h, out PAINTSTRUCT ps);
    [DllImport("user32.dll")] static extern bool EndPaint(IntPtr h, ref PAINTSTRUCT ps);
    bool hot, open;
    public FlatCombo(bool editable) {
        DropDownStyle = editable ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed; FlatStyle = FlatStyle.Flat; IntegralHeight = false; MaxDropDownItems = 10;
        BackColor = Theme.CardHi; ForeColor = Theme.Text; Font = Theme.Body; ItemHeight = 26; Cursor = Cursors.Hand;
    }
    public FlatCombo() : this(false) { }
    protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnDropDown(EventArgs e) { open = true; Invalidate(); base.OnDropDown(e); }
    protected override void OnDropDownClosed(EventArgs e) { open = false; Invalidate(); base.OnDropDownClosed(e); }
    protected override void OnSelectedIndexChanged(EventArgs e) { Invalidate(); base.OnSelectedIndexChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x000F && IsHandleCreated) { // WM_PAINT: draw the closed box ourselves
            PAINTSTRUCT ps; IntPtr dc = BeginPaint(Handle, out ps);
            try {
                using (Graphics g0 = Graphics.FromHdc(dc))
                using (BufferedGraphics bg = BufferedGraphicsManager.Current.Allocate(g0, ClientRectangle)) { Draw(bg.Graphics); bg.Render(g0); }
            } finally { EndPaint(Handle, ref ps); }
            return;
        }
        if (m.Msg == 0x0014) { m.Result = (IntPtr)1; return; } // WM_ERASEBKGND
        base.WndProc(ref m);
    }

    void Draw(Graphics g) {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color bg = Theme.Card; for (Control p = Parent; p != null; p = p.Parent) if (p.BackColor.A == 255) { bg = p.BackColor; break; }
        g.Clear(bg);
        bool lit = open || Focused || (DropDownStyle == ComboBoxStyle.DropDown && ContainsFocus);
        Color border = lit ? Anim.Mix(Theme.Accent, Theme.Border, 0.25f) : (hot ? Anim.Mix(Theme.Border, Theme.Dim, 0.45f) : Theme.Border);
        using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), 9)) {
            using (SolidBrush b = new SolidBrush(Enabled ? Theme.CardHi : Anim.Mix(Theme.CardHi, Theme.Card, 0.6f))) g.FillPath(b, gp);
            using (Pen p = new Pen(border, lit ? 1.5f : 1f)) g.DrawPath(p, gp);
        }
        if (DropDownStyle == ComboBoxStyle.DropDownList) {
            string t = SelectedIndex >= 0 ? GetItemText(SelectedItem) : "";
            TextRenderer.DrawText(g, t, Font, new Rectangle(12, 0, Width - 44, Height), Enabled ? Theme.Text : Theme.Dim,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        // The edit box of a typeable list reaches close to the right end, so its chevron sits further right.
        float cx = DropDownStyle == ComboBoxStyle.DropDown ? Width - 12.5f : Width - 18f, cy = Height / 2f;
        using (Pen p = new Pen(hot || open ? Theme.Text : Theme.Dim, 1.6f)) {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            if (open) g.DrawLines(p, new PointF[] { new PointF(cx - 4.5f, cy + 2f), new PointF(cx, cy - 2.5f), new PointF(cx + 4.5f, cy + 2f) });
            else g.DrawLines(p, new PointF[] { new PointF(cx - 4.5f, cy - 2f), new PointF(cx, cy + 2.5f), new PointF(cx + 4.5f, cy - 2f) });
        }
    }

    protected override void OnDrawItem(DrawItemEventArgs e) {
        if (e.Index < 0) return;
        bool sel = (e.State & DrawItemState.Selected) != 0;
        using (SolidBrush b = new SolidBrush(Theme.CardHi)) e.Graphics.FillRectangle(b, e.Bounds);
        if (sel && (e.State & DrawItemState.ComboBoxEdit) == 0) {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(e.Bounds.X + 3, e.Bounds.Y + 1, e.Bounds.Width - 7, e.Bounds.Height - 3);
            using (GraphicsPath gp = G.RR(r, 6)) using (SolidBrush b2 = new SolidBrush(Anim.Mix(Theme.Sel, Theme.Text, 0.06f))) e.Graphics.FillPath(b2, gp);
        }
        TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font, new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 14, e.Bounds.Height),
            sel ? Theme.Text : Anim.Mix(Theme.Dim, Theme.Text, 0.55f), TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

// Check box: rounded square, filled with the accent colour and a tick when checked.
class FlatCheck : CheckBox {
    float hov, on;
    public FlatCheck() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand; ForeColor = Theme.Text; Font = Theme.Body;
    }
    protected override void OnCheckedChanged(EventArgs e) {
        float from = on, to = Checked ? 1f : 0f;
        Anim.Run(this, "c", 130, delegate(float t) { on = from + (to - from) * t; Invalidate(); }, null);
        base.OnCheckedChanged(e);
    }
    protected override void OnCreateControl() { on = Checked ? 1f : 0f; base.OnCreateControl(); }
    protected override void OnMouseEnter(EventArgs e) { hov = 1f; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hov = 0f; Invalidate(); base.OnMouseLeave(e); }
    internal static Color Bg(Control c) {
        for (Control p = c.Parent; p != null; p = p.Parent) if (p.BackColor.A == 255) return p.BackColor;
        return Theme.Bg;
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Bg(this));
        if (!IsHandleCreated || !Created) on = Checked ? 1f : 0f;
        int s = 18, y = (Height - s) / 2;
        Rectangle box = new Rectangle(1, y, s, s);
        using (GraphicsPath gp = G.RR(box, 5)) {
            using (SolidBrush b = new SolidBrush(Anim.Mix(Theme.CardHi, Theme.Accent, on))) g.FillPath(b, gp);
            Color bc = Anim.Mix(hov > 0 ? Theme.Dim : Anim.Mix(Theme.Border, Theme.Dim, 0.35f), Theme.Accent, on);
            using (Pen p = new Pen(bc, 1.2f)) g.DrawPath(p, gp);
        }
        if (on > 0.05f) using (Pen p = new Pen(Color.FromArgb((int)(255 * on), Theme.OnAccent), 2f)) {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            g.DrawLines(p, new PointF[] { new PointF(box.X + 4.5f, y + 9.5f), new PointF(box.X + 7.8f, y + 12.6f), new PointF(box.X + 13.6f, y + 5.8f) });
        }
        Color tc = Enabled ? (hov > 0 ? Theme.Text : Anim.Mix(Theme.Text, Theme.Dim, 0.15f)) : Theme.Dim;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(s + 11, 0, Width - s - 11, Height), tc,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

// Radio button: ring that fills with the accent colour, dark dot in the middle.
class FlatRadio : RadioButton {
    float hov, on;
    public FlatRadio() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand; ForeColor = Theme.Text; Font = Theme.Body;
    }
    protected override void OnCheckedChanged(EventArgs e) {
        float from = on, to = Checked ? 1f : 0f;
        Anim.Run(this, "c", 130, delegate(float t) { on = from + (to - from) * t; Invalidate(); }, null);
        base.OnCheckedChanged(e);
    }
    protected override void OnCreateControl() { on = Checked ? 1f : 0f; base.OnCreateControl(); }
    protected override void OnMouseEnter(EventArgs e) { hov = 1f; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hov = 0f; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(FlatCheck.Bg(this));
        if (!Created) on = Checked ? 1f : 0f;
        int s = 18, y = (Height - s) / 2;
        using (SolidBrush b = new SolidBrush(Anim.Mix(Theme.CardHi, Theme.Accent, on))) g.FillEllipse(b, 1, y, s, s);
        Color bc = Anim.Mix(hov > 0 ? Theme.Dim : Anim.Mix(Theme.Border, Theme.Dim, 0.35f), Theme.Accent, on);
        using (Pen p = new Pen(bc, 1.2f)) g.DrawEllipse(p, 1, y, s, s);
        if (on > 0.05f) { float d = 7f * on; using (SolidBrush b = new SolidBrush(Theme.OnAccent)) g.FillEllipse(b, 1 + s / 2f - d / 2f, y + s / 2f - d / 2f, d, d); }
        Color tc = Enabled ? (hov > 0 ? Theme.Text : Anim.Mix(Theme.Text, Theme.Dim, 0.15f)) : Theme.Dim;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(s + 11, 0, Width - s - 11, Height), tc,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

// Scrollable list of check boxes (replaces CheckedListBox).
class CheckList : Panel {
    System.Collections.Generic.List<FlatCheck> rows = new System.Collections.Generic.List<FlatCheck>();
    public CheckList() { AutoScroll = true; BackColor = Theme.Card; }
    public int Count { get { return rows.Count; } }
    public void Add(string text, bool on) {
        FlatCheck c = new FlatCheck(); c.Text = text; c.Checked = on;
        c.SetBounds(4, 4 + rows.Count * 32 + AutoScrollPosition.Y, Math.Max(40, ClientSize.Width - 26), 28);
        c.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        rows.Add(c); Controls.Add(c);
    }
    public void Clear() { foreach (FlatCheck c in rows) { Controls.Remove(c); c.Dispose(); } rows.Clear(); AutoScrollPosition = Point.Empty; }
    public bool GetItemChecked(int i) { return rows[i].Checked; }
    public void SetItemChecked(int i, bool on) { rows[i].Checked = on; }
}

// Plain list with roomy rows and a rounded highlight.
class FlatList : ListBox {
    public FlatList() {
        DrawMode = DrawMode.OwnerDrawFixed; ItemHeight = 28; BorderStyle = BorderStyle.None; IntegralHeight = false;
        BackColor = Theme.CardHi; ForeColor = Theme.Text; Font = Theme.Body;
    }
    protected override void OnDrawItem(DrawItemEventArgs e) {
        using (SolidBrush b = new SolidBrush(BackColor)) e.Graphics.FillRectangle(b, e.Bounds);
        if (e.Index < 0 || e.Index >= Items.Count) return;
        bool sel = (e.State & DrawItemState.Selected) != 0;
        if (sel) {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + 2, e.Bounds.Width - 9, e.Bounds.Height - 4);
            using (GraphicsPath gp = G.RR(r, 6)) using (SolidBrush b2 = new SolidBrush(Anim.Mix(Theme.Sel, Theme.Text, 0.07f))) e.Graphics.FillPath(b2, gp);
        }
        TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font, new Rectangle(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height),
            sel ? Theme.Text : Anim.Mix(Theme.Dim, Theme.Text, 0.6f), TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

// Small round "?" that opens an explanation.
class HelpDot : Control {
    bool hov;
    public HelpDot() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        Size = new Size(20, 20); Cursor = Cursors.Hand; TabStop = false;
    }
    protected override void OnMouseEnter(EventArgs e) { hov = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hov = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(FlatCheck.Bg(this));
        using (SolidBrush b = new SolidBrush(hov ? Theme.Sel : Theme.CardHi)) g.FillEllipse(b, 1, 1, 17, 17);
        TextRenderer.DrawText(g, "?", Theme.Small, new Rectangle(1, 0, 18, 19), hov ? Theme.Text : Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

// Square button with one of the line icons and a thin border.
class IconBtn : Control {
    string key; float hov;
    public IconBtn(string key) {
        this.key = key; Cursor = Cursors.Hand; Size = new Size(44, 40); AccessibleRole = AccessibleRole.PushButton; Keyb.Act(this, delegate { OnClick(EventArgs.Empty); });
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }
    protected override void OnMouseEnter(EventArgs e) { float f = hov; Anim.Run(this, "h", 140, delegate(float t) { hov = f + (1f - f) * t; Invalidate(); }, null); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { float f = hov; Anim.Run(this, "h", 140, delegate(float t) { hov = f * (1f - t); Invalidate(); }, null); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; Color bg = FlatCheck.Bg(this); g.Clear(bg);
        using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), 10)) {
            using (SolidBrush b = new SolidBrush(Anim.Mix(bg, Theme.CardHi, 0.4f + 0.6f * hov))) g.FillPath(b, gp);
            using (Pen p = new Pen(Anim.Mix(Theme.Border, Theme.Dim, hov * 0.5f))) g.DrawPath(p, gp);
        }
        using (Pen p = new Pen(Anim.Mix(Theme.Dim, Theme.Text, 0.6f + 0.4f * hov), 1.9f)) {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            float s = 17f / 24f; g.TranslateTransform((Width - 17f) / 2f, (Height - 17f) / 2f); g.ScaleTransform(s, s);
            Icons.Draw(g, p, key); g.ResetTransform();
        }
        if (Focused && ShowFocusCues) Keyb.Ring(g, new Rectangle(1, 1, Width - 3, Height - 3), 5);
    }
}

// Round profile picture: the Discord avatar when there is one, otherwise the first letter of the name. Dot: the small state mark at its edge.
class AvatarView : Control {
    Image img; string letter = "?"; Color dot = Color.Empty;
    public AvatarView() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); TabStop = false; }
    public string Letter { get { return letter; } set { letter = value ?? "?"; Invalidate(); } }
    public Color Dot { get { return dot; } set { dot = value; Invalidate(); } }
    Color ring = Color.Empty; public Color Ring { get { return ring; } set { ring = value; Invalidate(); } }  // a line around the picture (Account)
    public void SetImage(Image i) { if (img != null) img.Dispose(); img = i; Invalidate(); }
    protected override void Dispose(bool disposing) { if (disposing && img != null) img.Dispose(); base.Dispose(disposing); }
    // The picture or the letter in a circle. known: somebody is signed in, so the letter is in the colour of the app.
    public static void Face(Graphics g, Rectangle r, Image pic, string name, bool known, Font f) {
        string s = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpper();
        using (GraphicsPath gp = new GraphicsPath()) {
            gp.AddEllipse(r);
            if (pic != null) {
                using (TextureBrush tb = new TextureBrush(pic, WrapMode.Clamp)) { tb.TranslateTransform(r.X, r.Y); tb.ScaleTransform(r.Width / (float)pic.Width, r.Height / (float)pic.Height); g.FillPath(tb, gp); }
                return;
            }
            using (SolidBrush b = new SolidBrush(known ? Anim.Mix(Theme.Card, Theme.Accent, 0.2f) : Theme.CardHi)) g.FillPath(b, gp);
            TextRenderer.DrawText(g, s, f, new Rectangle(r.X, r.Y, r.Width + 1, r.Height + 1), known ? Theme.Accent : Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; Color bg = FlatCheck.Bg(this); g.Clear(bg);
        int side = Math.Min(Width, Height); Rectangle all = new Rectangle((Width - side) / 2, (Height - side) / 2, side - 1, side - 1), face = all;
        if (!ring.IsEmpty) { using (Pen p = new Pen(ring, 3f)) g.DrawEllipse(p, all.X + 2, all.Y + 2, all.Width - 4, all.Height - 4); face = Rectangle.Inflate(all, -8, -8); }
        using (Font f = new Font(Theme.Title.FontFamily, face.Height * 0.4f, FontStyle.Bold, GraphicsUnit.Pixel)) Face(g, face, img, letter, true, f);
        if (dot.IsEmpty) return;
        int d = Math.Max(10, side / 5); Rectangle at = new Rectangle(all.Right - d - 2, all.Bottom - d - 2, d, d);
        using (SolidBrush edge = new SolidBrush(bg)) g.FillEllipse(edge, at.X - 3, at.Y - 3, d + 6, d + 6); using (SolidBrush b = new SolidBrush(dot)) g.FillEllipse(b, at);
    }
}
