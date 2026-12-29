// Which cores the game keeps for itself. Hybrid Intel CPUs (P-cores and E-cores) and AMD CPUs with two core dies
// (CCDs; on X3D models one of them has the 3D V-Cache) run games best on the fast cores. While Fortnite runs, Game
// Mode can move the background apps it lowers onto the other cores, and puts them back when the game closes.
// The game and its anti-cheat are never touched. CPUs whose cores are all alike get no change at all.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

class CoreInfo { public ulong Mask; public int Eff; }      // one physical core: its logical processors and efficiency class
class L3Info { public ulong Mask; public long Size; }      // one L3 cache: the logical processors that share it

class CpuSplit {
    public int Fast, Slow, Groups = 1; // physical cores: P and E on a hybrid CPU, otherwise all of them in Fast
    public string Kind = "uniform";   // hybrid | x3d | ccd | uniform | unknown
    public ulong Game, Background;
    public List<CoreInfo> Cores;      // null when the layout could not be read
    public string Text = "", Where = "";  // a sentence for the Game Mode page; where background apps go ("E-cores")
    public bool Useful { get { return Game != 0 && Background != 0; } }
    public static CpuSplit TestOverride;  // the Game Mode test uses a made-up layout

    public static int Count(ulong m) { int n = 0; while (m != 0) { m &= m - 1; n++; } return n; }

    public static CpuSplit Plan(List<CoreInfo> cores, List<L3Info> l3) {
        CpuSplit s = new CpuSplit(); s.Cores = cores != null && cores.Count > 0 ? cores : null;
        if (cores == null || cores.Count == 0) { s.Kind = "unknown"; s.Text = "The CPU layout could not be read, so no app is moved to other cores."; return s; }
        int hi = cores.Max(c => c.Eff), lo = cores.Min(c => c.Eff); s.Fast = cores.Count(c => c.Eff == hi); s.Slow = cores.Count - s.Fast;
        if (hi != lo) {
            foreach (CoreInfo c in cores) { if (c.Eff == hi) s.Game |= c.Mask; else s.Background |= c.Mask; }
            int p = cores.Count(c => c.Eff == hi);
            s.Kind = "hybrid"; s.Where = "E-cores";
            s.Text = "This CPU has " + p + " P-cores and " + (cores.Count - p) + " E-cores: the apps above go to the E-cores while you play.";
            return s;
        }
        List<L3Info> dies = (l3 ?? new List<L3Info>()).Where(x => x.Mask != 0).GroupBy(x => x.Mask).Select(g => g.First()).OrderBy(x => x.Mask).ToList();
        if (dies.Count >= 2) {
            long big = dies.Max(x => x.Size); s.Groups = dies.Count;
            bool vcache = dies.Any(x => x.Size != big);
            L3Info keep = vcache ? dies.First(x => x.Size == big) : dies[0];
            s.Game = keep.Mask;
            foreach (L3Info x in dies) if (x != keep) s.Background |= x.Mask;
            s.Kind = vcache ? "x3d" : "ccd"; s.Where = "the other die";
            s.Text = vcache ? "This CPU has two core dies, one with 3D V-Cache (" + big / 1048576 + " MB L3): the apps above go to the other die while you play."
                            : "This CPU has two core dies: Fortnite keeps the first one and the apps above go to the second while you play.";
            return s;
        }
        s.Text = "All cores of this CPU are alike, so Windows already spreads the load well: no app is moved to other cores.";
        return s;
    }

    static CpuSplit detected;
    public static CpuSplit Get() {
        if (TestOverride != null) return TestOverride;
        if (detected == null) detected = Detect();
        return detected;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetLogicalProcessorInformationEx(int relationship, IntPtr buffer, ref int length);

    // Reads this PC's cores and L3 caches (processor group 0, the 64-bit app only).
    static CpuSplit Detect() {
        List<CoreInfo> cores = new List<CoreInfo>(); List<L3Info> l3 = new List<L3Info>();
        if (IntPtr.Size != 8) return Plan(null, null);
        try {
            int len = 0;
            GetLogicalProcessorInformationEx(0xffff, IntPtr.Zero, ref len);
            if (len <= 0 || len > 4 * 1024 * 1024) return Plan(null, null);
            IntPtr buf = Marshal.AllocHGlobal(len);
            try {
                if (!GetLogicalProcessorInformationEx(0xffff, buf, ref len)) return Plan(null, null);
                int off = 0;
                while (off + 8 <= len) {
                    IntPtr p = IntPtr.Add(buf, off);
                    int rel = Marshal.ReadInt32(p), size = Marshal.ReadInt32(p, 4);
                    if (size <= 0) break;
                    if (rel == 0 && size >= 48 && Marshal.ReadInt16(p, 30) >= 1 && Marshal.ReadInt16(p, 40) == 0)  // a core: EfficiencyClass at 9, GroupMask at 32
                        cores.Add(new CoreInfo { Mask = (ulong)Marshal.ReadInt64(p, 32), Eff = Marshal.ReadByte(p, 9) });
                    else if (rel == 2 && size >= 56 && Marshal.ReadByte(p, 8) == 3 && Marshal.ReadInt16(p, 48) == 0)  // a cache: Level at 8, size at 12, GroupMask at 40
                        l3.Add(new L3Info { Mask = (ulong)Marshal.ReadInt64(p, 40), Size = (uint)Marshal.ReadInt32(p, 12) });
                    off += size;
                }
            } finally { Marshal.FreeHGlobal(buf); }
        } catch { return Plan(null, null); }
        return Plan(cores, l3);
    }
}
