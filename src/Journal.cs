// Settings storage and the change journal (history of every system change with old/new values and verification state).
using System;
using System.Collections.Generic;
using System.IO;

static class AppInfo {
    public const string Version = "4.0.10";
    // What changed in this version, for the Settings page: short lines. The full history is below.
    // The installer's "What is new" shows the first 4, two lines each: keep them under ~105 characters.
    public static readonly string[] News = {
        "Safer undo: the app marks each old value it saves, and asks before it puts back one it did not save.",
        "Sign-in holds on when the internet drops for a moment, and shows a link when no browser opens.",
        "Sign out and a late answer from our server can no longer mix up two accounts on one PC.",
        "Your account page online can change your e-mail, sign out every PC and delete the account.",
        "Fixed: when Windows refuses to put your old DNS servers back, the app keeps them and can try again.",
        "New page DNS: ranks DNS servers by answer time. One click switches, another puts yours back.",
        "Three new settings: Notepad and Paint without AI, and no maker's apps that install themselves.",
        "New page Resources: Windows tools, driver and program downloads from the makers' own sites, and guides.",
        "New Account page look: your picture in a ring, your plan and your PCs in clear cards.",
        "Click your account in the menu for Settings, Rate the app, Discord and Sign out.",
        "Game Mode is free: one round button gives Fortnite more CPU while it runs and undoes it afterwards.",
        "One page Tweaks: every setting is a card with a switch that works at once. Search goes through all of them.",
        "One app for every plan: paid settings stand below your own with their plan. Only my plan hides them.",
        "A bar at the top counts the changes that start working after a restart, with a button for it.",
        "PC Check notices when the BIOS was reset: memory speed or Resizable BAR that got lost.",
        "Rate the app with stars. It asks once, after a week, and never during a game.",
        "Upgrade opens the plans on our website. The button I paid: install it here is on the Account page now.",
        "New Account page: your plan, PCs, codes and sign-in in one place. A PC is removed only after you confirm.",
        "New sign-in screen: Create account or Sign in, then Discord or an e-mail and a password.",
        "The request for a review on Home has a No thanks now: one press and it never comes back.",
        "Safer updates: a new version is downloaded into a folder that other programs cannot change.",
        "Installed outside Program Files? Other programs can no longer change the files in the app's own folder.",
        "Fixed: one setting Windows refused could stop every later change (Cannot verify rollback files).",
        "The notice about a new version is in the middle of the screen now, not in the corner.",
        "After a Fortnite update: a card on Fixes shows what changed and can clear the old shader cache.",
        "Before a setting goes on, the app tells you when this PC uses what it would stop.",
        "Believer Aim is free now and needs no account. A card at the bottom of Home opens or downloads it.",
        "X-Ray: the button Copy report puts the result into a help post as text.",
        "Small laptop screens: the window fits, and the buttons stay in sight.",
        "PC Check sets the graphics card for Fortnite with one button. It no longer sends you to Pro for it.",
        "Fixed: Fortnite was called not installed when the Epic launcher is set up for one user only.",
        "Fixed: on Intel processors with P-cores and E-cores the power plan now sets both kinds.",
        "Fixed: Clear the shader cache also finds the folders of AMD, Intel and newer NVIDIA drivers.",
        "New versions: a page in the menu and a notice after the PC starts. Settings turns the notice off.",
        "Benchmark also measures VALORANT and Counter-Strike 2, and shows an example of the Freeze Detective.",
    };
    public const string Changelog =
        "4.0.10  Safer undo. The app marks each old value it saves in a place only administrators can change. When a saved value has no mark, it is not put back by itself: the app shows what it would write and asks. The rescue file leaves such values out. What older versions saved is taken over at the first start and is undone as before.\r\n" +
        "4.0.9  Accounts and sign-in. The sign-in waits through a short loss of the connection, shows its link when no browser opens and says why a code was refused. An answer that comes late, after Cancel or Sign out, is thrown away. Sign out says what happened on this PC and on our server. When your plan can't be checked, the app says so and tries again, and it does not send you to pay a second time. The account page online can change the e-mail address, sign out every PC and delete the account; changes like these ask for a fresh sign-in. Fixed: when Windows refused to put the old DNS servers back, their backup could get lost. Now it is kept until Windows really uses them again.\r\n" +
        "4.0.8  A new page DNS in every plan: it asks seven public DNS servers and the one of your router the same six names, puts them in order of their answer time and switches to the one you choose. Put back my DNS returns the servers you had, and the change is on the Undo page too. A faster DNS server can open the launcher, stores and websites sooner. It does not change your ping in a match.\r\n" +
        "4.0.7  Eight new settings. In every plan: Notepad and Paint without AI, and no apps that come with a mouse or keyboard by themselves. Plus: big Windows updates half a year later, Bluetooth off, and Windows services share processes again. Premium: no old IPv6 tunnels, and Wi-Fi that stays with one router (Intel cards). A new page Resources opens Windows tools, the makers' own download pages, guides and our Discord. The app downloads nothing from there by itself. The Account page has a new look, and a click on your account in the menu opens Settings, Rate the app, Discord and Sign out. Long names of settings are no longer cut.\r\n" +
        "4.0.6  Game Mode is in the free app: the whole page works for Fortnite, in all three modes. Plus adds other games and Boost-Ups. All settings are on one page called Tweaks: cards with a switch that works at once, a search over everything, and risky ones in a section of their own. The menu is the same in every plan, and what a plan does not have is shown below your own settings with the plan it belongs to (Only my plan hides it). A bar at the top counts the changes that start working after a restart. PC Check remembers the BIOS version, the memory speed and Resizable BAR and says when they got lost, for example after a BIOS update. The BIOS page (Premium) has groups, a search and 18 more settings. It only gives advice and writes nothing to the BIOS. The app can be rated with stars: it asks once, a week after the first day. The full app is called Believer Tweaks, without Pro. Upgrade opens the plans on our website.\r\n" +
        "4.0.5  A new sign-in screen: pick Create account or Sign in, then Discord or an e-mail. The code to compare with the page in your browser is easier to read. The Account page is new: your plan, your PCs, the name, promo and creator codes, and a link to your account online. Removing a PC asks first.\r\n" +
        "4.0.4  The button is called Sign in now: the page in your browser takes Discord or an e-mail and a password. The request for a review on Home can be turned off for good with No thanks, and it stays away while a game runs. In the full app, the timer row of Game Mode no longer sends you to a retired setting: newer Windows gives each program its own timer.\r\n" +
        "4.0.3  Safer updates and installs. A new version is downloaded into a folder that only administrators can write to, so no other program can swap the file before it starts. When the app is installed outside Program Files, in a folder of its own, that folder now gets the same rules as Program Files. With other files in the same folder its rules stay as they are.\r\n" +
        "4.0.2  Fixed: when Windows refused one setting, every later change stopped with \"No settings changed. Cannot verify rollback files.\" Such a setting no longer blocks the others, and a PC that is stuck is put right when the app starts. Your saved original settings stay as they are.\r\n" +
        "4.0.1  The small window about a new version, which comes after the PC starts, is in the middle of the screen now and not in the corner.\r\n" +
        "4.0.0  Premium: the Freeze Detective. While Benchmark runs, the app listens to Windows' own event tracing and looks for what made the game stand still: a program, a driver, the drive, the graphics card or the game itself. It names a cause only when that explains enough of the freeze, says what to do about it, and never opens the game. Premium: My CPU, a power plan for the kind of cores your processor has, with every line explained and on its own switch; on a Ryzen X3D with two groups of cores it checks what AMD's driver needs and leaves the plan alone. Premium: the interrupt map on the Latency Test page shows for 20 seconds which driver interrupts which core. When one core does most of that work for several devices, it offers to move the graphics card or the network card to another core, and a second map after the restart says whether to keep it. Premium: the BIOS checklist has a page of its own. It reads your board, processor, memory and graphics card and sorts its hints: what to do, what to check, what is worth a try, what to leave alone and what is right already. Each one names its place in the menus of ASUS, MSI, Gigabyte and ASRock boards, says when to leave it and how to go back, and the list can be copied to your phone. The app changes nothing in the BIOS. Plus: the Games page has a tile for each game, with maximum performance, Low Latency Mode and the highest refresh rate in the NVIDIA profile of that game. Plus: a check of the network card and its cable, a check of the mouse and its USB port, and PC health, which reads hardware errors, driver resets, blue screens and drive problems from Windows' own log. Plus: three new settings (background downloads leave room for your game, OneDrive uploads only with spare speed, no update restarts from 8 am to 2 am), and a setup code can be used in part, with one tick per setting. Every edition: a card on Fixes shows what an update of Fortnite changed on this PC and can clear the old shader cache. Before a setting goes on, the app looks whether this PC uses what it would stop, such as a second keyboard layout, and asks; the buttons that switch on many settings leave such ones out. Benchmark also measures VALORANT and Counter-Strike 2. A new version gets a page of its own in the menu and a notice after the PC starts, which Settings turns off. X-Ray copies its result as text for a help post, without your account or your files. The full app opens faster. The window fits small laptop screens, and the buttons of the setup and of the X-Ray stay in sight. Free: Believer Aim is free and needs no account, PC Check sets the graphics card for Fortnite with one button, and Benchmark shows an example of the Freeze Detective. The page Get Pro shows Plus and Premium side by side, with their prices, the 14-day refund and what each one adds for the parts of this PC. Fixed: on processors with P-cores and E-cores the power plan and the processor settings of the library reached one kind of core only; a plan made by 3.5.0 gets the missing values by itself. Fixed: with an Epic Games Launcher that is installed for one user only, the app said Fortnite was not installed and left out its settings; undo of those settings also works after the game moved to another folder. Fixed: the setting for NVMe drives, also part of the Performance power plan, could let a drive sleep sooner instead of later; it is put right by itself. Fixed: Clear the shader cache did not know the folders of AMD, Intel and newer NVIDIA drivers. Fixed: the settings of a network card belong to that card now, also after a Windows upgrade gave it another number. Fixed: a slow moment from before the recording could count as a stutter. Fixed: on boards that report the clock of the memory, DDR4-3600 was shown as 1800.\r\n" +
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
