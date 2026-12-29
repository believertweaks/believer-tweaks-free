// The window for stars: five of them, and a few words for who wants to write some. It opens by itself once, a week after the first day
// (Community.cs), and from the card on Home. Stars count in the average on our website without a name. Words go there only with
// the button "Post", after the team has looked at them. Nothing about this PC is sent.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Five buttons, each with a star and its number (the owner's choice, 2026-12-29). Mouse, Tab and the arrow keys (or 1 to 5) pick them.
class StarPick : Control {
    public static readonly string[] Words = { "Pick your stars", "Bad", "Not good", "OK", "Good", "Great" };
    int val, hot; const int Gap = 7;
    public event EventHandler Picked;
    public StarPick() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        TabStop = true; Cursor = Cursors.Hand; Size = new Size(280, 62); AccessibleRole = AccessibleRole.Slider; AccessibleName = "Your stars, 1 to 5";
    }
    public int Value {
        get { return val; }
        set { int v = Math.Max(0, Math.Min(5, value)); if (v == val) return; val = v; AccessibleDescription = Words[v]; Invalidate(); if (Picked != null) Picked(this, EventArgs.Empty); }
    }
    float Step { get { return (Width + Gap) / 5f; } }
    int At(int x) { return Math.Max(1, Math.Min(5, (int)(x / Step) + 1)); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int h = At(e.X); if (h != hot) { hot = h; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = 0; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { Focus(); Value = At(e.X); } }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Left) Value = Math.Max(1, val - 1); else if (e.KeyCode == Keys.Right) Value = val + 1;
        else if (e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D5) Value = e.KeyCode - Keys.D0; else if (e.KeyCode >= Keys.NumPad1 && e.KeyCode <= Keys.NumPad5) Value = e.KeyCode - Keys.NumPad0;
        else return;
        e.Handled = true;
    }
    static PointF[] Star(float cx, float cy, float r) {
        PointF[] p = new PointF[10];
        for (int i = 0; i < 10; i++) { double a = -Math.PI / 2 + i * Math.PI / 5; float d = i % 2 == 0 ? r : r * 0.46f; p[i] = new PointF(cx + (float)Math.Cos(a) * d, cy + (float)Math.Sin(a) * d); }
        return p;
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; Color bg = FlatCheck.Bg(this); g.Clear(bg);
        for (int i = 0; i < 5; i++) {
            bool on = i + 1 == val, over = i + 1 == hot && Enabled; Rectangle r = new Rectangle((int)Math.Round(i * Step), 0, (int)Math.Round(Step - Gap) - 1, Height - 1);
            Color back = on ? Theme.Accent : over ? Anim.Mix(Theme.CardHi, Theme.Text, 0.1f) : Theme.CardHi, ink = on ? Theme.OnAccent : over ? Theme.Text : Theme.Dim;
            using (GraphicsPath gp = G.RR(r, 12)) using (SolidBrush b = new SolidBrush(back)) g.FillPath(b, gp);
            PointF[] s = Star(r.X + r.Width / 2f, 22, 8.5f); using (SolidBrush b = new SolidBrush(ink)) using (Pen p = new Pen(ink, 2.5f)) { p.LineJoin = LineJoin.Round; g.FillPolygon(b, s); g.DrawPolygon(p, s); }
            TextRenderer.DrawText(g, (i + 1).ToString(), Theme.Bold, new Rectangle(r.X, 34, r.Width + 1, 24), ink, back, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (Focused && ShowFocusCues && i + 1 == Math.Max(1, val)) Keyb.Ring(g, r, 12);
        }
    }
}

class RateWindow : Form {
    const int W = 320, Pad = 20; internal const int Round = 16; readonly Panel body = new Panel(); readonly int below;  // below: where the part starts that moves with the words
    public readonly StarPick Stars = new StarPick(); public readonly TextBox Words = new TextBox();
    public readonly Button Go, Quiet; readonly Label note; readonly string told, who; readonly LinkText later, no;
    public bool Never, Shares; bool busy;
    // The work of sending: what goes wrong comes back as a sentence, null when all went well. Tests put their own in.
    readonly Func<Dictionary<string, object>, string> send;

    // name: the name of the account in the app. The window says it before anything is posted; it is changed on the Account page.
    public RateWindow(string name, Func<Dictionary<string, object>, string> send) {
        this.send = send; who = string.IsNullOrEmpty(name) ? "Player" : name.Length > 24 ? name.Substring(0, 24) : name;
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; Text = "Rate the app"; Font = Theme.Body; KeyPreview = true;
        BackColor = Anim.Mix(Theme.Border, Theme.Text, 0.12f); body.BackColor = Theme.Card; body.Paint += delegate(object s, PaintEventArgs e) { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using (GraphicsPath gp = G.RR(new Rectangle(0, 0, body.Width - 1, body.Height - 1), Round)) using (Pen p = new Pen(BackColor)) e.Graphics.DrawPath(p, gp); }; Controls.Add(body); int inner = W - 2 * Pad;
        int y = Line(body, "How is your PC now?", Theme.Head, Theme.Text, Pad - 3, 18, inner).Bottom;
        y = Line(body, "Rate Believer Tweaks", Theme.Small, Theme.Dim, Pad - 2, y, inner).Bottom + 12;
        Stars.SetBounds(Pad, y, inner, 62); body.Controls.Add(Stars); y = Stars.Bottom + 12;

        RoundPanel box = new RoundPanel(); box.BackColor = Theme.CardHi; box.SetBounds(Pad, y, inner, 58); body.Controls.Add(box);
        Words.Multiline = true; Words.AcceptsReturn = true; Words.BorderStyle = BorderStyle.None; Words.BackColor = box.BackColor; Words.ForeColor = Theme.Text; Words.Font = Theme.Small; Words.MaxLength = 700;
        Words.AccessibleName = "Tell us more, if you want"; Words.SetBounds(12, 9, inner - 24, 40); box.Controls.Add(Words); box.Click += delegate { Words.Focus(); };
        Label cue = new Label(); cue.UseMnemonic = false; cue.Text = "Tell us more, if you want"; cue.Font = Theme.Small; cue.ForeColor = Theme.Dim; cue.BackColor = box.BackColor; cue.Cursor = Cursors.IBeam; cue.SetBounds(10, 9, inner - 24, 20); box.Controls.Add(cue); cue.BringToFront();
        cue.Click += delegate { Words.Focus(); }; Words.TextChanged += delegate { cue.Visible = Words.TextLength == 0; }; below = box.Bottom + 10;

        told = "Post shows this on our website as \"" + who + "\", after our team has read it.";
        note = Line(body, "", Theme.Small, Theme.Dim, Pad - 2, below, inner);
        Go = MainForm.MkBtn("Send", true); Go.Click += delegate { Send(true); }; body.Controls.Add(Go);
        Quiet = MainForm.MkBtn("Only to us", false); Quiet.Click += delegate { Send(false); }; body.Controls.Add(Quiet);
        later = Link(body, "Later", Pad - 2, 0, 60, ContentAlignment.MiddleLeft); later.Click += delegate { if (!busy) DialogResult = DialogResult.Cancel; };
        no = Link(body, "Don't ask again", W - Pad - 116, 0, 118, ContentAlignment.MiddleRight); no.Click += delegate { if (busy) return; Never = true; DialogResult = DialogResult.Cancel; };

        Stars.TabIndex = 0; box.TabIndex = 1; Go.TabIndex = 2; Quiet.TabIndex = 3; later.TabIndex = 4; no.TabIndex = 5;
        Stars.Picked += delegate { Fit(); }; Words.TextChanged += delegate { Fit(); }; Fit();
        MouseEventHandler drag = delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) MainForm.DragWindow(this); }; body.MouseDown += drag; foreach (Control c in body.Controls) if (c is Label && !(c is LinkText)) c.MouseDown += drag;
        KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape && !busy) DialogResult = DialogResult.Cancel; };
        Shown += delegate { Stars.Focus(); };
        FormClosing += delegate(object s, FormClosingEventArgs e) { if (busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
    }

    static LinkText Link(Control p, string text, int x, int y, int w, ContentAlignment at) {
        LinkText l = new LinkText(); l.UseMnemonic = false; l.Text = text; l.Font = Theme.Small; l.ForeColor = Theme.Dim; l.Cursor = Cursors.Hand; l.TextAlign = at; l.SetBounds(x, y, w, 24); p.Controls.Add(l); return l;
    }

    static Label Line(Control p, string text, Font font, Color col, int x, int y, int w) {
        Label l = new Label(); l.UseMnemonic = false; l.Text = text; l.Font = font; l.ForeColor = col; l.SetBounds(x, y, w, TextRenderer.MeasureText(text, font, new Size(w, 4000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2); p.Controls.Add(l); return l;
    }

    // Without words there is one wide button. With words the person decides where they go, and the window says what Post does.
    void Fit() {
        bool words = Words.Text.Trim().Length > 0, on = Stars.Value > 0 && !busy; int inner = W - 2 * Pad, half = (inner - 8) / 2, y = below;
        if (note.ForeColor != Theme.Bad) note.Text = words ? told : "Stars count on our website without your name.";
        note.SetBounds(Pad - 2, y, inner + 4, TextRenderer.MeasureText(note.Text, note.Font, new Size(inner + 4, 4000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2); y = note.Bottom + 10;
        Go.Text = busy ? "Sending" : words ? "Post" : "Send"; Go.Enabled = on; Quiet.Visible = words; Quiet.Enabled = on;
        Quiet.SetBounds(Pad, y, half, 38); Go.SetBounds(words ? Pad + half + 8 : Pad, y, words ? half : inner, 38); y = Go.Bottom + 10;
        later.Top = no.Top = y; int h = y + 24 + 12;
        if (body.Height != h || Region == null) {  // the window is cut round itself: Windows 10 has no round windows, and those of Windows 11 are less round
            body.SetBounds(0, 0, W, h); ClientSize = new Size(W, h); Region old = Region; using (GraphicsPath gp = G.RR(new Rectangle(0, 0, W, h), Round)) Region = new Region(gp); if (old != null) old.Dispose(); body.Invalidate();
        }
        Stars.Enabled = Words.Enabled = !busy;
    }

    internal static Dictionary<string, object> Pack5(int stars, string words, string name, bool share) {
        Dictionary<string, object> d = new Dictionary<string, object>(); string t = (words ?? "").Trim();
        d["stars"] = stars.ToString(); d["text"] = t; if (t.Length > 0) { d["name"] = (name ?? "").Trim(); d["share"] = share ? "1" : ""; }
        return d;
    }

    // What the server answered, in plain words.
    internal static string Why(ApiResult r) {
        if (r.Ok) return null;
        switch (r.Error) {
            case "no_links": return "Links and addresses can't be in a review. Take them out and send it again.";
            case "too_early": return "Ratings open a week after your first day with the app. Try again in a few days.";
            case "no_stars": return "Pick your stars first.";
            case "offline": return "No connection to the server. Check your internet and try again.";
            default: return Api.Explain(r);
        }
    }

    internal void Send(bool post) {
        if (busy || Stars.Value == 0) return;
        Shares = post && Words.Text.Trim().Length > 0; Dictionary<string, object> d = Pack5(Stars.Value, Words.Text, who, Shares);
        busy = true; note.ForeColor = Theme.Dim; Fit();
        System.Threading.ThreadPool.QueueUserWorkItem(delegate {
            string bad; try { bad = send(d); } catch (Exception ex) { bad = "It could not be sent: " + ex.Message; }
            try { BeginInvoke((MethodInvoker)delegate { busy = false; if (bad == null) { DialogResult = DialogResult.OK; Close(); return; } note.Text = bad; note.ForeColor = Theme.Bad; Fit(); }); } catch (InvalidOperationException) { }
        });
    }
}
