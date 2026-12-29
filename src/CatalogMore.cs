// More library settings (3.1): the taskbar and Explorer, playing and sound, web browsers, and additions to the older categories.
// Same rules as Catalog.cs: one switch each, the old value is saved first, and only what can change on this PC is offered.
// Texts say what a setting really does. Nothing here promises FPS it does not give.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;

static partial class Catalog {
    static void AddMoreCats() {
        Cats.Add(new CatDef("desktop", "Taskbar and Explorer", "Small annoyances of the desktop, the taskbar and File Explorer. Some show after you sign out and in.", "dock", Free));
        Cats.Add(new CatDef("gaming", "Playing and sound", "Windows shortcuts and sounds that get in the way of a match.", "gamemode", Free));
    }

    static void AddMore() {
        AddDesktop(); AddGaming(); AddMorePrivacy();
    }

    // ---------------------------------------------------------------- taskbar and Explorer
    const string TOAST = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";
    const string MenuClsid = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
    static void AddDesktop() {
        Add("d_ext", "desktop", Free, true, "Show file extensions", "A fake “skin.png.exe” no longer looks like a picture.").Tagged("SAFER FILES")
            .Dw("HKCU", ADV, "HideFileExt", 0);
        Add("d_endtask", "desktop", Free, true, "“End task” on the taskbar", "Right-click a frozen game on the taskbar and close it at once, without Task Manager (Windows 11).").Tagged("CONVENIENT")
            .Dw("HKCU", ADV + @"\TaskbarDeveloperSettings", "TaskbarEndTask", 1).Needs(Sys.NeedWin11);
        Add("d_shake", "desktop", Free, true, "Shaking a window no longer hides the others", "Moving a window back and forth quickly stops minimizing everything else.").Tagged("NO SURPRISES")
            .Dw("HKCU", ADV, "DisallowShaking", 1);
        Add("d_sync", "desktop", Free, true, "No offers in File Explorer", "Explorer stops showing OneDrive and Microsoft 365 offers at the top of your folders.").Tagged("NO ADS")
            .Dw("HKCU", ADV, "ShowSyncProviderNotifications", 0);
        Add("d_suggest", "desktop", Free, true, "No “Suggested” notifications", "Windows stops sending notifications that advertise its own features.").Tagged("NO ADS")
            .Dw("HKCU", TOAST + @"\Windows.SystemToast.Suggested", "Enabled", 0);
        Add("d_backupnag", "desktop", Free, true, "No backup reminders", "Windows stops asking you to back up your PC to OneDrive.").Tagged("NO ADS")
            .Dw("HKCU", TOAST + @"\Windows.SystemToast.BackupReminder", "Enabled", 0);
        Add("d_spot", "desktop", Free, true, "No “Learn about this picture” icon", "Hides the icon Windows Spotlight puts on your desktop.").Tagged("CLEANER WINDOWS")
            .Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", "{2cc5ca98-6485-489a-920e-b3e88a6ccce3}", 1);
        Add("d_thispc", "desktop", Free, false, "Explorer opens on This PC", "New Explorer windows show your drives instead of recent files.").Tagged("CONVENIENT")
            .Dw("HKCU", ADV, "LaunchTo", 1);
        Add("d_recent", "desktop", Free, false, "No recent files in Explorer", "Explorer's Home page stops listing the files and folders you opened.").Tagged("PRIVACY")
            .Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowRecent", 0).Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowFrequent", 0)
            .Skip("You open your last files from Explorer's Home page.");
        Add("d_taskview", "desktop", Free, false, "Hide the Task View button", "One button less on the taskbar. Win+Tab still works.").Tagged("CLEANER WINDOWS")
            .Dw("HKCU", ADV, "ShowTaskViewButton", 0);
        Add("d_searchbox", "desktop", Free, false, "Hide the taskbar search box", "Frees space on the taskbar. Press the Windows key and type to search.").Tagged("CLEANER WINDOWS")
            .Dw("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", 0);
        Add("d_left", "desktop", Free, false, "Start button on the left", "Moves Start and the taskbar icons from the center to the left (Windows 11).").Tagged("CONVENIENT")
            .Dw("HKCU", ADV, "TaskbarAl", 0).Needs(Sys.NeedWin11);
        Add("d_animbar", "desktop", Free, false, "No taskbar animations", "Taskbar buttons appear at once instead of sliding in.").Tagged("SNAPPIER")
            .Dw("HKCU", ADV, "TaskbarAnimations", 0);
        Add("d_menu", "desktop", Free, false, "Full right-click menu", "Right-click shows every option at once, without “Show more options” (Windows 11).").Tagged("CONVENIENT")
            .With(delegate { using (RegistryKey b = Reg.Base("HKCU")) using (RegistryKey k = b.CreateSubKey(MenuClsid + @"\InprocServer32")) k.SetValue("", ""); },
                  delegate { using (RegistryKey b = Reg.Base("HKCU")) b.DeleteSubKeyTree(MenuClsid, false); })
            .Watch(delegate { return Reg.Read("HKCU", MenuClsid + @"\InprocServer32", "") == ""; })
            .Needs(delegate { return Sys.NeedWin11() ?? (Reg.Read("HKCU", MenuClsid + @"\InprocServer32", "") == "" ? "Windows already has it set this way" : null); })
            .Does("Adds an empty key for the new menu's component under HKCU\\Software\\Classes\\CLSID, so Explorer falls back to the classic menu. Switching this off deletes that key. Shows after you sign out and in.");
        Add("d_wall", "desktop", Free, false, "Wallpaper in full quality", "Windows stops compressing your wallpaper picture. Set the wallpaper again to see it.").Tagged("SHARPER PICTURE")
            .Dw("HKCU", @"Control Panel\Desktop", "JPEGImportQuality", 100);
        Add("d_startsound", "desktop", Free, false, "No Windows startup sound", "The PC starts quietly.").Tagged("QUIET")
            .Dw("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\BootAnimation", "DisableStartupSound", 1);
    }

    // ---------------------------------------------------------------- playing and sound
    const string TIMERKEY = @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel";
    static void AddGaming() {
        Add("g_duck", "gaming", Free, true, "Calls don't turn your game down", "Windows can lower every other sound during a voice call, footsteps included. This keeps the game at full volume.").Tagged("FULL GAME SOUND")
            .Dw("HKCU", @"Software\Microsoft\Multimedia\Audio", "UserDuckingPreference", 3);
        Add("g_contrast", "gaming", Free, true, "No High Contrast shortcut", "Left Alt + Left Shift + Print Screen no longer changes all your colors in the middle of a match.").Tagged("NO SURPRISES")
            .Sz("HKCU", @"Control Panel\Accessibility\HighContrast", "Flags", "122").Skip("You use High Contrast.");
        Add("g_mousekeys", "gaming", Free, true, "No Mouse Keys shortcut", "Left Alt + Left Shift + Num Lock no longer makes the number pad move the cursor.").Tagged("NO SURPRISES")
            .Sz("HKCU", @"Control Panel\Accessibility\MouseKeys", "Flags", "58").Skip("You move the cursor with the number pad.");
        Add("g_narrator", "gaming", Free, true, "No Narrator shortcut", "Ctrl + Win + Enter no longer starts the screen reader by accident.").Tagged("NO SURPRISES")
            .Dw("HKCU", @"Software\Microsoft\Narrator\NoRoam", "WinEnterLaunchEnabled", 0).Skip("You use Narrator.");
        Add("g_lang", "gaming", Free, false, "Alt+Shift doesn't switch the language", "Building or sprinting with Alt and Shift no longer switches your keyboard language. Win+Space still does. Sign out and in to use it.").Tagged("NO SURPRISES")
            .Sz("HKCU", @"Keyboard Layout\Toggle", "Language Hotkey", "3").Sz("HKCU", @"Keyboard Layout\Toggle", "Hotkey", "3").Sz("HKCU", @"Keyboard Layout\Toggle", "Layout Hotkey", "3")
            .Skip("You switch languages with Alt+Shift or Ctrl+Shift.");
        Add("g_prtsc", "gaming", Free, false, "Print Screen doesn't open the Snipping Tool", "The key only copies the screen, so you can bind it in the game.").Tagged("NO SURPRISES")
            .Dw("HKCU", @"Control Panel\Keyboard", "PrintScreenKeyForSnippingEnabled", 0);
        Add("g_notifsound", "gaming", Free, false, "Silent notifications", "Windows notifications still appear, but without a sound.").Tagged("QUIET")
            .Dw("HKCU", TOAST, "NOC_GLOBAL_SETTING_ALLOW_NOTIFICATION_SOUND", 0);
        Add("g_rgb", "gaming", Free, false, "Windows leaves your RGB lights alone", "Dynamic Lighting stops taking over keyboards and mice, so only your device's own app controls them (Windows 11).").Tagged("NO CONFLICTS")
            .Dw("HKCU", @"Software\Microsoft\Lighting", "AmbientLightingEnabled", 0).Needs(Sys.NeedWin11).Skip("You set your lights in the Windows settings.");
        Tweak mpo = Add("g_mpo", "gaming", Free, false, "Fix flicker: no overlay planes", "For a screen that flickers or goes black for a moment with a game, video or second monitor. Without such trouble leave it off.").Tagged("FLICKER FIX")
            .Dw("HKLM", @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", 5).Skip("Nothing flickers: windowed games can get a little more input lag with this.")
            .Does("Windows stops handing windows to the graphics card as separate layers (multiplane overlay).");
        mpo.Reboot = true;
    }

    // ---------------------------------------------------------------- privacy, part two
    const string PAINT = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint";
    static void AddMorePrivacy() {
        Add("pv_recall", "privacy", Free, true, "Turn off Recall", "Windows can't save pictures of your screen for its AI search (Copilot+ PCs).").Tagged("PRIVACY")
            .Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1).Needs(Sys.NeedWin11_24H2).Skip("You use Recall to find things you have seen.");
        Add("pv_click", "privacy", Free, true, "Turn off Click to Do", "Windows stops analyzing what is on your screen to offer AI actions.").Tagged("PRIVACY")
            .Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableClickToDo", 1).Needs(Sys.NeedWin11_24H2).Skip("You use Click to Do.");
        // learn.microsoft.com: "Manage Notepad" (the value is read by Notepad.exe) and "Policy CSP - WindowsAI" (WindowsCopilot.admx, read by PaintUI.dll)
        Add("pv_notepad", "privacy", Free, true, "Notepad: no AI", "Notepad goes back to a plain text editor: its AI writing buttons are gone.").Tagged("PRIVACY")
            .Dw("HKLM", @"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures", 1).Needs(Sys.NeedWin11).Skip("You let Notepad write or shorten texts for you.");
        Add("pv_paint", "privacy", Free, true, "Paint: no AI", "Paint loses its AI buttons Cocreator, Image Creator and Generative fill.").Tagged("PRIVACY")
            .Dw("HKLM", PAINT, "DisableCocreator", 1).Dw("HKLM", PAINT, "DisableImageCreator", 1).Dw("HKLM", PAINT, "DisableGenerativeFill", 1).Needs(Sys.NeedWin11).Skip("You make pictures with AI in Paint.");
        // DeviceSetup.admx, read by newdev.dll
        Add("pv_devapps", "ui", Free, true, "No apps that come with a mouse or keyboard", "Windows stops downloading the maker's app by itself when you plug something in. The driver still installs.").Tagged("LESS BACKGROUND")
            .Dw("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Device Metadata", "PreventDeviceMetadataFromNetwork", 1).Skip("You want the app of a new device to appear by itself.")
            .Does("The Windows policy Prevent device metadata retrieval from the Internet. An app that is part of a driver can still arrive, and apps you already have stay.");
    }

    static bool HasKey(string hive, string path) {
        try { using (RegistryKey b = Reg.Base(hive)) using (RegistryKey k = b.OpenSubKey(path)) return k != null; } catch { return false; }
    }

}
