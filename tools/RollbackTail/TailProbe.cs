// Temporary instrumented copy only. Single FriendRoom, Linux x64, headless --net-auto.
// Stack transitions charge one category at a time. Never write inside a measured callback.
using System.Buffers.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace NewKOF.BattleCore.Netplay;

public static class TailProbe
{
    public enum Bucket { Other, Simulate, Replay, Hash, Verify, Receive, Send, Flush, Apply, Publish, Witness, Scene, Trace, Transition }

    private struct Slot
    {
        public long Wall, Cpu, Calls;
    }

    private const int Capacity = 10000;
    private static readonly int Width = Enum.GetValues<Bucket>().Length;
    private static readonly Slot[] Values = new Slot[Width * Capacity];
    private static readonly (long Start, long End, long Wait, long Slices, long Skew)[] Ticks =
        new (long, long, long, long, long)[Capacity];
    private static readonly SafeFileHandle Scheduler = File.OpenHandle("/proc/thread-self/schedstat");
    private static int _used, _thread;
    private static long _start, _last, _cpu, _wait, _slices, _skew;
    private static Bucket _bucket;
    private static bool _active;

    [StructLayout(LayoutKind.Sequential)]
    private struct Timespec { public long Seconds, Nanoseconds; }

    [DllImport("libc", EntryPoint = "clock_gettime")]
    private static extern int Clock(int id, out Timespec result);

    private static long Cpu()
    {
        if (Clock(3, out var ts) != 0) throw new IOException("CLOCK_THREAD_CPUTIME_ID");
        return ts.Seconds * 1_000_000_000 + ts.Nanoseconds;
    }

    // Second field is cumulative runnable wait. This is not all off-CPU time.
    private static (long Wait, long Slices) ReadScheduler()
    {
        Span<byte> bytes = stackalloc byte[128];
        var row = bytes[..RandomAccess.Read(Scheduler, bytes, 0)];
        row = row[(row.IndexOf((byte)' ') + 1)..];
        if (!Utf8Parser.TryParse(row, out long wait, out int n) ||
            !Utf8Parser.TryParse(row[(n + 1)..], out long slices, out _))
            throw new IOException("Unexpected Linux schedstat format");
        return (wait, slices);
    }

    public static void Prime()
    {
        if (Stopwatch.Frequency != 1_000_000_000 || !OperatingSystem.IsLinux() || !Environment.Is64BitProcess)
            throw new PlatformNotSupportedException();
        _thread = Environment.CurrentManagedThreadId;
        Begin(Stopwatch.GetTimestamp());
        using (Enter(Bucket.Other)) { }
        End(_start);
        _used = 0;
    }

    public static void Begin(long qpc)
    {
        if (_thread != Environment.CurrentManagedThreadId || _used == Capacity)
            throw new InvalidOperationException("Probe thread or capacity mismatch");
        // Unmeasured polls before the scheduled start have no End. Reuse the same slot.
        Array.Clear(Values, _used * Width, Width);
        (_wait, _slices) = ReadScheduler();
        _cpu = Cpu();
        _last = _start = qpc;
        _skew = Stopwatch.GetTimestamp() - qpc;
        _bucket = Bucket.Other;
        _active = true;
    }

    private static void Switch(Bucket next)
    {
        long cpu = Cpu(), now = Stopwatch.GetTimestamp();
        ref var value = ref Values[_used * Width + (int)_bucket];
        value.Wall += now - _last;
        value.Cpu += cpu - _cpu;
        _last = now;
        _cpu = cpu;
        _bucket = next;
    }

    public readonly struct SpanTimer(Bucket previous, bool enabled) : IDisposable
    {
        public void Dispose()
        {
            if (enabled) Switch(previous);
        }
    }

    public static SpanTimer Enter(Bucket next)
    {
        var previous = _bucket;
        if (_active)
        {
            Switch(next);
            Values[_used * Width + (int)next].Calls++;
        }
        return new SpanTimer(previous, _active);
    }

    public static void End(long qpc)
    {
        if (!_active || qpc != _start || _bucket != Bucket.Other) throw new InvalidOperationException("Trace mismatch");
        Switch(Bucket.Other);
        var (wait, slices) = ReadScheduler();
        Ticks[_used++] = (_start, _last, wait - _wait, slices - _slices, _skew + Stopwatch.GetTimestamp() - _last);
        _active = false;
    }

    public static void Save(string folder)
    {
        using var writer = new StreamWriter(File.Open(Path.Combine(folder, "tail.csv"), FileMode.CreateNew));
        writer.Write("qpc,endNs,waitNs,slices,edgeNs");
        foreach (var key in Enum.GetNames<Bucket>()) writer.Write($",{key}Ns,{key}CpuNs,{key}Calls");
        writer.WriteLine();
        for (int i = 0; i < _used; i++)
        {
            var t = Ticks[i];
            writer.Write($"{t.Start},{t.End},{t.Wait},{t.Slices},{t.Skew}");
            for (int j = 0; j < Width; j++)
            {
                var v = Values[i * Width + j];
                writer.Write($",{v.Wall},{v.Cpu},{v.Calls}");
            }
            writer.WriteLine();
        }
    }
}
