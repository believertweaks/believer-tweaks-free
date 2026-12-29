// PC Check: looks for real setup mistakes that cost FPS or smoothness (monitor below its refresh rate, cable in the
// motherboard, memory without XMP/EXPO, old or missing graphics driver, Fortnite on the weak GPU or on a hard drive,
// power saver, a full disk). Only reads; the few fixes run when the user presses a button and can be undone.
// The decisions are pure functions (…Verdict) so the self-test can check them without the real hardware.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

class Finding {
    public const int Ok = 0, Info = 1, Warn = 2, Bad = 3;
    public string Id = "", Title = "", Text = "", Action = "", Other = "";  // Action: button text ("" = none), Other: a quiet link under the button
    public int Level; public object Data;
    public Finding(string id, int level, string title, string text) { Id = id; Level = level; Title = title; Text = text; }
}

static class PcCheck {
    // ------------------------------------------------------------ displays
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DEVMODE {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DISPLAY_DEVICE {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string dev, uint i, ref DISPLAY_DEVICE dd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string dev, ref DEVMODE dm, IntPtr hwnd, uint flags, IntPtr lParam);
    const int ENUM_CURRENT = -1, DM_INTERLACED = 2, ATTACHED = 1, PRIMARY = 4;

    public class Screen { public string Dev = "", Monitor = "", Adapter = ""; public bool Primary; public int W, H, Hz, MaxHz; }

    static DEVMODE NewMode() { DEVMODE m = new DEVMODE(); m.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)); return m; }

    public static List<Screen> Screens() {
        List<Screen> list = new List<Screen>();
        for (uint i = 0; i < 16; i++) {
            DISPLAY_DEVICE d = new DISPLAY_DEVICE(); d.cb = Marshal.SizeOf(d);
            if (!EnumDisplayDevices(null, i, ref d, 0)) break;
            if ((d.StateFlags & ATTACHED) == 0) continue;
            DEVMODE cur = NewMode();
            if (!EnumDisplaySettings(d.DeviceName, ENUM_CURRENT, ref cur)) continue;
            Screen s = new Screen(); s.Dev = d.DeviceName; s.Adapter = (d.DeviceString ?? "").Trim(); s.Primary = (d.StateFlags & PRIMARY) != 0;
            s.W = cur.dmPelsWidth; s.H = cur.dmPelsHeight; s.Hz = cur.dmDisplayFrequency; s.MaxHz = s.Hz;
            DISPLAY_DEVICE mon = new DISPLAY_DEVICE(); mon.cb = Marshal.SizeOf(mon);
            if (EnumDisplayDevices(d.DeviceName, 0, ref mon, 0)) s.Monitor = (mon.DeviceString ?? "").Trim();
            for (int k = 0; k < 4000; k++) {
                DEVMODE m = NewMode();
                if (!EnumDisplaySettings(d.DeviceName, k, ref m)) break;
                if (m.dmPelsWidth == s.W && m.dmPelsHeight == s.H && m.dmBitsPerPel == cur.dmBitsPerPel && (m.dmDisplayFlags & DM_INTERLACED) == 0 && m.dmDisplayFrequency > s.MaxHz)
                    s.MaxHz = m.dmDisplayFrequency;
            }
            list.Add(s);
        }
        return list;
    }

    // Sets the refresh rate of one display (same resolution). 0 = done, otherwise the Windows error code.
    public static int SetHz(string dev, int hz) {
        DEVMODE m = NewMode();
        if (!EnumDisplaySettings(dev, ENUM_CURRENT, ref m)) return -100;
        m.dmFields = 0x80000 | 0x100000 | 0x400000;  // width, height, frequency
        m.dmDisplayFrequency = hz;
        int r = ChangeDisplaySettingsEx(dev, ref m, IntPtr.Zero, 2 /* CDS_TEST */, IntPtr.Zero);
        if (r != 0) return r;
        return ChangeDisplaySettingsEx(dev, ref m, IntPtr.Zero, 1 /* CDS_UPDATEREGISTRY */, IntPtr.Zero);
    }

    // A monitor counts as "below its refresh rate" when a clearly faster mode exists at the same resolution (60 vs 59.94 Hz does not count).
    public static bool HzLow(int hz, int max) { return hz > 0 && max >= hz + 5 && max >= hz * 1.1; }

    // ------------------------------------------------------------ graphics adapters
    public class Gpu { public string Name = "", Pnp = ""; public DateTime? Driver; }
    public static List<Gpu> Gpus() {
        List<Gpu> l = new List<Gpu>();
        try {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\cimv2", "SELECT Name, PNPDeviceID, DriverDate FROM Win32_VideoController"))
                foreach (ManagementBaseObject o in s.Get()) {
                    Gpu g = new Gpu(); g.Name = Convert.ToString(o["Name"] ?? "").Trim(); g.Pnp = Convert.ToString(o["PNPDeviceID"] ?? "");
                    string dd = Convert.ToString(o["DriverDate"] ?? "");
                    if (dd.Length >= 8) { try { g.Driver = ManagementDateTimeConverter.ToDateTime(dd); } catch { } }
                    if (g.Pnp.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase) || g.Name.IndexOf("Basic Display", StringComparison.OrdinalIgnoreCase) >= 0) l.Add(g);
                }
        } catch { }
        return l;
    }
    public static bool Discrete(string n) {
        string u = (n ?? "").ToUpperInvariant();
        if (u.Contains("NVIDIA") || u.Contains("GEFORCE") || u.Contains("QUADRO") || u.Contains("RTX")) return true;
        if (u.Contains("ARC") && u.Contains("INTEL")) return true;
        if ((u.Contains("RADEON") || u.Contains("AMD")) && (Regex.IsMatch(u, @"\bRX\b|RX ?\d") || u.Contains("RADEON PRO") || u.Contains("FIREPRO"))) return true;
        return false;
    }
    public static bool Integrated(string n) {
        string u = (n ?? "").ToUpperInvariant();
        if (Discrete(n)) return false;
        return u.Contains("INTEL") || u.Contains("RADEON") || u.Contains("AMD") || u.Contains("VEGA");
    }
    public static string DriverPage(string n) {
        string u = (n ?? "").ToUpperInvariant();
        if (u.Contains("NVIDIA") || u.Contains("GEFORCE")) return "https://www.nvidia.com/en-us/drivers/";
        if (u.Contains("AMD") || u.Contains("RADEON")) return "https://www.amd.com/en/support/download/drivers.html";
        if (u.Contains("INTEL")) return "https://www.intel.com/content/www/us/en/support/detect.html";
        return "";
    }

    // Graphics driver: missing (Microsoft Basic Display Adapter) or older than about half a year.
    public static Finding DriverVerdict(string name, DateTime? date, DateTime now) {
        if ((name ?? "").IndexOf("Basic Display", StringComparison.OrdinalIgnoreCase) >= 0)
            return new Finding("driver", Finding.Bad, "No graphics driver", "Windows is using its basic display driver, so games run very slowly. Install the driver from your graphics card's maker.");
        if (date == null) return new Finding("driver", Finding.Ok, "Graphics driver", name + ": driver date unknown.");
        int days = (int)(now - date.Value).TotalDays;
        string when = date.Value.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        if (days > 180) return new Finding("driver", Finding.Warn, "Old graphics driver", name + ": the driver is from " + when + " (" + (days / 30) + " months old). New drivers often fix stutters and crashes in Fortnite.");
        return new Finding("driver", Finding.Ok, "Graphics driver", name + ": driver from " + when + ".");
    }

    // Desktop with a graphics card but the monitor on the motherboard: the game then runs on the built-in graphics.
    public static bool CableInMotherboard(bool laptop, string screenAdapter, IEnumerable<string> gpus) {
        return !laptop && Integrated(screenAdapter) && gpus.Any(Discrete);
    }

    // ------------------------------------------------------------ memory
    // Speed printed in the part number: Corsair CMK16GX4M2B3200C16, G.Skill F4-3600C16, F5-6000J3038, Kingston Fury KF432C16 / KF560C36.
    public static int RatedFromPart(string part, int type) {
        string p = (part ?? "").Trim().ToUpperInvariant(); int best = 0;
        int lo = type == 34 ? 4400 : 2400, hi = type == 26 ? 5333 : 9600;
        Match kf = Regex.Match(p, @"^KF[45](\d{2})[A-Z]");  // Kingston Fury: KF + DDR generation + speed in hundreds (KF432 = DDR4-3200)
        if (kf.Success) { int v = int.Parse(kf.Groups[1].Value) * 100; if (v >= lo && v <= hi) best = v; }
        foreach (Match m in Regex.Matches(p, @"(?<!\d)(\d{4})(?!\d)")) { int v = int.Parse(m.Groups[1].Value); if (v >= lo && v <= hi && v > best) best = v; }
        return best;
    }
    // type: SMBIOS memory type (26 = DDR4, 34 = DDR5). cfg: configured speed (MT/s; some PCs report the clock, half of it). speed: the module's own rating.
    public static Finding RamVerdict(int type, int cfg, int speed, string part, bool laptop) {
        if (type == 26 && cfg > 0 && cfg < 1800) cfg *= 2;
        if (type == 34 && cfg > 0 && cfg < 3000) cfg *= 2;
        if (cfg <= 0) return new Finding("ram", Finding.Ok, "Memory speed", "Memory speed unknown.");
        string kind = type == 26 ? "DDR4" : (type == 34 ? "DDR5" : "memory");
        int rated = Math.Max(speed, RatedFromPart(part, type));
        if (rated >= cfg * 1.08 && rated - cfg >= 200)
            return new Finding("ram", laptop ? Finding.Info : Finding.Bad, "Memory below its rated speed",
                kind + " runs at " + cfg + " MT/s, but the modules are rated for " + rated + " MT/s. Turn on XMP (Intel) or EXPO / DOCP (AMD) in the BIOS: faster memory raises the lowest FPS in busy fights.");
        if (laptop) return new Finding("ram", Finding.Ok, "Memory speed", kind + " runs at " + cfg + " MT/s (set by the laptop's maker).");
        if ((type == 26 && cfg <= 2666) || (type == 34 && cfg <= 4800))
            return new Finding("ram", Finding.Info, "Memory at standard speed", kind + " runs at " + cfg + " MT/s, the standard speed without XMP / EXPO. If the box of your memory says a higher speed, turn XMP / EXPO on in the BIOS.");
        return new Finding("ram", Finding.Ok, "Memory speed", kind + " runs at " + cfg + " MT/s.");
    }
    static Finding Ram(bool laptop) { int now, rated; return Ram(laptop, out now, out rated); }
    static Finding Ram(bool laptop, out int now, out int rated) {
        int type = 0, cfg = 0, speed = 0; string part = "";
        try {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\cimv2", "SELECT * FROM Win32_PhysicalMemory"))
                foreach (ManagementBaseObject o in s.Get()) {
                    int t = Int(o, "SMBIOSMemoryType"), c = Int(o, "ConfiguredClockSpeed"), sp = Int(o, "Speed");
                    if (t > 0) type = t;
                    if (c > 0 && (cfg == 0 || c < cfg)) cfg = c;
                    if (sp > speed) speed = sp;
                    string pn = Convert.ToString(o["PartNumber"] ?? "").Trim(); if (pn.Length > part.Length) part = pn;
                }
        } catch { }
        if (cfg == 0) cfg = speed;
        now = cfg * ((type == 26 && cfg < 1800) || (type == 34 && cfg < 3000) ? 2 : 1); rated = Math.Max(speed, RatedFromPart(part, type));
        Finding f = RamVerdict(type, cfg, speed, part, laptop);
        if (f.Level >= Finding.Info && f.Title != "Memory speed") f.Action = "How to";
        return f;
    }
    static int Int(ManagementBaseObject o, string p) { try { object v = o[p]; return v == null ? 0 : Convert.ToInt32(v); } catch { return 0; } }

    // ------------------------------------------------------------ disks
    public static Finding DiskVerdict(string what, double freeGb, double totalGb) {
        double pct = totalGb > 0 ? freeGb / totalGb * 100 : 100;
        string t = string.Format(CultureInfo.InvariantCulture, "{0}: {1:0.#} GB free of {2:0} GB.", what, freeGb, totalGb);
        if (freeGb < 5) return new Finding("disk", Finding.Bad, "Disk almost full", t + " Windows and Fortnite updates need free space; a full disk causes stutters and failed updates.");
        if (freeGb < 15 || pct < 8) return new Finding("disk", Finding.Warn, "Low disk space", t + " Free some space so updates and shader caches have room.");
        return new Finding("disk", Finding.Ok, "Disk space", t);
    }
    // Media type of the disk that holds a drive letter: "SSD", "HDD" or "".
    public static string MediaOf(char letter) {
        try {
            string num = null;
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT DiskNumber FROM MSFT_Partition WHERE DriveLetter = '" + char.ToUpperInvariant(letter) + "'"))
                foreach (ManagementBaseObject o in s.Get()) { num = Convert.ToString(o["DiskNumber"]); break; }
            if (num == null) return "";
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT MediaType FROM MSFT_PhysicalDisk WHERE DeviceId = '" + num + "'"))
                foreach (ManagementBaseObject o in s.Get()) { string mt = Convert.ToString(o["MediaType"]); return mt == "4" ? "SSD" : (mt == "3" ? "HDD" : ""); }
        } catch { }
        return "";
    }

    // ------------------------------------------------------------ all checks
    public static List<Finding> Run(Hw hw) {
        List<Finding> r = new List<Finding>();
        bool laptop = hw != null && hw.Known ? hw.Laptop : (SystemInformation.PowerStatus.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0;
        List<Gpu> gpus = Gpus(); List<string> gnames = gpus.Select(x => x.Name).ToList();

        // displays: refresh rate and which adapter drives them
        List<Screen> scr = new List<Screen>(); try { scr = Screens(); } catch { }
        bool anyLow = false; int n = 0;
        foreach (Screen s in scr) {
            n++; string nm = (s.Monitor.Length > 0 && s.Monitor != "Generic PnP Monitor" ? s.Monitor : "Display " + n) + (scr.Count > 1 ? (s.Primary ? " (main)" : "") : "");
            if (HzLow(s.Hz, s.MaxHz)) {
                Finding f = new Finding("hz", Finding.Bad, "Monitor below its refresh rate", nm + " runs at " + s.Hz + " Hz, but it supports " + s.MaxHz + " Hz at " + s.W + " x " + s.H + ". Windows often leaves new monitors at 60 Hz: you see fewer frames than your PC makes.");
                f.Action = "Set " + s.MaxHz + " Hz"; f.Data = s; r.Add(f); anyLow = true;
            }
            if (CableInMotherboard(laptop, s.Adapter, gnames)) {
                string dg = gnames.First(Discrete);
                r.Add(new Finding("cable", Finding.Bad, "Monitor plugged into the motherboard", nm + " is driven by " + s.Adapter + ", not by your " + dg + ". The game then runs on the weak built-in graphics. Plug the monitor cable into a port on the graphics card (the lower, horizontal ports on the back of the PC)."));
            }
        }
        if (!anyLow && scr.Count > 0) {
            Screen m = scr.FirstOrDefault(x => x.Primary) ?? scr[0];
            r.Add(new Finding("hz", Finding.Ok, "Monitor refresh rate", (scr.Count > 1 ? "All displays run" : "Your display runs") + " at the highest refresh rate available (" + m.Hz + " Hz on the main one)."));
        }

        // graphics driver of the card that matters (discrete ones; otherwise all)
        List<Gpu> main = gpus.Where(x => Discrete(x.Name)).ToList(); if (main.Count == 0) main = gpus;
        foreach (Gpu g in main) {
            Finding f = DriverVerdict(g.Name, g.Driver, DateTime.Now);
            if (f.Level >= Finding.Warn && DriverPage(g.Name).Length > 0) { f.Action = "Get the driver"; f.Data = DriverPage(g.Name); }
            r.Add(f);
        }

        // Fortnite on the right GPU and on a fast disk
        string fn = Sys.FnExe();
        if (fn != null) {
            if (Sys.GpuCount() >= 2 && gpus.Any(x => Discrete(x.Name))) {
                string v = Reg.Read("HKCU", @"Software\Microsoft\DirectX\UserGpuPreferences", fn) ?? "";
                if (v.Contains("GpuPreference=2")) r.Add(new Finding("gpu", Finding.Ok, "Fortnite's graphics card", "Windows starts Fortnite on the high-performance graphics card."));
                else { Finding f = new Finding("gpu", Finding.Warn, "Fortnite may start on the weak graphics", "This PC has " + Sys.GpuCount() + " graphics adapters and Fortnite has no choice set, so Windows may run it on the built-in one."); f.Action = "Fix"; r.Add(f); }  // "gpupref" is in every edition since 3.3.2
            }
            string media = MediaOf(fn[0]);
            if (media == "HDD") { Finding f = new Finding("fnhdd", Finding.Warn, "Fortnite is on a hard drive", "Fortnite is installed on a hard disk (HDD). Expect long loading and textures that appear late. An SSD fixes both."); f.Action = "How to"; r.Add(f); }
            else if (media == "SSD") r.Add(new Finding("fnhdd", Finding.Ok, "Fortnite's disk", "Fortnite is installed on an SSD."));
        }

        // power
        bool onBattery = laptop && SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline;
        if (onBattery) r.Add(new Finding("battery", Finding.Warn, "Running on battery", "On battery Windows slows the processor and graphics down to save power. Plug the charger in to play."));
        string plan = ""; try { plan = Sys.Run("powercfg", "/getactivescheme").ToLowerInvariant(); } catch { }
        if (plan.Contains("a1841308") || plan.Contains("power saver")) { Finding f = new Finding("plan", Finding.Bad, "Power saver is on", "The Power saver plan holds the processor back all the time."); f.Action = "Fix"; r.Add(f); }
        else if (plan.Length > 0) r.Add(new Finding("plan", Finding.Ok, "Power plan", plan.Contains(PowerPlan.Ours) ? "The Believer power plan is active." : plan.Contains("8c5e7fda") || plan.Contains("high performance") || plan.Contains("ultimate") ? "High performance plan is active." : "Balanced plan: fine for games."));

        // free space: system disk and Fortnite's disk
        try {
            string sys = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            DriveInfo d = new DriveInfo(sys);
            Finding f = DiskVerdict("System disk (" + sys.TrimEnd('\\') + ")",d.AvailableFreeSpace / 1073741824.0, d.TotalSize / 1073741824.0);
            if (f.Level >= Finding.Warn) f.Action = "Open Cleanup"; r.Add(f);
            if (fn != null && char.ToUpperInvariant(fn[0]) != char.ToUpperInvariant(sys[0])) {
                DriveInfo d2 = new DriveInfo(fn.Substring(0, 3));
                Finding f2 = DiskVerdict("Fortnite's disk (" + fn.Substring(0, 2) + ")",d2.AvailableFreeSpace / 1073741824.0, d2.TotalSize / 1073741824.0); f2.Id = "disk2";
                r.Add(f2);
            }
        } catch { }

        // settings of the BIOS that were lost since the last look (BiosWatch.cs); it names the memory itself then
        Finding bios = null; try { bios = BiosWatch.Look(); } catch { }
        if (bios != null) r.Add(bios);
        if (bios == null || bios.Id != "biosreset" || !((bool[])bios.Data)[0]) r.Add(Ram(laptop));
        // problems first, then tips, then what is fine
        return r.Select((f, i) => new { f, i }).OrderByDescending(x => x.f.Level).ThenBy(x => x.i).Select(x => x.f).ToList();
    }
}
