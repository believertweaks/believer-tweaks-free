// Game Mode page: while Fortnite runs, background apps get a lower CPU priority (and, on CPUs with two kinds of cores,
// move to the cores the game does not need: see CpuCores.cs) and the game a higher priority;
// everything is put back when the game closes. In every edition, for Fortnite; other games are added on the Games page (Plus).
// Boost-Ups (Plus and Premium): named groups of quick actions run by hand,
// when the game starts, when the app starts or every few hours.
// Nothing here is persistent: priorities live only as long as the processes. Since 3.3.3 it can also pause a few background
// services while you play (GmServices, off by default): their start type is never changed and they are started again after.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

partial class MainForm {
    const string GameProc = "FortniteClient-Win64-Shipping";

    // Open windowed apps (never system or game processes), largest first: the "pick an open app" list of the custom mode.
    static readonly string[] KeepApps = { "explorer", "dwm", "winlogon", "csrss", "svchost", "lsass", "services", "system", "idle", "searchhost", "searchapp", "startmenuexperiencehost", "shellexperiencehost", "textinputhost", "applicationframehost", "taskmgr", "sihost", "ctfmon", "runtimebroker", "fortniteclient-win64-shipping", "fortnitelauncher", "easyanticheat", "easyanticheat_eos", "beservice", "epicgameslauncher", "believertweaks", "msmpeng", "securityhealthsystray", "nvcontainer", "systemsettings", "lockapp", "widgets" };
    class AppRow { public int Id; public string Name, Title; public long Mem; }
    static List<AppRow> ListApps() {
        List<AppRow> res = new List<AppRow>(); int me = Process.GetCurrentProcess().Id;
        foreach (Process p in Process.GetProcesses()) {
            try {
                if (p.Id == me || p.MainWindowHandle == IntPtr.Zero || p.MainWindowTitle.Length == 0) continue;
                if (Array.IndexOf(KeepApps, p.ProcessName.ToLower()) >= 0) continue;
                AppRow r = new AppRow(); r.Id = p.Id; r.Name = p.ProcessName; r.Title = p.MainWindowTitle; r.Mem = p.WorkingSet64; res.Add(r);
            } catch { } finally { p.Dispose(); }
        }
        return res.OrderByDescending(x => x.Mem).ToList();
    }

    // Never touched by Game Mode: Windows, the game and its anti-cheat, voice chat, streaming, overlays, peripherals.
    static readonly string[] GmNever = {
        "discord", "discordptb", "discordcanary", "vesktop", "teamspeak", "ts3client_win64", "ts3client_win32", "mumble",
        "obs64", "obs32", "obs", "streamlabs obs", "streamlabs", "xsplit.core", "nvidia share", "nvidia overlay", "nvcontainer",
        "amdrsserv", "radeonsoftware", "rtss", "msiafterburner", "lghub", "lghub_agent", "lghub_system_tray", "steelseriesgg",
        "steelseriesengine", "razer synapse", "razer synapse 3", "razercentralservice", "icue", "exitlag", "audiodg", "gameoverlayui" };

    // Balanced: apps that usually run in the background and do not need CPU time during a match.
    static readonly string[] GmBalanced = {
        "onedrive", "dropbox", "googledrivefs", "megasync", "steamwebhelper", "epicwebhelper", "ms-teams", "teams", "slack", "skype",
        "spotify", "adobe desktop service", "creative cloud", "ccxprocess", "adobeipcbroker", "acrotray", "phoneexperiencehost",
        "yourphone", "wallpaper64", "wallpaper32", "msedgewebview2", "steam" };

    static readonly string[] GmModeName = { "Balanced", "Performance", "Custom" };
    static readonly string[] GmModeDesc = {
        "Lowers cloud sync, chat, music and launcher helpers like OneDrive and Spotify.",
        "Balanced plus every open app, browsers too. Voice chat and streaming stay as they are.",
        "Only the apps in your own list below." };

    class GmEntry { public bool Game; public int Pid; public DateTime Start; public string Name; public ProcessPriorityClass Was, Set; public bool Pri; public long WasMask, SetMask; }

    PowerBtn gmToggle; FactRows gmFacts; FactRows.Row gfGame, gfTime, gfCpu, gfGpu; Label gmState, gmDesc; SegBar gmSeg; Toggle gmGameHigh, gmCores, gmTimerHold, gmSvcs; bool gmTimerHeld; PageView gmPage;
    List<string> gmPaused = new List<string>(); int gmSvcRow0;  // services paused in this session, and the first of their rows in the table
    [System.Runtime.InteropServices.DllImport("ntdll.dll")] static extern int NtSetTimerResolution(uint want, bool set, out uint now);  // in 100 ns units; Windows drops the request when the app closes
    NameChips gmCustom; FlatCombo gmPick; MiniTable gmLog; StatBox gmStApps, gmStLast; RoundPanel gmOptCard, gmListCard, gmLogCard, buCard;
    List<GmEntry> gmApplied = new List<GmEntry>(); bool gmActive, gameWasRunning; string gmGameName = "Fortnite"; DateTime gmSince;
    Timer gmTimer; DateTime appStart = DateTime.Now;
    int GmMode { get { int m; return int.TryParse(Settings.Get("gm_mode", "0"), out m) && m >= 0 && m <= 2 ? m : 0; } }

    void BuildGameMode() {
        Panel p = NewPage("Game Mode", "More CPU for your game while it runs. Undone when it closes."); gmPage = (PageView)p;

        // the round switch, and beside it what is going on now
        RoundPanel c = new RoundPanel(); c.Plain = true; c.BackColor = Theme.Bg; c.SetBounds(24, 84, 742, 344); p.Controls.Add(c);
        gmToggle = new PowerBtn(); gmToggle.SetBounds(0, 0, 372, 344); gmToggle.On = Settings.Get("gm_on", "0") == "1"; c.Controls.Add(gmToggle); Fluid.Set(gmToggle, "P");
        gmToggle.Click += delegate { GmSwitch(!gmToggle.On); };
        gmState = p.Controls.OfType<Banner>().First().Sub1;  // what it does right now stands under the name of the page
        gmFacts = new FactRows(); gfGame = gmFacts.Add("gamemode", "Detected game"); gfTime = gmFacts.Add("latency", "Running for"); gfCpu = gmFacts.Add("system", "CPU"); gfGpu = gmFacts.Add("gpu", "GPU"); gmFacts.Add("spark", "Add games");
        gmFacts.SetBounds(396, 19, 346, 5 * FactRows.RowH); c.Controls.Add(gmFacts); Fluid.Set(gmFacts, "P");
        PlanBtn ag = new PlanBtn(1); ag.AccessibleName = "Add games: see Plus"; ag.Location = new Point(742 - ag.Width, 19 + 4 * FactRows.RowH + 14); ag.Click += delegate { OpenPlans("Game Mode for more games", 1); }; c.Controls.Add(ag); Fluid.Set(ag, "R"); ag.BringToFront();

        // the mode
        RoundPanel m = Card(24, 438, 742, 96); p.Controls.Add(m);
        gmSeg = new SegBar(GmModeName); gmSeg.Location = new Point(20, 14); gmSeg.Picked += delegate(int i) { GmSetMode(i); }; m.Controls.Add(gmSeg); Fluid.Set(gmSeg, "L");
        gmDesc = Lbl(m, "", Theme.Small, Theme.Dim, 21, 58, 700, 34); Fluid.Set(gmDesc, "W");

        gmStApps = new StatBox("APPS WITH LESS PRIORITY", 24, 546, 365, 90); gmStLast = new StatBox("LAST SESSION", 401, 546, 365, 90);
        foreach (StatBox s in new[] { gmStApps, gmStLast }) p.Controls.Add(s);

        // options
        gmOptCard = Card(24, 648, 742, 4 * RowStep); p.Controls.Add(gmOptCard); int r = 0; CpuSplit split = CpuSplit.Get();
        gmGameHigh = Tgl(Settings.Get("gm_high", "1") == "1", delegate(bool on) { Settings.Set("gm_high", on ? "1" : "0"); });
        r = SetRow(gmOptCard, r, "High priority for the game", "The game gets CPU time first, before every normal program.", gmGameHigh);
        gmCores = Tgl(split.Useful && Settings.Get("gm_cores", "1") == "1", delegate(bool on) { if (gmCores.Enabled) Settings.Set("gm_cores", on ? "1" : "0"); }); gmCores.Enabled = split.Useful;
        r = SetRow(gmOptCard, r, "Keep other apps off the game's cores", split.Text, gmCores);
        gmTimerHold = Tgl(Settings.Get("gm_timer", "0") == "1", delegate(bool on) { Settings.Set("gm_timer", on ? "1" : "0"); });
        r = SetRow(gmOptCard, r, "Windows timer at 0.5 ms", "For Windows 10 before version 2004. On newer Windows it usually does not reach the game.", gmTimerHold);
        // 3.3.3: GmServices, off until the user switches it on
        gmSvcs = Tgl(Settings.Get("gm_svc", "0") == "1", delegate(bool on) {
            Settings.Set("gm_svc", on ? "1" : "0");
            if (!on && gmActive) GmServicesBack(); else if (on && gmActive) SetStatus("Background services pause from the next game session.");
        });
        SetRow(gmOptCard, r, "Pause background services while you play", "Search indexing, SysMain and telemetry stop during the game and start again after it.", gmSvcs);

        // the list of the Custom mode
        gmListCard = Card(24, 0, 742, 170); p.Controls.Add(gmListCard);
        Lbl(gmListCard, "Your list", Theme.Head, Theme.Text, 20, 14, 300, 24);
        Lbl(gmListCard, "Only these apps get less CPU time in Custom mode. Pick an open app or type its name.", Theme.Small, Theme.Dim, 20, 40, 700, 18);
        gmPick = new FlatCombo(true); gmPick.SetBounds(20, 68, 300, 32); gmListCard.Controls.Add(gmPick); gmPick.DropDown += delegate { GmFillPick(); };
        Button add = Btn(gmListCard, "Add", false, 330, 66, 90, delegate { GmAddCustom(); }); add.Height = 36; Fluid.Set(add, "L");
        gmCustom = new NameChips(); gmCustom.EmptyText = "The list is empty."; gmCustom.SetBounds(20, 114, 702, 30); Fluid.Set(gmCustom, "W"); gmListCard.Controls.Add(gmCustom);
        foreach (string s in Settings.Get("gm_custom", "").Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) gmCustom.Items.Add(s);
        gmCustom.Removed += delegate { GmSaveCustom(); GmLayout(); };

        // boost-ups
        buCard = Card(24, 0, 742, 200); p.Controls.Add(buCard);
        Lbl(buCard, "Boost-Ups", Theme.Head, Theme.Text, 20, 14, 300, 24);
        Label bl = Lbl(buCard, "Groups of quick actions: by hand, when your game starts, or on a schedule.", Theme.Small, Theme.Dim, 20, 40, 560, 18); bl.AutoEllipsis = true; Fluid.Set(bl, "W");
        PlanBtn bp = new PlanBtn(1); bp.AccessibleName = "Boost-Ups: see Plus"; bp.Location = new Point(722 - bp.Width, 20); bp.Click += delegate { OpenPlans("Boost-Ups", 1); }; buCard.Controls.Add(bp); Fluid.Set(bp, "R");

        // the last session
        gmLogCard = Card(24, 0, 742, 160); p.Controls.Add(gmLogCard);
        Lbl(gmLogCard, "Last session", Theme.Head, Theme.Text, 20, 14, 300, 24);
        gmLog = new MiniTable(new[] { "APP", "WAS", "SET TO", "STATE" }, new[] { 30, 20, 25, 25 }); gmLog.EmptyText = "No session yet. Start your game with Game Mode on."; gmLog.SetBounds(10, 48, 722, 62); Fluid.Set(gmLog, "W"); gmLogCard.Controls.Add(gmLog);

        GmSetMode(GmMode, true); GmRefreshState(); GmGamesShow(); GmLayout();

        gmTimer = new Timer(); gmTimer.Interval = 4000; gmTimer.Tick += delegate { GmTick(); }; gmTimer.Start();
        FormClosing += delegate(object s, FormClosingEventArgs e) { if (!e.Cancel && gmActive) GmEnd(); };
        // services paused by a session that did not end here (the app was closed or crashed during a game): start them again,
        // unless that game still runs with the pause on (then the session that starts in a moment ends it)
        if (GmServices.Saved().Count > 0 && !(gmToggle.On && gmSvcs.On && RunningGame() != null)) {
            List<string> b = GmServices.Resume();
            if (b.Count > 0) Journal.Add("gamemode-services", "services", "-", "started again after an unfinished game session: " + GmServices.Titles(b), "reverted");
        }
    }

    // Starts the paused services again and marks their rows in the session table.
    int GmServicesBack() {
        if (gmPaused.Count == 0) return 0;
        List<string> back = GmServices.Resume();
        for (int i = 0; i < gmPaused.Count; i++) {  // their rows follow the apps' rows (GmStart)
            int ix = gmSvcRow0 + i; if (ix < 0 || ix >= gmLog.Rows.Count) continue;
            bool ok = back.Contains(gmPaused[i]);
            gmLog.Rows[ix].T[3] = ok ? "started again" : "left as it is now"; gmLog.Rows[ix].Tint = ok ? Theme.Good : Theme.Dim;
        }
        gmLog.Invalidate();
        Journal.Add("gamemode-services", "services", "-", back.Count > 0 ? "started again: " + GmServices.Titles(back) : "nothing to start again", "reverted");
        gmPaused.Clear();
        return back.Count;
    }

    // The cards under the options follow each other; the list card is there only in Custom mode.
    void GmLayout() { if (gmPage != null && gmLogCard != null) Design(gmPage, GmLayoutNow); }
    void GmLayoutNow() {
        int y = gmOptCard.Bottom + 12, x = 0, lines = 1;
        foreach (string n in gmCustom.Items) { int w = TextRenderer.MeasureText(n, Theme.Body).Width + 38; if (x > 0 && x + w > 702) { x = 0; lines++; } x += w + 8; }
        gmListCard.Visible = GmMode == 2; gmCustom.Height = lines * 36; gmListCard.Height = gmCustom.Bottom + 12;
        if (GmMode == 2) { gmListCard.Top = y; y = gmListCard.Bottom + 12; }
        buCard.Height = 74;
        buCard.Top = y; y = buCard.Bottom + 12;
        if (gmLog.Rows.Count == 0) gmLog.Height = 62;
        gmLogCard.Top = y; gmLogCard.Height = gmLog.Bottom + 14;
        gmPage.AutoScrollMinSize = new Size(0, gmLogCard.Bottom + 16);
    }

    void GmGamesShow() {
        if (gmFacts == null) return;
        gmWaits = "Waiting for Fortnite"; GmFacts();
    }

    // ---------------------------------------------------------------- Game Mode
    void GmSetMode(int m) { GmSetMode(m, false); }
    void GmSetMode(int m, bool quiet) {
        Settings.Set("gm_mode", m.ToString()); gmSeg.Sel = m; gmDesc.Text = GmModeDesc[m]; GmLayout();
        if (!quiet && gmActive) SetStatus("The new mode is used from the next game session.");
    }

    void GmSwitch(bool on) {
        gmToggle.On = on;
        Settings.Set("gm_on", on ? "1" : "0");
        if (!on && gmActive) GmEnd();
        SetStatus(on ? "Game Mode on: it starts by itself when your game runs." : "Game Mode off.");
        GmRefreshState();
    }

    void GmRefreshState() {
        if (gmState == null) return;
        UpdateHomeTiles(); TrayShow(); int low = gmApplied.Count(e => !e.Game);
        if (!gmToggle.On) { gmToggle.Word = "Activate"; gmState.Text = "Switch it on once: it starts by itself with your game and puts everything back after it."; gmState.ForeColor = Anim.Mix(Theme.Dim, Theme.Text, 0.25f); }
        else if (gmActive) { gmToggle.Word = "Active"; gmState.Text = gmGameName + " is running. Everything goes back when it closes."; gmState.ForeColor = Theme.Good; }
        else { gmToggle.Word = "Ready"; gmState.Text = "Waiting for your game. Keep this app open or in the tray."; gmState.ForeColor = Anim.Mix(Theme.Dim, Theme.Text, 0.25f); }
        gmToggle.SetLive(gmActive);
        GmFacts();
        gmStApps.Set(gmActive ? low.ToString() : "0", gmActive ? "Right now" : "Only while you play", gmActive && low > 0 ? Theme.Good : Color.Empty);
        string[] l = Settings.Get("gm_last", "").Split('|'); DateTime at;
        if (l.Length == 3 && DateTime.TryParseExact(l[0], "s", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out at)) gmStLast.Set(l[1], l[2] + ", " + JShort(at), Color.Empty); else gmStLast.Set("—", "No session yet", Color.Empty);
    }
    // The rows beside the round switch. The game itself is never opened: only its name in the list of programs and the icon of its file are used.
    DateTime gmSeen; bool gmSeenLate; string gmWaits = ""; Image gmPic; int gmTemp = -1;
    void GmPicture(string name) {
        gmPic = null; Image i = null; string other = null;
        Bg(delegate { i = GameIcon(name == "Fortnite" ? Sys.FnExe() : other); return null; }, delegate(string ignored) { gmPic = i; GmFacts(); });
    }
    static readonly Dictionary<string, Image> gameIcons = new Dictionary<string, Image>();
    static Image GameIcon(string exe) {
        if (exe == null) return null; Image i; lock (gameIcons) if (gameIcons.TryGetValue(exe, out i)) return i;
        try { using (Icon ic = Icon.ExtractAssociatedIcon(exe)) i = ic.ToBitmap(); } catch { i = null; }
        lock (gameIcons) gameIcons[exe] = i; return i;
    }
    static string Pct(float v) { return v < 0 ? "\u2014" : Math.Round(v).ToString(System.Globalization.CultureInfo.InvariantCulture) + "% usage"; }
    void GmFacts() {
        if (gmFacts == null) return; TimeSpan t = DateTime.Now - gmSeen; int min = Math.Max(0, (int)t.TotalMinutes);
        gfGame.Value = gameWasRunning ? gmGameName : "No game is open"; gfGame.Under = gameWasRunning ? "Game profile" : gmWaits; gfGame.Pic = gameWasRunning ? gmPic : null; gfGame.Tint = gameWasRunning ? Color.Empty : Theme.Dim;
        gfTime.Value = !gameWasRunning ? "N/A" : (gmSeenLate ? "Over " : "") + (min >= 60 ? min / 60 + " h " + min % 60 + " min" : min < 1 ? "1 min" : min + " min"); gfTime.Tint = gfGame.Tint;
        gfCpu.Value = Pct(cpuVal); gfGpu.Value = Pct(gpuVal); gfGpu.Side = gmTemp > 0 ? gmTemp + " \u00B0C" : ""; gmFacts.Show2();
    }
    // Once a second while the page is on screen; the temperature (NVIDIA only) every five seconds.
    void GmLive() {
        GmFacts();
    }
    void GmFillPick() {
        gmPick.Items.Clear();
        foreach (string n in ListApps().Select(a => a.Name.ToLower()).Distinct().OrderBy(x => x)) gmPick.Items.Add(n);
    }
    void GmAddCustom() {
        string n = gmPick.Text.Trim().ToLower(); if (n.EndsWith(".exe")) n = n.Substring(0, n.Length - 4);
        if (n.Length == 0 || n.Contains(",")) return;
        if (GmProtected(n)) { SetStatus(n + " is protected (Windows, the game, voice chat or streaming) and is never changed."); return; }
        if (!gmCustom.Items.Contains(n)) gmCustom.Items.Add(n);
        gmPick.Text = ""; GmSaveCustom(); GmLayout();
    }
    void GmSaveCustom() { Settings.Set("gm_custom", string.Join(",", gmCustom.Items.ToArray())); gmCustom.Refill(); }

    // Launchers, browsers and other programs that Windows sometimes takes for a game.
    static readonly string[] NotGames = { "chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "yandex", "browser", "battle.net", "riotclientux", "riotclientservices", "eadesktop", "origin", "upc", "ubisoftconnect", "galaxyclient", "playnite.desktopapp", "playnite.fullscreenapp", "vlc", "mpc-hc64", "mpc-be64", "code", "devenv", "photoshop", "blender", "unity", "unityeditor", "unrealeditor", "davinci resolve", "resolve", "powershell", "cmd", "rundll32", "java", "javaw", "python", "node" };
    internal static bool IsHelperApp(string n) { n = n.ToLower(); return Array.IndexOf(NotGames, n) >= 0 || Array.IndexOf(GmBalanced, n) >= 0 || n.Contains("believer"); }
    internal static bool GmProtected(string n) {
        n = n.ToLower();
        return Array.IndexOf(GmNever, n) >= 0 || Array.IndexOf(KeepApps, n) >= 0 || n == GameProc.ToLower() || n.Contains("anticheat") || n.Contains("easyanticheat") || n.Contains("battleye");
    }

    // Names of processes to lower in the given mode (processes are matched by name, without .exe).
    HashSet<string> GmTargets(int mode) {
        HashSet<string> t = new HashSet<string>();
        if (mode == 2) { foreach (string s in gmCustom.Items) t.Add(s.ToLower()); return t; }
        foreach (string s in GmBalanced) t.Add(s);
        if (mode == 1) foreach (AppRow a in ListApps()) t.Add(a.Name.ToLower());
        return t;
    }

    // The game that runs now (Fortnite or one chosen on the Games page), or null.
    static string RunningGame() {
        Process[] gp = Process.GetProcessesByName(GameProc); foreach (Process x in gp) x.Dispose(); if (gp.Length > 0) return "Fortnite";
        return null;
    }
    static HashSet<string> GameProcs() {
        HashSet<string> r = new HashSet<string>(); r.Add(GameProc.ToLower());
        return r;
    }

    void GmTick() {
        string name = RunningGame(); bool running = name != null, news = running != gameWasRunning || (running && name != gmGameName);
        if (running && (!gameWasRunning || name != gmGameName)) { gmSeen = DateTime.Now; gmSeenLate = (DateTime.Now - appStart).TotalSeconds < 12; GmPicture(name); }
        if (running) gmGameName = name;
        gameWasRunning = running;
        if (gmToggle.On) { if (running && !gmActive) GmStart(); else if (!running && gmActive) GmEnd(); else if (news) GmRefreshState(); } else if (news) GmRefreshState();
    }

    void GmStart() {
        gmActive = true; gmApplied.Clear(); gmSince = DateTime.Now; HashSet<string> games = GameProcs();
        if (Settings.ReadOnly) { SetStatus("Game Mode: read-only mode is on, nothing was changed."); GmRefreshState(); return; }
        if (gmTimerHold.On) { uint now; gmTimerHeld = NtSetTimerResolution(5000, true, out now) == 0; }
        HashSet<string> targets = GmTargets(GmMode); int me = Process.GetCurrentProcess().Id, session = Process.GetCurrentProcess().SessionId;
        CpuSplit split = CpuSplit.Get(); bool move = gmCores.On && split.Useful; long bg = (long)split.Background;
        foreach (Process pr in Process.GetProcesses()) {
            try {
                string n = pr.ProcessName.ToLower();
                if (pr.Id == me || pr.SessionId != session) continue;
                bool game = games.Contains(n);
                if (game && (!gmGameHigh.On || PlayGame.HandsOff(n))) continue;
                if (!game && (!targets.Contains(n) || GmProtected(n))) continue;
                GmEntry e = new GmEntry(); e.Game = game; e.Pid = pr.Id; e.Start = pr.StartTime; e.Name = pr.ProcessName;
                ProcessPriorityClass was = pr.PriorityClass, want = game ? ProcessPriorityClass.High : ProcessPriorityClass.BelowNormal;
                e.Was = was; e.Set = was;
                bool already = game ? (was == ProcessPriorityClass.High || was == ProcessPriorityClass.RealTime) : (was == ProcessPriorityClass.BelowNormal || was == ProcessPriorityClass.Idle);
                if (!already) { pr.PriorityClass = want; e.Set = want; e.Pri = true; }
                if (move && !game) {  // only background apps move; the game is never touched
                    try {
                        long wm = (long)pr.ProcessorAffinity, to = wm & bg; if (to == 0) to = bg;
                        if (to != wm) { pr.ProcessorAffinity = (IntPtr)to; e.WasMask = wm; e.SetMask = to; }
                    } catch { }
                }
                if (e.Pri || e.SetMask != 0) gmApplied.Add(e);
            } catch { } finally { pr.Dispose(); }
        }
        List<MiniTable.Row> log = new List<MiniTable.Row>();
        foreach (GmEntry e in gmApplied) log.Add(new MiniTable.Row { T = new[] { e.Name, PrioName(e.Was), PrioName(e.Set) + (e.SetMask != 0 ? ", " + split.Where : ""), "active" }, Tint = Theme.Good });
        // 3.3.3: the background services, after the apps (GmServices)
        gmPaused = gmSvcs.On ? GmServices.Pause() : new List<string>(); gmSvcRow0 = log.Count;
        foreach (string n in gmPaused) log.Add(new MiniTable.Row { T = new[] { GmServices.Titles(new[] { n }) + " (service)", "Running", "Paused", "active" }, Tint = Theme.Good });
        if (gmPaused.Count > 0) Journal.Add("gamemode-services", "services", "-", "paused while " + gmGameName + " runs: " + GmServices.Titles(gmPaused), "ok");
        gmLog.Set(log); GmLayout();
        int moved = gmApplied.Count(e => e.SetMask != 0);
        Journal.Add("gamemode-priority", "process priority", "-", gmApplied.Count + " process(es), mode " + GmModeName[GmMode] + (moved > 0 ? ", " + moved + " moved to " + split.Where : ""), "ok");
        SetStatus("Game Mode active: " + gmApplied.Count(e => e.Pri) + " priority change(s)" + (moved > 0 ? ", " + moved + " app(s) moved to " + split.Where : "")
            + (gmPaused.Count > 0 ? ", " + gmPaused.Count + " background service(s) paused" : "") + ". Undone when " + gmGameName + " closes.");
        GmRefreshState();
    }

    static string PrioName(ProcessPriorityClass p) { return p == ProcessPriorityClass.BelowNormal ? "Below normal" : p == ProcessPriorityClass.AboveNormal ? "Above normal" : p.ToString(); }

    void GmEnd() {
        int back = 0; if (gmTimerHeld) { uint now; NtSetTimerResolution(5000, false, out now); gmTimerHeld = false; }
        for (int i = 0; i < gmApplied.Count; i++) {
            GmEntry e = gmApplied[i]; string state;
            try {
                using (Process pr = Process.GetProcessById(e.Pid)) {
                    if (pr.StartTime != e.Start) state = "closed";
                    else {
                        bool did = false, other = false;
                        if (e.Pri) { if (pr.PriorityClass == e.Set) { pr.PriorityClass = e.Was; did = true; } else other = true; }
                        if (e.SetMask != 0) { if ((long)pr.ProcessorAffinity == e.SetMask) { pr.ProcessorAffinity = (IntPtr)e.WasMask; did = true; } else other = true; }
                        state = !did ? "changed by someone else, left as is" : other ? "partly restored (the rest was changed by someone else)" : "restored";
                        if (did) back++;
                    }
                }
            } catch { state = "closed"; }
            if (i < gmLog.Rows.Count) { gmLog.Rows[i].T[3] = state; gmLog.Rows[i].Tint = state == "restored" ? Theme.Good : Theme.Dim; }
        }
        gmLog.Invalidate(); int svcBack = GmServicesBack(); TimeSpan len = DateTime.Now - gmSince;
        Settings.Set("gm_last", gmSince.ToString("s", System.Globalization.CultureInfo.InvariantCulture) + "|" + (len.TotalHours >= 1 ? (int)len.TotalHours + " h " + len.Minutes + " min" : Math.Max(1, (int)len.TotalMinutes) + " min") + "|" + gmGameName.Replace("|", " "));
        gmApplied.Clear(); gmActive = false;
        Journal.Add("gamemode-priority", "process priority", "-", back + " process(es) restored", "reverted");
        SetStatus("Game Mode ended: " + back + " app(s) back to their normal priority" + (svcBack > 0 ? ", " + svcBack + " background service(s) started again" : "") + ".");
        GmRefreshState();
    }

}

// 3.3.3: while the game runs, a few Windows background services that read the disk or send data are stopped, and they are
// started again when the game closes. Rules:
// - only a service that is running now and is not disabled is stopped; only the ones stopped here are started again;
// - the start type is never changed, so a restart of the PC always brings them back too;
// - the names are saved before anything is stopped, so if the app is closed or crashes, its next start puts them back.
// The self-test swaps State/Disabled/Stop/Start for fakes (Real = false): tests never touch a real service.
static class GmServices {
    public class Svc { public string Name, Title, Why; }
    public static readonly Svc[] All = {
        new Svc { Name = "WSearch", Title = "Windows Search indexer", Why = "reads your files to keep the search index up to date" },
        new Svc { Name = "SysMain", Title = "SysMain", Why = "reads apps from the disk ahead of time" },
        new Svc { Name = "DiagTrack", Title = "Diagnostic data (telemetry)", Why = "collects and sends usage data to Microsoft" } };
    public static bool Real = true;
    public static Func<string, int> State = RealState;  // 4 running, 1 stopped, 0 unknown or not installed (sc.exe codes)
    public static Func<string, bool> Disabled = RealDisabled;
    public static Action<string> Stop = Services.Stop, Start = Services.Start;
    public static string FilePath { get { return Path.Combine(Store.Dir, "gm_services.txt"); } }

    static int RealState(string n) {
        Match m = Regex.Match(Sys.Run("sc.exe", "query \"" + n + "\""), @"STATE\s*:\s*(\d+)");  // the numbers are not translated
        return m.Success ? int.Parse(m.Groups[1].Value) : 0;
    }
    static bool RealDisabled(string n) {
        using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + n)) {
            object v = k == null ? null : k.GetValue("Start"); return k == null || (v is int && (int)v == 4);
        }
    }
    static bool Off { get { return Real && SignInTask.DevRun; } }  // --shots and the other test runs never change this PC

    public static List<string> Saved() {
        try { return File.Exists(FilePath) ? File.ReadAllLines(FilePath).Select(l => l.Trim()).Where(l => All.Any(s => s.Name == l)).Distinct().ToList() : new List<string>(); }
        catch { return new List<string>(); }
    }
    public static string Titles(IEnumerable<string> names) { return string.Join(", ", names.Select(n => All.First(s => s.Name == n).Title).ToArray()); }

    // Stops the running ones; returns the names it stopped.
    public static List<string> Pause() {
        List<string> stop = new List<string>(), done = new List<string>();
        if (Off) return done;
        foreach (Svc s in All) { try { if (State(s.Name) == 4 && !Disabled(s.Name)) stop.Add(s.Name); } catch { } }
        if (stop.Count == 0) return done;
        List<string> keep = Saved(); foreach (string n in stop) if (!keep.Contains(n)) keep.Add(n);
        Directory.CreateDirectory(Store.Dir); File.WriteAllLines(FilePath, keep.ToArray());  // first, so they come back even after a crash
        foreach (string n in stop) { try { Stop(n); done.Add(n); } catch { } }
        return done;
    }
    // Starts again the ones stopped here that are not running and not disabled now; returns their names.
    public static List<string> Resume() {
        List<string> back = new List<string>();
        if (Off) return back;
        foreach (string n in Saved()) { try { if (!Disabled(n) && State(n) != 4) { Start(n); back.Add(n); } } catch { } }
        try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { }
        return back;
    }
}
