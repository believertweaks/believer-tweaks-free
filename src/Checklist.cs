// Home checklist "Your road to max FPS": the steps that make the biggest difference, ticked off from the real state of
// the PC and of the app (PC Check result, benchmark history, which recommended tweaks are on, measured mouse rate,
// region test). Each row opens the page that does it. Nothing here changes the system.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class MainForm {
    // Home shows only the next open step; "All steps" opens the full list.
    // 3.3.3: the step is a coach: the icon of its page, why it matters, a button that opens the page and a dot per step (StepDots).
    // "Hide steps" makes it the slim row of before (kept in the settings); it is slim by itself once every step is done.
    Label nextCap, nextTitle, nextWhy; LinkText nextAll, nextHide; Button nextGo; StepDots nextBar; RoundPanel coach; IconBox nextIcon;
    string nextKey; List<ChecklistView.Item> checkItems; bool listBusy, listAgain, coachFull, coachHidden;
    const int CoachH = 132, CoachSlimH = 76, CoachX = 70, CoachGoW = 176;

    // Adds the card at y and returns the y below it.
    int AddChecklist(Panel p, int y) {
        coachHidden = Settings.Get("coach_small", "0") == "1";
        RoundPanel c = coach = Card(24, y, 742, CoachSlimH); p.Controls.Add(c);
        c.Tint = Theme.Ice;
        nextIcon = new IconBox("check"); nextIcon.BackColor = Color.Transparent; nextIcon.Location = new Point(20, 20); c.Controls.Add(nextIcon);
        nextCap = Lbl(c, "NEXT STEP", Theme.Caps, Theme.Accent2, CoachX, 16, 420, 16);
        nextTitle = Lbl(c, "Loading...", Theme.Head, Theme.Text, CoachX - 1, 34, 440, 26); nextTitle.AutoEllipsis = true;
        nextWhy = Lbl(c, "", Theme.Small, Theme.Dim, CoachX, 62, 430, 34);
        nextGo = Btn(c, "Go", false, 742 - 20 - 110, 19, 110, delegate { int ix = Array.IndexOf(navKeys, nextKey ?? "home"); if (ix >= 0) GoTo(ix); });
        nextAll = CoachLink(c, "All steps", delegate { if (coachHidden && checkItems != null && checkItems.Any(i => !i.Done)) CoachHide(false); else ShowAllSteps(); });
        nextHide = CoachLink(c, "Hide steps", delegate { CoachHide(true); });
        nextBar = new StepDots(); c.Controls.Add(nextBar);
        foreach (Label l in new Label[] { nextCap, nextTitle, nextWhy, nextAll, nextHide }) l.BackColor = Color.Transparent;  // the card is a banner when full
        coachFull = coachHidden; CoachLay(!coachHidden);  // the opposite first, so the layout runs
        Shown += delegate { RefreshChecklist(); };
        return y + c.Height;
    }
    // 3.3.3: the coach's links are small chips, right-aligned under (or next to) the main button
    Chip CoachLink(Control c, string text, Action click) {
        Chip l = new Chip(text, Theme.Ice, false); l.KeepRight = true; c.Controls.Add(l); l.BringToFront();  // over the title's box, which grows with the card
        l.Click += delegate { click(); };
        return l;
    }
    internal void CoachHide(bool hide) {
        coachHidden = hide; Settings.Set("coach_small", hide ? "1" : "0");
        ChecklistView.Item next = checkItems == null ? null : checkItems.FirstOrDefault(i => !i.Done);
        CoachShow(next, checkItems == null ? 0 : checkItems.Count(i => i.Done));
    }
    // Full or slim, in the coordinates Home was drawn in (Fluid.cs); the last results below move with it.
    void CoachPlace(bool full) { if (full == coachFull) return; if (homeP == null) { CoachLay(full); return; } Design(homeP, delegate { CoachLay(full); }); }
    void CoachLay(bool full) {
        if (full == coachFull) return;
        coachFull = full; RoundPanel c = coach;
        c.Height = full ? CoachH : CoachSlimH; c.Hero = full;
        nextWhy.Visible = full; nextHide.Visible = full; nextBar.Visible = full;
        int gx = 742 - 20 - CoachGoW;
        if (full) {
            nextCap.Top = 18; nextTitle.SetBounds(CoachX - 1, 36, 440, 26);
            nextGo.SetBounds(gx, 22, CoachGoW, 38);
            nextHide.Location = new Point(742 - 20 - nextHide.Width, 72);
            nextAll.Location = new Point(nextHide.Left - 6 - nextAll.Width, 72);
            nextBar.SetBounds(CoachX, 104, nextBar.Width, 14);
        } else {
            nextCap.Top = 16; nextTitle.SetBounds(CoachX - 1, 34, 440, 26);
            nextGo.SetBounds(742 - 20 - 110, 19, 110, 38);
            nextAll.Location = new Point(742 - 20 - 110 - 12 - nextAll.Width, 26);
        }
        Fluid.Set(nextGo, "R"); Fluid.Set(nextAll, "R"); Fluid.Set(nextHide, "R"); Fluid.Set(nextBar, "L");
        c.Invalidate(true);
        if (homeResCap != null) {  // Home.cs
            int b = c.Top + c.Height; homeResCap.Top = b + 18; homeResB.Top = b + 42; homeResL.Top = b + 42;
            homeP.AutoScrollMinSize = new Size(0, b + 42 + 152 + 14);
        }
    }
    // Fills the card with the next open step (null: all done).
    void CoachShow(ChecklistView.Item next, int done) {
        if (nextTitle == null || checkItems == null) return;
        if (next == null) {
            nextCap.Text = "ALL " + checkItems.Count + " STEPS DONE"; nextCap.ForeColor = Theme.Good;
            nextTitle.Text = "You're set. Benchmark again after every change."; nextKey = "bench"; nextGo.Text = "Benchmark";
            nextIcon.Key = "bench"; nextIcon.Tint = Theme.Good;
            nextAll.Text = "All steps"; CoachPlace(false);
            return;
        }
        nextCap.Text = "Next step, " + done + " of " + checkItems.Count + " done"; nextCap.ForeColor = Theme.Accent2;
        nextTitle.Text = next.Title; nextKey = next.Key; nextWhy.Text = next.Why ?? "";
        nextIcon.Key = next.Key; nextIcon.Tint = Theme.Ice;
        int ix = Array.IndexOf(navKeys, next.Key);
        nextGo.Text = coachHidden ? "Go" : "Open " + (ix >= 0 ? navNames[ix] : "page");
        nextAll.Text = coachHidden ? "Show steps" : "All steps";
        nextBar.Set(checkItems);
        CoachPlace(!coachHidden);
    }

    // Why each step matters, in one or two short sentences. Keys: the page, or "compare" for the second Benchmark step.
    internal static string CoachText(string key) {
        switch (key) {
            case "check": return "It finds setup mistakes that cost FPS, like memory without XMP or an old graphics driver. It only reads.";
            case "bench": return "Play the same replay or Creative island three times. Then you can see what each change really does on this PC.";
            case "fps": case "tweaks": return "Switch on the ones picked for this PC. Each one keeps your old value, so you can undo it any time.";
            case "backups": return "Windows, driver and Fortnite updates can quietly reset settings. Settings Guard puts your tweaks back and tells you.";
            case "net": return "It pings every Fortnite region, so you can pick the one with the lowest ping.";
            case "input": return "Move the mouse for 2 seconds. Below 1000 Hz, each move reaches the game a little later.";
            case "clean": return "Clears temporary files that Windows and apps leave behind and frees disk space.";
            case "compare": return "Record 3 runs after your changes. The app tells you if the difference is bigger than the normal spread between runs.";
        }
        return null;
    }
    internal static readonly string[] CoachKeys = { "check", "bench", "fps", "tweaks", "backups", "net", "input", "clean", "compare" };

    // Builds the steps. Blocker checks of the recommended tweaks can take a moment (WMI, driver calls), so this runs in the background.
    void RefreshChecklist() {
        if (nextTitle == null || !IsHandleCreated) return;  // the first refresh comes from Shown
        if (listBusy) { listAgain = true; return; }
        listBusy = true;
        int problems = pcProblems; bool checkedPc = checkLast != null;
        List<ChecklistView.Item> items = null;
        Bg(delegate { items = ChecklistItems(problems, checkedPc); return null; }, delegate(string ignored) {
            listBusy = false;
            if (items != null) {
                checkItems = items;
                CoachShow(items.FirstOrDefault(i => !i.Done), items.Count(i => i.Done));
            }
            if (listAgain) { listAgain = false; RefreshChecklist(); }
        });
    }

    void ShowAllSteps() {
        if (checkItems == null) return;
        Form f = new Form(); f.FormBorderStyle = FormBorderStyle.None; f.StartPosition = FormStartPosition.Manual; f.ShowInTaskbar = false; f.BackColor = Theme.Border;
        int h = 56 + checkItems.Count * ChecklistView.RowH + 14;
        f.Size = new Size(560, h); Point at = nextAll.PointToScreen(new Point(nextAll.Width, 0)), card = coach.PointToScreen(Point.Empty);
        int fx = coachFull ? card.X + 14 : at.X - 560 + 120, fy = at.Y - h - 14;
        if (fy < Screen.FromControl(this).WorkingArea.Top) fy = at.Y + nextAll.Height + 10;  // no room above: below the link
        f.Location = new Point(fx, fy);
        Panel inner = new Panel(); inner.SetBounds(1, 1, 558, h - 2); inner.BackColor = Theme.Card; f.Controls.Add(inner);
        Lbl(inner, "Your road to max FPS", Theme.Head, Theme.Text, 18, 14, 400, 24);
        Label x = Lbl(inner, "\u2715", Theme.Body, Theme.Dim, 558 - 40, 12, 28, 26); x.TextAlign = ContentAlignment.MiddleCenter; x.Cursor = Cursors.Hand; x.Click += delegate { f.Close(); };
        ChecklistView v = new ChecklistView(); v.SetBounds(8, 52, 542, checkItems.Count * ChecklistView.RowH); v.Set(checkItems); inner.Controls.Add(v);
        v.Open += delegate(string key) { f.Close(); int ix = Array.IndexOf(navKeys, key); if (ix >= 0) GoTo(ix); };
        f.Deactivate += delegate { f.Close(); };
        f.KeyPreview = true; f.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) f.Close(); };
        f.FormClosed += delegate { f.Dispose(); };
        f.Show(this);
    }
    List<ChecklistView.Item> ChecklistItems(int problems, bool checkedPc) {
        List<ChecklistView.Item> l = new List<ChecklistView.Item>();
        List<BenchRun> runs = Comparable(BenchLoad());
        l.Add(Item("check", "Run PC Check and fix what it finds", checkedPc && problems == 0,
            !checkedPc ? "not run yet" : problems > 0 ? problems + (problems == 1 ? " problem" : " problems") + " to fix" : "no problems"));
        l.Add(Item("bench", "Record a Benchmark before tweaking", runs.Count > 0,
            runs.Count > 0 ? Math.Round(runs[0].Fps) + " FPS baseline" : "your starting point"));
        HashSet<string> rec = new HashSet<string>((hw.Laptop ? Profiles.Balanced(hw) : Profiles.Performance(hw)).Ids);
        List<Tweak> want = Tweaks.Live.Where(t => rec.Contains(t.Id)).ToList();
        int on = 0, todo = 0;
        foreach (Tweak t in want) { if (t.IsOn()) on++; else { string why = null; try { why = t.WhyNot(); } catch { } if (why == null) todo++; } }
        l.Add(Item(Edition.IsFree ? "tweaks" : "fps", "Apply the recommended tweaks", todo == 0 && on > 0,
            todo == 0 ? (on > 0 ? on + " on" : "nothing needed") : on + " on, " + todo + " to go"));
        l.Add(Item("clean", "Clean temporary files", Settings.Get("clean_last", "").Length > 0, Settings.Get("clean_last", "").Length > 0 ? "done" : "frees disk space"));
        FpsVerdict comparison = CompareBenchRuns(runs);
        string progress = Math.Min(3, comparison.Before) + "/3 before, " + Math.Min(3, comparison.After) + "/3 after";
        l.Add(Item("bench", "Compare runs in Benchmark", comparison.Ready, comparison.Ready ? comparison.Title : progress, "compare"));
        return l;
    }

    static ChecklistView.Item Item(string key, string title, bool done, string note) { return Item(key, title, done, note, key); }
    static ChecklistView.Item Item(string key, string title, bool done, string note, string coachKey) {
        ChecklistView.Item i = new ChecklistView.Item(); i.Key = key; i.Title = title; i.Done = done; i.Note = note; i.Why = CoachText(coachKey); return i;
    }
}

// One dot per step under the coach: mint with a tick when done, a ring for the next one, dim for the rest; the line between them
// is mint as far as the steps are done. Pointing at a dot names its step.
class StepDots : Control {
    public const int Step = 22;
    List<ChecklistView.Item> items = new List<ChecklistView.Item>(); readonly ToolTip tip = new ToolTip(); int shown = -1;
    public StepDots() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        SetStyle(ControlStyles.Selectable, false); BackColor = Color.Transparent;  // sits on the banner's own surface
        Size = new Size(Step * 5, 14);
    }
    public void Set(List<ChecklistView.Item> l) {
        items = l ?? new List<ChecklistView.Item>(); Width = Math.Max(1, items.Count) * Step - 8;
        AccessibleName = items.Count(i => i.Done) + " of " + items.Count + " steps done"; Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        int k = e.X / Step; if (k >= items.Count) k = -1;
        if (k != shown) { shown = k; if (k < 0) tip.Hide(this); else tip.Show(items[k].Title + (items[k].Done ? " (done)" : ""), this, k * Step, Height + 6, 4000); }
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) { shown = -1; tip.Hide(this); base.OnMouseLeave(e); }
    protected override void Dispose(bool disposing) { if (disposing) tip.Dispose(); base.Dispose(disposing); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        int next = items.FindIndex(i => !i.Done), cy = Height / 2;
        for (int k = 0; k + 1 < items.Count; k++)
            using (Pen p = new Pen(items[k].Done ? Color.FromArgb(160, Theme.Good) : Anim.Mix(Theme.CardHi, Theme.Dim, 0.35f), 2f)) g.DrawLine(p, k * Step + 14, cy, (k + 1) * Step, cy);
        for (int k = 0; k < items.Count; k++) {
            RectangleF d = new RectangleF(k * Step + 1, cy - 6, 12, 12);
            if (items[k].Done) {
                using (SolidBrush b = new SolidBrush(Theme.Good)) g.FillEllipse(b, d);
                using (Pen ck = new Pen(Theme.Card, 1.8f)) { ck.StartCap = LineCap.Round; ck.EndCap = LineCap.Round; g.DrawLines(ck, new PointF[] { new PointF(d.X + 3.2f, d.Y + 6.2f), new PointF(d.X + 5.3f, d.Y + 8.3f), new PointF(d.X + 9f, d.Y + 4f) }); }
            } else if (k == next) {
                using (SolidBrush b = new SolidBrush(Anim.Mix(Theme.Card, Theme.Ice, 0.3f))) g.FillEllipse(b, d);
                using (Pen p = new Pen(Theme.Ice, 2f)) g.DrawEllipse(p, d.X + 1, d.Y + 1, d.Width - 2, d.Height - 2);
                using (SolidBrush c = new SolidBrush(Theme.Ice)) g.FillEllipse(c, d.X + 4, d.Y + 4, d.Width - 8, d.Height - 8);
            } else using (Pen p = new Pen(Anim.Mix(Theme.Card, Theme.Dim, 0.75f), 1.6f)) g.DrawEllipse(p, d.X + 1, d.Y + 1, d.Width - 2, d.Height - 2);
        }
    }
}

// Rows with a check circle, the step and a short note. The first open step is marked as next. Click opens its page.
class ChecklistView : Control {
    public class Item { public string Key, Title, Note, Why; public bool Done; }
    public event Action<string> Open;
    List<Item> items = new List<Item>(); int hover = -1; public const int RowH = 30;
    public ChecklistView() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); BackColor = Theme.Card; Cursor = Cursors.Hand; }
    public void Set(List<Item> l) { items = l ?? new List<Item>(); Invalidate(); }
    protected override void OnMouseMove(MouseEventArgs e) { int h = e.Y / RowH; if (h >= items.Count) h = -1; if (h != hover) { hover = h; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e) { int h = e.Y / RowH; if (h >= 0 && h < items.Count && Open != null) Open(items[h].Key); base.OnMouseClick(e); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(BackColor);
        int next = items.FindIndex(i => !i.Done);
        for (int k = 0; k < items.Count; k++) {
            Item it = items[k]; int y = k * RowH;
            if (k == hover) using (SolidBrush hb = new SolidBrush(Theme.CardHi)) using (GraphicsPath gp = G.RR(new Rectangle(0, y + 1, Width - 1, RowH - 2), 6)) g.FillPath(hb, gp);
            Rectangle cr = new Rectangle(10, y + 8, 14, 14);
            if (it.Done) {
                using (SolidBrush b = new SolidBrush(Theme.Good)) g.FillEllipse(b, cr);
                using (Pen ck = new Pen(Theme.Card, 2f)) g.DrawLines(ck, new PointF[] { new PointF(cr.X + 3.2f, cr.Y + 6.8f), new PointF(cr.X + 5.6f, cr.Y + 9.2f), new PointF(cr.X + 9.8f, cr.Y + 4.2f) });
            } else using (Pen rp = new Pen(k == next ? Theme.Accent2 : Theme.Dim, 1.6f)) g.DrawEllipse(rp, cr);
            Color tc = it.Done ? Theme.Dim : Theme.Text;
            TextRenderer.DrawText(g, it.Title, k == next ? Theme.Bold : Theme.Body, new Rectangle(36, y, Width - 36 - 220, RowH), tc, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            string note = (k == next ? "Next: " : "") + it.Note;
            TextRenderer.DrawText(g, note, Theme.Small, new Rectangle(Width - 220, y, 220 - 24, RowH), k == next ? Theme.Accent2 : Theme.Dim, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, "›", Theme.Body, new Rectangle(Width - 16, y, 14, RowH), Theme.Dim, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }
    }
}
