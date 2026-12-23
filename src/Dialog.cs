// The app's own question and message windows, in the dark style of the rest of the app (instead of the white Windows ones).
// Msg.Show takes the same arguments as MessageBox.Show.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

static class Msg {
    public static DialogResult Show(IWin32Window owner, string text, string title, MessageBoxButtons buttons, MessageBoxIcon icon) {
        using (Form f = Build(text, title, buttons, icon)) return f.ShowDialog(owner);
    }

    // The first paragraph is the question and is set larger; a "•" list below it gets its own box that scrolls when it is long.
    internal static Form Build(string text, string title, MessageBoxButtons buttons, MessageBoxIcon icon) {
        const int W = 500, pad = 24, tx = pad + 36 + 16; int tw = W - tx - pad;
        Form f = new Form(); f.FormBorderStyle = FormBorderStyle.None; f.StartPosition = FormStartPosition.CenterParent; f.ShowInTaskbar = false; f.Text = title; f.Font = Theme.Body;
        f.BackColor = Anim.Mix(Theme.Border, Theme.Text, 0.12f); f.KeyPreview = true;
        Panel body = new Panel(); body.BackColor = Theme.Card; f.Controls.Add(body);
        IconBox ib = new IconBox(icon == MessageBoxIcon.Warning || icon == MessageBoxIcon.Error ? "alert" : icon == MessageBoxIcon.Information ? "info" : "help");
        ib.Tint = icon == MessageBoxIcon.Error ? Theme.Bad : icon == MessageBoxIcon.Warning ? Theme.Warn : Theme.Accent2; ib.Location = new Point(pad, pad); body.Controls.Add(ib);
        string t = text.Replace("\r\n", "\n"); int cut = t.IndexOf("\n\n"); string head = cut > 0 && cut <= 160 ? t.Substring(0, cut) : t.Length <= 120 && t.IndexOf('\n') < 0 ? t : "";
        string rest = head.Length == t.Length ? "" : head.Length > 0 ? t.Substring(cut + 2) : t;
        int y = pad + 2;
        if (head.Length > 0) { Label h = Add(body, head, Theme.Head, Theme.Text, tx, y, tw); y = h.Bottom + 8; if (rest.Length == 0) y = Math.Max(y, pad + 40); }
        foreach (string para in rest.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries)) {
            if (!para.StartsWith("•")) { Label l = Add(body, para, Theme.Body, head.Length > 0 ? Theme.Dim : Theme.Text, tx, y, tw); y = l.Bottom + 10; continue; }
            RoundPanel box = new RoundPanel(); box.BackColor = Anim.Mix(Theme.Card, Theme.CardHi, 0.7f);
            int full = TextRenderer.MeasureText(para, Theme.Small, new Size(tw - 40, 4000), TextFormatFlags.WordBreak).Height + 6, bh = Math.Min(full, 216);
            box.SetBounds(tx, y, tw, bh + 18); body.Controls.Add(box);
            if (full <= 216) Add(box, para, Theme.Small, Theme.Text, 14, 9, tw - 28);
            else {
                TextBox tb = new TextBox(); tb.Multiline = true; tb.ReadOnly = true; tb.BorderStyle = BorderStyle.None; tb.ScrollBars = ScrollBars.Vertical; tb.BackColor = box.BackColor; tb.ForeColor = Theme.Text; tb.Font = Theme.Small;
                tb.Text = para.Replace("\n", "\r\n"); tb.TabStop = false; tb.SetBounds(14, 9, tw - 22, bh); box.Controls.Add(tb); DarkNative.Apply(tb);
            }
            y = box.Bottom + 14;
        }
        y = Math.Max(y + 8, pad + 48);
        Panel foot = new Panel(); foot.BackColor = Anim.Mix(Theme.Card, Theme.Bg, 0.6f); foot.SetBounds(0, y, W, 66); body.Controls.Add(foot);
        bool yn = buttons == MessageBoxButtons.YesNo || buttons == MessageBoxButtons.YesNoCancel, okc = buttons == MessageBoxButtons.OKCancel;
        Button a = MainForm.MkBtn(yn ? "Yes" : "OK", true); a.DialogResult = yn ? DialogResult.Yes : DialogResult.OK; a.SetBounds(W - pad - 112, 14, 112, 38); foot.Controls.Add(a); f.AcceptButton = a; f.CancelButton = a;
        if (yn || okc) { Button b = MainForm.MkBtn(yn ? "No" : "Cancel", false); b.DialogResult = yn ? DialogResult.No : DialogResult.Cancel; b.SetBounds(W - pad - 112 - 10 - 112, 14, 112, 38); foot.Controls.Add(b); f.CancelButton = b; }
        body.SetBounds(1, 1, W, y + 66); f.ClientSize = new Size(W + 2, y + 68);
        MouseEventHandler drag = delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) MainForm.DragWindow(f); };
        body.MouseDown += drag; foreach (Control c in body.Controls) if (c is Label) c.MouseDown += drag;
        f.HandleCreated += delegate { MainForm.RoundCorners(f); };
        return f;
    }
    static Label Add(Control p, string text, Font font, Color col, int x, int y, int w) {
        Label l = new Label(); l.UseMnemonic = false; l.Text = text; l.Font = font; l.ForeColor = col; l.SetBounds(x, y, w, TextRenderer.MeasureText(text, font, new Size(w, 4000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2); p.Controls.Add(l); return l;
    }
}
