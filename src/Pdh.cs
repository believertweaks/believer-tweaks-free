// Windows performance counters through PDH, with English counter paths (works on every Windows language).
// Used instead of .NET's PerformanceCounter, which needs the Performance Counter DLL Host service: some PCs and
// other optimizers turn that service off, and then every .NET counter reads 0.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

class PdhQuery : IDisposable {
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQuery(string src, IntPtr user, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
    [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")] static extern int PdhGetFormattedCounterValue(IntPtr counter, uint fmt, IntPtr type, out Val v);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhGetFormattedCounterArray(IntPtr counter, uint fmt, ref int size, out int count, IntPtr items);
    [DllImport("pdh.dll")] static extern int PdhCloseQuery(IntPtr query);
    [StructLayout(LayoutKind.Explicit, Size = 16)] struct Val { [FieldOffset(0)] public uint Status; [FieldOffset(8)] public double D; }
    const uint Fmt = 0x200 | 0x8000;  // PDH_FMT_DOUBLE | PDH_FMT_NOCAP100
    IntPtr q;

    public PdhQuery() { if (PdhOpenQuery(null, IntPtr.Zero, out q) != 0) q = IntPtr.Zero; }
    public bool Ok { get { return q != IntPtr.Zero; } }
    // Adds a counter; IntPtr.Zero when this PC does not have it. Wildcard paths (*) work with Values().
    public IntPtr Add(string path) { IntPtr c; return q != IntPtr.Zero && PdhAddEnglishCounter(q, path, IntPtr.Zero, out c) == 0 ? c : IntPtr.Zero; }
    public bool Collect() { return q != IntPtr.Zero && PdhCollectQueryData(q) == 0; }
    // -1 when there is no value (yet): rate counters need two collections.
    public double Value(IntPtr c) { Val v; return c != IntPtr.Zero && PdhGetFormattedCounterValue(c, Fmt, IntPtr.Zero, out v) == 0 ? v.D : -1; }
    // Every instance of a wildcard counter: name and value.
    public List<KeyValuePair<string, double>> Values(IntPtr c) {
        List<KeyValuePair<string, double>> r = new List<KeyValuePair<string, double>>();
        if (c == IntPtr.Zero) return r;
        int size = 0, n;
        if (PdhGetFormattedCounterArray(c, Fmt, ref size, out n, IntPtr.Zero) != unchecked((int)0x800007D2) || size <= 0) return r;
        IntPtr buf = Marshal.AllocHGlobal(size);
        try {
            if (PdhGetFormattedCounterArray(c, Fmt, ref size, out n, buf) != 0) return r;
            int step = IntPtr.Size + 16;  // PDH_FMT_COUNTERVALUE_ITEM_W: name pointer, then the 16-byte value
            for (int i = 0; i < n; i++) {
                IntPtr item = new IntPtr(buf.ToInt64() + (long)i * step);
                if (Marshal.ReadInt32(item, IntPtr.Size) != 0) continue;
                string name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(item));
                r.Add(new KeyValuePair<string, double>(name ?? "", BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, IntPtr.Size + 8))));
            }
        } finally { Marshal.FreeHGlobal(buf); }
        return r;
    }
    public void Dispose() { if (q != IntPtr.Zero) { PdhCloseQuery(q); q = IntPtr.Zero; } }
}
