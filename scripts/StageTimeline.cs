using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using Godot;
using IO = System.IO;

namespace NewKOF;

/// <summary>Opt-in bounded diagnostic. It observes callbacks, never runs gameplay or performs frame-loop I/O.</summary>
internal sealed class StageTimeline
{
    internal enum Site { root, scene, entry, boot, start, opening, go, advance, presentation, sync, pre, post, leave, selected, prime, ready }
    private readonly record struct Epoch(long Before, long Direct, long After)
    {
        public static Epoch Read()
        {
            long before = Stopwatch.GetTimestamp();
            long direct = OperatingSystem.IsWindows() && Native.QueryPerformanceCounter(out long q) ? q : -1;
            return new(before, direct, Stopwatch.GetTimestamp());
        }
        public bool Verified => Before <= Direct && Direct <= After;
    }
    internal readonly record struct Count(long Cpu, long JitMethods, long JitTicks, int GC0, int GC1, int GC2, long Allocation)
    {
        public static Count Missing => new(-1, -1, -1, -1, -1, -1, -1);
        public static Count Take(bool enabled) => enabled
            ? new(Native.ThreadWork(), JitInfo.GetCompiledMethodCount(currentThread: true),
                  JitInfo.GetCompilationTime(currentThread: true).Ticks,
                  GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2),
                  GC.GetAllocatedBytesForCurrentThread())
            : Missing;
        public static Count Delta(in Count a, in Count b) => a.JitTicks >= 0 && b.JitTicks >= 0
            ? new(a.Cpu < 0 || b.Cpu < 0 || b.Cpu < a.Cpu ? -1 : b.Cpu - a.Cpu,
                  b.JitMethods - a.JitMethods, b.JitTicks - a.JitTicks, b.GC0 - a.GC0,
                  b.GC1 - a.GC1, b.GC2 - a.GC2, b.Allocation - a.Allocation)
            : Missing;
    }
    private readonly record struct Span(Site Name, int Entry, long Frame, int Phase, int Logic, long Tid, long Start, long End, Count Counters);

    internal readonly struct Scope : IDisposable
    {
        private readonly StageTimeline? _owner;
        private readonly Count _before;
        private readonly Site _site;
        private readonly int _entry, _phase, _logic;
        private readonly long _frame, _begin;
        internal Scope(StageTimeline owner, Site site, int logic, bool counters)
        {
            _owner = owner; _site = site;
            _entry = owner._entry; _phase = owner._phase; _frame = owner._frame; _logic = logic;
            _before = Count.Take(counters);
            _begin = Stopwatch.GetTimestamp();
        }
        public void Dispose()
        {
            if (_owner is null) return;
            long end = Stopwatch.GetTimestamp();
            var after = Count.Take(_before.JitTicks >= 0);
            _owner.Add(new(_site, _entry, _frame, _phase, _logic, _owner._mainTid, _begin, end, Count.Delta(_before, after)));
        }
    }

    private const int Capacity = 32768;
    private readonly Span[] _buffer = new Span[Capacity];
    private readonly string _output, _level;
    private readonly bool _counters, _drawCallbacks, _visible;
    private readonly Epoch _initial;
    private readonly long _mainTid;
    private long _frame = -1;
    private int _count, _dropped, _entry, _phase, _renderPre, _renderPost, _priming, _left;
    private int _calN, _cal50, _cal95, _calMax;

    private StageTimeline(string output, string level, bool calibrate)
    {
        _initial = Epoch.Read();
        _output = output; _level = level;
        _mainTid = Native.ThreadId();
        _counters = level != "wall";
        _drawCallbacks = level == "full";
        _visible = DisplayServer.GetName() != "headless";
        if (_counters) { _ = Count.Take(true); _ = Count.Take(true); }
        if (calibrate) Calibrate();
        if (_drawCallbacks)
        {
            RenderingServer.FramePreDraw += OnPre;
            RenderingServer.FramePostDraw += OnPost;
        }
    }

    public static StageTimeline? Open(string[] args)
    {
        const string selector = "--nk-stage-trace=";
        string? value = null, level = "full";
        bool calibrate = false;
        foreach (var v in args)
            if (v.StartsWith(selector, StringComparison.Ordinal)) value = v[selector.Length..];
            else if (v.StartsWith("--nk-stage-trace-level=", StringComparison.Ordinal)) level = v["--nk-stage-trace-level=".Length..];
            else if (v == "--nk-stage-trace-calibrate") calibrate = true;
        if (value is null) return null;
        if (level is not ("wall" or "main" or "full") || !IO.Path.IsPathFullyQualified(value) ||
            IO.Path.GetExtension(value) != ".tsv" || IO.File.Exists(value) || !IO.Directory.Exists(IO.Path.GetDirectoryName(value)))
        {
            GD.PushError("NKTRACE needs new, absolute .tsv path and wall/main/full level");
            return null;
        }
        return new StageTimeline(value, level, calibrate);
    }

    internal Scope Root(long processFrame, int logic, bool paused)
    {
        _frame = processFrame;
        if (_phase is 3 or 4) _phase = paused ? 4 : 3;
        return Time(Site.root, logic, true);
    }

    internal Scope Time(Site site, int logic = -1, bool detailed = false)
    {
        if (_count < Capacity) return new Scope(this, site, logic, _counters && detailed);
        _dropped++;
        return default;
    }
    private void Point(Site site, int logic, long tid)
    {
        long q = Stopwatch.GetTimestamp();
        Add(new(site, _entry, _frame, _phase, logic, tid, q, q, Count.Missing));
    }
    internal void Selected() => Point(Site.selected, -1, _mainTid);
    internal void Start()
    {
        _entry++;
        _phase = 1;
        _priming = 0;
        _left = 0;
        Point(Site.start, -1, _mainTid);
    }
    internal void SetupDone() => _phase = 2;
    internal void Intro(int logic)
    {
        _phase = 2;
        _priming = 1;
        Point(Site.opening, logic, _mainTid);
    }
    internal void Go(int logic)
    {
        if (_priming == 0) return;
        _priming = 0;
        Point(Site.go, logic, _mainTid);
        _phase = 3;
    }
    internal void Leave()
    {
        if (_entry == 0 || _left != 0) return;
        Point(Site.leave, -1, _mainTid);
        _left = 1;
        _phase = 0;
    }
    private void OnPre() => Point(Site.pre, -1, Native.ThreadId());
    private void OnPost() => Point(Site.post, -1, Native.ThreadId());
    private void Add(Span s)
    {
        // Godot 4.7.2 emits the pre-draw and the (possibly deferred) post-draw signal on
        // the main thread. Do not invent an off-thread interval if that contract differs.
        if (s.Tid != _mainTid) { Interlocked.Increment(ref _dropped); return; }
        if (_count >= Capacity) { _dropped++; return; }
        _buffer[_count++] = s;
        if (s.Name == Site.pre) _renderPre++;
        if (s.Name == Site.post) _renderPost++;
    }
    private void Calibrate()
    {
        // Explicit opt-in for tool self-check, NOT for startup acceptance.
        long[] loops = new long[96];
        for (int i = 0; i < loops.Length; i++)
        {
            long t = Stopwatch.GetTimestamp();
            var before = Count.Take(_counters);
            var after = Count.Take(_counters);
            _ = Count.Delta(before, after);
            loops[i] = Stopwatch.GetTimestamp() - t;
        }
        Array.Sort(loops);
        _calN = loops.Length;
        _cal50 = (int)loops[47]; _cal95 = (int)loops[91]; _calMax = (int)loops[^1];
    }
    public void Finish()
    {
        if (_drawCallbacks)
        {
            RenderingServer.FramePreDraw -= OnPre;
            RenderingServer.FramePostDraw -= OnPost;
        }
        var stop = Epoch.Read();
        string clock = OperatingSystem.IsWindows() ? "qpc" : "monotonic";
        string match = _initial.Verified && stop.Verified ? "verified" : "unverified";
        string cpu = !_counters ? "off" : OperatingSystem.IsWindows() ? "cycles" : OperatingSystem.IsLinux() ? "ns" : "off";
        try
        {
            using var fs = new IO.FileStream(_output, IO.FileMode.CreateNew, IO.FileAccess.Write, IO.FileShare.Read);
            using var w = new IO.StreamWriter(fs);
            w.WriteLine(FormattableString.Invariant($"NKTRACE\t1\t{Stopwatch.Frequency}\t{System.Environment.ProcessId}\t{clock}\t{match}\t{cpu}\t{_mainTid}\t{_initial.Before}\t{_initial.Direct}\t{_initial.After}\t{(_drawCallbacks ? 1 : 0)}\t{_calN}\t{_cal50}\t{_cal95}\t{_level}"));
            for (int i = 0; i < _count; i++)
            {
                ref readonly var r = ref _buffer[i];
                var c = r.Counters;
                w.WriteLine(FormattableString.Invariant($"R\t{r.Name}\t{r.Entry}\t{r.Frame}\t{r.Phase}\t{r.Logic}\t{r.Tid}\t{r.Start}\t{r.End}\t{c.Cpu}\t{c.JitMethods}\t{c.JitTicks}\t{c.GC0}\t{c.GC1}\t{c.GC2}\t{c.Allocation}"));
            }
            w.WriteLine(FormattableString.Invariant($"END\t{_dropped}\t{stop.After}\t{_count}\t{_renderPre}\t{_renderPost}\t{_calMax}\t{(_visible ? 1 : 0)}\t{stop.Before}\t{stop.Direct}\t{stop.After}"));
        }
        catch (Exception e) when (e is IO.IOException or UnauthorizedAccessException)
        {
            GD.PushError($"NKTRACE not saved: {e.GetType().Name}");
        }
    }

    private static class Native
    {
        [DllImport("kernel32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool QueryPerformanceCounter(out long timestamp);
        [DllImport("kernel32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryThreadCycleTime(nint thread, out ulong cycles);
        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern nint GetCurrentThread();
        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern uint GetCurrentThreadId();
        [StructLayout(LayoutKind.Sequential)]
        private struct Timespec { public long Seconds, Nanoseconds; }
        [DllImport("libc", ExactSpelling = true)]
        private static extern int clock_gettime(int clock, out Timespec time);
        [DllImport("libc", ExactSpelling = true)]
        private static extern int gettid();
        internal static long ThreadId() => OperatingSystem.IsWindows() ? GetCurrentThreadId()
            : OperatingSystem.IsLinux() ? gettid() : System.Environment.CurrentManagedThreadId;
        internal static long ThreadWork()
        {
            if (OperatingSystem.IsWindows())
                return QueryThreadCycleTime(GetCurrentThread(), out ulong cycles) && cycles <= long.MaxValue ? (long)cycles : -1;
            // Linux x64, CLOCK_THREAD_CPUTIME_ID. These are not Windows cycle counts.
            if (OperatingSystem.IsLinux() && clock_gettime(3, out var t) == 0)
                return t.Seconds * 1_000_000_000L + t.Nanoseconds;
            return -1;
        }
    }
}
