// Benchmark: real FPS in Fortnite, before and after changes. Frame times come from FrameCapture (Windows DXGI events),
// so nothing touches the game. A run = 10 s countdown to switch to the game, then 30/60/120 s of recording with a sound
// at the start and the end. Results (average FPS, 1 % and 0.1 % lows, stutters) are kept in a history and compared
// with the first run, which is the baseline.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class MainForm {
    const string FnProcess = "FortniteClient-Win64-Shipping";
    FrameCapture bench; Timer benchTimer; int benchPhase; DateTime benchT0; int benchSecs = 60; Process benchProc;
    Label benchStatus, benchBig, benchBigCap; Button benchBtn; ComboBox benchDur; MiniBar benchBar;
    Label[] bVal = new Label[4], bDelta = new Label[4]; FrameChart benchChart; RoundPanel benchHist; Panel benchPage; Label benchLegend;

    internal class BenchRun { public string Profile; public DateTime When; public double Fps, Low1, Low01, P99; public int Stutters, Frames, TweaksOn, Secs; }
    static string BenchFile { get { return Path.Combine(Store.Dir, "benchmark.csv"); } }
    static string BenchFramesFile { get { return Path.Combine(Store.Dir, "benchmark_last.txt"); } }
    // 3.3.3: the frames of the last run of each set of settings and length (for the before/after chart), and which tweaks
    // each set of settings had on (for the measured result on each tweak card). Only hashes and tweak ids, nothing personal.
    internal static string BenchFramesFor(string profile, int secs) { return profile == null || profile.Length < 16 ? "" : Path.Combine(Store.Dir, "bench_frames_" + profile.Substring(0, 16) + "_" + secs + ".txt"); }
    internal static string BenchIdsFile { get { return Path.Combine(Store.Dir, "benchmark_ids.txt"); } }
    internal static Dictionary<string, HashSet<string>> BenchIdsLoad() {
        Dictionary<string, HashSet<string>> d = new Dictionary<string, HashSet<string>>();
        try {
            if (File.Exists(BenchIdsFile)) foreach (string line in File.ReadAllLines(BenchIdsFile)) {
                string[] p = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0 || !System.Text.RegularExpressions.Regex.IsMatch(p[0], "^[0-9A-F]{64}$")) continue;
                d[p[0]] = new HashSet<string>(p.Skip(1));
            }
        } catch { }
        return d;
    }
    internal static void BenchIdsSave(string profile, IEnumerable<string> ids) {
        if (BenchIdsLoad().ContainsKey(profile)) return;
        Directory.CreateDirectory(Store.Dir);
        File.AppendAllText(BenchIdsFile, profile + " " + string.Join(" ", ids.Where(x => x.IndexOf(' ') < 0).ToArray()) + "\r\n");
    }
    static void BenchFramesSave(string profile, int secs, List<double> frames) {
        string text = string.Join(",", frames.Select(x => x.ToString("0.###", Inv)).ToArray());
        File.WriteAllText(BenchFramesFile, text);
        string f = BenchFramesFor(profile, secs); if (f.Length == 0) return;
        File.WriteAllText(f, text);
        try {  // keep the newest 12
            foreach (FileInfo old in new DirectoryInfo(Store.Dir).GetFiles("bench_frames_*.txt").OrderByDescending(x => x.LastWriteTimeUtc).Skip(12)) old.Delete();
        } catch { }
    }
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    static List<BenchRun> BenchLoad() {
        List<BenchRun> r = new List<BenchRun>();
        try {
            if (!File.Exists(BenchFile)) return r;
            foreach (string line in File.ReadAllLines(BenchFile)) {
                string[] p = line.Split(','); if (p.Length < 9) continue;
                BenchRun b = new BenchRun();
                b.When = DateTime.ParseExact(p[0], "s", Inv); b.Fps = double.Parse(p[1], Inv); b.Low1 = double.Parse(p[2], Inv); b.Low01 = double.Parse(p[3], Inv);
                b.P99 = double.Parse(p[4], Inv); b.Stutters = int.Parse(p[5]); b.Frames = int.Parse(p[6]); b.TweaksOn = int.Parse(p[7]); b.Secs = int.Parse(p[8]);
                if (p.Length >= 10 && System.Text.RegularExpressions.Regex.IsMatch(p[9], "^[0-9A-F]{64}$")) b.Profile = p[9];
                r.Add(b);
            }
        } catch { }
        return r;
    }
    static void BenchAdd(BenchRun b) {
        Directory.CreateDirectory(Store.Dir);
        File.AppendAllText(BenchFile, string.Format(Inv, "{0:s},{1:0.0},{2:0.0},{3:0.0},{4:0.00},{5},{6},{7},{8},{9}\r\n", b.When, b.Fps, b.Low1, b.Low01, b.P99, b.Stutters, b.Frames, b.TweaksOn, b.Secs, b.Profile));
    }
    static List<double> BenchLoadFrames() { return BenchLoadFrames(BenchFramesFile); }
    static List<double> BenchLoadFrames(string file) {
        List<double> f = new List<double>();
        try { if (file.Length > 0 && File.Exists(file)) foreach (string s in File.ReadAllText(file).Split(',')) { double d; if (double.TryParse(s, NumberStyles.Float, Inv, out d)) f.Add(d); } } catch { }
        return f;
    }
    internal static string BenchProfile(IEnumerable<string> ids) {
        string text = string.Join("\n", ids.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        using (var hash = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).Replace("-", "");
    }

    // Older rows have no profile identity. Keep them in history only.
    static List<BenchRun> Comparable(List<BenchRun> runs) {
        BenchRun last = runs.LastOrDefault();
        if (last == null || last.Profile == null) return new List<BenchRun>();
        return runs.Where(r => r.Profile != null && r.Secs == last.Secs).ToList();
    }

void BuildBench() {
        Panel p = NewPage("Benchmark", "Your real FPS in Fortnite, before and after tweaks.");
        benchPage = p;
        RoundPanel h = Card(24, 92, 742, 166); h.Hero = true; h.Tint = Tints.Page("bench"); p.Controls.Add(h);
        IconBox ib = new IconBox("bench"); ib.Tint = Theme.Ice; ib.BackColor = Color.Transparent; ib.SetBounds(22, 22, 48, 48); h.Controls.Add(ib);
        Lbl(h, "Measure your FPS", new Font(Theme.Title.FontFamily, 16.5f, FontStyle.Regular), Theme.Text, 84, 18, 470, 32);
        Lbl(h, "Open the same replay or Creative island each time, press Start and switch to the game. A sound marks the start and the end.", Theme.Small, Theme.Dim, 86, 52, 440, 36);
        benchDur = Combo(h, 84, 116, 110, new string[] { "30 s", "60 s", "120 s" }); benchDur.SelectedIndex = 1;
        benchBtn = Btn(h, "Start", true, 204, 112, 140, delegate { BenchClick(); }); benchBtn.Height = 38;
        benchStatus = Lbl(h, "Fortnite must be running.", Theme.Small, Theme.Dim, 356, 122, 230, 18);
        benchBar = new MiniBar(); benchBar.SetBounds(86, 156, 258, 4); benchBar.Fill = Theme.Good; benchBar.Visible = false; h.Controls.Add(benchBar);
        benchBig = Lbl(h, "—", Theme.Huge, Theme.Text, 560, 26, 160, 54); benchBig.TextAlign = ContentAlignment.MiddleRight;
        benchBigCap = Lbl(h, "AVERAGE FPS", Theme.Caps, Theme.Dim, 560, 82, 160, 16); benchBigCap.TextAlign = ContentAlignment.MiddleRight;

        string[] cap = { "AVERAGE FPS", "1% LOW", "0.1% LOW", "STUTTERS" };
        for (int i = 0; i < 4; i++) {
            RoundPanel t = Card(24 + i * 188, 272, 178, 100); p.Controls.Add(t);
            CapsLabel cl = new CapsLabel(cap[i]); cl.SetBounds(16, 16, 150, 16); t.Controls.Add(cl);
            bVal[i] = Lbl(t, "—", Theme.Big, Theme.Text, 13, 34, 160, 34);
            bDelta[i] = Lbl(t, "", Theme.Small, Theme.Dim, 16, 72, 156, 18);
        }
        int cy = AddVerdictCard(p, 386) + 14;  // Verdict.cs
        RoundPanel ch = Card(24, cy, 742, 176); p.Controls.Add(ch);
        CapsLabel cc = new CapsLabel("FRAME TIMES OF THE LAST RUN"); cc.SetBounds(18, 16, 260, 16); ch.Controls.Add(cc);
        Label lg = benchLegend = Lbl(ch, "Lower and flatter is better. Red marks are stutters.", Theme.Small, Theme.Dim, 280, 14, 444, 18); lg.TextAlign = ContentAlignment.MiddleRight;
        benchChart = new FrameChart(); benchChart.SetBounds(16, 40, 710, 124); ch.Controls.Add(benchChart);
        benchHist = Card(24, cy + 190, 742, 80); p.Controls.Add(benchHist);
        benchTimer = new Timer(); benchTimer.Interval = 250; benchTimer.Tick += delegate { BenchTick(); };
        FormClosed += delegate { if (bench != null) { bench.Dispose(); bench = null; } };
        BenchShow();
    }

    void BenchClick() {
        if (benchPhase != 0) { BenchStop("Benchmark cancelled."); return; }
        string name = Environment.GetEnvironmentVariable("BT_BENCH_PROCESS");  // developer override, to test on any DirectX app
        if (string.IsNullOrEmpty(name)) name = FnProcess;
        Process[] ps = Process.GetProcessesByName(name);
        if (ps.Length == 0) { benchStatus.ForeColor = Theme.Warn; benchStatus.Text = "Start Fortnite first, then press Start."; return; }
        benchProc = ps[0];
        bench = new FrameCapture(ps.Select(x => x.Id));
        if (!bench.Start()) { benchStatus.ForeColor = Theme.Bad; benchStatus.Text = bench.Error; bench = null; return; }
        benchSecs = benchDur.SelectedIndex == 0 ? 30 : benchDur.SelectedIndex == 2 ? 120 : 60;
        benchPhase = 1; benchT0 = DateTime.UtcNow; benchBtn.Text = "Cancel"; benchDur.Enabled = false;
        benchBar.Val = 0; benchBar.Visible = true; benchBigCap.Text = "LIVE FPS"; benchStatus.ForeColor = Theme.Text;
        benchTimer.Start(); BenchTick();
    }

    void BenchTick() {
        if (bench == null) return;
        double el = (DateTime.UtcNow - benchT0).TotalSeconds; double live = bench.LiveFps();
        benchBig.Text = live > 0 ? ((int)Math.Round(live)).ToString() : "—";
        bool gone; try { gone = benchProc.HasExited; } catch { gone = false; }
        if (gone) { BenchStop("Fortnite closed during the run. Nothing was saved."); return; }
        if (benchPhase == 1) {
            int left = (int)Math.Ceiling(10 - el);
            benchStatus.Text = live > 0 ? "Recording starts in " + left + " s" : "Switch to the game: starts in " + left + " s";
            benchBar.Val = (float)(el * 10);
            if (el >= 10) {
                bench.BeginRecording();
                benchPhase = 2; benchT0 = DateTime.UtcNow; benchBar.Fill = Theme.Ice;
                System.Media.SystemSounds.Asterisk.Play();
            }
            return;
        }
        int rem = (int)Math.Ceiling(benchSecs - el);
        benchStatus.Text = "Recording: " + Math.Max(0, rem) + " s left";
        benchBar.Val = (float)(el / benchSecs * 100);
        if (el >= benchSecs) BenchFinish();
    }

    void BenchFinish() {
        bool gap;
        List<double> frames = bench.Frames(out gap);
        BenchReset();
        System.Media.SystemSounds.Asterisk.Play();
        Meas m = Lab.FromFrames(frames);
        if (m.Ok && (gap || Math.Abs(frames.Sum() - benchSecs * 1000.0) > benchSecs * 50.0)) {
            m.Ok = false; m.Error = "incomplete capture. Try again.";
        }
        if (!m.Ok) {
            benchStatus.ForeColor = Theme.Warn; benchStatus.Text = "Not saved: " + m.Error;
            return;
        }
        BenchRun b = new BenchRun(); b.When = DateTime.Now; b.Fps = m.Fps; b.Low1 = m.Low1; b.Low01 = m.Low01; b.P99 = m.P99;
        b.Stutters = m.Stutters; b.Frames = m.Frames; b.Secs = benchSecs;
        var state = Store.Load(Store.StateFile);
        var ids = Tweaks.Everything.Where(t => state.ContainsKey(t.Id)).Select(t => t.Id).Distinct().ToList();
        b.TweaksOn = ids.Count; b.Profile = BenchProfile(ids);
        try {
            BenchAdd(b);
            BenchFramesSave(b.Profile, b.Secs, frames);
            try { BenchIdsSave(b.Profile, ids); } catch { }  // only the per-tweak result needs it
        } catch (Exception ex) {
            benchStatus.ForeColor = Theme.Bad; benchStatus.Text = "Save failed."; SetStatus("Error: could not save the benchmark — " + ex.Message);
            return;
        }
        benchStatus.ForeColor = Theme.Good; benchStatus.Text = "Done. Results saved.";
        BenchShow();
        SetStatus(string.Format(Inv, "Saved: benchmark {0:0} FPS average, {1:0} FPS 1% low.", b.Fps, b.Low1));
    }

    // Records two short real runs of a process with the same code path as the page (capture, statistics, saving). Developer use only.
    internal static void DevBenchSample(string process, string report) {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int run = 0; run < 2; run++) {
            Process[] ps = Process.GetProcessesByName(process);
            if (ps.Length == 0) { sb.AppendLine("process not running: " + process); break; }
            FrameCapture fc = new FrameCapture(ps.Select(x => x.Id));
            if (!fc.Start()) { sb.AppendLine("start failed: " + fc.Error); break; }
            System.Threading.Thread.Sleep(15000);
            List<double> frames = fc.Frames(); fc.Dispose();
            Meas m = Lab.FromFrames(frames);
            sb.AppendLine("run " + (run + 1) + ": " + m.Summary());
            if (!m.Ok) continue;
            BenchRun b = new BenchRun(); b.When = DateTime.Now.AddMinutes(run - 30); b.Fps = m.Fps; b.Low1 = m.Low1; b.Low01 = m.Low01; b.P99 = m.P99;
            b.Stutters = m.Stutters; b.Frames = m.Frames; b.TweaksOn = run * 7; b.Secs = 15;
            BenchAdd(b); File.WriteAllText(BenchFramesFile, string.Join(",", frames.Select(x => x.ToString("0.###", Inv)).ToArray()));
        }
        File.WriteAllText(report, sb.ToString());
    }

    // Screenshots only (DevShots.cs): three runs before and three after the first tweak of the main tweak page, in the temporary
    // data folder, so the report, the measured card and the details can be looked at. Made-up numbers; never on the website.
    internal Tweak DevProofData() {
        int pi = Array.IndexOf(navKeys, Edition.IsFree ? "tweaks" : "fps"); if (pi < 0) return null;
        Tweak tw = null;
        foreach (KeyValuePair<Tweak, TweakCard> k in proofCards) {
            if (k.Value.IsDisposed) continue;
            Control c = k.Value; while (c != null && c != pages[pi]) c = c.Parent;
            if (c != null) { tw = k.Key; break; }
        }
        if (tw == null) return null;
        string p0 = BenchProfile(new string[0]), p1 = BenchProfile(new[] { tw.Id });
        double[] fps = { 140.2, 142.1, 141.0, 151.8, 152.6, 151.2 }, low = { 92, 94, 93, 99, 101, 100 }, tiny = { 61, 63, 62, 66, 67, 65 };
        Random rnd = new Random(7);
        for (int i = 0; i < 6; i++) {
            BenchRun b = new BenchRun(); b.When = DateTime.Now.AddMinutes(i - 40); b.Fps = fps[i]; b.Low1 = low[i]; b.Low01 = tiny[i]; b.P99 = 1000 / low[i];
            b.Stutters = 2; b.Secs = 60; b.TweaksOn = i < 3 ? 0 : 1; b.Profile = i < 3 ? p0 : p1;
            List<double> fr = new List<double>(); double ms = 1000 / fps[i], sum = 0;
            while (sum < 60000) { double x = ms * (0.9 + 0.2 * rnd.NextDouble()) + (rnd.Next(400) == 0 ? ms * 1.8 : 0); fr.Add(x); sum += x; }
            b.Frames = fr.Count; BenchAdd(b); BenchFramesSave(b.Profile, b.Secs, fr); BenchIdsSave(b.Profile, i < 3 ? new string[0] : new[] { tw.Id });
        }
        BenchShow();  // the report, and through RefreshProofs the cards
        return tw;
    }

    void BenchStop(string why) {
        BenchReset(); benchStatus.ForeColor = Theme.Dim; benchStatus.Text = why; BenchShow();
    }
    void BenchReset() {
        benchTimer.Stop(); benchPhase = 0;
        if (bench != null) { bench.Dispose(); bench = null; }
        benchBtn.Text = "Start"; benchDur.Enabled = true; benchBar.Visible = false; benchBar.Fill = Theme.Good; benchBigCap.Text = "AVERAGE FPS";
    }

    // Shows the last run, its change against the first run (the baseline), the frame-time chart and the history.
    void BenchShow() { Design(benchPage, BenchShowNow); }
    void BenchShowNow() {
        List<BenchRun> runs = BenchLoad();
        var matched = Comparable(runs);
        BenchRun last = runs.Count > 0 ? runs[runs.Count - 1] : null, first = matched.Count > 1 ? matched[0] : null;
        benchBig.Text = last != null ? ((int)Math.Round(last.Fps)).ToString() : "—";
        double[] now = last == null ? null : new double[] { last.Fps, last.Low1, last.Low01, last.Stutters };
        double[] was = first == null ? null : new double[] { first.Fps, first.Low1, first.Low01, first.Stutters };
        for (int i = 0; i < 4; i++) {
            bVal[i].Text = now == null ? "—" : (i == 3 ? ((int)now[i]).ToString() : now[i].ToString("0", Inv));
            if (now == null) { bDelta[i].Text = ""; continue; }
            if (was == null) { bDelta[i].Text = last.Profile == null ? "History only" : "Baseline for " + last.Secs + " s"; bDelta[i].ForeColor = Theme.Dim; continue; }
            if (i == 3) {
                int d = (int)(now[3] - was[3]);
                bDelta[i].Text = d == 0 ? "Same as baseline" : (d < 0 ? d + " vs baseline" : "+" + d + " vs baseline");
                bDelta[i].ForeColor = d < 0 ? Theme.Good : d > 0 ? Theme.Warn : Theme.Dim;
            } else {
                double pc = was[i] > 0 ? (now[i] - was[i]) / was[i] * 100 : 0;
                bDelta[i].Text = Math.Abs(pc) < 1 ? "Same as baseline" : pc.ToString("+0;-0", Inv) + "% vs baseline";
                bDelta[i].ForeColor = pc >= 1 ? Theme.Good : pc <= -1 ? Theme.Warn : Theme.Dim;
            }
        }
        benchChart.SetFrames(last != null ? BenchLoadFrames() : new List<double>());
        ShowVerdict(matched); BuildBenchHistory(runs);
        RefreshProofs();  // TweakList.cs: the measured result on the tweak cards
    }

    void BuildBenchHistory(List<BenchRun> runs) {
        benchHist.SuspendLayout();
        foreach (Control c in benchHist.Controls.Cast<Control>().ToList()) { benchHist.Controls.Remove(c); c.Dispose(); }
        Lbl(benchHist, "History", Theme.Head, Theme.Text, 20, 14, 200, 24);
        if (runs.Count == 0) {
            Lbl(benchHist, "No runs yet. Your first run becomes the baseline that later runs are compared with.", Theme.Small, Theme.Dim, 20, 44, 700, 18);
            benchHist.Height = 80;
        } else {
            Chip clr = new Chip("Clear history", Theme.Dim, false); clr.Location = new Point(742 - 20 - clr.Width, 14); benchHist.Controls.Add(clr); Fluid.Set(clr, "R");
            clr.Click += delegate {
                if (Msg.Show(this, "Delete all benchmark results? The next run becomes the new baseline.", "Believer Tweaks", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                try {
                    File.Delete(BenchFile); File.Delete(BenchFramesFile); File.Delete(BenchIdsFile);
                    foreach (FileInfo fr in new DirectoryInfo(Store.Dir).GetFiles("bench_frames_*.txt")) fr.Delete();
                } catch { }
                BenchShow();
            };
            string[] hd = { "WHEN", "TWEAKS ON", "LENGTH", "AVERAGE", "1% LOW", "VS BASELINE" }; int[] hx = { 20, 190, 320, 420, 520, 620 };
            for (int k = 0; k < hd.Length; k++) { CapsLabel cl = new CapsLabel(hd[k]); cl.SetBounds(hx[k], 50, (k + 1 < hx.Length ? hx[k + 1] : 722) - hx[k] - 6, 16); benchHist.Controls.Add(cl); }
            int y = 74;
            List<BenchRun> show = Enumerable.Reverse(runs).Take(10).ToList();
            foreach (BenchRun r in show) {
                Panel sep = new Panel(); sep.SetBounds(20, y - 4, 702, 1); sep.BackColor = Theme.Border; benchHist.Controls.Add(sep);
                Lbl(benchHist, r.When.ToString("MMM d, HH:mm", Inv), Theme.Body, Theme.Text, 20, y + 2, 160, 20);
                Lbl(benchHist, r.TweaksOn.ToString(), Theme.Body, Theme.Text, 190, y + 2, 120, 20);
                Lbl(benchHist, r.Secs + " s", Theme.Body, Theme.Text, 320, y + 2, 90, 20);
                Lbl(benchHist, r.Fps.ToString("0", Inv) + " FPS", Theme.Body, Theme.Text, 420, y + 2, 100, 20);
                Lbl(benchHist, r.Low1.ToString("0", Inv) + " FPS", Theme.Body, Theme.Text, 520, y + 2, 100, 20);
                if (r.Profile == null) {
                    Lbl(benchHist, "legacy", Theme.Small, Theme.Dim, 620, y + 2, 100, 20);
                    y += 32; continue;
                }
                BenchRun first = runs.First(x => x.Profile != null && x.Secs == r.Secs);
                double pc = first.Fps > 0 ? (r.Fps - first.Fps) / first.Fps * 100 : 0;
                bool base0 = ReferenceEquals(r, first);
                Label dl = Lbl(benchHist, base0 ? "baseline" : (Math.Abs(pc) < 1 ? "same" : pc.ToString("+0;-0", Inv) + "%"), Theme.Bold, base0 ? Theme.Dim : pc >= 1 ? Theme.Good : pc <= -1 ? Theme.Warn : Theme.Dim, 620, y + 2, 100, 20);
                y += 32;
            }
            benchHist.Height = y + 10;
        }
        benchHist.ResumeLayout();
        Polish(benchHist);
        benchPage.AutoScrollMinSize = new Size(0, benchHist.Bottom + 16 - benchPage.AutoScrollPosition.Y);
    }
}

// Frame-time chart: for every pixel column the slowest and the average frame in that part of the run.
// Guide lines show the frame time of 60, 144 and 240 FPS; spikes over 2.5x the median are drawn in red.
// 3.3.3: with the last run before a change (SetBefore), its average is drawn as a grey line under this run's.
class FrameChart : Control {
    List<double> f = new List<double>(), before = new List<double>(); double median;
    public FrameChart() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
    public void SetFrames(List<double> frames) {
        f = frames ?? new List<double>();
        if (f.Count > 0) { List<double> s = new List<double>(f); s.Sort(); median = s[s.Count / 2]; } else median = 0;
        Invalidate();
    }
    public void SetBefore(List<double> frames) { before = frames ?? new List<double>(); Invalidate(); }
    // the average frame time of each pixel column, smoothed over about 1/60 of the run
    static double[] Smooth(List<double> fr, int cols) {
        double per = (double)fr.Count / cols; double[] v = new double[cols];
        for (int c = 0; c < cols; c++) {
            int i0 = (int)(c * per), i1 = Math.Min(fr.Count, Math.Max(i0 + 1, (int)((c + 1) * per))); double sum = 0;
            for (int i = i0; i < i1; i++) sum += fr[i];
            v[c] = sum / Math.Max(1, i1 - i0);
        }
        int k = Math.Max(1, cols / 120); double[] s = new double[cols];
        for (int c = 0; c < cols; c++) { double sum = 0; int n = 0; for (int j = Math.Max(0, c - k); j <= Math.Min(cols - 1, c + k); j++) { sum += v[j]; n++; } s[c] = sum / n; }
        return s;
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        Rectangle r = new Rectangle(44, 4, Width - 48, Height - 10);
        if (f.Count < 2) {
            using (Pen bp = new Pen(Theme.Border)) g.DrawLine(bp, r.Left, r.Bottom, r.Right, r.Bottom);
            TextRenderer.DrawText(g, "Your frame times appear here after the first run.", Theme.Small, r, Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        List<double> s = new List<double>(f); s.Sort();
        double p99 = s[Math.Min(s.Count - 1, (int)(s.Count * 0.99))];
        double top = Math.Max(p99 * 1.3, median * 1.8); top = Math.Max(top, 4);
        Func<double, float> Y = delegate(double ms) { return r.Bottom - (float)(Math.Min(ms, top) / top * r.Height); };
        float lastY = float.MaxValue;
        foreach (int fps in new int[] { 30, 60, 144, 240 }) {
            double ms = 1000.0 / fps; if (ms > top) continue;
            float y = Y(ms); if ((lastY != float.MaxValue && Math.Abs(y - lastY) < 16) || r.Bottom - y < 10) continue;  // keep the labels apart
            lastY = y;
            using (Pen gp = new Pen(Color.FromArgb(70, Theme.Dim))) { gp.DashStyle = DashStyle.Dot; g.DrawLine(gp, r.Left, y, r.Right, y); }
            TextRenderer.DrawText(g, fps + " FPS", Theme.Caps, new Rectangle(0, (int)y - 8, 42, 16), Theme.Dim, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        int cols = Math.Max(1, r.Width); double per = (double)f.Count / cols;
        PointF[] avg = new PointF[cols]; PointF[] mx = new PointF[cols + 2];
        List<RectangleF> spikes = new List<RectangleF>();
        for (int c = 0; c < cols; c++) {
            int a = (int)(c * per), b = Math.Max(a + 1, (int)((c + 1) * per)); b = Math.Min(b, f.Count);
            double sum = 0, hi = 0; for (int i = a; i < b; i++) { sum += f[i]; if (f[i] > hi) hi = f[i]; }
            float x = r.Left + c;
            avg[c] = new PointF(x, Y(sum / Math.Max(1, b - a))); mx[c + 1] = new PointF(x, Y(hi));
            if (hi > 2.5 * median) spikes.Add(new RectangleF(x - 1, Y(hi) - 1, 3, 3));
        }
        mx[0] = new PointF(r.Left, r.Bottom); mx[cols + 1] = new PointF(r.Left + cols - 1, r.Bottom);
        using (GraphicsPath gp = new GraphicsPath()) {
            gp.AddLines(mx); gp.CloseFigure();
            using (LinearGradientBrush lb = new LinearGradientBrush(new Rectangle(r.X, r.Y, r.Width, r.Height + 1), Color.FromArgb(70, Theme.Ice), Color.FromArgb(8, Theme.Ice), 90f)) g.FillPath(lb, gp);
        }
        if (before.Count > 1) {
            double[] bs = Smooth(before, cols); PointF[] bp2 = new PointF[cols];
            for (int c = 0; c < cols; c++) bp2[c] = new PointF(r.Left + c, Y(bs[c]));
            using (Pen bpn = new Pen(Anim.Mix(Theme.Dim, Theme.Text, 0.25f), 1.6f)) { bpn.LineJoin = LineJoin.Round; g.DrawLines(bpn, bp2); }
        }
        using (Pen ap = new Pen(Theme.Accent, 1.4f)) { ap.LineJoin = LineJoin.Round; g.DrawLines(ap, avg); }
        using (SolidBrush sb = new SolidBrush(Theme.Bad)) foreach (RectangleF sr in spikes) g.FillEllipse(sb, sr);
        using (Pen bp = new Pen(Theme.Border)) g.DrawLine(bp, r.Left, r.Bottom, r.Right, r.Bottom);
    }
}
