// Home: a greeting with the one-click button, three cards (Undo, PC Check, help), the live load of this PC with Game Mode next to it,
// a card with a switch for each tweak page, the "next step" coach and the last results (FPS and latency).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

partial class MainForm {
    class HomeTile { public RoundPanel Card; public IconBox Icon; public string Key; public Label Sub; public Toggle Sw; public Func<int[]> Count; }
    List<HomeTile> homeTiles = new List<HomeTile>(); Label lblHomeStatus; PcParts pcParts;
    const int HomeY = 88, QuickH = 116, MonY = HomeY + QuickH + 12, MonH = 272, TileW = 239, TileH = 72, HomeList = MonY + MonH + 44;  // the rows of the page
    Label[] hbVal = new Label[3], hlVal = new Label[3]; Label hbSub, hbNote, hlSub, hlNote;

    static Color HomeTint(string key) { return Tints.Page(key); }  // the colour of a section, Art.cs

    void BuildHome() {
        Panel p = NewPage("Welcome back", "");
        Banner b = p.Controls.OfType<Banner>().First(); b.Room(230); lblHomeTitle = b.Name1; lblHomeStatus = b.Sub1;
        firstVisit = Settings.Get("greeted", "0") != "1" && Settings.Get("nick", "").Length == 0 && Journal.All().Count == 0; if (firstVisit) lblHomeTitle.Text = "Welcome";
        Btn(b, "Optimize now", true, 742 - 200, 6, 200, delegate { OptimizeNow(); }).Height = 42;
        Label bn = Lbl(b, "You review every change first", Theme.Small, Theme.Dim, 742 - 230, 52, 233, 18); bn.TextAlign = ContentAlignment.MiddleRight;

        HomeQuick(p, 0, "backups", "Undo", Theme.Ice, "backups"); HomeQuick(p, 1, "check", "Open", Theme.Ice, "check");
        HomeQuick(p, 2, "help", "Open Discord", Theme.Accent, null); UpdateHelpCard();
        BuildHomeMonitor(p); BuildHomeGame(p);

        HomeCaption(p, "OPTIMIZATIONS", HomeList - 25, "library", "All tweaks");
        // Home is built before the tweak pages, so the tiles look their page up when they are used.
        int tx = 0;
        foreach (TabDef d in TabDefs) {
            string k = d.Key;
            List<Tweak> list = d.Ids.Select(id => Tweaks.Get(id)).Where(t => t != null && !t.Hidden && t.Risk == null).ToList();
            if (list.Count == 0) { HomeTileAdd(p, k, d.Icon, d.Title, tx++, null, null); continue; }  // nothing of it in the own plan: the tile opens the page
            HomeTileAdd(p, k, d.Icon, d.Title, tx++,
                delegate { TabState s = tabStates.FirstOrDefault(x => x.Def.Key == k); List<Tweak> l = s != null ? s.List : list; return new int[] { l.Count(t => t.IsOn()), l.Count }; },
                delegate(bool on) { TabState s = tabStates.FirstOrDefault(x => x.Def.Key == k); if (s == null) return; if (on) ApplyTab(s); else UndoTab(s); });
        }
        HomeLibTile(p, tx);

        int cb = AddChecklist(p, HomeList + 2 * TileH + 12 + 16);  // the next-step coach, Checklist.cs: full or slim, so what follows moves with it

        // Last results: FPS from the Benchmark, latency from the Latency Test.
        homeP = p; homeResCap = HomeCaption(p, "LAST RESULTS", cb + 18, null, null);
        string[] bc = { "AVERAGE FPS", "1% LOW", "STUTTERS" };
        string[] lc = { "SMOOTHNESS", "STALLS > 1 MS", "LONGEST STALL" };
        RoundPanel rb = homeResB = HomeResult(p, 24, cb + 42, "bench", "Your FPS", bc, hbVal, out hbSub, out hbNote);
        RoundPanel rl = homeResL = HomeResult(p, 24 + 365 + 12, cb + 42, "latency", "Your latency", lc, hlVal, out hlSub, out hlNote);
        HomeClick(rb, "bench");
        HomeClick(rl, "latency");
        AddAimCard(p, cb + 42 + 152 + 12);
        HomeTail(cb);
        RefreshHomeResults();
    }
    // What follows the coach moves with it (Checklist.cs): the last results and the Believer Aim card. b: the bottom of the coach.
    void HomeTail(int b) {
        homeResCap.Top = b + 18; homeResB.Top = b + 42; homeResL.Top = b + 42; homeAim.Top = b + 42 + 152 + 12;
        homeP.AutoScrollMinSize = new Size(0, b + 42 + 152 + 12 + 76 + 14);
    }
    Panel homeP; CapsLabel homeResCap; RoundPanel homeResB, homeResL;

    // ---- the three cards at the top: an icon and a quick action, then what it says
    Label[] hqVal = new Label[3], hqSub = new Label[3]; Chip[] hqGo = new Chip[3]; IconBox[] hqIcon = new IconBox[3];
    static int TileX(int col) { return 24 + col * (TileW + 12) + (col == 2 ? 1 : 0); }
    void HomeQuick(Panel p, int n, string icon, string go, Color tint, string key) {
        RoundPanel c = Card(TileX(n), HomeY, TileW, QuickH); p.Controls.Add(c);
        IconBox ib = hqIcon[n] = new IconBox(icon); ib.Tint = tint; ib.BackColor = Color.Transparent; ib.SetBounds(16, 13, 32, 32); c.Controls.Add(ib);
        Chip g = hqGo[n] = new Chip(go, tint, true); g.KeepRight = true; g.Location = new Point(TileW - 14 - g.Width, 16); c.Controls.Add(g); Fluid.Set(g, "R");
        hqVal[n] = Lbl(c, "\u2014", Theme.Big, Theme.Text, 14, 53, TileW - 28, 30); hqVal[n].AutoEllipsis = true; Fluid.Set(hqVal[n], "W");
        hqSub[n] = Lbl(c, "", Theme.Small, Theme.Dim, 15, 84, TileW - 29, 18); hqSub[n].AutoEllipsis = true; Fluid.Set(hqSub[n], "W");
        if (key != null) { HomeClick(c, key); return; }
        c.Cursor = Cursors.Hand; c.Click += delegate { HelpCardClick(); }; foreach (Control ch in c.Controls) { ch.Cursor = Cursors.Hand; ch.Click += delegate { HelpCardClick(); }; }
        reviewNo = (LinkText)LinkLike(c, "No thanks", TileW - 14 - 80, 81, 80, delegate { ReviewNever(); }); reviewNo.TextAlign = ContentAlignment.MiddleRight; reviewNo.BackColor = Color.Transparent; reviewNo.Visible = false; Fluid.Set(reviewNo, "R");
    }
    void UpdateHomeQuick() {
        if (hqVal[2] == null) return;
        int log = Journal.All().Count; Finding first = checkLast == null ? null : checkLast.Where(x => x.Level >= Finding.Warn).OrderByDescending(x => x.Level).FirstOrDefault();
        hqVal[0].Text = log == 0 ? "No changes yet" : log == 1 ? "1 change" : log.ToString(CultureInfo.InvariantCulture) + " changes";
        hqSub[0].Text = log == 0 ? "Each one can be put back" : log == 1 ? "You can put it back" : "You can put each one back";
        hqVal[1].Text = pcProblems < 0 ? "Checking..." : pcProblems == 0 ? "No problems" : pcProblems == 1 ? "1 problem" : pcProblems.ToString(CultureInfo.InvariantCulture) + " problems";
        hqSub[1].Text = pcProblems < 0 ? "PC Check is reading your PC" : pcProblems == 0 ? "PC Check found nothing" : first != null ? first.Title : "Open PC Check to fix them";
        Color c = pcProblems > 0 ? Theme.Warn : pcProblems == 0 ? Theme.Good : Theme.Ice; hqIcon[1].Tint = c; hqGo[1].Tint = c; hqGo[1].Text = pcProblems > 0 ? "Fix it" : "Open"; hqIcon[1].Invalidate(); hqGo[1].Invalidate();
        UpdateHelpCard(); UpdateAimCard();
    }

    // ---- live load: one part at a time, the last minute
    LoadChart hmChart; Label hmName, hmFact; SegBar hmSeg;
    void BuildHomeMonitor(Panel p) {
        RoundPanel c = Card(24, MonY, 2 * TileW + 12, MonH); p.Controls.Add(c); const int w = 2 * TileW + 12;
        hmName = Lbl(c, "Processor", Theme.Head, Theme.Text, 16, 15, 270, 22); hmName.AutoEllipsis = true; Fluid.Set(hmName, "W");
        hmFact = Lbl(c, "Reading...", Theme.Small, Theme.Dim, 17, 38, 270, 18); hmFact.AutoEllipsis = true; Fluid.Set(hmFact, "W");
        hmSeg = new SegBar("CPU", "GPU", "RAM"); hmSeg.AccessibleName = "Part of the PC"; hmSeg.SetBounds(w - 16 - 174, 16, 174, 34); c.Controls.Add(hmSeg); Fluid.Set(hmSeg, "R");
        hmChart = new LoadChart(); hmChart.SetBounds(16, 74, w - 32, MonH - 74 - 14); c.Controls.Add(hmChart); Fluid.Set(hmChart, "W");
        hmSeg.Picked += delegate(int i) { hmChart.Sel = i; hmChart.Invalidate(); HomeMonitorText(); };
    }
    void HomeMonitorText() {
        if (hmChart == null) return;
        int i = hmChart.Sel; string[] t = pcParts == null ? null : i == 0 ? pcParts.CpuText() : i == 1 ? pcParts.GpuText() : pcParts.RamText(); float v = hmChart.Last;
        string now = v < 0 ? "" : Math.Round(v).ToString(CultureInfo.InvariantCulture) + (i == 2 ? "% in use" : "% load"), fact = t == null ? pcParts == null ? "Reading..." : "" : t[1];
        hmName.Text = t == null ? i == 0 ? "Processor" : i == 1 ? "Graphics" : "Memory" : t[0]; hmFact.Text = now + (now.Length > 0 && fact.Length > 0 ? ", " : "") + fact;
    }
    void HomeLiveTick() {
        bool seen = Visible && WindowState != FormWindowState.Minimized && !OverlayUp, live = hmChart != null && pages[0].Visible && seen, gm = false;
        gm = gmPage != null && gmPage.Visible && seen;
        homeLive = live || gm; if (!homeLive) return;
        if (!liveStarted) { liveStarted = true; StartLiveThreads(); }
        if (gm) GmLive();
        if (!live) return;
        MEMSTAT m = new MEMSTAT(); m.dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(MEMSTAT));
        hmChart.Push(cpuVal, gpuVal, GlobalMemoryStatusEx(ref m) ? m.dwMemoryLoad : -1f); HomeMonitorText();
    }

    // ---- Game Mode: the game it sees, the mode, on and off.
    PillLabel hgState; Label hgGame, hgMode; Button hgSwitch;
    void BuildHomeGame(Panel p) {
        const int w = TileW + 1; RoundPanel c = Card(TileX(2), MonY, w, MonH); p.Controls.Add(c);
        IconBox ib = new IconBox("gamemode"); ib.Tint = Theme.Ice; ib.BackColor = Color.Transparent; ib.SetBounds(14, 13, 32, 32); c.Controls.Add(ib);
        Lbl(c, "Game Mode", Theme.Head, Theme.Text, 46, 18, 110, 22);
        hgState = new PillLabel(); hgState.Font = Theme.Caps; hgState.ForeColor = Theme.Dim; hgState.Text = "Off"; hgState.SetBounds(w - 14 - 62, 17, 62, 24); c.Controls.Add(hgState); Fluid.Set(hgState, "R");
        Panel line = new Panel(); line.BackColor = Theme.Border; line.SetBounds(14, 58, w - 28, 1); c.Controls.Add(line); Fluid.Set(line, "W");
        hgGame = HomeGameBox(c, 72, w, "Game"); hgMode = HomeGameBox(c, 138, w, "Mode");
        hgSwitch = Btn(c, "Turn on", true, 14, MonH - 14 - 40, 102, delegate { GmSwitch(!gmToggle.On); }); Fluid.Set(hgSwitch, "P");
        Button o = Btn(c, "Options", false, 124, MonH - 14 - 40, 102, delegate { GoTo(Array.IndexOf(navKeys, "gamemode")); }); Fluid.Set(o, "P"); o.Height = 40;
        hgSwitch.Height = 40;
    }
    Label HomeGameBox(Panel p, int y, int w, string cap) {
        RoundPanel b = new RoundPanel(); b.Radius = 8; b.BackColor = Anim.Mix(Theme.Card, Theme.CardHi, 0.35f); b.SetBounds(14, y, w - 28, 56); p.Controls.Add(b); Fluid.Set(b, "W");
        Fluid.Set(Lbl(b, cap, Theme.Small, Theme.Dim, 10, 8, w - 50, 18), "W"); Label v = Lbl(b, "", Theme.Bold, Theme.Text, 10, 27, w - 50, 20); v.AutoEllipsis = true; Fluid.Set(v, "W"); return v;
    }
    void UpdateHomeGame() {
        if (hgState == null || gmToggle == null) return;
        bool on = gmToggle.On; Color c = on ? Theme.Good : Theme.Dim; int i = Array.IndexOf(navKeys, "gamemode"); if (i < navs.Count) navs[i].Lit = on ? Theme.Good : Color.Empty;
        hgState.Text = !on ? "Off" : gmActive ? "Active" : "Ready"; hgState.ForeColor = c; hgState.Tint = on ? c : Color.Empty;
        hgGame.Text = gameWasRunning ? gmGameName : "No game is open"; hgMode.Text = GmModeName[GmMode];
        AButton b = (AButton)hgSwitch; b.Text = on ? "Turn off" : "Turn on"; b.SetBase(on ? Theme.CardHi : Theme.Accent, Theme.Hover(!on));
    }

    // The library has no single switch: its tile opens the page.
    void HomeLibTile(Panel p, int n) {
        RoundPanel c = HomeTileCard(p, n, "library", Tints.Page("library"), Edition.IsFree ? "More tweaks" : "All tweaks", Theme.Text);
        Lbl(c, Catalog.Items.Count() + " more settings", Theme.Small, Theme.Dim, 52, 38, TileW - 52 - 34, 18);
        Label ar = Lbl(c, "\u203A", Theme.Head, Theme.Dim, TileW - 34, (TileH - 24) / 2, 20, 24); ar.TextAlign = ContentAlignment.MiddleCenter; Fluid.Set(ar, "R");
        HomeClick(c, "library");
    }
    RoundPanel HomeTileCard(Panel p, int n, string icon, Color tint, string title, Color text) {
        RoundPanel c = Card(TileX(n % 3), HomeList + n / 3 * (TileH + 12), TileW, TileH); p.Controls.Add(c);
        IconBox ib = new IconBox(icon); ib.Tint = tint; ib.BackColor = Color.Transparent; ib.SetBounds(14, 19, 36, 36); c.Controls.Add(ib);
        Fluid.Set(Lbl(c, title, Theme.Bold, text, 51, 17, TileW - 52 - 64, 20), "W"); return c;
    }

    CapsLabel HomeCaption(Panel p, string text, int y, string key, string link) {
        CapsLabel cl = new CapsLabel(text); cl.SetBounds(26, y, CapsLabel.TextWidth(text, Theme.Caps) + 2, 16); p.Controls.Add(cl);
        if (key == null) return cl;
        Chip l = new Chip(link, Theme.Ice, true); l.Location = new Point(24 + 742 - l.Width, y - 5); p.Controls.Add(l); Fluid.Set(l, "R");  // 3.3.3
        l.Click += delegate { int ix = Array.IndexOf(navKeys, key); if (ix >= 0) GoTo(ix); };
        return cl;
    }

    // Clicking a card or anything on it (except buttons and switches) opens the page.
    void HomeClick(Control c, string key) {
        c.Cursor = Cursors.Hand;
        c.Click += delegate { int ix = Array.IndexOf(navKeys, key); if (ix >= 0) GoTo(ix); };
        foreach (Control ch in c.Controls) if (!(ch is Toggle) && !(ch is Button)) HomeClick(ch, key);
    }

    void HomeTileAdd(Panel p, string key, string icon, string title, int n, Func<int[]> count, Action<bool> sw) {
        bool locked = count == null && sw == null; HomeTile t = new HomeTile(); t.Key = key; t.Count = count;
        RoundPanel c = t.Card = HomeTileCard(p, n, icon, locked ? Theme.Dim : HomeTint(key), title, locked ? Theme.Dim : Theme.Text); t.Icon = c.Controls.OfType<IconBox>().First();
        t.Sub = Lbl(c, locked ? "In Plus" : "", Theme.Small, Theme.Dim, 52, 38, TileW - 52 - 64, 18); Fluid.Set(t.Sub, "W");
        if (locked) {
            HomeClick(c, key);
        } else {
            t.Sw = new Toggle(); t.Sw.AccessibleName = title; t.Sw.Location = new Point(TileW - 14 - 46, (TileH - 24) / 2); c.Controls.Add(t.Sw);
            Toggle tg = t.Sw;
            tg.Toggled += delegate { sw(tg.On); UpdateHomeTiles(); };
            HomeClick(c, key);
        }
        homeTiles.Add(t);
    }

    void UpdateHomeTiles() {
        foreach (HomeTile t in homeTiles) {
            if (t.Sw == null) continue;
            if (t.Count != null) {
                int[] n = t.Count(); int on = n[0], all = n[1];
                t.Sw.On = on > 0;
                if (t.Card != null) { t.Icon.Tint = on > 0 ? Theme.Good : Theme.Ice; t.Icon.Soft = on == 0; t.Card.Invalidate(true); }
                t.Sub.Text = on == 0 ? all + " tweaks, all off" : on >= all ? "All " + all + " on" : on + " of " + all + " on";
                t.Sub.ForeColor = on > 0 ? Theme.Good : Theme.Dim;
            }
        }
        UpdateHomeGame();
    }

    RoundPanel HomeResult(Panel p, int x, int y, string icon, string title, string[] caps, Label[] vals, out Label sub, out Label note) {
        const int w = 365, h = 152;
        RoundPanel c = Card(x, y, w, h); p.Controls.Add(c);
        IconBox ib = new IconBox(icon); ib.Tint = HomeTint(icon); ib.BackColor = Color.Transparent; ib.SetBounds(16, 14, 36, 36); c.Controls.Add(ib);
        Lbl(c, title, Theme.Bold, Theme.Text, 62, 13, 280, 20);
        sub = Lbl(c, "", Theme.Small, Theme.Dim, 62, 34, 290, 18);
        int cw = (w - 32) / 3;
        for (int i = 0; i < 3; i++) {
            CapsLabel cl = new CapsLabel(caps[i]); cl.SetBounds(18 + i * cw, 66, cw - 6, 16); c.Controls.Add(cl);
            vals[i] = Lbl(c, "—", Theme.Big, Theme.Text, 15 + i * cw, 82, cw - 4, 32);
        }
        note = Lbl(c, "", Theme.Small, Theme.Dim, 18, 122, w - 36, 18);
        return c;
    }

    // Reads the saved results again (cheap: a small file and two settings).
    void RefreshHomeResults() {
        if (hbSub == null) return;
        List<BenchRun> runs = BenchLoad(); if (runs.Count > 0) { string of = runs[runs.Count - 1].Game; runs = runs.Where(x => x.Game == of).ToList(); }  // the game of the last run
        if (runs.Count == 0) {
            hbSub.Text = "No benchmark yet"; for (int i = 0; i < 3; i++) hbVal[i].Text = "—";
            hbNote.Text = "Run one in your game to see your real FPS"; hbNote.ForeColor = Theme.Dim;
        } else {
            BenchRun r = runs[runs.Count - 1], f = runs[0];
            hbSub.Text = (PlayGame.IsFn(r.Game) ? "Benchmark, " : r.GameName + ", ") + r.When.ToString("MMM d, HH:mm", CultureInfo.InvariantCulture);
            hbVal[0].Text = Math.Round(r.Fps).ToString(CultureInfo.InvariantCulture);
            hbVal[1].Text = Math.Round(r.Low1).ToString(CultureInfo.InvariantCulture);
            hbVal[2].Text = r.Stutters.ToString(CultureInfo.InvariantCulture);
            if (runs.Count > 1 && f.Fps > 0) {
                double d = (r.Fps - f.Fps) / f.Fps * 100;
                hbNote.Text = (d >= 0 ? "+" : "") + Math.Round(d) + "% FPS since your first run (" + Math.Round(f.Fps) + ")";
                hbNote.ForeColor = d >= 1 ? Theme.Good : d <= -1 ? Theme.Warn : Theme.Dim;
            } else { hbNote.Text = "Your starting point. Benchmark again after tweaking."; hbNote.ForeColor = Theme.Dim; }
        }
        hlSub.Text = "Latency Test is in Plus"; hlNote.Text = "See what it measures  ›"; hlNote.ForeColor = Theme.Accent2;
    }

    // Status line under the greeting.
    void UpdateHomeStatus() {
        if (lblHomeStatus == null) return;
        int on = Tweaks.Live.Count(t => t.IsOn()), all = Tweaks.Live.Count;
        lblHomeStatus.Text = (on == 0 ? "No tweaks are on yet." : on >= all ? "All " + all + " tweaks are on." : on + " of " + all + " tweaks are on.")
            + (pcProblems > 0 ? " PC Check found " + pcProblems + (pcProblems == 1 ? " problem." : " problems.") : "");
        UpdateHomeTiles(); UpdateHomeQuick();
        RefreshChecklist();
    }
}

// The chart on Home: the last 60 readings of processor, graphics and memory load (0-100 %), one of them shown. -1 = no reading.
class LoadChart : Control {
    const int Max = 60; readonly List<float>[] hist = { new List<float>(), new List<float>(), new List<float>() }; public int Sel;
    public LoadChart() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); TabStop = false; AccessibleRole = AccessibleRole.Chart; AccessibleName = "Load in the last minute"; }
    public float Last { get { List<float> h = hist[Sel]; return h.Count == 0 ? -1f : h[h.Count - 1]; } }
    public void Push(float cpu, float gpu, float ram) {
        float[] v = { cpu, gpu, ram };
        for (int i = 0; i < 3; i++) { if (v[i] < 0 && hist[i].Count == 0) continue; hist[i].Add(v[i]); if (hist[i].Count > Max) hist[i].RemoveAt(0); }
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.Clear(Parent != null ? Parent.BackColor : Theme.Card); int left = TextRenderer.MeasureText("100%", Theme.Small, Size.Empty, TextFormatFlags.NoPadding).Width + 12, top = 8, bottom = Height - 28, w = Width - left - 6, h = bottom - top;
        const TextFormatFlags f = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        using (SolidBrush grid = new SolidBrush(Theme.Border)) for (int i = 0; i <= 5; i++) {
            int y = top + h * i / 5; g.FillRectangle(grid, left, y, w, 1); TextRenderer.DrawText(g, 100 - i * 20 + "%", Theme.Small, new Rectangle(0, y - 9, left - 12, 18), Theme.Dim, f | TextFormatFlags.Left);
        }
        string[] when = { "60 s ago", "45 s", "30 s", "15 s", "Now" };
        for (int i = 0; i < 5; i++) TextRenderer.DrawText(g, when[i], Theme.Small, new Rectangle(left + w * i / 4 - (i == 0 ? 0 : i == 4 ? 80 : 40), Height - 18, 80, 18), Theme.Dim, f | (i == 0 ? TextFormatFlags.Left : i == 4 ? TextFormatFlags.Right : TextFormatFlags.HorizontalCenter));
        List<float> v = hist[Sel]; if (v.Count == 0) return;
        g.SmoothingMode = SmoothingMode.AntiAlias; Color c = Theme.Good; PointF[] pts = new PointF[v.Count];
        for (int i = 0; i < v.Count; i++) pts[i] = new PointF(left + w * (float)(i + Max - v.Count) / (Max - 1), bottom - h * Math.Max(0f, Math.Min(100f, v[i])) / 100f);
        if (v.Count > 1) {
            using (GraphicsPath fill = new GraphicsPath()) { fill.AddLines(pts); fill.AddLine(pts[pts.Length - 1].X, bottom, pts[0].X, bottom); fill.CloseFigure(); using (SolidBrush b = new SolidBrush(Color.FromArgb(26, c))) g.FillPath(b, fill); }
            using (Pen pen = new Pen(c, 1.8f)) { pen.LineJoin = LineJoin.Round; g.DrawLines(pen, pts); }
        }
        PointF end = pts[pts.Length - 1]; using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, end.X - 3.5f, end.Y - 3.5f, 7, 7);
    }
}
