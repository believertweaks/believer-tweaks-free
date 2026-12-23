// Hardware detection, profiles (Safe / Balanced / Performance / custom JSON) and diagnostics helpers.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

class Hw {
    public bool Laptop, Known; public string Cpu = "?", Gpu = "?", Os = "?", Disk = "unknown"; public int RamGb, Hz;
    public bool Ssd { get { return Disk == "SSD"; } }
    public string GpuVendor {
        get {
            string g = (Gpu ?? "").ToUpper();
            if (g.Contains("NVIDIA")) return "NVIDIA";
            if (g.Contains("AMD") || g.Contains("RADEON")) return "AMD";
            if (g.Contains("INTEL")) return "Intel";
            return "other";
        }
    }
    public string Summary() {
        return Cpu + "\r\n" + Gpu + "\r\n" + RamGb + " GB RAM  |  system disk: " + Disk + "  |  " + (Hz > 0 ? Hz + " Hz" : "refresh rate unknown") + "\r\n" + (Laptop ? "Laptop" : "Desktop") + "  |  " + Os;
    }
}

static class HwInfo {
    static string Q(string scope, string query, string prop) {
        try {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(scope, query)) {
                foreach (ManagementBaseObject o in s.Get()) { object v = o[prop]; if (v != null) return Convert.ToString(v).Trim(); }
            }
        } catch { }
        return null;
    }

    public static Hw Detect() {
        Hw h = new Hw();
        string cim = @"root\cimv2";
        h.Cpu = Q(cim, "SELECT Name FROM Win32_Processor", "Name") ?? "?";
        h.Gpu = Q(cim, "SELECT Name FROM Win32_VideoController WHERE AdapterRAM > 0", "Name") ?? Q(cim, "SELECT Name FROM Win32_VideoController", "Name") ?? "?";
        h.Os = Q(cim, "SELECT Caption FROM Win32_OperatingSystem", "Caption") ?? "?"; int win = h.Os.IndexOf("Windows", StringComparison.Ordinal); if (win > 0) h.Os = h.Os.Substring(win);  // "Microsoft" is translated on some PCs
        long rb; string ram = Q(cim, "SELECT TotalPhysicalMemory FROM Win32_ComputerSystem", "TotalPhysicalMemory");
        if (ram != null && long.TryParse(ram, out rb)) h.RamGb = (int)Math.Round(rb / 1073741824.0);
        int hzv; string hz = Q(cim, "SELECT CurrentRefreshRate FROM Win32_VideoController WHERE CurrentRefreshRate > 0", "CurrentRefreshRate");
        if (hz != null && int.TryParse(hz, out hzv)) h.Hz = hzv;
        string mt = Q(@"root\Microsoft\Windows\Storage", "SELECT MediaType FROM MSFT_PhysicalDisk", "MediaType");
        h.Disk = mt == "4" ? "SSD" : (mt == "3" ? "HDD" : "unknown");
        h.Laptop = (SystemInformation.PowerStatus.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0;
        h.Known = true;
        return h;
    }
}

class Profile {
    public string Name = "", Note = "";
    public List<string> Ids = new List<string>();
}

static class Profiles {
    static JavaScriptSerializer J = new JavaScriptSerializer();
    static string Dir { get { return Path.Combine(Store.Dir, "profiles"); } }

    // Retired tweaks are never added, and Memory Integrity ("vbs") is left out on purpose: it lowers protection, so it is only switched on by hand.
    // Experimental tweaks (MSI mode, interrupt moderation) and memory compression are also hand-only: they depend too much on the PC.
    static void Add(Profile p, string id) { if (!p.Ids.Contains(id) && Tweaks.All.Any(x => x.Id == id && !x.Hidden)) p.Ids.Add(id); }

    public static Profile Safe(Hw hw) {
        Profile p = new Profile(); p.Name = "Safe";
        p.Note = "Minimal, fully reversible: mouse acceleration, keyboard pop-ups, Game Mode and background recording.";
        foreach (string id in new string[] { "mouse", "keys", "gamemode", "dvr" }) Add(p, id);
        return p;
    }

    public static Profile Balanced(Hw hw) {
        Profile p = Safe(hw); p.Name = "Balanced";
        p.Note = "Adds windowed-game optimizations, the strong GPU on two-GPU PCs, a bigger NVIDIA shader cache and background limits. On desktops also the Believer power plan, power throttling off and the USB wake-up fix.";
        foreach (string id in new string[] { "winopt", "gpupref", "bgapps", "delivery", "nvshader" }) Add(p, id);
        if (!hw.Laptop) { Add(p, "power"); Add(p, "throttle"); Add(p, "usb"); }
        return p;
    }

    public static Profile Performance(Hw hw) {
        Profile p = Balanced(hw); p.Name = "Performance";
        p.Note = "Everything above on any PC, plus GPU scheduling, game priority, unparked CPU cores, no power saving on PCI Express, Wi-Fi and the network card, NVIDIA maximum performance and Low Latency Mode for Fortnite, and a full shutdown. Uses more power and runs warmer; on laptops battery life drops.";
        foreach (string id in new string[] { "power", "throttle", "usb", "hags", "ifeo", "pcie", "wifi", "faststart", "park", "nicpower", "nvpower", "nvlatency" }) Add(p, id);
        return p;
    }

    public static string ToJson(Profile p) {
        Dictionary<string, object> d = new Dictionary<string, object>();
        d["format"] = "believertweaks-profile"; d["version"] = 1; d["name"] = p.Name; d["note"] = p.Note; d["tweaks"] = p.Ids.ToArray();
        return J.Serialize(d);
    }

    // Strict validation: structure, version, name length, list size and that every id exists in the catalog.
    public static Profile FromJson(string json, out string error) {
        error = null;
        try {
            if (string.IsNullOrEmpty(json) || json.Length > 20000) { error = "The file is empty or too large."; return null; }
            Dictionary<string, object> d = J.DeserializeObject(json) as Dictionary<string, object>;
            if (d == null || Api.S(d, "format") != "believertweaks-profile") { error = "This is not a Believer Tweaks profile."; return null; }
            if (Api.S(d, "version") != "1") { error = "Unsupported profile version."; return null; }
            Profile p = new Profile(); p.Name = Api.S(d, "name").Trim(); p.Note = Api.S(d, "note");
            if (p.Name.Length == 0 || p.Name.Length > 60) { error = "The profile name must be 1-60 characters."; return null; }
            if (p.Note.Length > 300) p.Note = p.Note.Substring(0, 300);
            object raw;
            if (!d.TryGetValue("tweaks", out raw) || !(raw is System.Collections.IEnumerable) || raw is string) { error = "The tweak list is missing."; return null; }
            foreach (object o in (System.Collections.IEnumerable)raw) {
                string id = Convert.ToString(o);
                if (!Tweaks.All.Any(x => x.Id == id)) { error = "Unknown tweak id: " + id; return null; }
                if (Tweaks.All.Any(x => x.Id == id && x.Risk != null)) { error = "The profile contains a risky tweak (" + id + "). Risky tweaks are only switched on by hand, after their warning."; return null; }
                if (Tweaks.All.Any(x => x.Id == id && x.Hidden)) continue;
                if (!p.Ids.Contains(id)) p.Ids.Add(id);
                if (p.Ids.Count > 50) { error = "Too many tweaks in the profile."; return null; }
            }
            return p;
        } catch (Exception ex) { error = "Could not read the file: " + ex.Message; return null; }
    }

    static string SafeFile(string name) {
        StringBuilder sb = new StringBuilder();
        foreach (char c in name) sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
        return sb.ToString();
    }

    public static void SaveCustom(Profile p) { Directory.CreateDirectory(Dir); File.WriteAllText(Path.Combine(Dir, SafeFile(p.Name) + ".json"), ToJson(p)); }

    public static List<Profile> Custom() {
        List<Profile> r = new List<Profile>();
        try {
            if (!Directory.Exists(Dir)) return r;
            foreach (string f in Directory.GetFiles(Dir, "*.json")) { string err; Profile p = FromJson(File.ReadAllText(f), out err); if (p != null) r.Add(p); }
        } catch { }
        return r;
    }
}

static class NetDiag {
    // Round-trip statistics to a host. This is NOT the ping to a Fortnite server.
    public static string Test(string host, int count) {
        List<long> rtt = new List<long>(); int lost = 0; string err = null;
        using (Ping p = new Ping()) {
            for (int i = 0; i < count; i++) {
                try { PingReply r = p.Send(host, 1500); if (r.Status == IPStatus.Success) rtt.Add(r.RoundtripTime); else lost++; }
                catch (Exception ex) { lost++; err = ex.InnerException != null ? ex.InnerException.Message : ex.Message; }
                System.Threading.Thread.Sleep(200);
            }
        }
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Target: " + host + "   (round trip to this host, not your Fortnite server)");
        if (rtt.Count == 0) { sb.AppendLine("No reply" + (err != null ? ": " + err : "") + ". Lost " + lost + " of " + count + "."); return sb.ToString(); }
        double jit = 0;
        for (int k = 1; k < rtt.Count; k++) jit += Math.Abs(rtt[k] - rtt[k - 1]);
        jit = rtt.Count > 1 ? jit / (rtt.Count - 1) : 0;
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "RTT min/avg/max: {0}/{1:0.0}/{2} ms | jitter {3:0.0} ms | loss {4}% ({5} of {6})", rtt.Min(), rtt.Average(), rtt.Max(), jit, lost * 100 / count, lost, count));
        try {
            Directory.CreateDirectory(Store.Dir);
            File.AppendAllText(Path.Combine(Store.Dir, "nethistory.csv"), string.Format(CultureInfo.InvariantCulture, "{0:s},{1},{2},{3:0.0},{4},{5:0.0},{6},{7}\r\n", DateTime.Now, host, rtt.Min(), rtt.Average(), rtt.Max(), jit, lost, count));
        } catch { }
        return sb.ToString();
    }

    public static string DnsTest(string name) {
        Stopwatch sw = Stopwatch.StartNew();
        try { IPAddress[] a = System.Net.Dns.GetHostAddresses(name); sw.Stop(); return "DNS lookup " + name + ": " + a.Length + " address(es) in " + sw.ElapsedMilliseconds + " ms"; }
        catch (Exception ex) { return "DNS lookup " + name + " failed: " + ex.Message; }
    }

    public static string Adapters() {
        StringBuilder sb = new StringBuilder();
        foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces()) {
            if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
            IPInterfaceProperties ip = ni.GetIPProperties(); List<string> dns = new List<string>();
            foreach (IPAddress a in ip.DnsAddresses) dns.Add(a.ToString());
            string gw = ip.GatewayAddresses.Count > 0 ? ip.GatewayAddresses[0].Address.ToString() : "-";
            sb.AppendLine(ni.Name + " (" + ni.NetworkInterfaceType + ", " + (ni.Speed / 1000000) + " Mbps), gateway " + gw + ", DNS " + string.Join(", ", dns.ToArray()));
        }
        return sb.Length == 0 ? "No active network adapter found." : sb.ToString();
    }

    public static string History() {
        string f = Path.Combine(Store.Dir, "nethistory.csv");
        if (!File.Exists(f)) return "No measurements yet.";
        string[] lines = File.ReadAllLines(f);
        return string.Join("\r\n", lines.Skip(Math.Max(0, lines.Length - 15)).ToArray());
    }
}

static class Report {
    public static string Build(Hw hw, string extra) {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Believer Tweaks diagnostic report  -  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  -  app " + AppInfo.Version);
        sb.AppendLine(new string('-', 70));
        sb.AppendLine(hw.Known ? hw.Summary() : "Hardware not detected yet.");
        string plan = Sys.Run("powercfg", "/getactivescheme").Trim();
        sb.AppendLine("Power plan: " + plan);
        try { DriveInfo c = new DriveInfo("C"); sb.AppendLine(string.Format("Disk C: free {0:0.0} GB of {1:0.0} GB", c.AvailableFreeSpace / 1073741824.0, c.TotalSize / 1073741824.0)); } catch { }
        sb.AppendLine(); sb.AppendLine("Tweaks:");
        foreach (Tweak t in Tweaks.All) sb.AppendLine("  [" + (t.IsOn() ? "on " : "off") + "] " + t.Title);
        sb.AppendLine(); sb.AppendLine("Change journal entries: " + Journal.All().Count + ", pending: " + Journal.Pending());
        sb.AppendLine(); sb.AppendLine("Network adapters:"); sb.AppendLine(NetDiag.Adapters());
        sb.AppendLine("Recent network measurements (time, host, min, avg, max, jitter, lost, sent):"); sb.AppendLine(NetDiag.History());
        if (!string.IsNullOrEmpty(extra)) { sb.AppendLine(); sb.AppendLine(extra); }
        return sb.ToString();
    }
}
