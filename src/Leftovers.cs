// Leftovers of other tweak tools. Scripts and "FPS packs" often change settings that lower FPS, break sound or the network, or
// keep the anti-cheat from starting, and nobody remembers them later. This looks for such settings and offers the Windows
// standard for each one found. Every repair is a normal switch: the value that was there is saved and can be put back.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

class Leftover {
    public Tweak Fix; public string Why; public string Hive, Path, Name; public RegistryValueKind Kind; public Func<string> Found;  // Hive, Path, Name: its registry value (none for a start option). Found: the odd value in plain words, or null when it is fine
    public string Now() { try { return Found(); } catch { return null; } }
}

static class Leftovers {
    static List<Leftover> all;
    public static List<Leftover> All { get { if (all == null) all = Build(); return all; } }
    public static IEnumerable<Tweak> Fixes { get { return All.Select(l => l.Fix); } }
    const string MM = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", Gfx = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", Svc = @"SYSTEM\CurrentControlSet\Services\", Ifeo = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\";

    static List<Leftover> Build() {
        List<Leftover> r = new List<Leftover>(); boot = null;
        // how Windows starts (bcdedit)
        Boot(r, "numproc", "Windows uses only some of the CPU cores", "“Number of processors” was ticked in msconfig. It is a limit, not a boost.", v => v + " cores");
        Boot(r, "truncatememory", "Windows uses only part of the memory", "“Maximum memory” was ticked in msconfig. It hides memory from games.", v => "limited");
        Boot(r, "removememory", "Windows leaves memory unused", "A start option takes memory away from Windows and games.", v => v + " MB");
        Boot(r, "useplatformclock", "Windows is forced to use a slow clock (HPET)", "Costs FPS and adds stutter on current CPUs. Windows picks the right clock itself.", v => Yes(v) ? "forced" : null);
        Boot(r, "useplatformtick", "Windows is forced to use the platform tick", "A test option that makes timing coarser on current CPUs.", v => Yes(v) ? "forced" : null);
        Boot(r, "tscsyncpolicy", "Changed CPU clock synchronization", "A test option for hardware makers. The standard is right for every normal PC.", v => v.ToLowerInvariant());
        Boot(r, "testsigning", "Windows test mode is on", "Easy Anti-Cheat refuses to start Fortnite in test mode.", v => Yes(v) ? "on" : null);
        Boot(r, "nointegritychecks", "Driver signature checks are off", "Lets unsigned drivers load. Anti-cheats and Windows security do not accept it.", v => Yes(v) ? "off" : null);
        Boot(r, "nx", "Data Execution Prevention is off", "A basic protection that anti-cheats expect. Turning it off gives no FPS.", v => v.Equals("AlwaysOff", StringComparison.OrdinalIgnoreCase) ? "off" : null, "OptIn");

        // memory and the processor
        Add(r, "pagefile", "The page file is off", "Games close with “out of memory” errors, even on PCs with a lot of memory.", "HKLM", MM, "PagingFiles", new[] { @"?:\pagefile.sys" }, RegistryValueKind.MultiString, v => string.IsNullOrEmpty((v ?? "").Trim('\0', ' ')) ? "off" : null);
        Add(r, "syscache", "Windows keeps memory for files like a server", "LargeSystemCache takes memory away from games.", "HKLM", MM, "LargeSystemCache", 0, RegistryValueKind.DWord, v => v == "1" ? "on" : null);
        Add(r, "priosep", "Background programs come first", "Windows gives background services as much CPU time as your game.", "HKLM", @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 2, RegistryValueKind.DWord, v => { int n; return int.TryParse(v, out n) && (n == 24 || n > 63 || n < 0) ? "value " + n : null; });
        Add(r, "sysresp", "Media programs take too much CPU time", "SystemResponsiveness is far above the standard of 20.", "HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness", 20, RegistryValueKind.DWord, v => { int n; return int.TryParse(v, out n) && n > 20 ? n + "%" : null; });
        foreach (string x in new[] { "csrss.exe", "dwm.exe", "svchost.exe" })
            Add(r, "prio_" + x.Substring(0, x.Length - 4), "Changed priority for " + x, "A part of Windows competes with your game for CPU time.", "HKLM", Ifeo + x + @"\PerfOptions", "CpuPriorityClass", null, RegistryValueKind.DWord, v => v != null ? "value " + v : null);

        // mouse, keyboard, graphics, network
        Add(r, "mousequeue", "Short mouse queue", "With a fast mouse, movements can get lost when the CPU is busy. Lowering it does not cut input lag.", "HKLM", Svc + @"mouclass\Parameters", "MouseDataQueueSize", 100, RegistryValueKind.DWord, Short);
        Add(r, "kbdqueue", "Short keyboard queue", "Key presses can get lost when the CPU is busy. Lowering it does not cut input lag.", "HKLM", Svc + @"kbdclass\Parameters", "KeyboardDataQueueSize", 100, RegistryValueKind.DWord, Short);
        Add(r, "tdrlevel", "Windows does not recover the graphics driver", "One driver error freezes the whole PC instead of a short black screen.", "HKLM", Gfx, "TdrLevel", null, RegistryValueKind.DWord, v => v == "0" ? "off" : null);
        Add(r, "tdrdelay", "The graphics driver gets too long to answer", "After a driver error the PC hangs much longer than needed.", "HKLM", Gfx, "TdrDelay", null, RegistryValueKind.DWord, v => { int n; return int.TryParse(v, out n) && n > 30 ? n + " s" : null; });
        Add(r, "offload", "The network card hands its work to the CPU", "DisableTaskOffload costs CPU time on every packet.", "HKLM", Svc + @"Tcpip\Parameters", "DisableTaskOffload", null, RegistryValueKind.DWord, v => v == "1" ? "on" : null);

        // services that Windows, sound, the network, the store or an anti-cheat need
        Service(r, "EasyAntiCheat_EOS", 3, "Easy Anti-Cheat is disabled", "Fortnite does not start without it.");
        Service(r, "EasyAntiCheat", 3, "Easy Anti-Cheat (older version) is disabled", "Some games do not start without it.");
        Service(r, "EpicOnlineServices", 3, "Epic Online Services are disabled", "Friends, parties and sign-in in Epic games need them.");
        Service(r, "CryptSvc", 2, "Cryptographic Services are disabled", "Anti-cheats and Windows Update cannot check files without them.");
        Service(r, "Audiosrv", 2, "Windows Audio is disabled", "No sound and no voice chat.");
        Service(r, "AudioEndpointBuilder", 2, "Windows Audio Endpoint Builder is disabled", "No sound and no voice chat.");
        Service(r, "W32Time", 3, "Windows Time is disabled", "The clock drifts, and a wrong clock breaks sign-in and matchmaking.");
        Service(r, "BFE", 2, "The Base Filtering Engine is disabled", "The firewall, VPNs and some anti-cheats stop working.");
        Service(r, "mpssvc", 2, "Windows Firewall is disabled", "The PC is open on every network, and parts of Windows stop working.");
        Service(r, "Dhcp", 2, "DHCP Client is disabled", "The PC may lose its network connection.");
        Service(r, "Dnscache", 2, "DNS Client is disabled", "Every name lookup goes out to the network again.");
        Service(r, "EventLog", 2, "Windows Event Log is disabled", "Many parts of Windows depend on it.");
        Service(r, "Schedule", 2, "Task Scheduler is disabled", "Windows maintenance and many programs stop working.");
        Service(r, "wlidsvc", 3, "Microsoft account sign-in is disabled", "The Store, Xbox sign-in and cross-play need it.");
        Service(r, "ClipSVC", 3, "Store licenses are disabled", "Store and Xbox games do not start.");
        Service(r, "AppXSvc", 3, "App installation is disabled", "Store apps and parts of Windows cannot update.");
        return r;
    }
    static bool Yes(string v) { return v.Equals("Yes", StringComparison.OrdinalIgnoreCase); }
    static string Short(string v) { int n; return int.TryParse(v, out n) && n > 0 && n < 50 ? n + " of 100" : null; }

    // good == null: Windows has no such value, so the repair removes it.
    internal static void Add(List<Leftover> r, string id, string title, string why, string hive, string path, string name, object good, RegistryValueKind kind, Func<string, string> odd) {
        Leftover l = new Leftover(); l.Why = why; l.Hive = hive; l.Path = path; l.Name = name; l.Kind = kind; l.Found = delegate { return odd(Reg.Read(hive, path, name)); };
        l.Fix = new Tweak("lo_" + id, "system", title, why, false, true).With(delegate {
            Reg.Save(hive, path, name);
            if (good == null) Reg.Delete(hive, path, name); else Reg.Set(hive, path, name, good, kind);
            if (odd(Reg.Read(hive, path, name)) != null) throw new Exception("Windows did not accept the standard value for " + name);
        }, delegate { Reg.Restore(hive, path, name); }).Does(hive + "\\" + path + "\\" + name + (good == null ? ": removed (the Windows standard)." : ": set to the Windows standard.")); r.Add(l);
    }
    static void Service(List<Leftover> r, string svc, int start, string title, string why) {
        Add(r, "svc_" + svc.ToLowerInvariant(), title, why, "HKLM", Svc + svc, "Start", start, RegistryValueKind.DWord, v => v == "4" ? "disabled" : null);
    }

    // ---- start options: bcdedit prints "name   value" with the same names in every Windows language
    static Dictionary<string, string> boot;
    public static Dictionary<string, string> ParseBoot(string text) {
        Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in Regex.Matches(text ?? "", @"^([a-z]+)[ \t]+(\S.*?)\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)) d[m.Groups[1].Value] = m.Groups[2].Value;
        return d;
    }
    // One plain word or number: it becomes part of a command.
    internal static bool BootWord(string v) { return Regex.IsMatch(v, @"^[A-Za-z0-9]{0,32}\z"); }
    static string BootValue(string name) { if (boot == null) boot = ParseBoot(Sys.Run("bcdedit.exe", "/enum {current}")); string v; return boot.TryGetValue(name, out v) ? v : null; }
    static void Boot(List<Leftover> r, string name, string title, string why, Func<string, string> odd, string good = null) {
        Leftover l = new Leftover(); l.Why = why; l.Found = delegate { string v = BootValue(name); return v == null ? null : odd(v); };
        l.Fix = new Tweak("lo_boot_" + name, "system", title, why, false, true).With(delegate {
            boot = null; string was = BootValue(name); Dictionary<string, string> b = Store.Load(Store.BackupFile);
            if (!b.ContainsKey("boot_" + name)) { b["boot_" + name] = was ?? ""; UndoSeals.Seal("boot_" + name, b["boot_" + name]); Store.Save(Store.BackupFile, b); }
            Sys.Run("bcdedit.exe", good == null ? "/deletevalue {current} " + name : "/set {current} " + name + " " + good); boot = null;
            string now = BootValue(name); if (now != null && odd(now) != null) throw new Exception("Windows did not accept the start option (is BitLocker or a policy locking it?)");
        }, delegate {
            Dictionary<string, string> b = Store.Load(Store.BackupFile); string was; if (!b.TryGetValue("boot_" + name, out was)) return; UndoSeals.Need("boot_" + name, was);
            if (!BootWord(was)) throw new Exception("The saved start option is damaged. Nothing was changed.");
            Sys.Run("bcdedit.exe", was.Length == 0 ? "/deletevalue {current} " + name : "/set {current} " + name + " " + was); boot = null;
            b = Store.Load(Store.BackupFile); b.Remove("boot_" + name); Store.Save(Store.BackupFile, b);
        }).Does("bcdedit: " + name + (good == null ? " is removed (the Windows standard)." : " is set to " + good + ".")); r.Add(l);
    }

    // What is odd right now, and what was repaired here before (so it can be undone).
    public static List<KeyValuePair<Leftover, string>> Scan() {
        boot = null; List<KeyValuePair<Leftover, string>> r = new List<KeyValuePair<Leftover, string>>(); Dictionary<string, string> on = Store.Load(Store.StateFile);
        foreach (Leftover l in All) { bool done = on.ContainsKey(l.Fix.Id); string now = l.Now(); if (now != null || done) r.Add(new KeyValuePair<Leftover, string>(l, now)); }
        return r;
    }
}
