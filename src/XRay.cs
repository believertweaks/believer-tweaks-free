// 4.0 X-Ray: the first screen, in both editions. In about ten seconds it only reads this PC: PC Check's setup checks, a short
// latency test on one CPU core, twenty pings to the router, which apps use the CPU in the background, and how many recommended
// settings are still off. It shows each finding with the number it measured, who can fix it (Free, Plus, Premium, or you in
// Windows or the BIOS) and a setup score from 0 to 100. The score only adds up what was found here; it never claims FPS: only a
// benchmark run on this PC can say that. Nothing on the PC changes. The game and its anti-cheat are never opened or read.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

class XItem {
    public string Id = "", Title = "", Fact = "", Who = "", Page = "";  // Who: free, plus, premium, you; Page: where it is fixed
    public int Level, Cost;  // Level as in Finding (Ok, Info, Warn, Bad); Cost = points it takes off the score
    public XItem(string id, int level, int cost, string title, string fact, string who, string page) {
        Id = id; Level = level; Cost = cost; Title = title; Fact = fact; Who = who; Page = page;
    }
}

class XResult {
    public List<XItem> Items = new List<XItem>();
    public int Passed, Score = 100, On = -1;  // On: settings switched on with this app (-1 = not known)
    public bool LatDone, PingDone, AppsDone, RecDone, CheckDone;
    // Items holds only what is worth showing (the checks that passed are counted in Passed): the costly ones first.
    public List<XItem> Problems { get { return Items.Where(i => i.Level > Finding.Ok).OrderByDescending(i => i.Cost).ThenByDescending(i => i.Level).ToList(); } }
}

static class XRay {
    // ------------------------------------------------------------ pure decisions (the self-test checks these)
    public static int Score(IEnumerable<XItem> items) { return Math.Max(0, Math.Min(100, 100 - items.Sum(i => Math.Max(0, i.Cost)))); }
    public static string Word(int score) { return score >= 85 ? "Well tuned" : score >= 65 ? "A few things to fix" : score >= 40 ? "Worth fixing" : "Needs work"; }

    // PC Check's findings: problems cost 12, warnings 6. One with a button is fixed in the app (Free has PC Check too).
    public static XItem FromCheck(Finding f) {
        if (f.Level < Finding.Warn) return null;
        bool inApp = f.Action.Length > 0 && f.Action != "How to" && f.Action != "Get the driver";
        return new XItem("check_" + f.Id, f.Level, f.Level == Finding.Bad ? 12 : 6, f.Title, f.Text, inApp ? "free" : "you", "check");
    }

    // The latency test: how often Windows took the core away for more than 1 ms, and the longest stall.
    public static XItem FromLatency(Meas m, bool free) {
        if (m == null || !m.Ok) return null;
        string fact = string.Format(CultureInfo.InvariantCulture, "In a 5-second test Windows took a CPU core away {0} time{1} for more than 1 ms (longest {2:0.0} ms). Games feel stalls like these as hitches.",
            m.Over1ms, m.Over1ms == 1 ? "" : "s", m.MaxGapMs);
        string who = "plus", page = free ? "pro" : "latency";
        if (m.Over1ms >= 3 || m.MaxGapMs >= 2.0) return new XItem("latency", Finding.Bad, 15, "CPU stalls that cause hitches", fact, who, page);
        if (m.Over1ms >= 1 || m.MaxGapMs >= 1.0) return new XItem("latency", Finding.Warn, 8, "Some CPU stalls", fact, who, page);
        return new XItem("latency", Finding.Ok, 0, "No long CPU stalls", string.Format(CultureInfo.InvariantCulture, "In a 5-second test no stall was longer than {0:0.00} ms.", m.MaxGapMs), "", page);
    }

    // Pings to the router (ms, -1 = lost). A router that answers no ping at all says nothing: no finding.
    public static XItem FromPings(List<long> rtt, bool free) {
        if (rtt == null || rtt.Count == 0) return null;
        List<long> ok = rtt.Where(x => x >= 0).ToList();
        if (ok.Count == 0) return null;
        double loss = 100.0 * (rtt.Count - ok.Count) / rtt.Count, avg = ok.Average(), jit = 0;
        for (int i = 1; i < ok.Count; i++) jit += Math.Abs(ok[i] - ok[i - 1]);
        if (ok.Count > 1) jit /= ok.Count - 1;
        string fact = string.Format(CultureInfo.InvariantCulture, "{0} pings to your router: average {1:0} ms, jitter {2:0.0} ms, {3:0}% lost. On a cable this is usually under 1 ms with nothing lost.", rtt.Count, avg, jit, loss);
        string page = free ? "" : "net";
        if (loss >= 10) return new XItem("router", Finding.Bad, 10, "Packets lost before the internet", fact + " Wi-Fi or a bad cable drops them: a cable to the router fixes most of it.", "you", page);
        if (loss > 0 || jit >= 5 || avg >= 15) return new XItem("router", Finding.Warn, 6, "Unsteady connection to the router", fact + " Wi-Fi usually causes this: a cable to the router fixes most of it.", "you", page);
        return new XItem("router", Finding.Ok, 0, "Steady connection to the router", fact, "", page);
    }

    // Background apps by share of all CPU time during the sample (percent). The three biggest over 8% are shown.
    public static List<XItem> FromApps(Dictionary<string, double> cpu, bool free) {
        List<XItem> r = new List<XItem>(); int cost = 0;
        foreach (KeyValuePair<string, double> kv in cpu.Where(x => x.Value >= 8).OrderByDescending(x => x.Value).Take(3)) {
            int c = kv.Value >= 25 ? 6 : 4; if (cost + c > 10) c = Math.Max(0, 10 - cost); cost += c;
            string name = Friendly(kv.Key);
            r.Add(new XItem("app_" + kv.Key.ToLowerInvariant(), kv.Value >= 25 ? Finding.Bad : Finding.Warn, c, name + " uses the CPU in the background",
                string.Format(CultureInfo.InvariantCulture, "{0} used {1:0}% of all CPU time while nothing else ran. Close it before you play{2}.", name, kv.Value,
                free ? "" : ", or let Game Mode lower it while the game runs"), free ? "you" : "plus", free ? "startup" : "gamemode"));
        }
        return r;
    }

    // Recommended settings that can still be switched on here, then what a higher plan adds (paid = how many more for this PC
    // the Pro app knows; Free does not carry the paid settings, so it names what they cover instead of a number).
    public static List<XItem> FromSettings(int canOn, int paid, bool free) {
        List<XItem> r = new List<XItem>();
        if (canOn > 0)
            r.Add(new XItem("settings", canOn >= 10 ? Finding.Warn : Finding.Info, Math.Min(15, (canOn + 2) / 3),
                canOn == 1 ? "1 recommended setting is still off" : canOn + " recommended settings are still off",
                "Each one is a documented Windows setting, it is explained before you switch it on, and it can be undone.", free ? "free" : "plus", "library"));
        else r.Add(new XItem("settings", Finding.Ok, 0, "Recommended settings are on", "Everything recommended that this PC can use is switched on.", "", "library"));
        if (free)
            r.Add(new XItem("settings_more", Finding.Info, 0, "Plus goes further on this PC",
                "Services, power plan, network card and graphics driver settings, Game Mode while you play and the Latency Test.", "plus", "pro"));
        else if (paid > 0)
            r.Add(new XItem("settings_more", Finding.Info, 0, "Premium has more settings for this PC",
                paid + (paid == 1 ? " recommended setting" : " recommended settings") + " for this PC " + (paid == 1 ? "is" : "are") + " in Premium.", "premium", "account"));
        return r;
    }

    // ------------------------------------------------------------ the result as text, for a post in our help forum
    public const int ReportMax = 1900;  // one Discord message holds 2000 characters
    // The word in square brackets before a finding. The answers of our support go by it.
    public static string Code(XItem i) { return i.Id.StartsWith("check_") ? i.Id.Substring(6) : i.Id.StartsWith("app_") ? "app" : i.Id; }
    // What was found, the parts and the version. No account, no names of this PC or its user, no addresses, no files.
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int what);
    // Size of text and windows in percent, as set in Windows. The app is told a smaller screen then: the real width (118) against that one (8).
    public static int Scale() {
        try { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { IntPtr dc = g.GetHdc(); try { int told = GetDeviceCaps(dc, 8), real = GetDeviceCaps(dc, 118); return told > 0 && real >= told ? (int)Math.Round(real * 100.0 / told) : 0; } finally { g.ReleaseHdc(dc); } } } catch (System.ComponentModel.Win32Exception) { return 0; }
    }
    public static string Report(XResult r, Hw hw, string plan, int build, int scale = 0) {
        StringBuilder sb = new StringBuilder("Believer Tweaks " + AppInfo.Version + " " + plan + ", X-Ray report\r\n");
        if (hw != null && hw.Known) {
            sb.Append(hw.Os + (build > 0 ? " (build " + build + ")" : "") + ", " + (hw.Laptop ? "laptop" : "desktop") + "\r\n");
            sb.Append("CPU: " + hw.Cpu + "\r\nGraphics: " + hw.Gpu + "\r\n");
            sb.Append("Memory: " + hw.RamGb + " GB, system disk: " + hw.Disk + (hw.Hz > 0 ? ", monitor: " + hw.Hz + " Hz" : "") + (scale > 0 ? ", display scale: " + scale + "%" : "") + "\r\n");
        }
        sb.Append("Setup score: " + r.Score + " of 100, " + r.Passed + (r.Passed == 1 ? " check passed" : " checks passed") + "\r\n");
        if (r.On >= 0) sb.Append("Switched on with this app: " + r.On + "\r\n");
        List<string> late = new List<string>();
        if (!r.CheckDone) late.Add("PC setup"); if (!r.LatDone) late.Add("CPU stalls"); if (!r.PingDone) late.Add("router"); if (!r.AppsDone) late.Add("background apps"); if (!r.RecDone) late.Add("settings");
        if (late.Count > 0) sb.Append("Not finished: " + string.Join(", ", late.ToArray()) + "\r\n");
        List<XItem> all = r.Problems.Where(i => i.Id != "settings_more").ToList(); int left = all.Count, room = ReportMax - 40;
        foreach (XItem i in all) {  // the costly ones first; when it gets long, only their titles
            string head = "\r\n[" + Code(i) + "] " + i.Title + "\r\n", add = head + i.Fact + "\r\n";
            if (sb.Length + add.Length > room) add = head;
            if (sb.Length + add.Length > room) break;
            sb.Append(add); left--;
        }
        if (left > 0) sb.Append("\r\n+" + left + " more in PC Check\r\n");
        if (all.Count == 0) sb.Append("\r\nNothing to fix was found.\r\n");
        return sb.ToString();
    }
    // Settings the undo list knows and that are on now.
    static int SwitchedOn() {
        HashSet<string> mine = new HashSet<string>(Journal.All().Where(e => e.State == "ok" || e.State == "drifted").Select(e => e.Tweak));
        return Tweaks.Everything.Count(t => mine.Contains(t.Id) && t.IsOn());
    }

    static string Friendly(string proc) {
        string[,] names = { { "chrome", "Chrome" }, { "msedge", "Edge" }, { "firefox", "Firefox" }, { "opera", "Opera" }, { "brave", "Brave" }, { "discord", "Discord" },
            { "steam", "Steam" }, { "steamwebhelper", "Steam" }, { "epicgameslauncher", "Epic Games Launcher" }, { "msmpeng", "Microsoft Defender" },
            { "searchindexer", "Windows Search" }, { "onedrive", "OneDrive" }, { "teams", "Teams" }, { "ms-teams", "Teams" }, { "spotify", "Spotify" },
            { "obs64", "OBS" }, { "tiworker", "Windows Update" }, { "wuauclt", "Windows Update" }, { "compattelrunner", "Windows telemetry" } };
        string k = proc.ToLowerInvariant();
        for (int i = 0; i < names.GetLength(0); i++) if (names[i, 0] == k) return names[i, 1];
        return proc + ".exe";
    }

    // ------------------------------------------------------------ the probes (read only)
    // Games and anti-cheats are never opened, not even to read their CPU time.
    static readonly string[] NotOpened = { "fortniteclient-win64-shipping", "fortnitelauncher", "easyanticheat", "easyanticheat_eos", "beservice", "battleye",
        "cs2", "valorant-win64-shipping", "vgc", "vgtray", "r5apex", "r5apex_dx12", "cod", "modernwarfare", "blackops6" };
    static readonly string[] SystemNames = { "idle", "system", "registry", "memory compression", "secure system", "dwm", "csrss", "audiodg", "smss", "wininit", "lsass", "services" };

    static Dictionary<int, KeyValuePair<string, TimeSpan>> CpuTimes() {
        Dictionary<int, KeyValuePair<string, TimeSpan>> d = new Dictionary<int, KeyValuePair<string, TimeSpan>>();
        int me = Process.GetCurrentProcess().Id;
        foreach (Process p in Process.GetProcesses()) {
            try {
                string n = p.ProcessName, k = n.ToLowerInvariant();
                if (p.Id <= 4 || p.Id == me || NotOpened.Contains(k) || SystemNames.Contains(k)) continue;
                d[p.Id] = new KeyValuePair<string, TimeSpan>(n, p.TotalProcessorTime);
            } catch { } finally { p.Dispose(); }  // protected processes refuse: skipped
        }
        return d;
    }
    public static Dictionary<string, double> AppCpu(int ms) {
        Dictionary<int, KeyValuePair<string, TimeSpan>> a = CpuTimes();
        Stopwatch sw = Stopwatch.StartNew(); Thread.Sleep(ms); Dictionary<int, KeyValuePair<string, TimeSpan>> b = CpuTimes(); sw.Stop();
        double total = Math.Max(1, sw.Elapsed.TotalMilliseconds) * Environment.ProcessorCount;
        Dictionary<string, double> r = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<int, KeyValuePair<string, TimeSpan>> kv in b) {
            KeyValuePair<string, TimeSpan> was;
            if (!a.TryGetValue(kv.Key, out was) || was.Key != kv.Value.Key) continue;
            double share = (kv.Value.Value - was.Value).TotalMilliseconds / total * 100;
            double sum; r.TryGetValue(kv.Value.Key, out sum); r[kv.Value.Key] = sum + share;
        }
        return r;
    }

    public static List<long> PingRouter(int count) {
        List<long> r = new List<long>(); IPAddress gw = null;
        foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces()) {
            if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
            foreach (GatewayIPAddressInformation g in ni.GetIPProperties().GatewayAddresses)
                if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) { gw = g.Address; break; }
            if (gw != null) break;
        }
        if (gw == null) return r;
        using (Ping p = new Ping()) {
            for (int i = 0; i < count; i++) {
                try { PingReply rep = p.Send(gw, 1000); r.Add(rep.Status == IPStatus.Success ? rep.RoundtripTime : -1); } catch { r.Add(-1); }
                Thread.Sleep(60);
            }
        }
        return r;
    }

    // Recommended library settings that can be switched on here, and how many more a higher plan has for this PC.
    public static void CountSettings(out int canOn, out int paid) {
        canOn = 0; paid = 0; Stopwatch sw = Stopwatch.StartNew();
        foreach (Tweak t in Catalog.Items) {
            if (sw.ElapsedMilliseconds > 6000) break;  // a slow check must not hold the screen
            if (!t.Rec || t.Hidden || t.Risk != null || t.Cat == "apps" || t.IsOn() || InUse.Quick(t)) continue;
            string why; try { why = t.WhyNot(); } catch { why = "?"; }
            if (why != null) continue;
            if (MainForm.CanApply(t)) canOn++; else paid++;
        }
    }

    // The whole scan. step(name) is called as each part finishes. PC Check, the apps and the pings run together; the
    // latency test runs after them, alone, so their work does not show up as stalls.
    public static XResult Scan(Hw hw, Action<string> step) {
        XResult x = new XResult(); bool free = Edition.IsFree; object l = new object();
        Action<string> done = delegate(string s) { try { step(s); } catch { } };
        Thread tCheck = new Thread(delegate() {
            try {
                foreach (Finding f in PcCheck.Run(hw)) { XItem i = FromCheck(f); lock (l) { if (i != null) x.Items.Add(i); else if (f.Level == Finding.Ok) x.Passed++; } }
            } catch { }
            lock (l) x.CheckDone = true; done("check");
        });
        Thread tApps = new Thread(delegate() {
            try { List<XItem> a = FromApps(AppCpu(3000), free); lock (l) { x.Items.AddRange(a); if (a.Count == 0) x.Passed++; } } catch { }
            lock (l) x.AppsDone = true; done("apps");
        });
        Thread tPing = new Thread(delegate() {
            try { XItem p = FromPings(PingRouter(20), free); lock (l) { if (p != null) { if (p.Level >= Finding.Warn) x.Items.Add(p); else x.Passed++; } } } catch { }
            lock (l) x.PingDone = true; done("router");
        });
        Thread tRec = new Thread(delegate() {
            try { int c, p; CountSettings(out c, out p); foreach (XItem s in FromSettings(c, p, free)) lock (l) { if (s.Level > Finding.Ok) x.Items.Add(s); else x.Passed++; } } catch { }
            try { int on = SwitchedOn(); lock (l) x.On = on; } catch { }
            lock (l) x.RecDone = true; done("settings");
        });
        foreach (Thread t in new[] { tCheck, tApps, tPing, tRec }) { t.IsBackground = true; t.Start(); }
        foreach (Thread t in new[] { tCheck, tApps, tPing, tRec }) t.Join(15000);
        Meas m = null;
        try { m = Lab.SysTest(5); } catch { }
        XItem li = FromLatency(m, free);
        lock (l) { if (li != null) { if (li.Level >= Finding.Warn) x.Items.Add(li); else x.Passed++; } x.LatDone = true; }
        done("latency");
        lock (l) { x.Items = x.Items.GroupBy(i => i.Id).Select(g => g.First()).ToList(); x.Score = Score(x.Items); }
        return x;
    }

    // --shots and the self-test: a typical result, without measuring anything.
    public static XResult Sample(bool free) {
        XResult x = new XResult(); x.Passed = 7; x.On = free ? 9 : 24; x.CheckDone = x.AppsDone = x.PingDone = x.RecDone = x.LatDone = true;
        Finding hz = new Finding("hz", Finding.Bad, "Monitor below its refresh rate", "Display 1 runs at 60 Hz, but it supports 165 Hz at 2560 x 1440. Windows often leaves new monitors at 60 Hz: you see fewer frames than your PC makes.");
        hz.Action = "Set 165 Hz"; x.Items.Add(FromCheck(hz));
        x.Items.Add(FromCheck(new Finding("ram", Finding.Warn, "Memory below its rated speed", "Your memory runs at 2133 MT/s, but it is made for 3600 MT/s. Switch on XMP or EXPO in the BIOS.")));
        Meas m = new Meas(); m.Ok = true; m.Over1ms = 4; m.MaxGapMs = 2.6; m.Lost = 0.08; x.Items.Add(FromLatency(m, free));
        x.Items.AddRange(FromApps(new Dictionary<string, double> { { "chrome", 11.5 } }, free));
        x.Items.AddRange(FromSettings(free ? 14 : 31, free ? 0 : 6, free).Where(i => i.Level > Finding.Ok));
        x.Score = Score(x.Items);
        return x;
    }
}

partial class MainForm {
    Panel xr, xrBody; Chip xrCopy; Gauge xrGauge; Label xrWord, xrSum; Label[] xrStep = new Label[5]; XResult xrLast; bool xrBusy;
    static readonly string[] XrStepKeys = { "check", "latency", "router", "apps", "settings" };
    static readonly string[] XrStepNames = { "PC setup: monitor, driver, memory, disk, power", "CPU stalls: a 5-second test on one core",
        "Connection to the router: 20 pings", "Background apps: CPU use for 3 seconds", "Settings: recommended ones still off" };

    bool XRayNeeded { get { return Settings.Get("xray_done", "0") != "1" && !SignInTask.DevRun && !(gate != null && gate.Visible); } }

    void MaybeShowXRay() { if (XRayNeeded && (xr == null || !xr.Visible)) ShowXRay(null); }

    // sample: --shots shows a typical result instead of measuring.
    void ShowXRay(XResult sample) {
        if (xr == null) {
            xr = new Panel(); xr.SetBounds(0, 0, WinW, WinH); xr.BackColor = Theme.Bg; xr.MouseDown += Drag; Controls.Add(xr);
            xr.Controls.Add(TopBtn("✕", WinW - 44, delegate { Close(); })); xr.Controls.Add(TopBtn("–", WinW - 80, delegate { WindowState = FormWindowState.Minimized; }));
            RoundPanel lg = new RoundPanel(); lg.SetBounds((WinW - 760) / 2, 30, 36, 36); lg.BackColor = Theme.Accent; xr.Controls.Add(lg);
            Label fl = Lbl(lg, "BT", Theme.Bold, Theme.OnAccent, 0, 8, 36, 20); fl.TextAlign = ContentAlignment.MiddleCenter; fl.BackColor = Theme.Accent;
            Lbl(xr, "X-Ray of this PC", Theme.Head, Theme.Text, (WinW - 760) / 2 + 44, 34, 400, 26);
            Label ro = Lbl(xr, "Only reads. Nothing on this PC changes.", Theme.Small, Theme.Dim, (WinW - 760) / 2 + 360, 38, 400, 20); ro.TextAlign = ContentAlignment.MiddleRight;
            xrBody = new LowPanel(); xrBody.SetBounds((WinW - 760) / 2, LowPanel.TopY, 760, LowPanel.Full); xr.Controls.Add(xrBody);
        }
        LayOverlays(ClientSize.Width, ClientSize.Height); xr.Visible = true; xr.BringToFront();
        XrBuild();
        if (sample != null) { XrShow(sample); return; }
        if (xrBusy) return;
        xrBusy = true;
        Thread t = new Thread(delegate() {
            XResult r = null;
            try { r = XRay.Scan(hw, delegate(string s) { try { BeginInvoke((MethodInvoker)delegate { XrStepDone(s); }); } catch { } }); } catch { }
            try { BeginInvoke((MethodInvoker)delegate { xrBusy = false; if (r != null) XrShow(r); else { xrSum.Text = "The X-Ray could not finish. PC Check has the same checks."; } }); } catch { }
        });
        t.IsBackground = true; t.Start();
    }

    void XrBuild() {
        while (xrBody.Controls.Count > 0) xrBody.Controls[0].Dispose();
        RoundPanel sc = Card(0, 0, 250, 232); xrBody.Controls.Add(sc);
        xrGauge = new Gauge(); xrGauge.HighGood = true; xrGauge.NoPct = true; xrGauge.Caption = "SETUP SCORE"; xrGauge.Location = new Point(45, 10); xrGauge.BackColor = Theme.Card; sc.Controls.Add(xrGauge);
        xrWord = Lbl(sc, "Reading this PC...", Theme.Bold, Theme.Text, 10, 170, 230, 22); xrWord.TextAlign = ContentAlignment.MiddleCenter;
        Label how = Lbl(sc, "Points off for each thing found. Not an FPS number.", Theme.Small, Theme.Dim, 16, 194, 218, 34); how.TextAlign = ContentAlignment.TopCenter;
        RoundPanel st = Card(266, 0, 494, 232); xrBody.Controls.Add(st);
        Lbl(st, "WHAT IT READS", Theme.Caps, Theme.Dim, 20, 14, 300, 16);
        for (int i = 0; i < 5; i++) {
            Lbl(st, XrStepNames[i], Theme.Body, Theme.Text, 20, 40 + i * 32, 380, 22);
            xrStep[i] = Lbl(st, "...", Theme.Small, Theme.Dim, 400, 42 + i * 32, 76, 20); xrStep[i].TextAlign = ContentAlignment.MiddleRight;
        }
        xrSum = Lbl(st, "About ten seconds.", Theme.Small, Theme.Dim, 20, 202, 330, 22);
        xrCopy = new Chip("Copy report", Theme.Ice, false); xrCopy.Location = new Point(476 - xrCopy.Width, 197); xrCopy.Visible = false; st.Controls.Add(xrCopy); xrCopy.BringToFront();
        xrCopy.AccessibleName = "Copy the X-Ray report as text"; xrCopy.Click += delegate { XrCopyReport(); };
        new ToolTip().SetToolTip(xrCopy, "For a help post on our Discord: what was found, your parts and the app version.\r\nYour account and your files are not in it.");
        RoundPanel list = Card(0, 246, 760, 278); list.Name = "xrList"; xrBody.Controls.Add(list);
        Lbl(list, "WHAT TO FIX FIRST", Theme.Caps, Theme.Dim, 20, 14, 300, 16);
        Btn(xrBody, "Skip", false, 0, 541, 190, delegate { XrClose(null); });
        Button go = Btn(xrBody, "Continue", true, 580, 538, 180, delegate { XrClose(null); }); go.Height = 44;
        if (go.CanFocus) go.Focus();
    }

    void XrStepDone(string key) {
        int i = Array.IndexOf(XrStepKeys, key); if (i < 0 || xrStep[i] == null || xrStep[i].IsDisposed) return;
        xrStep[i].Text = "done"; xrStep[i].ForeColor = Theme.Accent;
    }

    void XrShow(XResult r) {
        xrLast = r;
        for (int i = 0; i < 5; i++) if (xrStep[i] != null && !xrStep[i].IsDisposed) { xrStep[i].Text = "done"; xrStep[i].ForeColor = Theme.Accent; }
        xrGauge.Val = r.Score; xrWord.Text = XRay.Word(r.Score);
        List<XItem> probs = r.Problems;
        int fixable = probs.Count(p => p.Cost > 0);
        xrSum.Text = (fixable == 0 ? "Nothing to fix" : fixable == 1 ? "1 thing to fix" : fixable + " things to fix") + ", " + r.Passed + (r.Passed == 1 ? " check passed" : " checks passed"); xrCopy.Visible = true;
        Control list = xrBody.Controls["xrList"]; if (list == null) return;
        if (probs.Count == 0) { Lbl(list, "This PC is set up well. Run a benchmark to know your FPS and 1% lows.", Theme.Body, Theme.Text, 20, 44, 700, 24); return; }
        // the costly findings first; what a higher plan adds always gets the last row
        XItem teaser = probs.FirstOrDefault(p => p.Id == "settings_more");
        List<XItem> rows = probs.Where(p => p != teaser).Take(teaser != null ? 3 : 4).ToList();
        if (teaser != null) rows.Add(teaser);
        int y = 40;
        foreach (XItem p in rows) { XrRow(list, p, y); y += 58; }
        if (probs.Count > rows.Count) {
            Chip more = new Chip("+" + (probs.Count - rows.Count) + " more in PC Check", Theme.Ice, true); more.Location = new Point(740 - more.Width, 10);
            more.Click += delegate { XrClose("check"); }; list.Controls.Add(more); more.BringToFront();
        }
    }

    void XrCopyReport() {
        if (xrLast == null) return;
        try { Clipboard.SetText(XRay.Report(xrLast, hw, License.TierName, Sys.WinBuild(), XRay.Scale())); xrSum.Text = "Copied. Paste it with Ctrl + V."; }
        catch (System.Runtime.InteropServices.ExternalException) { xrSum.Text = "Another program holds the clipboard. Try again."; }
    }

    void XrRow(Control list, XItem p, int y) {
        IconBox ic = new IconBox(p.Level >= Finding.Bad ? "alert" : p.Id == "latency" ? "latency" : p.Id == "router" ? "net" : p.Id.StartsWith("settings") ? "library" : p.Id.StartsWith("app_") ? "system" : "check");
        ic.Tint = p.Level >= Finding.Bad ? Theme.Bad : p.Level == Finding.Warn ? Theme.Warn : Theme.Ice; ic.Soft = true; ic.Location = new Point(20, y + 8); list.Controls.Add(ic);
        Lbl(list, p.Title, Theme.Bold, Theme.Text, 68, y, 430, 20);
        Label f = Lbl(list, p.Fact, Theme.Small, Theme.Dim, 68, y + 20, 440, 36); f.AutoEllipsis = true;
        ToolTip tip = new ToolTip(); tip.SetToolTip(f, p.Fact);
        string who = p.Who == "free" ? "Free" : p.Who == "plus" ? "Plus" : p.Who == "premium" ? "Premium" : p.Who == "you" ? "You" : "";
        bool locked = (p.Who == "plus" && Edition.IsFree) || (p.Who == "premium" && !License.IsPremium);
        string act = locked ? "Unlock with " + who : XrActName(p.Page);
        if (who.Length > 0) {
            Chip w = new Chip(who, p.Who == "free" ? Theme.Accent : p.Who == "you" ? Theme.Dim : Theme.Ice, false);
            w.TabStop = false; w.Cursor = Cursors.Default; w.Location = new Point(520, y + 16); list.Controls.Add(w);
            new ToolTip().SetToolTip(w, p.Who == "you" ? "Fixed in Windows, the BIOS or by a cable: the app shows how." : "Fixed in the app with " + who + ".");
        }
        if (act.Length > 0) {
            string page = locked ? (Edition.IsFree ? "pro" : "account") : p.Page;
            Chip a = new Chip(act, locked ? Theme.Ice : Theme.Accent, true); a.Location = new Point(740 - a.Width, y + 16);
            a.AccessibleName = act + ": " + p.Title; a.Click += delegate { XrClose(page); }; list.Controls.Add(a);
        }
    }

    string XrActName(string page) {
        switch (page) {
            case "check": return "Open PC Check";
            case "latency": return "Open Latency Test";
            case "net": return "Find the lag";
            case "gamemode": return "Open Game Mode";
            case "startup": return "Open Startup";
            case "library": return "Open Tweak Library";
            case "pro": return "See Plus";
            case "account": return "Open Account";
        }
        return "";
    }

    // Closes the X-Ray (it is shown once by itself; PC Check opens it again) and opens a page, or the next first-start step.
    void XrClose(string page) {
        Settings.Set("xray_done", "1");
        if (xr != null) xr.Visible = false;
        int ix = page == null ? -1 : Array.IndexOf(navKeys, page);
        if (ix >= 0) { GoTo(ix); return; }
    }
}
