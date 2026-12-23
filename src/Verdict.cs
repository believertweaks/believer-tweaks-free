// "Did it help?" on the Benchmark page (3.1). FPS changes a little from run to run by itself, so one run before and one after
// prove nothing. This compares groups of runs: those with the tweaks of the first run and those with the tweaks of the last one.
// With three runs on each side, Welch's t-test says if the difference is bigger than the runs' own spread (95 % confidence).
// The answer can also be "no clear difference" or "slower": that is the point. The result can be saved as a picture.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

class FpsVerdict {
    public const int Need = 3;
    public int Before, After; public bool Same, Ready;
    public double Fps0, Fps1, Low0, Low1; public int FpsWay, LowWay;  // -1 slower, 0 no clear difference, 1 faster
    // 3.3.3: how much the runs on each side differ among themselves (standard deviation), and the 0.1 % lows when the runs have them
    public double FpsSd0, FpsSd1, LowSd0, LowSd1, Tiny0, Tiny1, TinySd0, TinySd1; public int TinyWay; public bool HasTiny;
    public double FpsSpread { get { return Math.Max(FpsSd0, FpsSd1); } }
    public double LowSpread { get { return Math.Max(LowSd0, LowSd1); } }
    public double TinySpread { get { return Math.Max(TinySd0, TinySd1); } }
    static double Sd(IEnumerable<double> xs) { double[] x = xs.ToArray(); if (x.Length < 2) return 0; double m = x.Average(); return Math.Sqrt(x.Sum(v => (v - m) * (v - m)) / (x.Length - 1)); }

    // Two-sided 95 % points of Student's t by degrees of freedom.
    static double Crit(double df) {
        double[] d = { 1, 2, 3, 4, 5, 6, 8, 10, 15, 20, 30 }, t = { 12.71, 4.30, 3.18, 2.78, 2.57, 2.45, 2.31, 2.23, 2.13, 2.09, 2.04 };
        double r = t[0]; for (int i = 0; i < d.Length; i++) if (df >= d[i]) r = t[i];
        return r;
    }
    // 1 = b is higher than a beyond the spread and by at least 1 %, -1 = lower, 0 = can't tell them apart.
    public static int Way(double[] a, double[] b) {
        double ma = a.Average(), mb = b.Average(); if (ma <= 0 || Math.Abs(mb - ma) / ma < 0.01) return 0;
        double va = a.Sum(x => (x - ma) * (x - ma)) / (a.Length - 1) / a.Length, vb = b.Sum(x => (x - mb) * (x - mb)) / (b.Length - 1) / b.Length;
        double s = va + vb; if (s <= 1e-9) return mb > ma ? 1 : -1;
        double df = s * s / (va * va / (a.Length - 1) + vb * vb / (b.Length - 1));
        return Math.Abs(mb - ma) / Math.Sqrt(s) < Crit(df) ? 0 : mb > ma ? 1 : -1;
    }
    // runs: (tweaks on, average FPS, 1 % low), oldest first
    public static FpsVerdict Of(List<double[]> runs) {
        FpsVerdict v = new FpsVerdict(); if (runs.Count == 0) { v.Same = true; return v; }
        double t0 = runs[0][0], t1 = runs[runs.Count - 1][0];
        List<double[]> a = runs.Where(r => r[0] == t0).ToList(), b = runs.Where(r => r[0] == t1).ToList();
        v.Before = a.Count; v.Same = t0 == t1;
        // the "before" side is known as soon as there is one run: the report shows it while the "after" runs are missing
        v.Fps0 = a.Average(r => r[1]); v.Low0 = a.Average(r => r[2]); v.FpsSd0 = Sd(a.Select(r => r[1])); v.LowSd0 = Sd(a.Select(r => r[2]));
        v.HasTiny = (v.Same ? a : a.Concat(b)).All(r => r.Length > 3 && r[3] > 0);
        if (v.HasTiny) { v.Tiny0 = a.Average(r => r[3]); v.TinySd0 = Sd(a.Select(r => r[3])); }
        if (v.Same) return v;
        v.After = b.Count; v.Fps1 = b.Average(r => r[1]); v.Low1 = b.Average(r => r[2]);
        v.FpsSd1 = Sd(b.Select(r => r[1])); v.LowSd1 = Sd(b.Select(r => r[2]));
        if (v.HasTiny) { v.Tiny1 = b.Average(r => r[3]); v.TinySd1 = Sd(b.Select(r => r[3])); }
        v.Ready = v.Before >= Need && v.After >= Need;
        if (v.Ready) {
            v.FpsWay = Way(a.Select(r => r[1]).ToArray(), b.Select(r => r[1]).ToArray()); v.LowWay = Way(a.Select(r => r[2]).ToArray(), b.Select(r => r[2]).ToArray());
            if (v.HasTiny) v.TinyWay = Way(a.Select(r => r[3]).ToArray(), b.Select(r => r[3]).ToArray());
        }
        return v;
    }
    public string TinyPc { get { return P(Pc(Tiny0, Tiny1)); } }
    static double Pc(double a, double b) { return a > 0 ? (b - a) / a * 100 : 0; }
    static string P(double x) { return x.ToString("+0;-0;0", CultureInfo.InvariantCulture) + "%"; }
    public string AvgPc { get { return P(Pc(Fps0, Fps1)); } }
    public string LowPc { get { return P(Pc(Low0, Low1)); } }
    public string Title { get {
        if (!Ready) return "Did it help?";
        if (FpsWay < 0 || LowWay < 0) return FpsWay > 0 || LowWay > 0 ? "Mixed result" : "Slower than before";
        return FpsWay > 0 || LowWay > 0 ? "It helped" : "No clear difference";
    } }
    public string Text { get {
        if (Before == 0) return "Record 3 runs before and 3 after a change. Use the same duration, replay segment and graphics settings.";
        if (Same) return Before < Need ? "Runs before: " + Before + " of 3. Record the rest, then switch tweaks on." : "Runs before: done. Now switch tweaks on and record 3 more runs.";
        if (!Ready) return "Runs before: " + Math.Min(Before, Need) + " of 3, after: " + Math.Min(After, Need) + " of 3. One run proves nothing: FPS changes by itself too.";
        // the numbers themselves are in the bars below (CompareRows)
        string n = Before + " runs before and " + After + " after. ";
        if (FpsWay < 0 || LowWay < 0) return n + "The drop is bigger than the spread between runs. Undo your last changes on the Undo page and measure again.";
        if (FpsWay > 0 || LowWay > 0) return n + "The gain is bigger than the spread between runs, so it is most likely not chance.";
        return n + "That is within the normal spread between runs. No clear difference in these runs.";
    } }
    public Color Tint { get { return !Ready ? Theme.Text : FpsWay < 0 || LowWay < 0 ? Theme.Warn : FpsWay > 0 || LowWay > 0 ? Theme.Good : Theme.Text; } }

    // The result as a 1200 x 630 picture to share. Only measured numbers, how many runs they come from, and the two parts that matter: no names,
    // no paths, no account. Drawn like the report in the app: a grey bar before, a mint one after, both from zero.
    string Headline { get {
        if ((FpsWay < 0 || LowWay < 0) && (FpsWay > 0 || LowWay > 0)) return "Mixed result";
        if (FpsWay < 0 || LowWay < 0) return "Slower than before";
        if (FpsWay == 0 && LowWay == 0) return "No clear difference";
        double f = FpsWay > 0 ? Pc(Fps0, Fps1) : 0, l = LowWay > 0 ? Pc(Low0, Low1) : 0; return l > f ? l.ToString("0", CultureInfo.InvariantCulture) + "% better 1% low" : f.ToString("0", CultureInfo.InvariantCulture) + "% more FPS";
    } }
    public Bitmap Picture(string gpu, string cpu, string game = "Fortnite") {
        Bitmap bmp = new Bitmap(1200, 630, PixelFormat.Format32bppArgb); bmp.SetResolution(96, 96);
        Color back = Color.FromArgb(13, 14, 19), line = Color.FromArgb(38, 42, 54), grey = Color.FromArgb(92, 99, 117), dim = Color.FromArgb(150, 157, 173), white = Color.FromArgb(242, 244, 248), green = Color.FromArgb(52, 230, 160), amber = Color.FromArgb(246, 189, 84);
        using (Graphics g = Graphics.FromImage(bmp)) using (Font small = Fonts.Poppins("", 15.5f), label = Fonts.Poppins("Medium", 17f), num = Fonts.Poppins("SemiBold", 16.5f), brand = Fonts.Poppins("SemiBold", 19.5f), change = Fonts.Poppins("SemiBold", 28f), head = Fonts.Poppins("SemiBold", 51f)) {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.Clear(back);
            using (StringFormat left = new StringFormat(StringFormat.GenericTypographic), right = new StringFormat(StringFormat.GenericTypographic)) {
                left.FormatFlags |= StringFormatFlags.NoWrap; left.Trimming = StringTrimming.EllipsisCharacter; left.LineAlignment = right.LineAlignment = StringAlignment.Center; right.Alignment = StringAlignment.Far; right.FormatFlags |= StringFormatFlags.NoWrap;
                Action<string, Font, Color, float, float, float, float, StringFormat> put = delegate(string s, Font f, Color c, float x, float y, float w, float h, StringFormat sf) { using (SolidBrush b = new SolidBrush(c)) g.DrawString(s, f, b, new RectangleF(x, y, w, h), sf); };
                put("Believer Tweaks", brand, white, 64, 44, 500, 40, left); put(game + ", before and after", small, dim, 636, 44, 500, 40, right);
                bool drop = FpsWay < 0 || LowWay < 0; put(Headline, head, drop ? amber : FpsWay > 0 || LowWay > 0 ? green : white, 60, 108, 1080, 110, left);
                string[] cap = { "Average FPS", "1% low", "0.1% low" }; double[] a = { Fps0, Low0, Tiny0 }, z = { Fps1, Low1, Tiny1 }; int[] way = { FpsWay, LowWay, TinyWay }; int rows = HasTiny ? 3 : 2; double max = Math.Max(1, a.Take(rows).Concat(z.Take(rows)).Max()); float step = rows == 3 ? 88 : 120, top = rows == 3 ? 240 : 250;
                for (int i = 0; i < rows; i++) {
                    float y = top + i * step, x = 250, full = 590, wa = (float)(full * a[i] / max), wz = (float)(full * z[i] / max); Color c = way[i] > 0 ? green : way[i] < 0 ? amber : Color.FromArgb(190, 194, 200);
                    put(cap[i], label, white, 64, y, 180, 64, left);
                    Action<Color, float, float> bar = delegate(Color bc, float by, float bw) { using (GraphicsPath gp = G.RR(new Rectangle((int)x, (int)by, Math.Max(14, (int)bw), 22), 7)) using (SolidBrush b = new SolidBrush(bc)) g.FillPath(b, gp); }; bar(grey, y + 6, wa); bar(c, y + 34, wz);
                    put(a[i].ToString("0", CultureInfo.InvariantCulture), num, dim, x + wa + 14, y + 4, 90, 28, left); put(z[i].ToString("0", CultureInfo.InvariantCulture), num, white, x + wz + 14, y + 32, 90, 28, left);
                    put(way[i] == 0 ? "same" : P(Pc(a[i], z[i])), change, way[i] == 0 ? dim : c, 960, y, 176, 64, right);
                }
                using (Pen p = new Pen(line, 1)) g.DrawLine(p, 64, 522, 1136, 522);
                string pc = string.Join(", ", new[] { gpu, cpu }.Where(s => !string.IsNullOrEmpty(s)).ToArray()); put(pc, small, white, 64, 534, 1072, 32, left);
                put(Before + " runs before, " + After + " after. Other PCs can differ.", small, dim, 64, 568, 760, 32, left); put("believertweaks.com", small, green, 836, 568, 300, 32, right);
            }
        }
        return bmp;
    }
}

// 3.3.3: what one tweak did on this PC, from the Benchmark history (shown on its card and in its details, TweakList.cs).
// Runs of one length are cut into blocks of the same settings. Two blocks in a row where the tweak was off in the first and on
// in the second are a test of it; all runs with those two sets of settings are compared like the report does. If more than
// this tweak changed between them, the result belongs to the group and the card says so.
class TweakProof {
    public FpsVerdict V; public int Others, Secs;
    bool Up { get { return V.FpsWay > 0 || V.LowWay > 0; } }
    bool Down { get { return V.FpsWay < 0 || V.LowWay < 0; } }
    string Pc { get { return V.FpsWay != 0 ? V.AvgPc + " FPS" : V.LowPc + " 1% LOW"; } }
    public string Pill { get {
        if (!V.Ready) return V.Before >= FpsVerdict.Need ? "MEASURING " + Math.Min(V.After, FpsVerdict.Need) + "/" + FpsVerdict.Need : "TOO FEW RUNS";
        if (Up && Down) return "MIXED RESULT";
        if (!Up && !Down) return "NO CLEAR GAIN";
        if (Others > 0) return "GROUP " + Pc;
        return (Up ? "PROVEN " : "SLOWER ") + Pc;
    } }
    public Color Tint { get {
        if (!V.Ready) return V.Before >= FpsVerdict.Need ? Theme.Ice : Theme.Dim;
        return Down ? Theme.Warn : Up ? Theme.Good : Theme.Dim;
    } }
    // The badge (ProofBadge): the change in bold ("+8% FPS", empty when there is none to show), then a short word.
    public string Main { get { return V.Ready && (Up != Down) ? Pc : ""; } }
    public string Tag { get {
        string p = Pill, m = Main; if (m.Length == 0 || !p.EndsWith(m)) return p;
        return Others > 0 ? "WITH OTHERS" : p.Substring(0, p.Length - m.Length).Trim();
    } }
    public int Trend { get { return !V.Ready || Up == Down ? 0 : Up ? 1 : -1; } }
    public string Text { get {
        string runs = V.Before + (V.Before == 1 ? " run" : " runs") + " before it was on and " + V.After + " after, " + Secs + " s each.";
        if (!V.Ready) {
            if (V.Before < FpsVerdict.Need) return runs + " That is too few to tell it from chance. Next time: record 3 runs, switch only this on, then record 3 more.";
            return runs + " Record " + (FpsVerdict.Need - V.After) + " more with the same replay and settings to finish the test.";
        }
        string s = runs + " ";  // the numbers are in the bars above (CompareRows)
        if (Up && Down) s += "One number went up and the other went down, both beyond the spread.";
        else if (Up) s += "The gain is bigger than the spread between runs, so it is most likely not chance.";
        else if (Down) s += "The drop is bigger than the spread between runs. Switch it off and measure again.";
        else s += "That is within the normal spread between runs: no clear difference on this PC.";
        if (Others > 0) s += "\n" + Others + (Others == 1 ? " other setting" : " other settings") + " changed between these runs too, so this is the result of the group, not of this tweak alone.";
        return s;
    } }
}

partial class MainForm {
    // 3.3.3: the report. The verdict, how many runs are in (RunDots) and, for each number, a bar before and a bar after
    // (CompareRows). The frames of the last run before are drawn into the page's frame-time chart (BenchPage.cs), so there is one chart.
    Label vdTitle, vdText; LinkText vdFile; Button vdSave; FpsVerdict verdict; RunDots vdDots; CompareRows vdRows;
    const int VerdictH = 246;
    int AddVerdictCard(Panel p, int y) {
        RoundPanel c = Card(24, y, 742, VerdictH); p.Controls.Add(c);
        IconBox ib = new IconBox("lab"); ib.Tint = Tints.Page("latency"); ib.Location = new Point(20, 20); c.Controls.Add(ib);
        vdTitle = Lbl(c, "Did it help?", Theme.Head, Theme.Text, 68, 16, 440, 24);
        vdText = Lbl(c, "", Theme.Small, Theme.Dim, 68, 44, 440, 36);
        vdSave = Btn(c, "Copy picture", false, 742 - 20 - 150, 14, 150, delegate { CopyVerdict(); }); vdSave.Height = 34; vdSave.Visible = false; navTip.SetToolTip(vdSave, "Paste it into Discord with Ctrl + V. It shows your graphics card and processor, no names.");
        vdFile = new LinkText(); vdFile.Text = "Save as a file"; vdFile.Font = Theme.Link; vdFile.ForeColor = Theme.Dim; vdFile.Cursor = Cursors.Hand; vdFile.TextAlign = ContentAlignment.MiddleRight; vdFile.SetBounds(742 - 20 - 150, 53, 150, 20); vdFile.Click += delegate { SaveVerdict(); }; vdFile.Visible = false; c.Controls.Add(vdFile); Fluid.Set(vdFile, "R");
        vdDots = new RunDots(); vdDots.SetBounds(742 - 20 - 220, 30, 220, 20); c.Controls.Add(vdDots);
        Panel sep = new Panel(); sep.BackColor = Theme.Border; sep.SetBounds(20, 84, 702, 1); c.Controls.Add(sep);
        vdRows = new CompareRows(); vdRows.SetBounds(20, 96, 702, CompareRows.HeightFor(3)); c.Controls.Add(vdRows);
        return y + VerdictH;
    }
    static FpsVerdict CompareBenchRuns(List<BenchRun> runs) {
        var profiles = runs.Select(r => r.Profile).Distinct().ToList();
        return FpsVerdict.Of(runs.Select(r => new double[] { profiles.IndexOf(r.Profile), r.Fps, r.Low1, r.Low01 }).ToList());
    }
    void ShowVerdict(List<BenchRun> runs) {
        if (vdTitle == null) return;
        FpsVerdict v = verdict = CompareBenchRuns(runs);
        vdTitle.Text = v.Title; vdTitle.ForeColor = v.Tint; vdText.Text = v.Text; vdSave.Visible = vdFile.Visible = v.Ready;
        vdDots.Visible = !v.Ready; vdDots.Set(v.Before, v.Same ? 0 : v.After);
        vdRows.Set(CompareRows.Of(v, true));
        // the last run before, under the last run in the frame-time chart (benchmark_last.txt is that last run)
        List<double> fa = null;
        if (runs.Count > 0 && !v.Same) fa = BenchLoadFrames(BenchFramesFor(runs[0].Profile, runs[0].Secs, runs[0].Game));
        if (benchChart == null) return;
        benchChart.SetBefore(fa);
        benchLegend.Text = fa != null && fa.Count > 1 ? "Grey: your last run before the change. Lower is better." : "Lower and flatter is better. Red marks are stutters.";
    }

    // What one tweak did on this PC (see TweakProof). null: never measured off and then on, or the runs are from before 3.3.3.
    internal static TweakProof ProofOf(string id, List<BenchRun> all, Dictionary<string, HashSet<string>> ids) {
        TweakProof best = null; DateTime bestWhen = DateTime.MinValue;
        foreach (IGrouping<string, BenchRun> kind in all.Where(r => r.Profile != null).GroupBy(r => r.Secs + "," + r.Game).ToList()) {  // one length in one game
            List<BenchRun> runs = kind.ToList(); int secs = runs[0].Secs;
            List<string> blocks = new List<string>();  // the settings of each block of runs in a row
            foreach (BenchRun r in runs) if (blocks.Count == 0 || blocks[blocks.Count - 1] != r.Profile) blocks.Add(r.Profile);
            for (int k = blocks.Count - 1; k >= 1; k--) {
                HashSet<string> a, b; string pa = blocks[k - 1], pb = blocks[k];
                if (pa == pb || !ids.TryGetValue(pa, out a) || !ids.TryGetValue(pb, out b) || a.Contains(id) || !b.Contains(id)) continue;
                List<BenchRun> before = runs.Where(r => r.Profile == pa).ToList(), after = runs.Where(r => r.Profile == pb).ToList();
                DateTime when = after[after.Count - 1].When;
                if (best == null || when > bestWhen) {
                    TweakProof t = new TweakProof(); t.Secs = secs;
                    t.Others = a.Count(x => !b.Contains(x)) + b.Count(x => !a.Contains(x)) - 1;
                    t.V = FpsVerdict.Of(before.Select(r => new double[] { 0, r.Fps, r.Low1, r.Low01 }).Concat(after.Select(r => new double[] { 1, r.Fps, r.Low1, r.Low01 })).ToList());
                    best = t; bestWhen = when;
                }
                break;  // the latest test of this length
            }
        }
        return best;
    }
    void CopyVerdict() {
        if (verdict == null || !verdict.Ready) return;
        try { using (Bitmap b = verdict.Picture(hw.Gpu ?? "", hw.Cpu ?? "", play.Name)) Clipboard.SetImage(b); SetStatus("Copied. Paste it into Discord with Ctrl + V."); } catch (Exception ex) { SetStatus("Error: " + ex.Message); }
    }
    void SaveVerdict() {
        if (verdict == null || !verdict.Ready) return;
        using (SaveFileDialog d = new SaveFileDialog()) {
            d.Filter = "PNG (*.png)|*.png"; d.FileName = "Believer_result.png"; d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try { using (Bitmap b = verdict.Picture(hw.Gpu ?? "", hw.Cpu ?? "", play.Name)) b.Save(d.FileName, ImageFormat.Png); SetStatus("Saved: your result as a picture."); } catch (Exception ex) { SetStatus("Error: " + ex.Message); }
        }
    }
}

// Before and after as pairs of bars (3.3.3), the same on the Benchmark report and in a tweak's details. For each number: a grey
// bar for the runs before and a mint one for the runs after, both from zero so their lengths are honest, and the change on the right
// (mint when it is bigger than the spread between runs, amber when it is a drop, grey when it can't be told from chance).
class CompareRows : Control {
    public class Row { public string Name, Note, Delta; public double A, B; public bool HasA, HasB; public Color Tint; }
    public const int Head = 22, RowH = 38;
    public static int HeightFor(int rows) { return Head + rows * RowH; }
    List<Row> rows = new List<Row>();
    public string NameA = "Before", NameB = "After", NoB = "after: record runs with your change";  // Smart Lab also compares "without" and "with"
    public CompareRows() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); }
    public void Set(List<Row> r) { rows = r ?? new List<Row>(); Invalidate(); }
    static Color BarA { get { return Anim.Mix(Theme.CardHi, Theme.Dim, 0.45f); } }

    // The rows of a comparison: average FPS, 1 % low and, when the runs have it (or always, for the report), 0.1 % low.
    public static List<Row> Of(FpsVerdict v, bool allThree) {
        string[] name = { "AVERAGE FPS", "1% LOW", "0.1% LOW" };
        double[] a = { v.Fps0, v.Low0, v.Tiny0 }, b = { v.Fps1, v.Low1, v.Tiny1 }, sd = { v.FpsSpread, v.LowSpread, v.TinySpread };
        int[] way = { v.FpsWay, v.LowWay, v.TinyWay }; string[] pc = { v.AvgPc, v.LowPc, v.TinyPc };
        List<Row> l = new List<Row>();
        for (int i = 0; i < 3; i++) {
            bool has = i < 2 || v.HasTiny; if (!has && !allThree) continue;
            Row r = new Row(); r.Name = name[i]; r.Tint = Theme.Dim;
            r.HasA = has && v.Before > 0; r.A = a[i]; r.HasB = has && !v.Same && v.After > 0; r.B = b[i];
            r.Delta = r.HasA && r.HasB ? pc[i] : "";
            if (!has && v.Before > 0) r.Note = "not in older runs";
            else if (v.Ready) { r.Note = "spread \u00B1" + Math.Max(1, sd[i]).ToString("0", CultureInfo.InvariantCulture) + " FPS"; r.Tint = way[i] > 0 ? Theme.Good : way[i] < 0 ? Theme.Warn : Theme.Dim; }
            else if (r.HasB) r.Note = "not final yet";
            else r.Note = "";
            l.Add(r);
        }
        return l;
    }

    static void Caps(Graphics g, string s, int x, int y, Color c) {
        TextRenderer.DrawText(g, G.Say(s), Theme.Caps, new Point(x, y), c, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        const int x0 = 132, valW = 44; int x1 = Width - 96, barMax = Math.Max(40, x1 - x0 - valW - 8);
        // the legend over the bars
        int lx = x0;
        foreach (KeyValuePair<string, Color> k in new[] { new KeyValuePair<string, Color>(NameA, BarA), new KeyValuePair<string, Color>(NameB, Theme.Accent) }) {
            using (SolidBrush b = new SolidBrush(k.Value)) using (GraphicsPath gp = G.RR(new Rectangle(lx, 5, 14, 7), 3)) g.FillPath(b, gp);
            lx += 20; TextRenderer.DrawText(g, k.Key, Theme.Small, new Point(lx, 1), Theme.Dim, TextFormatFlags.NoPadding); lx += TextRenderer.MeasureText(g, k.Key, Theme.Small, Size.Empty, TextFormatFlags.NoPadding).Width + 18;
        }
        TextRenderer.DrawText(g, "Change", Theme.Caps, new Rectangle(x1, 2, Width - x1, 14), Theme.Dim, TextFormatFlags.Right | TextFormatFlags.NoPadding);
        if (rows.Count == 0 || rows.All(r => !r.HasA)) {
            TextRenderer.DrawText(g, "Your numbers before and after a change appear here, once there are runs.", Theme.Small, new Rectangle(0, Head, Width, Height - Head), Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        for (int i = 0; i < rows.Count; i++) {
            Row r = rows[i]; int y = Head + i * RowH;
            if (i > 0) using (Pen sp = new Pen(Theme.Border)) g.DrawLine(sp, 0, y, Width, y);
            Caps(g, r.Name, 0, y + 8, Theme.Dim);
            if (!string.IsNullOrEmpty(r.Note)) TextRenderer.DrawText(g, r.Note, Theme.Small, new Rectangle(0, y + 20, x0 - 10, 16), r.Tint == Theme.Dim ? Theme.Dim : r.Tint, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            double max = Math.Max(r.HasA ? r.A : 0, r.HasB ? r.B : 0); if (max <= 0) max = 1;
            Action<bool, double, int, Color, Font, Color, string> bar = delegate(bool has, double v, int by, Color fill, Font f, Color tc, string empty) {
                if (!has) { TextRenderer.DrawText(g, empty, Theme.Small, new Point(x0, by - 4), Theme.Dim, TextFormatFlags.NoPadding); return; }
                int w = Math.Max(6, (int)Math.Round(v / max * barMax));
                using (SolidBrush b = new SolidBrush(fill)) using (GraphicsPath gp = G.RR(new Rectangle(x0, by, w, 8), 4)) g.FillPath(b, gp);
                TextRenderer.DrawText(g, v.ToString("0", CultureInfo.InvariantCulture), f, new Point(x0 + w + 8, by - 5), tc, TextFormatFlags.NoPadding);
            };
            bar(r.HasA, r.A, y + 8, BarA, Theme.Small, Theme.Dim, "no runs yet");
            bar(r.HasB, r.B, y + 22, Theme.Accent, Theme.Bold, Theme.Text, NoB);
            if (!string.IsNullOrEmpty(r.Delta)) TextRenderer.DrawText(g, r.Delta, Theme.Head, new Rectangle(x1, y + 2, Width - x1, RowH - 4), r.Tint, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}

// How many runs are in, as dots: three before and three after are needed for a verdict.
class RunDots : Control {
    int before, after;
    public RunDots() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); }
    public void Set(int b, int a) { before = b; after = a; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        int x = Width;  // right-aligned: AFTER and its dots last
        foreach (KeyValuePair<string, int> k in new[] { new KeyValuePair<string, int>("AFTER", after), new KeyValuePair<string, int>("BEFORE", before) }) {
            for (int i = FpsVerdict.Need - 1; i >= 0; i--) {
                x -= 12; Rectangle d = new Rectangle(x, Height / 2 - 4, 8, 8);
                if (i < k.Value) using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, d);
                else using (Pen p = new Pen(Anim.Mix(Theme.Card, Theme.Dim, 0.7f), 1.4f)) g.DrawEllipse(p, d);
            }
            int w = CapsLabel.TextWidth(k.Key, Theme.Caps); x -= w + 4;
            TextRenderer.DrawText(g, G.Say(k.Key), Theme.Caps, new Point(x, Height / 2 - 7), Theme.Dim, TextFormatFlags.NoPadding);
            x -= 18;
        }
    }
}

// The measured result on a tweak card and in its details (3.3.3): a small trend mark, the change in bold and a short word.
class ProofBadge : PillLabel {
    static readonly Font Strong = StrongFont();
    static Font StrongFont() { return Fonts.Poppins("SemiBold", 8.5f); }  // 3.3.3
    public string Big = "", Word = ""; public int Trend;
    public ProofBadge() { UseMnemonic = false; }
    public void Set(string main, string tag, int trend, Color c) {
        Big = main ?? ""; Word = tag ?? ""; Trend = trend; ForeColor = c; Text = (Big + " " + Word).Trim();  // Text: for screen readers
        int w = 18 + (Big.Length > 0 ? TextRenderer.MeasureText(Big, Strong, Size.Empty, TextFormatFlags.NoPadding).Width + 6 : 0) + TextRenderer.MeasureText(G.Say(Word), Theme.Caps, Size.Empty, TextFormatFlags.NoPadding).Width + 3;
        Size = new Size(w, 22); Invalidate();  // as tall as the other chips of a card (IconChip)
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        // three little bars: rising, falling or level
        float[] h = Trend > 0 ? new float[] { 4, 7, 10 } : Trend < 0 ? new float[] { 10, 7, 4 } : new float[] { 5, 5, 5 };
        using (SolidBrush b = new SolidBrush(ForeColor)) for (int i = 0; i < 3; i++) g.FillRectangle(b, 1 + i * 4, 16 - h[i], 2.6f, h[i]);
        int x = 18;
        if (Big.Length > 0) { TextRenderer.DrawText(g, Big, Strong, new Rectangle(x, 0, Width - x, Height), ForeColor, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine); x += TextRenderer.MeasureText(Big, Strong, Size.Empty, TextFormatFlags.NoPadding).Width + 6; }
        TextRenderer.DrawText(g, G.Say(Word), Theme.Caps, new Rectangle(x, 0, Width - x, Height), Big.Length > 0 ? Anim.Mix(ForeColor, Theme.Dim, 0.45f) : ForeColor, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}
