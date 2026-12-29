// Tweaks as cards in a grid: an icon, the title, what it does, small tags and the switch.
// Clicking a card opens a dark details window with the full explanation, when not to use it and exactly what it changes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class MainForm {
    // Adds the cards at y on page p and returns the y below them.
    // more: what the own plan does not have, behind the own ones.
    int AddTweakList(Panel p, List<Tweak> list, int y, List<LockedItem> more = null) {
        List<LockedItem> shut = new List<LockedItem>(); TweakGrid g = new TweakGrid();
        foreach (Tweak t in list) {
            if (t.Tier >= 2 && !License.IsPremium && !t.IsOn()) shut.Add(new LockedItem { Cat = t.Cat ?? "", Title = t.Title, Desc = t.Desc, Tier = t.Tier, Warn = t.Exp, Big = t.Big, Reboot = t.Reboot, Note = t.Risk != null ? "risky" : t.Insecure ? "lowers protection" : "" }); else g.Controls.Add(MakeCard(t));  // one that is on can always be switched off
        }
        foreach (LockedItem i in more == null ? shut : shut.Concat(more)) g.Controls.Add(MakeLock(i));
        if (g.Controls.Count == 0) return y;
        int h = g.Flow(Fluid.W0); g.SetBounds(24, y, Fluid.W0, h); p.Controls.Add(g);
        return y + h;
    }

    static readonly string[] MoreEffect = { "power", "network", "background", "services", "gaming" };  // library groups that can be felt in a game; the others tidy Windows
    TweakCard MakeCard(Tweak t) {
        Toggle tg = new Toggle(); tg.On = t.IsOn();
        List<string> tags = new List<string>();
        tags.Add(t.Big ? "EFFECT3" : t.Cat == null || Array.IndexOf(MoreEffect, t.Cat) >= 0 ? "EFFECT2" : "EFFECT1");
        tags.Add(t.Risk != null ? "RISKY" : t.Exp || t.Hidden ? "EXPERIMENTAL" : t.Insecure ? "LOWERS PROTECTION" : !tg.On && InUse.Quick(t) ? "IN USE HERE" : "SAFE");  // InUse.cs: this PC needs what it stops
        if (t.Reboot) tags.Add("RESTART");
        TweakCard r = new TweakCard(TweakIcon(t), TweakTint(t), t.Title, t.Desc, tags, t.Tier >= 2 && !License.IsPremium ? "PREMIUM" : t.Hidden ? "REMOVED" : null, tg);
        string offWhen = OffWhen(t); if (offWhen != null) TweakCard.Tips.SetToolTip(tg, WrapTip(offWhen));
        tg.Toggled += delegate { OnToggle(t, tg); };
        pairs.Add(new KeyValuePair<Tweak, Toggle>(t, tg));
        r.Open += delegate { ShowTweakInfo(t, tg); };
        TweakProof pr = ProofFor(t.Id); if (pr != null) r.SetProof(pr);
        proofCards.Add(new KeyValuePair<Tweak, TweakCard>(t, r));
        return r;
    }

    // 3.3.3: the measured result of each tweak from the Benchmark history (Verdict.cs, TweakProof), read once per change of the history.
    List<BenchRun> proofRuns; Dictionary<string, HashSet<string>> proofIds; readonly Dictionary<string, TweakProof> proofMemo = new Dictionary<string, TweakProof>();
    readonly List<KeyValuePair<Tweak, TweakCard>> proofCards = new List<KeyValuePair<Tweak, TweakCard>>();
    TweakProof ProofFor(string id) {
        if (proofRuns == null) { proofRuns = BenchLoad(); proofIds = BenchIdsLoad(); proofMemo.Clear(); }
        TweakProof p; if (proofMemo.TryGetValue(id, out p)) return p;
        p = proofIds.Count == 0 ? null : ProofOf(id, proofRuns, proofIds); proofMemo[id] = p; return p;
    }
    void RefreshProofs() {
        proofRuns = null; proofCards.RemoveAll(k => k.Value.IsDisposed);
        foreach (KeyValuePair<Tweak, TweakCard> k in proofCards) k.Value.SetProof(ProofFor(k.Key.Id));
    }
    // Dark details window: what it does, when not to use it, what exactly changes, with its own switch.
    void ShowTweakInfo(Tweak t, Toggle rowToggle) { Form f = TweakInfoForm(t, rowToggle); f.ShowDialog(this); f.Dispose(); }
    internal Form TweakInfoForm(Tweak t, Toggle rowToggle) {
        Form f = new Form(); f.FormBorderStyle = FormBorderStyle.None; f.StartPosition = FormStartPosition.CenterParent; f.ShowInTaskbar = false;
        int H = t.Risk != null ? 600 : 470;  // risky tweaks also show their risk
        // 3.3.3: what it did on this PC, measured in Benchmark (or how to measure it, for the tweaks worth measuring)
        TweakProof proof = ProofFor(t.Id);
        string measured = proof != null ? proof.Text : t.Big ? "Not measured on this PC yet. Record 3 Benchmark runs, switch only this on, then record 3 more." : null;
        List<CompareRows.Row> proofRows = proof != null && proof.V.Before > 0 && !proof.V.Same ? CompareRows.Of(proof.V, false) : null;
        int measuredH = 0;
        if (measured != null) measuredH = 22 + TextRenderer.MeasureText(measured, Theme.Small, new Size(510, 4000), TextFormatFlags.WordBreak).Height + 4 + 16
            + (proof != null ? 30 : 0) + (proofRows != null ? CompareRows.HeightFor(proofRows.Count) + 12 : 0);
        H += measuredH;
        f.BackColor = Theme.Border; f.ClientSize = new Size(560, H); f.KeyPreview = true;
        f.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) f.Close(); };
        Panel body = new Panel(); body.BackColor = Theme.Bg; body.SetBounds(1, 1, 558, H - 2); f.Controls.Add(body);
        IconBox ib = new IconBox(TweakIcon(t)); ib.Tint = TweakTint(t); ib.BackColor = Theme.Bg; ib.Location = new Point(24, 24); body.Controls.Add(ib);
        Label ti = Lbl(body, t.Title, Theme.Head, Theme.Text, 72, 22, 420, 44); ti.AutoEllipsis = true;
        Label x = Lbl(body, "✕", Theme.Head, Theme.Dim, 520, 14, 28, 28); x.Cursor = Cursors.Hand; x.Click += delegate { f.Close(); };
        int y = 80;
        Label de = Lbl(body, t.Desc, Theme.Body, Theme.Text, 24, y, 510, 10); de.Height = Measure(de) + 4; y = de.Bottom + 18;
        if (t.Risk != null) {
            CapsLabel cr = new CapsLabel("THE RISK"); cr.ForeColor = Theme.Bad; cr.SetBounds(24, y, 200, 16); body.Controls.Add(cr); y += 22;
            Label rk = Lbl(body, t.Risk, Theme.Small, Theme.Text, 24, y, 510, 10); rk.Height = Measure(rk) + 4; y = rk.Bottom + 16;
        }
        UseFact use = InUse.Of(t);
        if (use != null) {
            CapsLabel cu = new CapsLabel("THIS PC USES IT"); cu.ForeColor = Theme.Warn; cu.SetBounds(24, y, 300, 16); body.Controls.Add(cu); y += 22;
            Label us = Lbl(body, use.ToString(), Theme.Small, Theme.Text, 24, y, 510, 10); us.UseMnemonic = false; us.Height = Measure(us) + 4; y = us.Bottom + 16;
        }
        string avoid = t.Cat != null ? t.Avoid : Tweaks.AvoidText(t.Id);
        if (!string.IsNullOrEmpty(avoid)) {
            CapsLabel ca = new CapsLabel("SKIP IT IF"); ca.ForeColor = Theme.Warn; ca.SetBounds(24, y, 200, 16); body.Controls.Add(ca); y += 22;
            Label av = Lbl(body, avoid, Theme.Small, Theme.Dim, 24, y, 510, 10); av.Height = Measure(av) + 4; y = av.Bottom + 16;
        }
        if (measured != null) {
            CapsLabel cm = new CapsLabel("MEASURED ON THIS PC"); cm.ForeColor = proof != null ? proof.Tint : Theme.Dim; cm.SetBounds(24, y, 260, 16); body.Controls.Add(cm); y += 22;
            if (proof != null) {
                ProofBadge pb = new ProofBadge(); pb.Set(proof.Main, proof.Tag, proof.Trend, proof.Tint); pb.Location = new Point(24, y); body.Controls.Add(pb); y += 30;
            }
            if (proofRows != null) {
                CompareRows cr2 = new CompareRows(); cr2.SetBounds(24, y, 510, CompareRows.HeightFor(proofRows.Count)); cr2.Set(proofRows); body.Controls.Add(cr2); y = cr2.Bottom + 12;
            }
            Label me = Lbl(body, measured, Theme.Small, proof != null ? Theme.Text : Theme.Dim, 24, y, 510, 10); me.Height = Measure(me) + 4; y = me.Bottom + 16;
        }
        CapsLabel cw = new CapsLabel("WHAT IT CHANGES"); cw.SetBounds(24, y, 200, 16); body.Controls.Add(cw); y += 22;
        TextBox tb = new TextBox(); tb.Multiline = true; tb.ReadOnly = true; tb.BorderStyle = BorderStyle.None; tb.ScrollBars = ScrollBars.Vertical;
        tb.BackColor = Theme.Card; tb.ForeColor = Theme.Dim; tb.Font = Theme.Small; tb.Text = ((t.Here() == null ? "" : t.Here() + "\r\n\r\n") + t.Details()).Replace("\r\n", "\n").Replace("\n", "\r\n");
        int boxH = Math.Max(60, H - 2 - 70 - y);
        RoundPanel tbHost = new RoundPanel(); tbHost.SetBounds(24, y, 510, boxH); body.Controls.Add(tbHost);
        tb.SetBounds(12, 10, 486, boxH - 20); tbHost.Controls.Add(tb);
        Toggle tg = new Toggle(); tg.On = rowToggle.On; tg.AccessibleName = t.Title; tg.BackColor = Theme.Bg; tg.Location = new Point(24, H - 2 - 46); body.Controls.Add(tg);
        Label tl = Lbl(body, tg.On ? "On" : "Off", Theme.Body, Theme.Text, 78, H - 2 - 46, 200, 24); tl.TextAlign = ContentAlignment.MiddleLeft;
        tg.Toggled += delegate { rowToggle.On = tg.On; Action show = delegate { if (tg.IsDisposed) return; tg.On = rowToggle.On; tl.Text = tg.On ? "On" : "Off"; }; OnToggle(t, rowToggle, show); show(); };
        Button cl = Btn(body, "Close", false, 534 - 110, H - 2 - 52, 110, delegate { f.Close(); });
        Polish(f); return f;
    }

    // Before a risky tweak goes on: the risk, when to skip it, and an "I understand" box that unlocks the button. True = go ahead.
    bool ConfirmRisk(Tweak t) {
        bool yes = false;
        Form f = RiskForm(t, delegate { yes = true; });
        f.ShowDialog(this); f.Dispose();
        return yes;
    }
    internal Form RiskForm(Tweak t, Action onYes) {
        Form f = new Form(); f.FormBorderStyle = FormBorderStyle.None; f.StartPosition = FormStartPosition.CenterParent; f.ShowInTaskbar = false;
        f.BackColor = Theme.Bad; f.KeyPreview = true;
        f.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) f.Close(); };
        Panel body = new Panel(); body.BackColor = Theme.Bg; f.Controls.Add(body);
        CapsLabel cap = new CapsLabel("RISKY TWEAK"); cap.ForeColor = Theme.Bad; cap.SetBounds(24, 22, 200, 16); body.Controls.Add(cap);
        Label ti = Lbl(body, t.Title, Theme.Head, Theme.Text, 24, 42, 470, 10); ti.Height = Measure(ti) + 2;
        int y = ti.Bottom + 12;
        Label gain = Lbl(body, t.Desc, Theme.Small, Theme.Dim, 24, y, 470, 10); gain.Height = Measure(gain) + 4; y = gain.Bottom + 16;
        CapsLabel cr = new CapsLabel("THE RISK"); cr.ForeColor = Theme.Bad; cr.SetBounds(24, y, 200, 16); body.Controls.Add(cr); y += 22;
        Label rk = Lbl(body, t.Risk, Theme.Body, Theme.Text, 24, y, 470, 10); rk.Height = Measure(rk) + 4; y = rk.Bottom + 16;
        UseFact use = InUse.Of(t);
        if (use != null) {
            CapsLabel cu = new CapsLabel("THIS PC USES IT"); cu.ForeColor = Theme.Warn; cu.SetBounds(24, y, 300, 16); body.Controls.Add(cu); y += 22;
            Label us = Lbl(body, use.ToString(), Theme.Body, Theme.Text, 24, y, 470, 10); us.UseMnemonic = false; us.Height = Measure(us) + 4; y = us.Bottom + 16;
        }
        string avoid = Tweaks.AvoidText(t.Id);
        if (!string.IsNullOrEmpty(avoid)) {
            CapsLabel ca = new CapsLabel("SKIP IT IF"); ca.ForeColor = Theme.Warn; ca.SetBounds(24, y, 200, 16); body.Controls.Add(ca); y += 22;
            Label av = Lbl(body, avoid, Theme.Small, Theme.Dim, 24, y, 470, 10); av.Height = Measure(av) + 4; y = av.Bottom + 16;
        }
        Label undo = Lbl(body, "You can switch it off any time: your original setting is saved." + (t.Reboot ? " Takes effect after a restart." : ""), Theme.Small, Theme.Dim, 24, y, 470, 18); undo.Height = Measure(undo) + 2; y = undo.Bottom + 12;
        CheckBox ok = Chk(body, "I understand the risk", 24, y, 300); y += 40;
        Button go = Btn(body, "Turn it on", true, 494 - 140, y, 140, delegate { if (onYes != null) onYes(); f.Close(); }); go.Enabled = false;
        Btn(body, "Cancel", false, 494 - 140 - 10 - 110, y, 110, delegate { f.Close(); });
        ok.CheckedChanged += delegate { go.Enabled = ok.Checked; };
        y += 38 + 22;
        body.SetBounds(2, 2, 518, y); f.ClientSize = new Size(522, y + 4);
        Polish(f);
        return f;
    }

    static int Measure(Label l) { return TextRenderer.MeasureText(l.Text, l.Font, new Size(l.Width, 4000), TextFormatFlags.WordBreak).Height; }
}

// Cards in two or three columns, by the room there is. Cards in one row share a height: tall enough for the longest text.
class TweakGrid : Panel, IFlow {
    public bool All;  // a page that has nothing but locked cards: "Only my plan" does not empty it
    const int Gap = 12, MinW = 290;
    public TweakGrid() { BackColor = Theme.Bg; DoubleBuffered = true; }
    public int Flow(int width) {
        List<IGridCard> cards = new List<IGridCard>(); foreach (Control c in Controls) { bool show = All || !LockCard.MineOnly || !(c is LockCard); c.Visible = show; if (show && c is IGridCard) cards.Add((IGridCard)c); }
        int cols = Math.Max(2, (width + Gap) / (MinW + Gap)), y = 0;
        for (int i = 0; i < cards.Count; i += cols) {
            List<IGridCard> row = cards.Skip(i).Take(cols).ToList();
            int h = row.Max(c => c.Needs((width - Gap * (cols - 1)) / cols));
            for (int k = 0; k < row.Count; k++) { int x = k * (width + Gap) / cols, x2 = (k + 1) * (width + Gap) / cols - Gap; ((Control)row[k]).SetBounds(x, y, x2 - x, h); row[k].Lay(); }
            y += h + Gap;
        }
        return Math.Max(0, y - Gap);
    }
}

// A small square with a drawing at the bottom of a card. What it means is in its tooltip, and for screen readers.
class CardChip : PillLabel {
    public readonly string Key, Tip; readonly string glyph; readonly int bars;
    public CardChip(string key, string tip) : this(key) { Tip = tip; Text = tip; AccessibleName = tip; }  // the BIOS page says it in its own words
    public CardChip(string key) {
        Key = key; Size = new Size(30, 28); UseMnemonic = false;
        switch (key) {
            case "EFFECT3": bars = 3; ForeColor = Theme.Good; Tip = "Big effect: worth measuring in Benchmark"; break;
            case "EFFECT2": bars = 2; ForeColor = Theme.Warn; Tip = "Some effect: it depends on your PC"; break;
            case "EFFECT1": bars = 1; ForeColor = Theme.Good; Tip = "Small effect: more for a cleaner Windows than for FPS"; break;
            case "SAFE": glyph = "shield"; ForeColor = Theme.Good; Tip = "No risk warning. Switching it off puts back what you had"; break;
            case "RISKY": glyph = "warn"; ForeColor = Theme.Bad; Tip = "Risky: read the risk before you switch it on"; break;
            case "EXPERIMENTAL": glyph = "warn"; ForeColor = Theme.Warn; Tip = "Experimental: check the result on your own PC"; break;
            case "IN USE HERE": glyph = "warn"; ForeColor = Theme.Warn; Tip = "This PC uses what it stops: open it to see what"; break;
            case "LOWERS PROTECTION": glyph = "lock"; ForeColor = Theme.Warn; Tip = "It turns down a Windows protection"; break;
            default: glyph = "restart"; ForeColor = Theme.Ice; Tip = "Takes effect after a restart"; break;
        }
        Text = Tip; AccessibleName = Tip;
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        using (GraphicsPath box = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), 8)) { using (SolidBrush b = new SolidBrush(Anim.Mix(Theme.Card, Theme.CardHi, 0.45f))) g.FillPath(b, box); using (Pen p = new Pen(Theme.Border)) g.DrawPath(p, box); }
        if (glyph != null) { IconChip.Draw(g, glyph, (Width - 12) / 2f - 0.5f, (Height - 12) / 2f - 0.5f, ForeColor); return; }
        g.SmoothingMode = SmoothingMode.None;
        for (int i = 0; i < 3; i++) { int h = 4 + 3 * i; using (SolidBrush b = new SolidBrush(i < bars ? ForeColor : Anim.Mix(Theme.CardHi, ForeColor, 0.2f))) g.FillRectangle(b, 9 + i * 4, 19 - h, 3, h); }
    }
}

// A card of the grid: the icon and the name on one line, two lines about it, a dashed line, then small squares (effect, risk, restart) and
// the switch. All cards are equally tall. The icon turns mint when the tweak is on; a click anywhere but the switch opens the details.
class TweakCard : RoundPanel, IGridCard {
    public event Action Open; const int Pad = 24, IconS = 36, TextX = Pad + 36; internal const int TextTop = 51;
    internal static readonly Font TitleF = Fonts.Poppins("SemiBold", Theme.Large ? 11f : 10f);
    internal static readonly ToolTip Tips = new ToolTip();
    // A long name gets a smaller size before it is cut.
    static readonly Font[] TitleS = { TitleF, Fonts.Poppins("SemiBold", Theme.Large ? 10f : 9f), Fonts.Poppins("SemiBold", Theme.Large ? 9f : 8.25f) };
    internal static Font NameFont(string name, int w) { foreach (Font f in TitleS) if (TextRenderer.MeasureText(name, f, Size.Empty, TextFormatFlags.NoPrefix).Width <= w) return f; return TitleS[TitleS.Length - 1]; }
    internal static void FitName(Label l) { Font f = NameFont(l.Text, l.Width); if (l.Font != f) l.Font = f; l.Top += (TitleF.Height - f.Height + 1) / 2; }  // stays on the line of the icon
    readonly IconBox icon; readonly Label title, desc; readonly string text; readonly PillLabel badge; readonly Toggle sw; readonly Color tint; readonly List<PillLabel> pills = new List<PillLabel>();
    // badge: a short word in the top right corner, or null
    public TweakCard(string iconKey, Color tint, string name, string text, List<string> tags, string badgeText, Toggle sw) {
        Glow = true; Cursor = Cursors.Hand; this.tint = tint; this.sw = sw; this.text = text; sw.AccessibleName = name;
        icon = new IconBox(iconKey); icon.Size = new Size(IconS, IconS); icon.BackColor = Color.Transparent; icon.Location = new Point(Pad - 3, 12); Controls.Add(icon);
        title = Text1(name, TitleF, Theme.Text); desc = Text1(text, Theme.Body, Theme.Dim); desc.AccessibleName = text; Tips.SetToolTip(title, name);
        foreach (string k in tags) {
            CardChip p = new CardChip(k); Controls.Add(p); pills.Add(p); Tips.SetToolTip(p, p.Tip);
            if (k.StartsWith("EFFECT")) benchTag = p;
        }
        if (badgeText != null) { badge = new PillLabel(); badge.Text = badgeText; badge.Font = Theme.Caps; badge.ForeColor = badge.Tint = Theme.Good; badge.Size = new Size(TextRenderer.MeasureText(G.Say(badgeText), Theme.Caps).Width + 14, 24); Controls.Add(badge); }
        Controls.Add(sw); sw.Changed += Light; Light();
    }
    Label Text1(string s, Font f, Color c) { Label l = new Label(); l.UseMnemonic = false; l.AutoEllipsis = true; l.Text = s; l.Font = f; l.ForeColor = c; Controls.Add(l); return l; }
    // on = mint, for every card; a risky one stays red
    void Light() { icon.Tint = !sw.On || tint == Theme.Bad ? tint : Theme.Good; Invalidate(true); }

    int sepY, fitFor = -1;
    static int Wrapped(string s, Font f, int w) { return TextRenderer.MeasureText(s, f, new Size(w, 400), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height; }
    internal static readonly int Two = Wrapped("Ag\nAg", Theme.Body, 400);
    static string Cut(string[] words, int n) { return string.Join(" ", words, 0, n).TrimEnd(',', '.', ':', ';') + "\u2026"; }
    // The text cut to two lines after a whole word.
    internal static string Fit(string s, int w) {
        if (Wrapped(s, Theme.Body, w) <= Two) return s;
        string[] words = s.Split(' '); int lo = 1, hi = words.Length - 1;
        while (lo < hi) { int mid = (lo + hi + 1) / 2; if (Wrapped(Cut(words, mid), Theme.Body, w) <= Two) lo = mid; else hi = mid - 1; }
        return Cut(words, lo);
    }
    internal static int High { get { return TextTop + Two + 30 + 63; } }
    public int Needs(int w) { return High; }
    public void Lay() {
        sepY = TextTop + Two + 30; int right = Width - Pad;
        if (badge != null) { badge.Location = new Point(Width - 12 - badge.Width, 12); right = badge.Left - 6; }
        title.SetBounds(TextX, 21, right - TextX + (badge == null ? 12 : 0), 24); FitName(title);
        int dw = Width - 2 * Pad + 4; if (fitFor != dw) { fitFor = dw; desc.Text = Fit(text, dw - 6); } desc.SetBounds(Pad - 3, TextTop, dw, Two + 2);
        int x = Pad; bool room = true;
        foreach (PillLabel p in pills) {
            if (p == benchTag && proof != null) { p.Visible = false; continue; }  // the measured result says more than a guess
            p.Location = new Point(x, sepY + 15 + (28 - p.Height) / 2); room = room && p.Right <= Width - Pad - 50; p.Visible = room; if (room) x = p.Right + 17;
        }
        sw.Location = new Point(Width - Pad - 46, sepY + 17);
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e); if (sepY <= 0) return; Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.None;
        using (Pen p = new Pen(Anim.Mix(Theme.Border, Theme.Text, 0.05f))) { p.DashPattern = new[] { 10f, 5f }; g.DrawLine(p, Pad, sepY, Width - Pad, sepY); }
        PillLabel last = null; using (SolidBrush b = new SolidBrush(Theme.Border)) foreach (PillLabel p in pills) { if (!p.Visible) continue; if (last != null) g.FillRectangle(b, last.Right + 8, sepY + 23, 1, 13); last = p; }
    }
    // 3.3.3: the result measured in Benchmark ("+8% FPS PROVEN", "NO CLEAR GAIN"), first among the tags; null takes it away.
    ProofBadge proof; PillLabel benchTag;
    public void SetProof(TweakProof p) {
        if (p == null) { if (proof != null) { pills.Remove(proof); Controls.Remove(proof); proof.Dispose(); proof = null; } }
        else {
            if (proof == null) { proof = new ProofBadge(); Controls.Add(proof); pills.Insert(0, proof); }
            proof.Set(p.Main, p.Tag, p.Trend, p.Tint);
        }
        if (benchTag != null) benchTag.Visible = proof == null;
        if (Width > 0) Lay();
    }
    protected override void OnControlAdded(ControlEventArgs e) {
        base.OnControlAdded(e);
        if (e.Control is Toggle) return;
        e.Control.Cursor = Cursors.Hand; e.Control.Click += delegate { if (Open != null) Open(); };
    }
    protected override void OnClick(EventArgs e) { base.OnClick(e); if (Open != null) Open(); }
}
