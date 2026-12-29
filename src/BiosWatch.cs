// BIOS watch, in every edition: notices when the settings of the BIOS were lost. A BIOS update, a flat battery on the board or a failed
// start can switch the memory profile (XMP, EXPO) and Resizable BAR off, and Windows says nothing about it.
// It only looks. The app keeps what it saw last in its own settings, compares it with every PC Check and never changes the BIOS.
// Sources: Microsoft, Win32_PhysicalMemory (ConfiguredClockSpeed) and Win32_BIOS (SMBIOSBIOSVersion); the window of the graphics card comes from
// the device resources Windows itself gave it (CM_Get_Res_Des_Data). Corsair, "How to stop XMP or EXPO disabling itself".
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// What is remembered. "", 0 or -1 = Windows did not say.
class BiosFacts {
    public string Board = "", Version = "", Sticks = "", Card = ""; public int Mts, Bar = -1;  // Bar: 1 = Resizable BAR on, 0 = off

    static string Clean(string s) { return (s ?? "").Replace('|', ' ').Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim(); }
    public string Pack() { return string.Join("|", new[] { "1", Clean(Board), Clean(Version), Clean(Sticks), Clean(Card), Mts.ToString(CultureInfo.InvariantCulture), Bar.ToString(CultureInfo.InvariantCulture) }); }
    public static BiosFacts Open(string s) {
        string[] p = (s ?? "").Split('|'); int mts, bar; if (p.Length != 7 || p[0] != "1") return null;
        if (!int.TryParse(p[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out mts) || !int.TryParse(p[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out bar)) return null;
        BiosFacts f = new BiosFacts(); f.Board = p[1]; f.Version = p[2]; f.Sticks = p[3]; f.Card = p[4]; f.Mts = mts; f.Bar = bar; return f;
    }
    public BiosFacts Copy() { return (BiosFacts)MemberwiseClone(); }
}

static class BiosWatch {
    const string Key = "bios_watch";
    public static volatile BiosFacts Last;                 // the last reading
    internal static BiosFacts FakeOld, FakeNow;            // the pictures show a made-up PC

    // ------------------------------------------------------------ the decisions (pure, for the self-test)
    static bool SamePc(BiosFacts a, BiosFacts b) { return a != null && a.Board == b.Board; }
    static bool SameSticks(BiosFacts a, BiosFacts b) { return a.Sticks.Length > 0 && a.Sticks == b.Sticks; }
    static bool SameCard(BiosFacts a, BiosFacts b) { return a.Card.Length > 0 && a.Card == b.Card; }

    // The same memory, clearly slower. Half of the old number is no loss: some BIOS versions report the clock, which is half the speed.
    public static bool Slower(BiosFacts old, BiosFacts now) {
        if (!SamePc(old, now) || !SameSticks(old, now) || old.Mts <= 0 || now.Mts <= 0) return false;
        return old.Mts - now.Mts >= 200 && now.Mts < old.Mts * 0.95 && Math.Abs(now.Mts * 2 - old.Mts) > 60;
    }
    public static bool BarLost(BiosFacts old, BiosFacts now) { return SamePc(old, now) && SameCard(old, now) && old.Bar == 1 && now.Bar == 0; }
    public static bool NewVersion(BiosFacts old, BiosFacts now) { return SamePc(old, now) && old.Version.Length > 0 && now.Version.Length > 0 && old.Version != now.Version; }

    // What to remember after a reading. The better values stay until they are back or the person says the change was theirs.
    public static BiosFacts Next(BiosFacts old, BiosFacts now, bool accepted) {
        if (now.Board.Length == 0) return old;  // Windows did not answer
        if (!SamePc(old, now)) return now.Copy();  // the first time, another board, or settings brought over from another PC
        BiosFacts r = now.Copy();
        if (now.Version.Length == 0 || !accepted) r.Version = old.Version.Length > 0 ? old.Version : now.Version;
        if (now.Sticks.Length == 0) { r.Sticks = old.Sticks; r.Mts = old.Mts; }
        else if (SameSticks(old, now) && (now.Mts <= 0 || !accepted && now.Mts < old.Mts)) r.Mts = old.Mts;
        if (now.Card.Length == 0) { r.Card = old.Card; r.Bar = old.Bar; }
        else if (SameCard(old, now) && (now.Bar < 0 || !accepted && old.Bar == 1)) r.Bar = old.Bar;
        return r;
    }

    // Null = nothing to say.
    public static Finding Judge(BiosFacts old, BiosFacts now) {
        if (old == null || now == null) return null;
        bool mem = Slower(old, now), bar = BarLost(old, now), ver = NewVersion(old, now); if (!mem && !bar && !ver) return null;
        string head = ver ? "The BIOS changed from version " + old.Version + " to " + now.Version + ". " : "";
        if (!mem && !bar) {
            List<string> kept = new List<string>(); if (SameSticks(old, now) && now.Mts > 0) kept.Add("memory at " + now.Mts + " MT/s"); if (SameCard(old, now) && now.Bar == 1) kept.Add("Resizable BAR on");
            Finding n = new Finding("biosnew", Finding.Info, "New BIOS version", head + (kept.Count > 0 ? "Still as before: " + string.Join(", ", kept.ToArray()) + ". " : "") + "Settings Windows can't see, like fan curves, may be back to standard: look at them once in the BIOS.");
            n.Action = "Got it"; return n;
        }
        Finding f = new Finding("biosreset", mem ? Finding.Bad : Finding.Warn, mem ? "BIOS settings look reset" : "Resizable BAR is off now",
            head + (mem ? "Your memory ran at " + old.Mts + " MT/s, now it runs at " + now.Mts + " MT/s. " : "") + (bar ? "Resizable BAR was on, now it is off. " : "")
            + "A BIOS update, a flat battery on the board or a failed start can do this. Switch " + (mem && bar ? "them" : "it") + " on again in the BIOS.");
        f.Action = "How to"; f.Other = "I changed it myself"; f.Data = new[] { mem, bar }; return f;
    }

    // One notice per loss: the same one is not told again at every start.
    public static string Mark(BiosFacts now) { return now.Version + "/" + now.Mts + "/" + now.Bar; }

    public static string HowTo(bool mem, bool bar) {
        return "1. Restart the PC and press Delete or F2 while it starts to open the BIOS.\r\n"
            + (mem ? "2. Memory: find XMP, EXPO, DOCP or \"Memory profile\" (often on the first screen) and set it to Profile 1 or Enabled.\r\n" : "")
            + (bar ? (mem ? "3" : "2") + ". Graphics card: find Resizable BAR (Re-Size BAR, on AMD boards also Smart Access Memory) and set it to Auto or Enabled. \"Above 4G Decoding\" has to be on too.\r\n" : "")
            + (mem && bar ? "4" : "3") + ". Choose Save & Exit (usually F10).\r\n\r\nThen press Check again here. This card goes away by itself when the old values are back."
            + "\r\n\r\nLost again after a day without power? Then the small battery on the board (often a CR2032) is probably empty."
            + (mem ? "\r\n\r\nIf the PC does not start with the memory profile on, it goes back to the standard speed after a few tries." : "");
    }

    // ------------------------------------------------------------ reading (WMI and the device tree, nothing is changed)
    static List<ManagementBaseObject> Ask(string q) {
        List<ManagementBaseObject> r = new List<ManagementBaseObject>();
        try { using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\cimv2", q)) foreach (ManagementBaseObject o in s.Get()) r.Add(o); } catch { }  // no answer: unknown
        return r;
    }
    static string Str(ManagementBaseObject o, string p) { try { return Convert.ToString(o[p] ?? "", CultureInfo.InvariantCulture).Trim(); } catch { return ""; } }
    static int Num(ManagementBaseObject o, string p) { int v; return int.TryParse(Str(o, p), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0; }

    static BiosFacts Read() {
        BiosFacts r = new BiosFacts(); List<string> sticks = new List<string>();
        foreach (ManagementBaseObject o in Ask("SELECT Manufacturer, Product FROM Win32_BaseBoard")) { r.Board = (Str(o, "Manufacturer") + " " + Str(o, "Product")).Trim(); break; }
        foreach (ManagementBaseObject o in Ask("SELECT SMBIOSBIOSVersion FROM Win32_BIOS")) { r.Version = Str(o, "SMBIOSBIOSVersion"); break; }
        foreach (ManagementBaseObject o in Ask("SELECT PartNumber, Capacity, SMBIOSMemoryType, ConfiguredClockSpeed FROM Win32_PhysicalMemory")) {
            int type = Num(o, "SMBIOSMemoryType"), mts = PcParts.Mts(type, Num(o, "ConfiguredClockSpeed")); sticks.Add(Str(o, "PartNumber") + ":" + Str(o, "Capacity") + ":" + type);
            if (mts > 0 && (r.Mts == 0 || mts < r.Mts)) r.Mts = mts;
        }
        r.Sticks = string.Join(",", sticks.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        List<string> cards = Sys.DedicatedGpus(); if (cards.Count > 0) { r.Card = cards[0]; int mb = Window(r.Card); r.Bar = mb > 256 ? 1 : mb > 0 ? 0 : -1; }
        return r;
    }

    // Called by PC Check in the background. Nothing is saved here.
    public static Finding Look() {
        if (FakeNow != null) return Judge(FakeOld, FakeNow);
        BiosFacts now = Read(); Last = now; return SignInTask.DevRun ? null : Judge(BiosFacts.Open(Settings.Get(Key, "")), now);
    }
    // Called on the window's own thread after a check, or when the person says the change was theirs.
    public static void Keep(bool accepted) {
        BiosFacts now = Last; if (now == null || SignInTask.DevRun) return;
        string was = Settings.Get(Key, ""); BiosFacts next = Next(BiosFacts.Open(was), now, accepted); if (next == null) return;
        string s = next.Pack(); if (s != was) Settings.Set(Key, s);
    }

    // ------------------------------------------------------------ Resizable BAR
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint inst, string id, uint flags);
    [DllImport("cfgmgr32.dll")] static extern int CM_Get_First_Log_Conf(out IntPtr conf, uint inst, uint flags);
    [DllImport("cfgmgr32.dll")] static extern int CM_Free_Log_Conf_Handle(IntPtr conf);
    [DllImport("cfgmgr32.dll")] static extern int CM_Get_Next_Res_Des(out IntPtr next, IntPtr from, uint type, out uint found, uint flags);
    [DllImport("cfgmgr32.dll")] static extern int CM_Free_Res_Des_Handle(IntPtr res);
    [DllImport("cfgmgr32.dll")] static extern int CM_Get_Res_Des_Data_Size(out uint size, IntPtr res, uint flags);
    [DllImport("cfgmgr32.dll")] static extern int CM_Get_Res_Des_Data(IntPtr res, byte[] data, uint size, uint flags);
    // The largest window of the card's memory the processor can reach, in MB: 256 = Resizable BAR off. -1 = unknown.
    public static int Window(string gpu) {
        try {
            uint inst; if (IntPtr.Size != 8 || CM_Locate_DevNodeW(out inst, gpu, 0) != 0) return -1; IntPtr conf; if (CM_Get_First_Log_Conf(out conf, inst, 2) != 0) return -1;  // ALLOC_LOG_CONF
            double most = 0;
            foreach (uint kind in new uint[] { 1, 7 }) {  // ResType_Mem, ResType_MemLarge: both start with count, type, first address, last address
                IntPtr at = conf, next; uint found; bool own = false;
                while (CM_Get_Next_Res_Des(out next, at, kind, out found, 0) == 0) {
                    if (own) CM_Free_Res_Des_Handle(at); at = next; own = true; uint size; if (CM_Get_Res_Des_Data_Size(out size, at, 0) != 0 || size < 24) continue; byte[] d = new byte[size]; if (CM_Get_Res_Des_Data(at, d, size, 0) != 0) continue;
                    ulong a = BitConverter.ToUInt64(d, 8), z = BitConverter.ToUInt64(d, 16); if (z > a) most = Math.Max(most, (z - a + 1) / 1048576.0);
                }
                if (own) CM_Free_Res_Des_Handle(at);
            }
            CM_Free_Log_Conf_Handle(conf); return most < 1 ? -1 : (int)Math.Round(most);
        } catch { return -1; }
    }

    // ------------------------------------------------------------ self-test: made-up PCs, nothing is read or saved
    static BiosFacts Pc(string version, int mts, int bar) { BiosFacts f = new BiosFacts(); f.Board = "ASUS TUF B650-PLUS"; f.Version = version; f.Sticks = "F5-6000J3038F16G:17179869184:34,F5-6000J3038F16G:17179869184:34"; f.Card = @"PCI\VEN_10DE&DEV_2882"; f.Mts = mts; f.Bar = bar; return f; }
    internal static void Sample(bool loss) { FakeOld = Pc("3024", 6000, 1); FakeNow = loss ? Pc("3057", 4800, 0) : Pc("3057", 6000, 1); }
    public static void Test(Action<string, bool, string> check) {
        BiosFacts good = Pc("3024", 6000, 1), lost = Pc("3024", 4800, 0), upd = Pc("3057", 6000, 1), both = Pc("3057", 4800, 0), other = Pc("3057", 4800, 0), sticks = Pc("3024", 4800, 1), card = Pc("3024", 6000, 0), none = Pc("3024", 0, -1);
        other.Board = "MSI B650M"; sticks.Sticks = "CMK32GX5M2B4800C40:17179869184:34"; card.Card = @"PCI\VEN_1002&DEV_747E";
        BiosFacts again = BiosFacts.Open(good.Pack());
        check("BIOS watch: what is remembered survives saving, damaged text is ignored", again != null && again.Pack() == good.Pack() && again.Mts == 6000 && again.Bar == 1 && BiosFacts.Open("") == null && BiosFacts.Open("1|a|b") == null && BiosFacts.Open("1|a|b|c|d|x|1") == null, null);
        Finding a = Judge(good, lost), b = Judge(good, both), c = Judge(good, Pc("3024", 6000, 0)), d = Judge(good, upd);
        check("BIOS watch: a lost memory profile and Resizable BAR are found, with and without a new BIOS", a != null && a.Id == "biosreset" && a.Level == Finding.Bad && a.Text.Contains("6000") && a.Text.Contains("4800") && a.Text.Contains("Resizable BAR") && !a.Text.Contains("version")
            && b != null && b.Text.Contains("3024") && b.Text.Contains("3057") && c != null && c.Level == Finding.Warn && !c.Text.Contains("MT/s"), a == null ? null : a.Text);
        check("BIOS watch: a new BIOS that lost nothing is only a tip", d != null && d.Id == "biosnew" && d.Level == Finding.Info, null);
        check("BIOS watch: no alarm on the first look, the same PC, another board, other memory, another card or no answer", Judge(null, lost) == null && Judge(good, good) == null && Judge(good, other) == null && Judge(good, sticks) == null && Judge(good, card) == null && Judge(good, none) == null, null);
        check("BIOS watch: small steps and a BIOS that reports half the number are no loss", !Slower(good, Pc("3024", 5800, 1)) && !Slower(good, Pc("3024", 3000, 1)) && Slower(good, Pc("3024", 5600, 1)) && !Slower(lost, good), null);
        BiosFacts kept = Next(good, both, false), ok = Next(good, both, true), blank = Next(good, none, true), up = Next(lost, good, false);
        check("BIOS watch: the loss stays on the list until it is repaired or confirmed", Judge(kept, both) != null && Judge(kept, upd).Id == "biosnew" && Judge(ok, both) == null && ok.Mts == 4800 && ok.Bar == 0 && ok.Version == "3057", null);
        check("BIOS watch: better values are taken over, missing answers change nothing", up.Mts == 6000 && up.Bar == 1 && blank.Mts == 6000 && blank.Bar == 1 && Next(good, new BiosFacts(), true) == good && Next(null, lost, false).Mts == 4800 && Next(good, other, false).Board == "MSI B650M" && Next(good, sticks, false).Mts == 4800, null);
        BiosFacts real = Read();
        check("BIOS watch: reads this PC, changes nothing", real.Board.Length > 0 && real.Mts > 0 && Judge(real, real) == null && BiosFacts.Open(real.Pack()) != null, real.Board + ", BIOS " + real.Version + ", " + real.Mts + " MT/s, bar " + real.Bar);
    }
}

partial class MainForm {
    bool biosTip;
    // The app sits next to the clock and nobody sees Home: say it there once per loss, never over a game.
    void BiosTrayNote(List<Finding> res) {
        Finding f = res.FirstOrDefault(x => x.Id == "biosreset"); BiosFacts now = BiosWatch.Last;
        if (f == null || now == null || !InTray || !Prefs.Notify || SignInTask.DevRun || UpdWatch.Busy()) return;
        string mark = BiosWatch.Mark(now); if (Settings.Get("bios_told", "") == mark) return; Settings.Set("bios_told", mark);
        if (!biosTip) { biosTip = true; tray.BalloonTipClicked += delegate { FromTray(); GoTo(Array.IndexOf(navKeys, "check")); }; }
        tray.ShowBalloonTip(8000, f.Title, "Open Believer Tweaks to see what changed and how to put it back.", ToolTipIcon.Info);
    }
}
