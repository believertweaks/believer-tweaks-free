// Settings storage and the change journal (history of every system change with old/new values and verification state).
using System;
using System.Collections.Generic;
using System.IO;

static class AppInfo {
    public const string Version = "3.5.0";
    // What changed in this version, for the Settings page: short lines. The full history is below.
    // The installer's "What is new" shows the first 4, two lines each: keep them under ~105 characters.
    public static readonly string[] News = {
        "A new look: every page in the menu, rounded cards and one clear font. Settings has large text too.",
        "Network preset Stable is free now: Wi-Fi stays awake and Windows shares no updates with other PCs.",
        "Believer power plan: a copy of your own plan at full speed. Switch it off and yours is back.",
        "Benchmark: copy your before and after as a picture, ready to paste into Discord.",
    };
    public const string Changelog =
        "3.5.0  A new look for the app and its installer: every page is in the menu at once, tweaks are rounded cards in rows, one font everywhere, and large text in Settings. The Backups page is called Undo. Free: the network preset Stable (Wi-Fi stays awake, Windows shares no updates with other PCs). Believer power plan: a copy of your own plan at full speed while the PC is plugged in; switching it off brings your plan back and removes the copy. Benchmark: copy your before and after as a picture. Plus: Smart Lab records runs before and after a change and says if it helped on this PC; two more network presets, Low delay and Streaming; the Performance power plan; maintenance with one button on Cleanup; a list of the apps Windows came with, to remove and put back; Startup shows what each program cost the last start of Windows. Premium: when a test gets worse, Smart Lab finds the one setting behind it. Fixed: in the full app the words Games, Settings, Theme, the Fix buttons and a few more showed as random letters.\r\n" +
        "3.4.0  PC X-Ray: once after the sign-in, and any time from PC Check. It reads your hardware settings, measures short CPU freezes and the ping to your router, looks at the CPU use of background apps and at the recommended settings, then shows a setup score from 0 to 100 and what to fix first. It changes nothing, and the score is not an FPS number. Free: the settings of Plus and Premium are listed too, locked, with the plan that has them; after paying, Free downloads the full app, checks its signature and installs it in its own place, and keeps your changes, the undo and your sign-in. If that install fails, Free stays and says so. Safer changes: when the app or the PC stops in the middle of a change, the next start puts the values back or shows the setting as on, so it can be undone.\r\n" +
        "3.3.3  A new look for the app and its installer: a deeper dark background, a brighter mint accent, the Poppins heading font, a soft glow on the main buttons and new tweak cards with colored tags. Benchmark: a before and after report with bars for average FPS, 1% and 0.1% lows, and the last run before shown in the frame-time chart; tweak cards show what a setting changed in your own runs (PROVEN only when nothing else changed). Home: the next step says why it helps and opens the right page. Plus and Premium: on first start pick Low FPS, Stutters or Network lag for a check that only reads, then one suggestion with why, when to leave it off and how to undo it; measure first, or apply only that one after a restore point. Game Mode can pause Windows Search, SysMain and telemetry while you play and starts them again after the game (off by default). Undo my changes works without a plan, and undo without our server's settings now names the setting. Keyboard: Tab stays inside the sign-in and setup screens.\r\n" +
        "3.3.2  Free: four game settings from the full app (Optimizations for windowed games, Hardware-accelerated GPU scheduling, the high-performance GPU for Fortnite and Fortnite without fullscreen optimizations), each with its own Undo. Plus: Windows Security scans at low priority, Windows cleanup keeps the DirectX shader cache, the Fault Tolerant Heap can be turned off, and the highest refresh rate for Fortnite on NVIDIA. Premium: UDP receive offload off on the network card. Setup and Optimize now stop before changing anything when Windows can't create a restore point: try again or cancel. Undo keeps the original values until they are confirmed back, also after a restart, and uninstalling keeps unfinished recovery data.\r\n" +
        "3.3.1  Signed update details, more reliable power plan detection, safer network changes and clearer setting descriptions. Older changes can still be undone.\r\n" +
        "3.3.0  The settings of Plus and Premium now come from our server with your sign-in, made for your PC: the app downloads them once (the first time it opens again by itself to show them) and keeps them, so undo works offline and after a plan ends. The full app is downloaded with your Discord account, from the website or with one-click update. Free: \"Download the full app\" opens the download already signed in.\r\n" +
        "3.2.0  A calmer look for the app and its installer: quiet dark blue, flat cards and one accent color, in the dark and the light theme. Every page and switch is where it was.\r\n" +
        "3.1.1  New PC or Windows reinstalled: when every place of your plan is taken, the sign-in screen can move one to this PC. Every Premium plan covers 3 PCs, also the plans bought as Pro. The app shows that it is creating a restore point instead of standing still. Free: the Tweaks page leads to the free settings in the Tweak Library. Clearer sign-in page in the browser.\r\n" +
        "3.1.0  New look with a resizable window, full screen and search (Ctrl+K). New pages: Fixes (one-button repairs, and a check for settings other tweak tools left behind) and Games (Game Mode and switches for every installed game). Find the lag: measures every stop on the way to the Fortnite servers. Your setup as a code. The app can stay in the tray and start with Windows. Backups shows every tweak that is on with its own Undo. The app is English only. Tweak Library: 217 settings in 11 groups, with Recommended and Switched on lists and cards that show their full text. Download tuner (Premium): finds the Windows setting that keeps your ping lowest while something downloads. \"Did it help?\" on the Benchmark page compares groups of runs. BIOS checklist: memory channels, TPM and tips to check by hand. Undo last changes and a rescue file. New Cleanup and Startup pages. Undo now keeps binary and list values exactly; cleanup never follows links into other folders.\r\n" +
        "3.0.0  Tweak Library: 135 more settings, each on its own switch, in 8 categories (built-in apps, ads and suggestions, privacy, background apps and updates, services, scheduled tasks, power, network card), with search, Apply recommended and Undo for each category; only settings that can change on your PC are shown. New plans: Plus (every tweak page and the library) and Premium (also the network card tuner, the BIOS checklist and a third PC); plans bought as Pro count as Premium. Network card tuner (Premium): power saving, Large Send Offload and flow control off, buffers raised to what your driver allows. BIOS checklist (Premium, System page): memory profile, Resizable BAR, Secure Boot and BIOS age, with where to find each on your board. Bufferbloat test (Network page): how much your ping grows when the line is busy, graded A+ to F. More cleanup: error reports, the Delivery Optimization cache, Epic Games Launcher logs, crash dumps, the thumbnail cache and old driver installers.\r\n" +
        "2.7.0  Russian and Ukrainian: pick the language in Settings (the first start follows Windows). One-click update: the app downloads the new version, checks it and installs it by itself. Game Mode (Pro) can move background apps off the cores Fortnite uses, on CPUs with P- and E-cores or two core dies. Creator codes: put a streamer's code in Account to support them; your price stays the same.\r\n" +
        "2.6.0  Settings Guard (Pro, on the Backups page): Windows, driver and Fortnite updates sometimes reset tweaks; the guard checks yours when you sign in to Windows and every 15 minutes while the app is open, and puts back what was reset. It never turns a security protection off again by itself. New RISKY section with three strong tweaks that have a real cost (CPU security mitigations off, the Windows hypervisor off, CPU idle states off): each shows its risk and needs your confirmation, and none is part of Optimize now or a profile.\r\n" +
        "2.5.0  Bottleneck analysis (Pro): while a Benchmark run records Fortnite, the app watches every CPU core, the graphics card, video memory, driver delays and memory, then tells you what holds your FPS back (the graphics card, the processor, driver delays, memory or a frame limit) and what to do about it on your PC. Live GPU and CPU numbers while it records, and the verdict on Home.\r\n" +
        "2.4.0  New layout: a narrow icon sidebar and a cleaner Home with your optimizations (one switch per page), your last FPS and latency results and the next step to take. Tweaks are a clean list now: click one for the details. Full screen: the button at the top right, a double click on the top bar, or F11. Shorter texts everywhere. Home shows real CPU and GPU numbers on PCs where Windows counters were off.\r\n" +
        "2.3.0  New tweak pages in Pro: FPS Boost, GPU, Input Lag, Network and System, each with a summary, Apply recommended and Undo this page, and its tweaks split into Surface (Windows settings) and Deep (drivers, power plan, scheduler). The GPU page shows your card's temperature, clock, load and power live and what holds it back; the System page does the same for the CPU; the Network page finds your best Fortnite region by pinging every one. 13 new tweaks: NVIDIA maximum performance, Low Latency Mode and a 10 GB shader cache (in Fortnite's own driver profile), Memory Integrity off, windowed-game optimizations, GPU scheduling, power throttling off, unparked CPU cores, GPU in MSI interrupt mode, memory compression off, network card power saving and interrupt moderation off, no network throttling. Home has a new checklist, Your road to max FPS, that ticks itself off as you go. New tools: Benchmark (real FPS in Fortnite with 1% and 0.1% lows, stutters, a frame-time chart and history compared with your first run; Free and Pro), Latency Test (stutter score before and after your changes) and a mouse polling-rate test. Removed: Fortnite Settings, Profiles, Network Analyzer, RAM cleaner, DNS optimizer, Game Ready and nine tweaks that did not help games (still shown while on, so you can undo them).\r\n" +
        "2.2.0  Fortnite Settings: sets the game's graphics for the most FPS on your PC (Max FPS in Performance mode, or Balanced on DirectX 12 for strong cards) with an FPS limit that matches your monitor. Your settings file is saved first; Restore or Revert all puts it back exactly. Free applies the recommended preset, Pro picks either preset and the FPS limit.\r\n" +
        "2.1.0  PC Check: finds setup mistakes that cost FPS: a monitor below its refresh rate (fixed in one click), the monitor cable in the motherboard, memory without XMP / EXPO, a missing or old graphics driver, Fortnite on the weak graphics or on a hard drive, power saver, a full disk. Runs on its own at start.\r\n" +
        "2.0.2  New look: charcoal design with framed panels, green switches, a new Home (score ring, live tiles), tweak cards with coloured icons, and your account at the bottom of the sidebar. Tweaks page in Free: Apply recommended and Revert all. GPU choice and the fullscreen fix are skipped on PCs that do not need them (one GPU, or no Fortnite).\r\n" +
        "2.0.1  Buying Pro: Get Pro opens the plans in your browser, already tied to your Discord account; Manage plan opens your subscription (change the card or cancel).\r\n" +
        "2.0.0  Two apps: Believer Tweaks Free (6 basic tweaks, one-click optimize, cleanup, startup, backups; free with a Discord sign-in) and Believer Tweaks Pro (everything, opens with a Pro plan). They share your changes, backups and sign-in.\r\n" +
        "1.9.0  Simpler app: Proof Lab, Diagnostics and the Fortnite page are gone; the Fortnite tweaks moved to System & FPS.\r\n" +
        "1.8.1  Join our Discord: a link in the sidebar and on the sign-in screen.\r\n" +
        "1.8.0  Sign-in with Discord (no e-mail or password), your own display name, free plan with basic tweaks for everyone signed in, PRO tags on Pro tweaks.\r\n" +
        "1.7.0  New look: graphite monochrome design, sidebar with names and sections, Welcome screen with clock and live graphs, new icon, installer;\r\n" +
        "       own rounded text fields, number fields with -/+, drop-down lists, check boxes and smooth buttons instead of the stock Windows ones;\r\n" +
        "       DNS ranking: 7 servers tested from your PC, sorted by answer time, the fastest marked Recommended, one-click Choose.\r\n" +
        "1.6.0  First-run setup (profile for your PC, Game Mode, restore point), 6-digit e-mail codes with 'send again', update check.\r\n" +
        "1.5.0  Sign-in screen on start (accounts, free during launch; 1 / 3 / 12-month plans ready), 60-second FPS benchmark with live overlay and history.\r\n" +
        "1.4.0  Game Mode (background apps get lower CPU priority while Fortnite runs, restored after) and Boost-Ups (scheduled quick actions).\r\n" +
        "1.3.1  Dark scroll bars, lists and combo boxes, sharp text on 125-200 % screens, layout fixes.\r\n" +
        "1.3.0  Animations, notifications, accent colour, GPU and ping on Home, OPTIMIZE NOW, game servers, browser cache cleanup.\r\n" +
        "1.2.0  Accounts and licensing, backup journal with verification, hardware-aware profiles, diagnostics center, new interface.\r\n" +
        "1.1.0  Proof Lab (A/B tests of every tweak with real Fortnite frame times), tweak details.\r\n" +
        "1.0.0  First release.";
}

static class Settings {
    static Dictionary<string, string> d;
    static string FilePath { get { return Path.Combine(Store.Dir, "settings.txt"); } }
    static void Ensure() { if (d == null) d = Store.Load(FilePath); }
    public static string Get(string key, string def) { Ensure(); string v; return d.TryGetValue(key, out v) ? v : def; }
    public static void Set(string key, string val) { Ensure(); d[key] = val; Store.Save(FilePath, d); }
    public static void ClearCache() { d = null; }
    // Only how the app looks and behaves: Game Mode, Boost-Ups, Settings Guard and results stay.
    public static void Reset() { Ensure(); foreach (string k in new[] { "theme", "large_text", "accent_v2", "anim", "notify", "homeping", "close_to", "win_size" }) d.Remove(k); Store.Save(FilePath, d); }
    public static bool ReadOnly { get { return Get("readonly", "0") == "1"; } }
    public static bool Dark { get { return Get("theme", "dark") == "dark"; } }
}

class JournalEntry { public string Id, Time, Tweak, Key, Old, New, State, Operation; }

static class Journal {
    static readonly object L = new object();
    static string FilePath { get { return Path.Combine(Store.Dir, "journal.log"); } }
    static string Clean(string s) { return s == null ? "<absent>" : s.Replace("\t", " ").Replace("\r", " ").Replace("\n", " "); }

    // states: pending (written before the change), ok (change verified), failed, reverted
    public static string Add(string tweak, string key, string oldv, string newv, string state, string operation = "") {
        string id = Guid.NewGuid().ToString("N");
        lock (L) {
            Directory.CreateDirectory(Store.Dir);
            File.AppendAllText(FilePath, id + "\t" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\t" + tweak + "\t" + Clean(key) + "\t" + Clean(oldv) + "\t" + Clean(newv) + "\t" + state + "\t" + Clean(operation) + "\r\n");
        }
        return id;
    }

    public static List<JournalEntry> All() {
        List<JournalEntry> r = new List<JournalEntry>();
        lock (L) {
            if (!File.Exists(FilePath)) return r;
            foreach (string line in File.ReadAllLines(FilePath)) {
                string[] p = line.Split('\t');
                if (p.Length < 7) continue;
                JournalEntry e = new JournalEntry();
                e.Id = p[0]; e.Time = p[1]; e.Tweak = p[2]; e.Key = p[3]; e.Old = p[4]; e.New = p[5]; e.State = p[6]; e.Operation = p.Length > 7 ? p[7] : "";
                r.Add(e);
            }
        }
        return r;
    }

    public static void SetState(string id, string state) {
        lock (L) {
            if (!File.Exists(FilePath)) return;
            string[] lines = File.ReadAllLines(FilePath);
            for (int i = 0; i < lines.Length; i++) {
                if (!lines[i].StartsWith(id + "\t")) continue;
                string[] p = lines[i].Split('\t');
                if (p.Length >= 7) { p[6] = state; lines[i] = string.Join("\t", p); }
            }
            File.WriteAllLines(FilePath, lines);
        }
    }

    public static int Pending() { int n = 0; foreach (JournalEntry e in All()) if (e.State == "pending") n++; return n; }
    public static void Clear() { lock (L) { try { File.Delete(FilePath); } catch { } } }
}
