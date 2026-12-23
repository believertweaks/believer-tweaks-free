// The parts of this PC (3.5): what is inside, read from Windows, shown over the load chart on Home.
// Nothing is guessed: a slot, a speed or a name Windows does not report is left out. Only reads; nothing on the PC changes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using System.Windows.Forms;

class PcParts {
    public bool Laptop, Card, DiskNvme, DiskSsd, Socketed = true;
    public string Cpu = "", Gpu = "", RamKind = "";
    public int Cores, Threads, RamGb, RamMts, Sticks, Hz; public double DiskBytes, DiskFree = -1, DiskRoom;
    public bool[] Slot;  // one per memory slot, true = a stick sits in it; null = the BIOS does not say which slots are used

    // "AMD Ryzen 5 8400F 6-Core Processor" -> "Ryzen 5 8400F", "NVIDIA GeForce RTX 4060" -> "GeForce RTX 4060"
    public static string Short(string s) {
        s = Regex.Replace(s ?? "", @"\((R|TM|C)\)|\bCPU\b|\bProcessor\b|@.*$|\b\d+-Core\b|\bwith Radeon.*$|^\s*(AMD|Intel|NVIDIA)\b(?!\s*$)|\b\d+th Gen\b|\bGraphics\b$", " ", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"^\s*(AMD|Intel|NVIDIA)\s+", ""); return Regex.Replace(s, @"\s+", " ").Trim();
    }
    // Graphics built into the processor is not a card.
    public static bool IsCard(string gpu) {
        return !string.IsNullOrEmpty(gpu) && gpu != "?" && !Regex.IsMatch(gpu, @"\bU?HD Graphics\b|\bIris\b|Radeon(\(TM\))?( \d+M?)? Graphics|Vega \d+ Graphics|Basic (Display|Render)|Remote|Virtual|Hyper-V|VMware|Parsec|Meta ", RegexOptions.IgnoreCase);
    }
    // The slot a stick sits in, from the names the BIOS gives it: 0 = A1, 1 = A2, 2 = B1, 3 = B2. -1 = the names don't say it.
    public static int SlotOf(string bank, string locator) {
        string l = (locator ?? "").ToUpperInvariant(), b = (bank ?? "").ToUpperInvariant();
        Match m = Regex.Match(l, @"DIMM[ _\-]?([AB])[ _\-]?([12])(?!\d)");
        if (m.Success) return (m.Groups[1].Value == "B" ? 2 : 0) + (m.Groups[2].Value == "2" ? 1 : 0);
        int channel = -1; m = Regex.Match(l, @"CONTROLLER[ _\-]?([01])");  // DDR5 on Intel: each controller is a side of the board
        if (m.Success) channel = m.Groups[1].Value == "1" ? 1 : 0;
        else { m = Regex.Match(l + " | " + b, @"CHANNEL[ _\-]?([AB])(?![A-Z])"); if (m.Success) channel = m.Groups[1].Value == "B" ? 1 : 0; }
        m = Regex.Match(l, @"DIMM[ _\-]?([01])(?!\d)");
        return channel < 0 || !m.Success ? -1 : channel * 2 + (m.Groups[1].Value == "1" ? 1 : 0);
    }
    // All slots of the board, or null when the names are unclear or two sticks claim the same slot.
    public static bool[] SlotMap(int slots, List<int> used) {
        if ((slots != 2 && slots != 4) || used.Count == 0 || used.Count > slots || used.Any(u => u < 0)) return null;
        bool[] r = new bool[slots];
        foreach (int u in used) { int i = slots == 2 ? u / 2 : u; if (r[i]) return null; r[i] = true; }
        return r;
    }
    // Some BIOSes report the clock, half of the number on the box.
    public static int Mts(int type, int cfg) { return (type == 26 && cfg > 0 && cfg <= 1800) || (type == 34 && cfg > 0 && cfg < 3000) ? cfg * 2 : cfg; }
    // The size as printed on the drive: 1000204886016 -> "1 TB", 512110190592 -> "512 GB"
    public static string DriveSize(double bytes) {
        double gb = bytes / 1e9; if (gb < 1) return "";
        return gb >= 950 ? (gb / 1000).ToString(Math.Abs(gb / 1000 - Math.Round(gb / 1000)) < 0.06 ? "0" : "0.0", CultureInfo.InvariantCulture) + " TB" : Math.Round(gb).ToString(CultureInfo.InvariantCulture) + " GB";
    }

    static List<ManagementBaseObject> Q(string scope, string query) {
        List<ManagementBaseObject> l = new List<ManagementBaseObject>();
        try { using (ManagementObjectSearcher s = new ManagementObjectSearcher(scope, query)) foreach (ManagementBaseObject o in s.Get()) l.Add(o); } catch { }  // no answer from Windows: that row stays without details
        return l;
    }
    static string T(ManagementBaseObject o, string p) { try { object v = o[p]; return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture).Trim(); } catch { return ""; } }
    static double N(ManagementBaseObject o, string p) { double v; return double.TryParse(T(o, p), NumberStyles.Any, CultureInfo.InvariantCulture, out v) ? v : 0; }

    // Takes a moment (WMI): call it in the background.
    public static PcParts Read(Hw hw) {
        PcParts r = new PcParts(); const string cim = @"root\cimv2", sto = @"root\Microsoft\Windows\Storage";
        r.Laptop = hw.Laptop; r.RamGb = hw.RamGb; r.Hz = hw.Hz; r.Cpu = Short(hw.Cpu == "?" ? "" : hw.Cpu);
        foreach (ManagementBaseObject o in Q(cim, "SELECT NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor")) { r.Cores += (int)N(o, "NumberOfCores"); r.Threads += (int)N(o, "NumberOfLogicalProcessors"); }
        List<string> gpus = Q(cim, "SELECT Name FROM Win32_VideoController").Select(o => T(o, "Name")).ToList();
        string gpu = gpus.FirstOrDefault(IsCard); r.Card = gpu != null; r.Gpu = Short(gpu ?? (hw.Gpu == "?" ? "" : hw.Gpu));

        List<int> used = new List<int>(); int type = 0, mts = 0; bool dimm = false;
        foreach (ManagementBaseObject o in Q(cim, "SELECT * FROM Win32_PhysicalMemory")) {
            r.Sticks++; used.Add(SlotOf(T(o, "BankLabel"), T(o, "DeviceLocator")));
            int t = (int)N(o, "SMBIOSMemoryType"), c = (int)N(o, "ConfiguredClockSpeed"), f = (int)N(o, "FormFactor"); if (c == 0) c = (int)N(o, "Speed");
            if (t > 0) type = t; if (f == 8 || f == 12) dimm = true; if (c > 0 && (mts == 0 || c < mts)) mts = c;
        }
        r.Socketed = dimm || r.Sticks == 0; r.RamMts = Mts(type, mts); r.RamKind = type == 34 ? "DDR5" : type == 26 ? "DDR4" : type == 24 ? "DDR3" : "";
        r.Slot = SlotMap((int)Q(cim, "SELECT MemoryDevices FROM Win32_PhysicalMemoryArray WHERE Use = 3").Sum(o => N(o, "MemoryDevices")), used);

        try {  // the drive Windows is on
            string root = Path.GetPathRoot(Environment.SystemDirectory); DriveInfo di = new DriveInfo(root); r.DiskFree = di.AvailableFreeSpace; r.DiskRoom = di.TotalSize;
            string num = Q(sto, "SELECT DiskNumber FROM MSFT_Partition WHERE DriveLetter = '" + char.ToUpperInvariant(root[0]) + "'").Select(o => T(o, "DiskNumber")).FirstOrDefault();
            int n; if (int.TryParse(num, out n)) foreach (ManagementBaseObject o in Q(sto, "SELECT Size, MediaType, BusType FROM MSFT_PhysicalDisk WHERE DeviceId = '" + n + "'")) { r.DiskBytes = N(o, "Size"); r.DiskSsd = N(o, "MediaType") == 4; r.DiskNvme = N(o, "BusType") == 17; break; }
        } catch { }  // an unusual system drive: its row stays without details
        return r;
    }

    // Two lines per part: its name, and one fact.
    public string[] CpuText() { return new[] { Cpu.Length > 0 ? Cpu : "Processor", Cores > 0 ? Cores + (Cores == 1 ? " core, " : " cores, ") + Threads + (Threads == 1 ? " thread" : " threads") : "" }; }
    public string[] RamText() {
        if (RamGb <= 0 && Sticks == 0) return null;
        string speed = RamMts > 0 ? RamMts + " MT/s" : "", where = Slot != null ? Slot.Count(b => b) + " of " + Slot.Length + " slots" : Sticks > 0 && Socketed ? Sticks + (Sticks == 1 ? " stick" : " sticks") : "";
        return new[] { ((RamGb > 0 ? RamGb + " GB " : "") + (RamKind.Length > 0 ? RamKind : "memory")).Trim(), where + (where.Length > 0 && speed.Length > 0 ? ", " : "") + speed };
    }
    public string[] DiskText() {
        if (DiskBytes <= 0) return null;
        return new[] { DriveSize(DiskBytes) + (DiskNvme ? " NVMe SSD" : DiskSsd ? " SSD" : " drive"), DiskFree >= 0 ? Math.Floor(DiskFree / 1073741824.0).ToString(CultureInfo.InvariantCulture) + " GB free" : "" };
    }
    public string[] GpuText() { return Gpu.Length == 0 ? null : new[] { Gpu, Hz > 0 ? "Screen at " + Hz + " Hz" : Card ? "" : "Built into the processor" }; }
}
