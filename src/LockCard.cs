// One app for every plan: what the own plan does not have stands behind the own settings, as a card of the same size. Its name can be
// read, the text is only a blurred stand-in (the same words on every card, nothing of the setting itself), and where the switch would be is
// a button with the plan. It opens the plans on the website (PlanPage.cs). Names come from the public list of the website (Locked.cs).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

// A card of a TweakGrid.
interface IGridCard { int Needs(int width); void Lay(); }

// The button of a plan: a cut gem and its name. Plus is blue, Premium is mint.
class PlanBtn : AButton {
    readonly Color tint; bool over;
    public PlanBtn(int tier) { Text = tier >= 2 ? "Premium" : "Plus"; tint = tier >= 2 ? Theme.Accent : Theme.Ice; Font = Theme.Bold; Cursor = Cursors.Hand; Size = new Size(Math.Max(104, TextRenderer.MeasureText(Text, Font).Width + 46), 32); }
    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; Color bg = Theme.Bg; for (Control p = Parent; p != null; p = p.Parent) if (p.BackColor.A == 255) { bg = p.BackColor; break; }
        g.Clear(bg); Pill(g, new Rectangle(0, 0, Width - 1, Height - 1), Text, tint, bg, Font, over);
        if (Focused && ShowFocusCues) Keyb.Ring(g, new Rectangle(2, 2, Width - 5, Height - 5), 7);
    }
    public static void Pill(Graphics g, Rectangle r, string text, Color tint, Color bg, Font f, bool over) {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (GraphicsPath gp = G.RR(r, 9)) { using (SolidBrush b = new SolidBrush(Anim.Mix(bg, tint, over ? 0.24f : 0.13f))) g.FillPath(b, gp); using (Pen p = new Pen(Anim.Mix(bg, tint, 0.55f))) g.DrawPath(p, gp); }
        int tw = TextRenderer.MeasureText(g, text, f, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width, x = r.X + (r.Width - tw - 22) / 2; GraphicsState st = g.Save();
        using (Pen p = new Pen(tint, 2.2f)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; g.TranslateTransform(x, r.Y + (r.Height - 15) / 2f); g.ScaleTransform(15 / 24f, 15 / 24f); Icons.Draw(g, p, "pro"); }
        g.Restore(st); TextRenderer.DrawText(g, text, f, new Rectangle(x + 22, r.Y, tw + 4, r.Height), Anim.Mix(tint, Theme.Text, 0.75f), TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

class LockCard : RoundPanel, IGridCard {
    public static bool MineOnly;  // "Only my plan"
    const int Pad = 24; readonly string icon, name; readonly PlanBtn go; readonly List<CardChip> chips = new List<CardChip>(); int sepY; readonly Action open;
    public LockCard(string icon, string name, int tier, string[] tags, Action open) {
        this.icon = icon; this.name = name; this.open = open; Glow = true; Cursor = Cursors.Hand;
        string plan = Locked.Plan(tier); AccessibleName = name + ", in " + plan;
        if (tags != null) foreach (string t in tags) { CardChip c = new CardChip(t); c.Cursor = Cursors.Hand; c.Click += delegate { open(); }; Controls.Add(c); chips.Add(c); TweakCard.Tips.SetToolTip(c, c.Tip); }
        go = new PlanBtn(tier); go.AccessibleName = name + ": see " + plan; go.Click += delegate { open(); }; Controls.Add(go); TweakCard.Tips.SetToolTip(this, name);
    }
    public int Needs(int w) { return TweakCard.High; }
    public void Lay() {
        sepY = TweakCard.High - 63; int x = Pad; foreach (CardChip c in chips) { c.Location = new Point(x, sepY + 15); x = c.Right + 17; }
        go.Location = new Point(Width - Pad - go.Width, sepY + 15); Invalidate();
    }
    protected override void OnClick(EventArgs e) { base.OnClick(e); open(); }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e); if (sepY <= 0) return; Graphics g = e.Graphics; GraphicsState st = g.Save(); g.SmoothingMode = SmoothingMode.AntiAlias;
        using (Pen p = new Pen(Anim.Mix(Theme.Dim, Theme.Ice, 0.4f), 1.8f)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; g.TranslateTransform(Pad, 18); Icons.Draw(g, p, icon); }
        g.Restore(st);
        TextRenderer.DrawText(g, name, TweakCard.NameFont(name, Width - 2 * Pad - 24), new Rectangle(Pad + 36, 21, Width - 2 * Pad - 24, 24), Anim.Mix(Theme.Dim, Theme.Text, 0.72f), TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        g.DrawImageUnscaled(Blurred(Width - 2 * Pad + 2 * Rim, BackColor), Pad - Rim, TweakCard.TextTop - Rim);
        g.SmoothingMode = SmoothingMode.None; using (Pen p = new Pen(Anim.Mix(Theme.Border, Theme.Text, 0.05f))) { p.DashPattern = new[] { 10f, 5f }; g.DrawLine(p, Pad, sepY, Width - Pad, sepY); }
        for (int i = 1; i < chips.Count; i++) using (SolidBrush b = new SolidBrush(Theme.Border)) g.FillRectangle(b, chips[i - 1].Right + 8, sepY + 23, 1, 13);
    }

    // The stand-in: drawn small and blown up again. One picture for each width.
    const int Rim = 5;  // room around the words, so the soft edge is not cut off
    static readonly Dictionary<string, Bitmap> blurs = new Dictionary<string, Bitmap>();
    static Bitmap Blurred(int w, Color bg) {
        w = Math.Max(40, w); string key = w + " " + bg.ToArgb(); Bitmap r; if (blurs.TryGetValue(key, out r)) return r;
        if (blurs.Count > 12) { foreach (Bitmap old in blurs.Values) old.Dispose(); blurs.Clear(); }
        int h = TweakCard.Two + 2 * Rim; const int small = 5; r = new Bitmap(w, h);
        using (Bitmap a = new Bitmap(w, h)) using (Bitmap b = new Bitmap(Math.Max(1, w / small), Math.Max(1, h / small))) {
            using (Graphics g = Graphics.FromImage(a)) { g.Clear(bg); TextRenderer.DrawText(g, "This text can be read after the upgrade, not before it. It says what the setting does.", Theme.Body, new Rectangle(Rim, Rim, w - 2 * Rim, h - Rim), Anim.Mix(Theme.Dim, Theme.Text, 0.12f), bg, TextFormatFlags.WordBreak); }
            using (Graphics g = Graphics.FromImage(b)) { g.Clear(bg); g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(a, new Rectangle(0, 0, b.Width, b.Height)); }
            using (Graphics g = Graphics.FromImage(r)) { g.Clear(bg); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(b, new Rectangle(0, 0, w, h)); }
        }
        return blurs[key] = r;
    }
}

partial class MainForm {
    LockCard MakeLock(LockedItem i) {
        List<string> tags = new List<string>();  // the same squares as on the card itself, from the public list
        tags.Add(i.Big ? "EFFECT3" : i.Cat.Length == 0 || Array.IndexOf(MoreEffect, i.Cat) >= 0 ? "EFFECT2" : "EFFECT1"); tags.Add(i.Note == "risky" ? "RISKY" : i.Warn ? "EXPERIMENTAL" : i.Note.Length > 0 ? "LOWERS PROTECTION" : "SAFE"); if (i.Reboot) tags.Add("RESTART"); LockedCat c = Locked.Cat(i.Cat); CatDef d = Catalog.Cat(i.Cat);
        return new LockCard(CatIcon(i.Title, i.Cat.Length == 0 ? "system" : d != null ? d.Icon : c != null ? c.Icon : "library"), i.Title, i.Tier, tags.ToArray(), delegate { OpenPlans(i.Title, i.Tier); });
    }

    // "Only my plan" beside the name of the page: hides what another plan has. The same on every page of Tweaks.
    readonly List<CheckBox> mineBoxes = new List<CheckBox>(); bool mineBusy;
    void AddMineBox(Banner b) {
        int w = TextRenderer.MeasureText("Only my plan", Theme.Body).Width + 40; b.Room(w + 20); CheckBox c = Chk(b, "Only my plan", 742 - w, 14, w); Fluid.Set(c, "R");
        c.Checked = LockCard.MineOnly = Settings.Get("only_mine", "0") == "1"; mineBoxes.Add(c);
        c.CheckedChanged += delegate {
            if (mineBusy) return; mineBusy = true; LockCard.MineOnly = c.Checked; Settings.Set("only_mine", c.Checked ? "1" : "0"); foreach (CheckBox o in mineBoxes) o.Checked = c.Checked; mineBusy = false;
            foreach (Panel pg in pages) if (pg.Controls.OfType<TweakGrid>().Any()) { PageView v = (PageView)pg; if (v.Visible) { v.Pos = 0; Reflow(v); } else v.Dirty = true; }
        };
    }
    void ShowMine() { foreach (CheckBox c in mineBoxes) c.Visible = !TopPlan; }
}
