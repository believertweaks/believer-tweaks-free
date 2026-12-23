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
    int AddTweakList(Panel p, List<Tweak> list, int y) {
        if (list.Count == 0) return y;
        TweakGrid g = new TweakGrid(); foreach (Tweak t in list) g.Controls.Add(MakeCard(t));
        int h = g.Flow(Fluid.W0); g.SetBounds(24, y, Fluid.W0, h); p.Controls.Add(g);
        return y + h;
    }

    TweakCard MakeCard(Tweak t) {
        Toggle tg = new Toggle(); tg.On = t.IsOn();
        List<KeyValuePair<string, Color>> tags = new List<KeyValuePair<string, Color>>();
        if (t.Big) tags.Add(new KeyValuePair<string, Color>("BENCHMARK", Theme.Accent));  // 3.3.3: a chip with bars, next to any risk
        if (t.Tier >= 2 && !License.IsPremium) tags.Add(new KeyValuePair<string, Color>("PREMIUM", Theme.Accent));
        else if (t.Risk != null) tags.Add(new KeyValuePair<string, Color>("RISKY", Theme.Bad));
        else if (t.Exp) tags.Add(new KeyValuePair<string, Color>("EXPERIMENTAL", Theme.Warn));
        else if (t.Hidden) tags.Add(new KeyValuePair<string, Color>("REMOVED", Theme.Warn));
        else if (t.Insecure) tags.Add(new KeyValuePair<string, Color>("LOWERS PROTECTION", Theme.Warn));
        else if (!tg.On && InUse.Quick(t)) tags.Add(new KeyValuePair<string, Color>("IN USE HERE", Theme.Warn));  // InUse.cs: this PC needs what it stops
        else if (!string.IsNullOrEmpty(t.Tag)) tags.Add(new KeyValuePair<string, Color>(t.Tag, Theme.Dim));
        if (t.Reboot) tags.Add(new KeyValuePair<string, Color>("RESTART", Theme.Dim));
        TweakCard r = new TweakCard(TweakIcon(t), TweakTint(t), t.Title, t.Desc, tags, tg);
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
        tg.Toggled += delegate { rowToggle.On = tg.On; OnToggle(t, rowToggle); tg.On = rowToggle.On; tl.Text = tg.On ? "On" : "Off"; };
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
    const int Gap = 12, MinW = 290;
    public TweakGrid() { BackColor = Theme.Bg; DoubleBuffered = true; }
    public int Flow(int width) {
        List<TweakCard> cards = Controls.OfType<TweakCard>().ToList(); int cols = Math.Max(2, (width + Gap) / (MinW + Gap)), y = 0;
        for (int i = 0; i < cards.Count; i += cols) {
            List<TweakCard> row = cards.Skip(i).Take(cols).ToList();
            int h = row.Max(c => c.Needs((width - Gap * (cols - 1)) / cols));
            for (int k = 0; k < row.Count; k++) { int x = k * (width + Gap) / cols, x2 = (k + 1) * (width + Gap) / cols - Gap; row[k].SetBounds(x, y, x2 - x, h); row[k].Lay(); }
            y += h + Gap;
        }
        return Math.Max(0, y - Gap);
    }
}

// A card of the grid: the icon and the name on one line, what it does, "Read more", a line, then the tags (the measured result, worth a
// benchmark, a risk, a restart) and the switch. The icon turns mint when the tweak is on; a click anywhere but the switch opens the details.
class TweakCard : RoundPanel {
    public event Action Open; const int Pad = 16, IconS = 30, TextX = Pad + IconS + 6;
    static readonly Font TitleF = Fonts.Poppins("SemiBold", Theme.Large ? 11f : 10f);
    internal static readonly ToolTip Tips = new ToolTip();
    readonly IconBox icon; readonly Label title, desc, more; readonly Toggle sw; readonly Color tint; readonly List<PillLabel> pills = new List<PillLabel>();
    public TweakCard(string iconKey, Color tint, string name, string text, List<KeyValuePair<string, Color>> tags, Toggle sw) {
        Glow = true; Cursor = Cursors.Hand; this.tint = tint; this.sw = sw; sw.AccessibleName = name;
        icon = new IconBox(iconKey); icon.Size = new Size(IconS, IconS); icon.BackColor = Color.Transparent; icon.Location = new Point(Pad, 14); Controls.Add(icon);
        title = Text1(name, TitleF, Theme.Text); desc = Text1(text, Theme.Small, Theme.Dim);
        foreach (KeyValuePair<string, Color> k in tags) {
            IconChip p = IconChip.For(k.Key, k.Value); Controls.Add(p); pills.Add(p);
            if (p.Tip != null) Tips.SetToolTip(p, p.Tip);
            if (k.Key == "BENCHMARK") benchTag = p;
        }
        more = Text1("Read more", Theme.Link, Theme.Dim); more.Size = new Size(TextRenderer.MeasureText(more.Text, Theme.Link).Width + 2, 18);
        more.MouseEnter += delegate { more.ForeColor = Theme.Text; }; more.MouseLeave += delegate { more.ForeColor = Theme.Dim; };
        Controls.Add(sw); sw.Changed += Light; Light();
    }
    Label Text1(string s, Font f, Color c) { Label l = new Label(); l.UseMnemonic = false; l.AutoEllipsis = true; l.Text = s; l.Font = f; l.ForeColor = c; Controls.Add(l); return l; }
    // on = mint, for every card; a risky one stays red
    void Light() { Color c = !sw.On || tint == Theme.Bad ? tint : Theme.Good; icon.Tint = c; icon.Soft = !sw.On; Invalidate(true); }

    int forW = -1, titleH, titleTop, descTop, descH, sepY;
    static int Wrapped(string s, Font f, int w) { return TextRenderer.MeasureText(s, f, new Size(w, 400), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height; }
    public int Needs(int w) {
        if (forW != w) {
            forW = w;
            // a label draws a wrapped line only when all of its line box fits, so the box is the full measured height
            int th = Wrapped(title.Text, TitleF, w - TextX - Pad); titleH = th + 1; titleTop = 14 + Math.Max(0, (IconS - th) / 2);
            descTop = Math.Max(14 + IconS, titleTop + titleH) + 6;
            descH = Math.Max(18, Math.Min(Theme.Small.Height * 4 + 2, Wrapped(desc.Text, Theme.Small, w - 2 * Pad) + 2));  // up to four lines, the rest in the details
        }
        return descTop + descH + 4 + 18 + 12 + 1 + 48;
    }
    public void Lay() {
        Needs(Width); sepY = Height - 49;  // cards of one row share a height: their last lines too
        title.SetBounds(TextX, titleTop, Width - TextX - Pad, titleH); desc.SetBounds(Pad - 3, descTop, Width - 2 * Pad + 3, descH); more.Location = new Point(Pad - 3, descTop + descH + 4);
        int x = Pad; bool room = true;
        foreach (PillLabel p in pills) {
            if (p == benchTag && proof != null) { p.Visible = false; continue; }  // the measured result says more than "worth measuring"
            p.Location = new Point(x, sepY + 1 + (48 - p.Height) / 2); room = room && p.Right <= Width - Pad - 50; p.Visible = room; if (room) x = p.Right + 12;
        }
        sw.Location = new Point(Width - Pad - 46, sepY + 13); forW = -1;
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); if (sepY > 0) using (SolidBrush b = new SolidBrush(Theme.Border)) e.Graphics.FillRectangle(b, Pad, sepY, Width - 2 * Pad, 1); }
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
