// Frame-time capture without touching the game. A real-time ETW session listens to the Present events of the
// Microsoft-Windows-DXGI provider (the same data Intel PresentMon reads) and keeps the time between two presents
// of one swap chain of the game process. Nothing is injected into the game and no game memory is read.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

class FrameCapture : IDisposable {
    static readonly Guid Dxgi = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    const string SessionName = "BelieverTweaksBenchmark";
    const ushort PresentStart = 42;           // DXGI Present::Start (IDXGISwapChain::Present and Present1)
    const ulong InvalidTrace = ulong.MaxValue;

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint StartTraceW(out ulong h, string name, IntPtr props);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint ControlTraceW(ulong h, string name, IntPtr props, uint code);
    [DllImport("advapi32.dll")] static extern uint EnableTraceEx2(ulong h, ref Guid provider, uint code, byte level, ulong any, ulong all, uint timeout, IntPtr p);
    [DllImport("advapi32.dll", SetLastError = true)] static extern ulong OpenTraceW(IntPtr logfile);
    [DllImport("advapi32.dll")] static extern uint ProcessTrace(ulong[] h, uint n, IntPtr start, IntPtr end);
    [DllImport("advapi32.dll")] static extern uint CloseTrace(ulong h);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate void RecordCallback(IntPtr record);

    readonly HashSet<int> pids;
    readonly object sync = new object();
    readonly Dictionary<long, List<double>> chains = new Dictionary<long, List<double>>();
    readonly Dictionary<long, List<long>> ends = new Dictionary<long, List<long>>();  // when each of those frames was presented, in processor ticks
    readonly Dictionary<long, int> presenter = new Dictionary<long, int>();           // the thread that presents
    readonly Dictionary<long, long> lastTs = new Dictionary<long, long>();
    readonly HashSet<long> interrupted = new HashSet<long>();
    readonly long g0, g1;
    ulong session, trace = InvalidTrace; IntPtr props, logfile, namePtr; RecordCallback cb; Thread worker;
    public string Error;

    public FrameCapture(IEnumerable<int> processIds) {
        pids = new HashSet<int>(processIds);
        byte[] b = Dxgi.ToByteArray(); g0 = BitConverter.ToInt64(b, 0); g1 = BitConverter.ToInt64(b, 8);
    }

    // EVENT_TRACE_PROPERTIES (x64: 120 bytes) followed by room for the session name.
    static IntPtr NewProps() {
        int size = 120 + 1024; IntPtr p = Marshal.AllocHGlobal(size); Marshal.Copy(new byte[size], 0, p, size);
        Marshal.WriteInt32(p, 0, size);           // Wnode.BufferSize
        Marshal.WriteInt32(p, 40, 1);             // Wnode.ClientContext: QPC time stamps
        Marshal.WriteInt32(p, 44, 0x00020000);    // Wnode.Flags: WNODE_FLAG_TRACED_GUID
        Marshal.WriteInt32(p, 48, 64);            // BufferSize in KB
        Marshal.WriteInt32(p, 64, 0x100);         // LogFileMode: EVENT_TRACE_REAL_TIME_MODE
        Marshal.WriteInt32(p, 68, 1);             // FlushTimer: 1 second, so live numbers stay fresh
        Marshal.WriteInt32(p, 116, 120);          // LoggerNameOffset
        return p;
    }

    // Stops a session left over from a crash, so a new one can start.
    static void StopLeftover() { IntPtr p = NewProps(); try { ControlTraceW(0, SessionName, p, 1); } finally { Marshal.FreeHGlobal(p); } }

    public bool Start() {
        if (IntPtr.Size != 8) { Error = "Frame capture needs 64-bit Windows."; return false; }
        props = NewProps();
        uint r = StartTraceW(out session, SessionName, props);
        if (r == 183) { StopLeftover(); r = StartTraceW(out session, SessionName, props); }  // ERROR_ALREADY_EXISTS
        if (r != 0) { session = 0; Error = r == 5 ? "Windows refused the frame capture: run the app as administrator." : "Windows refused the frame capture (error " + r + ")."; Dispose(); return false; }
        Guid g = Dxgi;
        r = EnableTraceEx2(session, ref g, 1, 0xFF, ulong.MaxValue, 0, 0, IntPtr.Zero);
        if (r != 0) { Error = "Could not listen to DirectX events (error " + r + ")."; Dispose(); return false; }
        // EVENT_TRACE_LOGFILEW (x64: 448 bytes): LoggerName at 8, ProcessTraceMode at 28, EventRecordCallback at 424.
        logfile = Marshal.AllocHGlobal(448); Marshal.Copy(new byte[448], 0, logfile, 448);
        namePtr = Marshal.StringToHGlobalUni(SessionName);
        Marshal.WriteIntPtr(logfile, 8, namePtr);
        Marshal.WriteInt32(logfile, 28, 0x10001100);  // PROCESS_TRACE_MODE_EVENT_RECORD | _RAW_TIMESTAMP (processor ticks, so other recordings fit to it) | _REAL_TIME
        cb = OnEvent; Marshal.WriteIntPtr(logfile, 424, Marshal.GetFunctionPointerForDelegate(cb));
        trace = OpenTraceW(logfile);
        if (trace == InvalidTrace) { Error = "Could not open the frame capture (error " + Marshal.GetLastWin32Error() + ")."; Dispose(); return false; }
        ulong t = trace;
        worker = new Thread(delegate() { try { ProcessTrace(new ulong[] { t }, 1, IntPtr.Zero, IntPtr.Zero); } catch { } });
        worker.IsBackground = true; worker.Start();
        return true;
    }

    // EVENT_RECORD (x64): EventHeader.ThreadId at 8, ProcessId at 12, TimeStamp at 16 (processor ticks), ProviderId at 24, EventDescriptor.Id at 40,
    // UserDataLength at 86, UserData at 96. The first field of Present::Start is the swap chain pointer.
    void OnEvent(IntPtr rec) {
        try {
            if ((ushort)Marshal.ReadInt16(rec, 40) != PresentStart) return;
            if (Marshal.ReadInt64(rec, 24) != g0 || Marshal.ReadInt64(rec, 32) != g1) return;
            int pid = Marshal.ReadInt32(rec, 12); if (!pids.Contains(pid)) return;
            long ts = Marshal.ReadInt64(rec, 16);
            int len = (ushort)Marshal.ReadInt16(rec, 86); IntPtr ud = Marshal.ReadIntPtr(rec, 96);
            long chain = len >= 8 && ud != IntPtr.Zero ? Marshal.ReadInt64(ud) : 0;
            lock (sync) {
                if (ts < from) return;  // shown before the recording began, Windows only hands it over late
                long prev;
                if (lastTs.TryGetValue(chain, out prev)) {
                    double ms = (ts - prev) * 1000.0 / Stopwatch.Frequency;
                    if (ms > 0 && ms < 1000) {  // longer gaps are alt-tab or loading, not frames
                        List<double> l; if (!chains.TryGetValue(chain, out l)) { l = new List<double>(); chains[chain] = l; }
                        l.Add(ms);
                        List<long> w; if (!ends.TryGetValue(chain, out w)) { w = new List<long>(); ends[chain] = w; }
                        w.Add(ts); presenter[chain] = Marshal.ReadInt32(rec, 8);
                    } else interrupted.Add(chain);
                }
                lastTs[chain] = ts;
            }
        } catch { }
    }

    long from;
    public void BeginRecording() {
        lock (sync) {
            from = Stopwatch.GetTimestamp();
            chains.Clear(); ends.Clear(); presenter.Clear();
            lastTs.Clear();
            interrupted.Clear();
        }
    }

    public List<double> Frames() { bool gap; return Frames(out gap); }
    public List<double> Frames(out bool gap) {
        lock (sync) {
            var best = chains.OrderByDescending(entry => entry.Value.Count).FirstOrDefault();
            gap = best.Value != null && interrupted.Contains(best.Key);
            return best.Value == null ? new List<double>() : new List<double>(best.Value);
        }
    }

    // The same frames with the moment each one was presented and the thread that did it.
    public List<double> Frames(out List<long> at, out int thread) {
        lock (sync) {
            var best = chains.OrderByDescending(entry => entry.Value.Count).FirstOrDefault();
            at = new List<long>(); thread = 0; if (best.Value == null) return new List<double>();
            at.AddRange(ends[best.Key]); thread = presenter[best.Key]; return new List<double>(best.Value);
        }
    }

    // Frames that took more than so many times the usual one: start and end of each, in order. Last: the newest frame that is known.
    public List<long[]> LongOnes(double times, out long last) {
        lock (sync) {
            List<long[]> r = new List<long[]>(); last = 0;
            var best = chains.OrderByDescending(entry => entry.Value.Count).FirstOrDefault(); if (best.Value == null || best.Value.Count < 20) return r;
            List<double> f = best.Value, s = new List<double>(f); s.Sort(); double limit = s[s.Count / 2] * times; List<long> w = ends[best.Key]; last = w[w.Count - 1];
            for (int i = 0; i < f.Count; i++) if (f[i] > limit) r.Add(new long[] { w[i] - (long)(f[i] * Stopwatch.Frequency / 1000), w[i] });
            return r;
        }
    }

    // FPS over the last second of captured frames (0 when nothing arrives).
    public double LiveFps() {
        List<double> f = Frames(); double sum = 0; int n = 0;
        for (int i = f.Count - 1; i >= 0 && sum < 1000; i--) { sum += f[i]; n++; }
        return sum > 0 ? n * 1000.0 / sum : 0;
    }

    public void Dispose() {
        if (trace != InvalidTrace) { try { CloseTrace(trace); } catch { } trace = InvalidTrace; }
        if (session != 0) { IntPtr p = NewProps(); try { ControlTraceW(session, null, p, 1); } finally { Marshal.FreeHGlobal(p); } session = 0; }
        if (worker != null) { worker.Join(3000); worker = null; }
        if (props != IntPtr.Zero) { Marshal.FreeHGlobal(props); props = IntPtr.Zero; }
        if (logfile != IntPtr.Zero) { Marshal.FreeHGlobal(logfile); logfile = IntPtr.Zero; }
        if (namePtr != IntPtr.Zero) { Marshal.FreeHGlobal(namePtr); namePtr = IntPtr.Zero; }
    }
}
