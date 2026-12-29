// Search over the whole app in the top bar (Ctrl+K): pages, tools and every tweak. Arrow keys and Enter work; a tweak opens its details
// with its own switch, a page or a tool opens at the right place.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

// The field: a magnifier on the left, the keys on the right while it is empty.
class SearchField : Field {
    public string Keys = "Ctrl K";
    public SearchField() { LeftPad = 22; RightPad = 50; Box.LostFocus += delegate { Invalidate(); }; Box.GotFocus += delegate { Invalidate(); }; Box.TextChanged += delegate { Invalidate(); }; }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e); Graphics g = e.Graphics;
        using (Pen p = new Pen(Anim.Mix(Theme.Dim, Theme.Text, foc), 1.6f)) {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; float cy = Height / 2f - 1;
            g.DrawEllipse(p, 12f, cy - 5f, 10f, 10f); g.DrawLine(p, 20.8f, cy + 3.8f, 24f, cy + 7f);
        }
        if (Box.Text.Length > 0 || Box.Focused || Keys.Length == 0) return;
        int w = TextRenderer.MeasureText(Keys, Theme.Caps).Width + 8; Rectangle r = new Rectangle(Width - w - 9, (Height - 18) / 2, w, 18);
        using (GraphicsPath gp = G.RR(r, 5)) using (Pen p = new Pen(Anim.Mix(Theme.Border, Theme.Dim, 0.35f))) g.DrawPath(p, gp);
        TextRenderer.DrawText(g, Keys, Theme.Caps, r, Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

class SearchHit { public string Title, Where, Icon, State = "", Words = ""; public Color Tint; public Tweak T; public Action Go; }

// The list under the field.
class SearchList : Control {
    public const int RowH = 46; public List<SearchHit> Items = new List<SearchHit>(); public int Sel; public event Action<SearchHit> Pick;
    public SearchList() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); Visible = false; }
    public void Set(List<SearchHit> items) { Items = items; Sel = 0; Height = Math.Max(1, items.Count) * RowH + 14; Invalidate(); }
    int At(int y) { int i = (y - 7) / RowH; return y >= 7 && i < Items.Count ? i : -1; }
    protected override void OnMouseMove(MouseEventArgs e) { int i = At(e.Y); Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; if (i >= 0 && i != Sel) { Sel = i; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseDown(MouseEventArgs e) { int i = At(e.Y); if (i >= 0 && Pick != null) Pick(Items[i]); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Theme.Bg);
        using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), 12)) {
            using (SolidBrush b = new SolidBrush(Anim.Mix(Theme.Card, Theme.CardHi, 0.55f))) g.FillPath(b, gp);
            using (Pen p = new Pen(Anim.Mix(Theme.Border, Theme.Text, 0.14f))) g.DrawPath(p, gp);
        }
        if (Items.Count == 0) { TextRenderer.DrawText(g, "Nothing found", Theme.Body, new Rectangle(18, 0, Width - 36, Height), Theme.Dim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left); return; }
        for (int i = 0; i < Items.Count; i++) {
            SearchHit h = Items[i]; Rectangle r = new Rectangle(7, 7 + i * RowH, Width - 15, RowH - 2);
            if (i == Sel) using (GraphicsPath gp = G.RR(r, 8)) using (SolidBrush b = new SolidBrush(Anim.Mix(Theme.Sel, Theme.Text, 0.06f))) g.FillPath(b, gp);
            Color tint = h.Tint.IsEmpty ? Theme.Accent2 : h.Tint;
            using (GraphicsPath gp = G.RR(new Rectangle(r.X + 8, r.Y + 7, 30, 30), 8)) using (SolidBrush b = new SolidBrush(Color.FromArgb(30, tint))) g.FillPath(b, gp);
            using (Pen p = new Pen(tint, 1.9f)) {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; GraphicsState st = g.Save(); float s = 16f / 24f;
                g.TranslateTransform(r.X + 15, r.Y + 14); g.ScaleTransform(s, s); Icons.Draw(g, p, h.Icon); g.Restore(st);
            }
            int sw = h.State.Length > 0 ? 44 : 0;
            TextRenderer.DrawText(g, h.Title, Theme.Bold, new Rectangle(r.X + 48, r.Y + 4, r.Width - 60 - sw, 20), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, h.Where, Theme.Small, new Rectangle(r.X + 48, r.Y + 22, r.Width - 60 - sw, 18), Theme.Dim, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (sw > 0) TextRenderer.DrawText(g, h.State, Theme.Small, new Rectangle(r.Right - 54, r.Y, 44, r.Height), h.State == "On" ? Theme.Good : Theme.Dim, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }
    }
}

partial class MainForm {
    SearchField topSearch; SearchList topHits; ClickAway topAway; const int SearchW = 330;

    void BuildSearch() {
        topSearch = new SearchField(); topSearch.SetBounds(40, 12, SearchW, 32); topPanel.Controls.Add(topSearch);
        topSearch.HandleCreated += delegate { try { CueSend(topSearch.Box.Handle, 0x1501, (IntPtr)1, "Search tweaks and tools"); } catch { } };
        topHits = new SearchList(); topHits.Width = 430; Controls.Add(topHits); topHits.Pick += SearchGo;
        topSearch.TextChanged += delegate { SearchShow(); };
        topSearch.KeyDown += delegate(object s, KeyEventArgs e) {
            if (!topHits.Visible) return;
            if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up) { int n = topHits.Items.Count; if (n > 0) { topHits.Sel = (topHits.Sel + (e.KeyCode == Keys.Down ? 1 : n - 1)) % n; topHits.Invalidate(); } e.Handled = e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; if (topHits.Items.Count > 0) SearchGo(topHits.Items[topHits.Sel]); }
        };
        topAway = new ClickAway(delegate(Point p) { if (!topHits.RectangleToScreen(topHits.ClientRectangle).Contains(p) && !topSearch.RectangleToScreen(topSearch.ClientRectangle).Contains(p)) { topHits.Visible = false; Application.RemoveMessageFilter(topAway); } });
    }
    // Sees every click in the app while the list is open, so a click anywhere else closes it.
    class ClickAway : IMessageFilter {
        readonly Action<Point> hit; public ClickAway(Action<Point> hit) { this.hit = hit; }
        public bool PreFilterMessage(ref Message m) { if (m.Msg == 0x201 || m.Msg == 0x204 || m.Msg == 0xA1) hit(Cursor.Position); return false; }
    }

    void LaySearch() { if (topSearch == null) return; topSearch.Left = ContentX; topHits.Location = new Point(SideW + ContentX, TopH - 8); }
    void SearchFocus() { topSearch.Focus(); topSearch.SelectAll(); if (topSearch.Text.Length > 0) SearchShow(); }
    bool SearchClose() {
        if (topSearch == null || (!topHits.Visible && !topSearch.ContainsFocus)) return false;
        topSearch.Text = ""; SearchHide(); ActiveControl = null; return true;
    }
    void SearchHide() { topHits.Visible = false; Application.RemoveMessageFilter(topAway); }

    void SearchShow() {
        string q = topSearch.Text.Trim(); if (q.Length < 2) { SearchHide(); return; }
        topHits.Set(SearchFind(q, 8));
        if (!topHits.Visible) { topHits.Visible = true; Application.RemoveMessageFilter(topAway); Application.AddMessageFilter(topAway); }
        topHits.BringToFront();
    }

    internal List<SearchHit> SearchFind(string q, int max) {
        string[] words = q.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        List<KeyValuePair<int, SearchHit>> found = new List<KeyValuePair<int, SearchHit>>();
        foreach (SearchHit h in SearchPool()) {
            string t = h.Title.ToLowerInvariant(), all = t + " " + h.Where.ToLowerInvariant() + " " + h.Words.ToLowerInvariant();
            if (!words.All(w => all.Contains(w))) continue;
            int score = t.StartsWith(words[0]) ? 0 : words.All(w => t.Contains(w)) ? 1 : 2;
            found.Add(new KeyValuePair<int, SearchHit>(score * 2 + (h.T == null ? 0 : 1), h));
        }
        List<SearchHit> r = found.OrderBy(k => k.Key).Select(k => k.Value).Take(max).ToList();
        int tweaks = found.Count(k => k.Value.T != null);
        if (tweaks > 1) {  // all of them as cards on the page Tweaks
            string all = q.Trim(); if (r.Count == max) r.RemoveAt(max - 1);
            r.Add(new SearchHit { Title = "All tweaks with \u201C" + all + "\u201D", Where = "Tweaks", Icon = "library", Go = delegate { GoTo(Array.IndexOf(navKeys, "library")); libSearch.Text = all; } });
        }
        foreach (SearchHit h in r) if (h.T != null) h.State = h.T.IsOn() ? "On" : "Off";
        return r;
    }

    List<SearchHit> searchPool; bool searchLib;
    List<SearchHit> SearchPool() {
        if (searchPool != null && searchLib == libScanned) return searchPool;
        List<SearchHit> r = new List<SearchHit>(); searchLib = libScanned;
        for (int i = 0; i < navKeys.Length; i++) { int ix = i; r.Add(new SearchHit { Title = navNames[i], Where = "Page", Icon = navKeys[i], Words = navKeys[i], Go = delegate { GoTo(ix); } }); }
        if (!TopPlan) r.Add(new SearchHit { Title = "Upgrade", Where = "Website", Icon = "pro", Words = "plus premium plans price buy", Go = delegate { OpenPlans(null, 0); } });
        foreach (SearchHit t in ToolHits()) r.Add(t);
        foreach (SearchHit t in ResHits()) r.Add(t);
        foreach (Tweak t in Tweaks.Everything) {
            if (t.Hidden || t.Id.StartsWith("irq_") || t.Id == "dnspick") continue;  // they belong to the interrupt map and the page DNS
            if (t.Cat != null && libScanned && !libAvail.Contains(t.Id)) continue;  // cannot change on this PC
            string where = t.Cat != null ? "Tweaks, " + Catalog.Cat(t.Cat).Title : TweakPage(t.Id);
            r.Add(new SearchHit { Title = t.Title, Where = where, Words = t.Desc ?? "", Icon = TweakIcon(t), Tint = TweakTint(t), T = t });
        }
        return searchPool = r;
    }
    string TweakPage(string id) {
        foreach (TabDef d in TabDefs) if (Array.IndexOf(d.Ids, id) >= 0) return d.Title;
        return "Tweaks";
    }

    // Tools that live on a page: the page opens with the tool in view.
    SearchHit ToolHit(string title, string key, string icon, string words, Func<Control> card) {
        return new SearchHit { Title = title, Where = "Tool, " + navNames[Array.IndexOf(navKeys, key)], Icon = icon, Words = words, Go = delegate { GoTo(Array.IndexOf(navKeys, key)); Control c = card(); if (c != null) ScrollTo(c); } };
    }
    IEnumerable<SearchHit> ToolHits() {
        List<SearchHit> r = new List<SearchHit>();
        r.Add(new SearchHit { Title = "Optimize now", Where = "Action", Icon = "boost", Words = "one click apply recommended profile", Go = delegate { GoTo(0); OptimizeNow(); } });
        r.Add(new SearchHit { Title = "Revert everything", Where = "Action", Icon = "backups", Words = "undo reset restore all changes", Go = delegate { RevertAll(); } });
        foreach (FixItem x in fixes) { FixItem f = x; r.Add(new SearchHit { Title = f.Title, Where = "Fix", Icon = f.Icon, Words = f.Sub + " repair broken", Go = delegate { GoTo(Array.IndexOf(navKeys, "fixes")); ScrollTo(fixCard); } }); }
        r.Add(ToolHit("Leftovers of other tweak tools", "fixes", "check", "bcdedit hpet useplatformclock testsigning page file disabled services optimizer", delegate { return loCard; }));
        r.Add(ToolHit("Fastest DNS server", "dns", "dns", "cloudflare google quad9 1.1.1.1 8.8.8.8 resolver name lookup internet", delegate { return null; }));
        r.Add(ToolHit("Start with Windows", "settings", "settings", "autostart tray minimize sign in close", delegate { return null; }));
        return r;
    }

    void SearchGo(SearchHit h) {
        topSearch.Text = ""; SearchHide(); ActiveControl = null;
        if (h.T == null) { h.Go(); return; }
        Toggle tg = pairs.Where(k => k.Key == h.T).Select(k => k.Value).FirstOrDefault();
        if (tg == null) { tg = new Toggle(); tg.On = h.T.IsOn(); }
        ShowTweakInfo(h.T, tg);
    }

    // Scrolls the page so that the card is near the top.
    void ScrollTo(Control c) {
        Control at = c; while (at != null && !(at.Parent is PageView)) at = at.Parent;
        if (at == null) return; PageView p = (PageView)at.Parent; p.Pos = at.Top + p.Pos - 16;
    }
}
