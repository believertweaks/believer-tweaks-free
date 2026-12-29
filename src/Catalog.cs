// The tweak library (3.0): many small settings, each on its own switch, grouped in categories.
// Every item is an ordinary Tweak: registry values are saved before they change, actions bring their own undo, all of it is journaled.
// Kinds of items: registry settings (privacy, ads, Edge, updates), Windows services (start type), scheduled tasks (enabled or not)
// and built-in apps (removed for this Windows account, put back from the copy Windows keeps or from the Microsoft Store).
// Items Windows does not have, or already has set the same way, are not offered: the counts only include what can change here.
// Tier: 0 = Free, 1 = Plus, 2 = Premium. The Free app compiles only the Free items.
// The library never writes a value one of the main tweaks writes, so undoing one never breaks the other (the self-test checks it).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Win32;

class CatDef {
    public string Key, Title, Sub, Icon; public int Tier;
    // A one-word name for the buttons on the library page.
    public string Short { get { switch (Key) { case "apps": return "Apps"; case "ui": return "Ads"; case "desktop": return "Explorer"; case "gaming": return "Gaming"; case "browsers": return "Browsers"; case "background": return "Background"; case "tasks": return "Tasks"; case "network": return "Network"; default: return Title; } } }
    public CatDef(string key, string title, string sub, string icon, int tier) { Key = key; Title = title; Sub = sub; Icon = icon; Tier = tier; }
}

static partial class Catalog {
    public const int Free = 0, Plus = 1, Premium = 2;
    public static readonly List<CatDef> Cats = new List<CatDef>();
    public static readonly List<Tweak> Items = new List<Tweak>();
    // Two lists over all categories: what is worth switching on here, and what is on now (Library.cs fills them).
    public static readonly CatDef Best = new CatDef("best", "Recommended", "Worth switching on for this PC, from every section. Built-in apps are not included: pick those yourself.", "check", Free);
    public static readonly CatDef Active = new CatDef("active", "Switched on", "Everything that is on now. Switching it off puts back what you had.", "tweaks", Free);
    public static CatDef Cat(string key) { return key == Best.Key ? Best : key == Active.Key ? Active : Cats.FirstOrDefault(c => c.Key == key); }
    public static List<Tweak> In(string cat) { return Items.Where(t => t.Cat == cat).ToList(); }

    static Catalog() {
        Cats.Add(new CatDef("apps", "Built-in apps", "Apps Windows installed for you. Removed only for your account; switch one off to get it back.", "profiles", Free));
        Cats.Add(new CatDef("ui", "Ads and suggestions", "Promoted apps, tips and web results Windows mixes into Start, search and the lock screen.", "ads", Free));
        Cats.Add(new CatDef("privacy", "Privacy", "What Windows collects about you and sends to Microsoft.", "eye", Free));
        AddMoreCats();
        AddApps(); AddUi(); AddPrivacy();
        AddMore();
    }

    static Tweak Add(string id, string cat, int tier, bool rec, string title, string desc) {
        Tweak t = new Tweak(id, "system", title, desc, false, false); t.Cat = cat; t.Tier = tier; t.Rec = rec;
        Items.Add(t); return t;
    }

    // ---------------------------------------------------------------- built-in apps
    static void App(string pkg, string title, string desc, bool rec) {
        string p = pkg;
        Add("app_" + pkg.ToLowerInvariant().Replace('.', '_'), "apps", Free, rec, title, desc).Tagged("CLEANER WINDOWS")
            .With(delegate { Appx.Remove(p); }, delegate { Appx.Restore(p); }).Watch(delegate { return Appx.Full(p) == null; })
            .Needs(delegate { return Appx.Full(p) == null ? "Not installed on this PC" : null; })
            .Does("Removes the app (" + pkg + ") for your Windows account with Remove-AppxPackage. Other accounts and Windows itself keep it. Switching this off reinstalls it from the copy Windows keeps, or opens its Microsoft Store page if Windows deleted that copy.");
    }
    static void AddApps() {
        const string promo = "Installed by Windows as a promotion.";
        App("Clipchamp.Clipchamp", "Remove Clipchamp", "Microsoft's video editor that comes with Windows.", true);
        App("Microsoft.BingNews", "Remove Microsoft News", "The news app. It also refreshes headlines in the background.", true);
        App("Microsoft.BingWeather", "Remove Weather", "The Weather app and its background updates.", true);
        App("Microsoft.BingSearch", "Remove Bing Search", "The Bing web search part of Windows search.", true);
        App("Microsoft.GetHelp", "Remove Get Help", "Microsoft's support chat app.", true);
        App("Microsoft.Getstarted", "Remove Tips", "The Windows Tips app.", true);
        App("Microsoft.MicrosoftSolitaireCollection", "Remove Solitaire Collection", "Card games with ads.", true);
        App("Microsoft.People", "Remove People", "The old contacts app.", true);
        App("Microsoft.PowerAutomateDesktop", "Remove Power Automate", "Microsoft's desktop automation tool.", true);
        App("Microsoft.Todos", "Remove Microsoft To Do", "Microsoft's to-do list app.", false);
        App("Microsoft.WindowsFeedbackHub", "Remove Feedback Hub", "The app that sends feedback and bug reports to Microsoft.", true);
        App("Microsoft.WindowsMaps", "Remove Maps", "Offline maps that update in the background.", true);
        App("Microsoft.ZuneVideo", "Remove Movies & TV", "The old video player and movie store.", true);
        App("Microsoft.ZuneMusic", "Remove Media Player", "Windows' music and video player.", false);
        App("Microsoft.YourPhone", "Remove Phone Link", "Connects your phone to the PC and runs in the background once set up.", false);
        App("Microsoft.MicrosoftOfficeHub", "Remove the Microsoft 365 app", "A launcher for Office web apps and subscriptions.", true);
        App("Microsoft.549981C3F5F10", "Remove Cortana", "The old voice assistant app.", true);
        App("MicrosoftTeams", "Remove Teams (personal)", "The chat app Windows 11 pinned to the taskbar.", true);
        App("MSTeams", "Remove new Teams", "Microsoft Teams. Keep it if you use Teams for school or work.", false);
        App("Microsoft.OutlookForWindows", "Remove new Outlook", "The new Outlook mail app.", false);
        App("Microsoft.windowscommunicationsapps", "Remove Mail and Calendar", "The old Mail and Calendar apps, retired by Microsoft.", true);
        App("Microsoft.Windows.DevHome", "Remove Dev Home", "A dashboard for programmers.", true);
        App("MicrosoftCorporationII.MicrosoftFamily", "Remove Microsoft Family", "The family safety app.", false);
        App("MicrosoftCorporationII.QuickAssist", "Remove Quick Assist", "Remote help over the internet. Keep it if someone helps you this way.", false);
        App("Microsoft.Microsoft3DViewer", "Remove 3D Viewer", "Views 3D models.", true);
        App("Microsoft.MixedReality.Portal", "Remove Mixed Reality Portal", "Only needed for Windows VR headsets.", true);
        App("Microsoft.SkypeApp", "Remove Skype", "Microsoft has shut Skype down.", true);
        App("Microsoft.Office.OneNote", "Remove OneNote for Windows 10", "The old OneNote app. The desktop OneNote is not touched.", true);
        App("Microsoft.MicrosoftStickyNotes", "Remove Sticky Notes", "Notes on the desktop.", false);
        App("Microsoft.WindowsSoundRecorder", "Remove Sound Recorder", "Records audio from the microphone.", false);
        App("Microsoft.WindowsAlarms", "Remove Clock", "Alarms, timers and focus sessions.", false);
        App("Microsoft.Copilot", "Remove Copilot", "Microsoft's AI assistant app.", true);
        App("king.com.CandyCrushSaga", "Remove Candy Crush Saga", promo, true);
        App("king.com.CandyCrushSodaSaga", "Remove Candy Crush Soda Saga", promo, true);
        App("Disney.37853FC22B2CE", "Remove Disney+", promo, true);
        App("AmazonVideo.PrimeVideo", "Remove Prime Video", promo, true);
        App("BytedancePte.Ltd.TikTok", "Remove TikTok", promo, true);
        App("Facebook.InstagramBeta", "Remove Instagram", promo, true);
        App("SpotifyAB.SpotifyMusic", "Remove Spotify", "Keep it if you listen to Spotify in this app.", false);
        App("4DF9E0F8.Netflix", "Remove Netflix", "Keep it if you watch Netflix in this app.", false);
    }

    // ---------------------------------------------------------------- ads and suggestions
    const string CDM = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", ADV = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
        SRCH = @"Software\Microsoft\Windows\CurrentVersion\SearchSettings";
    static void AddUi() {
        Add("ui_startads", "ui", Free, true, "No promoted apps in Start", "Start stops showing apps Microsoft is advertising.").Tagged("NO ADS")
            .Dw("HKCU", CDM, "SubscribedContent-338388Enabled", 0);
        Add("ui_silent", "ui", Free, true, "Stop Windows installing promoted apps", "Windows stops downloading games and apps on its own, so removed apps don't come back.").Tagged("NO ADS")
            .Dw("HKCU", CDM, "SilentInstalledAppsEnabled", 0).Dw("HKCU", CDM, "PreInstalledAppsEnabled", 0).Dw("HKCU", CDM, "OemPreInstalledAppsEnabled", 0);
        Add("ui_lock", "ui", Free, true, "No tips and ads on the lock screen", "The lock screen shows your picture without fun facts and offers.").Tagged("NO ADS")
            .Dw("HKCU", CDM, "RotatingLockScreenOverlayEnabled", 0).Dw("HKCU", CDM, "SubscribedContent-338387Enabled", 0);
        Add("ui_settings", "ui", Free, true, "No suggestions in the Settings app", "Settings stops suggesting Microsoft services and offers.").Tagged("NO ADS")
            .Dw("HKCU", CDM, "SubscribedContent-338393Enabled", 0).Dw("HKCU", CDM, "SubscribedContent-353694Enabled", 0).Dw("HKCU", CDM, "SubscribedContent-353696Enabled", 0);
        Add("ui_scoobe", "ui", Free, true, "No “finish setting up your PC” screens", "Windows stops showing full-screen offers for Microsoft 365, OneDrive and Game Pass after updates.").Tagged("NO ADS")
            .Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0);
        Add("ui_startrec", "ui", Free, true, "No recommendations in Start", "Start stops recommending tips, shortcuts and new apps (Windows 11).").Tagged("NO ADS")
            .Dw("HKCU", ADV, "Start_IrisRecommendations", 0).Needs(Sys.NeedWin11);
        Add("ui_accnotif", "ui", Free, true, "No account notifications in Start", "Start stops nagging you to back up or sign in to a Microsoft account (Windows 11).").Tagged("NO ADS")
            .Dw("HKCU", ADV, "Start_AccountNotifications", 0).Needs(Sys.NeedWin11);
        Add("ui_websearch", "ui", Free, true, "No web results in Windows search", "Searching in Start shows your apps, files and settings only, without Bing results.").Tagged("NO ADS")
            .Dw("HKCU", @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1).Skip("You search the web from the Start menu.");
        Add("ui_highlights", "ui", Free, true, "No search highlights", "The search box stops showing daily trivia and trending searches.").Tagged("NO ADS")
            .Dw("HKCU", SRCH, "IsDynamicSearchBoxEnabled", 0);
        Add("ui_widgets", "ui", Free, true, "Turn off Widgets", "Removes the Widgets board and its news feed, which keep a web process running in the background.").Tagged("LESS BACKGROUND")
            .Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0).Needs(Sys.NeedWin11).Skip("You use the Widgets board for weather, news or stocks.");
        Add("ui_feeds", "ui", Free, true, "Turn off News and interests", "Removes the weather and news button on the Windows 10 taskbar and its background updates.").Tagged("LESS BACKGROUND")
            .Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds", "EnableFeeds", 0).Needs(delegate { int build = Sys.WinBuild(); return build >= 19041 && build < 22000 ? null : "Requires Windows 10 with News and interests"; });
        Add("ui_copilot", "ui", Free, false, "Turn off the legacy Copilot sidebar", "Applies to the original Windows sidebar only. The standalone Copilot app has separate controls.").Tagged("CLEANER WINDOWS")
            .Dw("HKCU", @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1).Skip("You use Copilot.");
    }

    // ---------------------------------------------------------------- privacy
    const string CONSENT = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";
    static void AddPrivacy() {
        Add("pv_adid", "privacy", Free, true, "Turn off the advertising ID", "Apps can no longer use your ID to show you personal ads.").Tagged("PRIVACY")
            .Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0);
        Add("pv_tailored", "privacy", Free, true, "No tailored experiences", "Microsoft stops using your diagnostic data for personal tips and offers.").Tagged("PRIVACY")
            .Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0);
        Add("pv_lang", "privacy", Free, true, "Don't share your language list with websites", "Websites can't read which languages you have set up in Windows.").Tagged("PRIVACY")
            .Dw("HKCU", @"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 1);
        Add("pv_launch", "privacy", Free, true, "Don't track app launches", "Windows stops recording which apps you open.").Tagged("PRIVACY")
            .Dw("HKCU", ADV, "Start_TrackProgs", 0).Skip("You like the Most used list in Start: it needs this.");
        Add("pv_feedback", "privacy", Free, true, "Never ask for feedback", "No more “How likely are you to recommend Windows?” pop-ups.").Tagged("PRIVACY")
            .Dw("HKCU", @"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0);
        Add("pv_typing", "privacy", Free, true, "Turn off typing insights", "Windows stops collecting statistics about what you type.").Tagged("PRIVACY")
            .Dw("HKCU", @"Software\Microsoft\input\Settings", "InsightsEnabled", 0);
    }

}

// Built-in (Store) apps of the signed-in Windows account. The list comes from the registry, so checks are instant.
static class Appx {
    const string Repo = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
    static string[] cache; static DateTime cacheAt;
    public static void Forget() { cache = null; }
    static string[] Installed() {
        if (cache == null || (DateTime.Now - cacheAt).TotalSeconds > 10) {
            try { using (RegistryKey b = Reg.Base("HKCU")) using (RegistryKey k = b.OpenSubKey(Repo)) cache = k == null ? new string[0] : k.GetSubKeyNames(); }
            catch { cache = new string[0]; }
            cacheAt = DateTime.Now;
        }
        return cache;
    }
    // Full package name (Name_Version_Arch_Resource_Publisher) of an installed app, or null.
    public static string Full(string name) {
        foreach (string s in Installed()) if (s.StartsWith(name + "_", StringComparison.OrdinalIgnoreCase)) return s;
        return null;
    }
    static string Family(string full) { string[] p = full.Split('_'); return p.Length >= 2 ? p[0] + "_" + p[p.Length - 1] : null; }
    static string Ps(string script) { return Sys.Run("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" + script.Replace("\"", "\\\"") + "\""); }
    public static void Remove(string name) {
        string full = Full(name); if (full == null) return;
        string fam = Family(full); if (fam != null) Settings.Set("appx_pfn_" + name, fam);
        string o = Ps("Get-AppxPackage -Name '" + name + "' | Remove-AppxPackage -ErrorAction Stop; if (Get-AppxPackage -Name '" + name + "') { 'STILL' } else { 'GONE' }");
        Forget();
        if (!o.Contains("GONE") || Full(name) != null) throw new Exception("Windows did not remove the app" + (o.Trim().Length > 0 ? ": " + First(o) : ""));
    }
    public static void Restore(string name) {
        Forget(); if (Full(name) != null) return;
        string o = Ps("$p = Get-AppxPackage -AllUsers -Name '" + name + "' | Select-Object -First 1; if ($p -and (Test-Path (Join-Path $p.InstallLocation 'AppxManifest.xml'))) { Add-AppxPackage -DisableDevelopmentMode -Register (Join-Path $p.InstallLocation 'AppxManifest.xml') -ErrorAction Stop; 'BACK' } else { 'STORE' }");
        Forget();
        if (o.Contains("BACK") && Full(name) != null) return;
        // Windows deleted its copy: open the app's Store page so it can be installed again with one click.
        string fam = Settings.Get("appx_pfn_" + name, "");
        try { Process.Start(fam.Length > 0 ? "ms-windows-store://pdp/?PFN=" + fam : "ms-windows-store://search/?query=" + Uri.EscapeDataString(name)); } catch { }
        throw new Exception("Reinstall " + name + " in Microsoft Store, then retry Undo to verify the installation.");
    }
    static string First(string s) { s = s.Trim(); int i = s.IndexOf('\n'); return (i > 0 ? s.Substring(0, i) : s).Trim(); }
}

static class Services {
    public static void Stop(string name) { try { Sys.Run("sc.exe", "stop \"" + name + "\""); } catch { } }
    public static void Start(string name) { try { Sys.Run("sc.exe", "start \"" + name + "\""); } catch { } }
}

// Scheduled tasks. Existence comes from the registry (fast, not localized), the state from the task's XML (not localized either).
static class Tasks {
    public static bool Exists(string path) {
        return IsOff(path).HasValue;
    }
    // true = disabled, false = enabled, null = unknown.
    public static bool? IsOff(string path) {
        string x = Sys.Run("schtasks.exe", "/Query /TN \"" + path + "\" /XML");
        // Some schtasks versions emit UTF-16 XML through a redirected console pipe.
        if (x.IndexOf('\0') >= 0) x = x.Replace("\0", "");
        int a = x.IndexOf("<Settings>"), b = x.IndexOf("</Settings>");
        if (a < 0 || b < a) return null;
        return x.Substring(a, b - a).Contains("<Enabled>false</Enabled>");
    }
    // Windows keeps a few of its tasks for itself: administrators may read them, not change them (SdbinstMergeDbTask in Windows 11 24H2 and 25H2).
    // Asked from the Task Scheduler (IRegisteredTask.GetSecurityDescriptor). Unknown = not locked: Set then says what Windows answered.
    public static bool Locked(string path) {
        object svc = null, folder = null, task = null; System.Reflection.BindingFlags call = System.Reflection.BindingFlags.InvokeMethod;
        try {
            Type t = Type.GetTypeFromProgID("Schedule.Service"); if (t == null) return false;
            svc = Activator.CreateInstance(t); t.InvokeMember("Connect", call, null, svc, null); int i = path.LastIndexOf('\\');
            folder = t.InvokeMember("GetFolder", call, null, svc, new object[] { i > 0 ? path.Substring(0, i) : "\\" });
            task = folder.GetType().InvokeMember("GetTask", call, null, folder, new object[] { path.Substring(i + 1) });
            return !AdminsMayWrite((string)task.GetType().InvokeMember("GetSecurityDescriptor", call, null, task, new object[] { 4 }));  // 4 = the access list
        } catch { return false; }
        finally { foreach (object o in new[] { task, folder, svc }) if (o != null) System.Runtime.InteropServices.Marshal.ReleaseComObject(o); }
    }
    internal static bool AdminsMayWrite(string sddl) {
        System.Security.AccessControl.RawSecurityDescriptor sd = new System.Security.AccessControl.RawSecurityDescriptor(sddl); if (sd.DiscretionaryAcl == null) return true;
        foreach (System.Security.AccessControl.GenericAce g in sd.DiscretionaryAcl) {
            System.Security.AccessControl.CommonAce a = g as System.Security.AccessControl.CommonAce; if (a == null || a.AceQualifier != System.Security.AccessControl.AceQualifier.AccessAllowed) continue;
            string sid = a.SecurityIdentifier.Value; bool ours = sid == "S-1-5-32-544" || sid == "S-1-5-32-545" || sid == "S-1-5-11" || sid == "S-1-1-0";  // Administrators, Users, Authenticated Users, Everyone
            if (ours && (a.AccessMask & 0x50000002) != 0) return true;  // write data, generic write, generic all
        }
        return false;
    }
    public static void Set(string path, bool enable) {
        string o = Sys.Run("schtasks.exe", "/Change /TN \"" + path + "\" " + (enable ? "/ENABLE" : "/DISABLE"));
        bool? off = IsOff(path);
        if (off == null || off.Value == enable) throw new Exception("Task Scheduler did not change the task" + (o.Trim().Length > 0 ? ": " + o.Trim() : ""));
    }
}
