using System.Diagnostics;
using Godot;

namespace NewKOF;

/// <summary>
/// Development-only timing probe enabled by <c>--perf-probe</c>.
/// It only reads wall-clock timestamps and GC counters; it never changes gameplay,
/// resource order, or deterministic logic frames.
/// </summary>
internal static class PerfProbe
{
    public static readonly bool Enabled = OS.GetCmdlineUserArgs().Contains("--perf-probe");
    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    public static long Begin() => Enabled ? Stopwatch.GetTimestamp() : 0;

    public static double End(string phase, long start, string detail = "")
    {
        if (!Enabled || start == 0)
            return 0;
        double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
        string suffix = detail.Length > 0 ? " " + detail : string.Empty;
        GD.Print($"[PerfProbe] t={Clock.Elapsed.TotalMilliseconds:0.0} phase={phase} ms={ms:0.000} " +
            $"gc=({GC.CollectionCount(0)},{GC.CollectionCount(1)},{GC.CollectionCount(2)}) " +
            $"heap={GC.GetTotalMemory(false)}{suffix}");
        return ms;
    }

    public static void EndIfSlow(string phase, long start, double thresholdMs, string detail = "")
    {
        if (!Enabled || start == 0)
            return;
        double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
        if (ms < thresholdMs)
            return;
        string suffix = detail.Length > 0 ? " " + detail : string.Empty;
        GD.Print($"[PerfProbe] slow phase={phase} ms={ms:0.000} " +
            $"gc=({GC.CollectionCount(0)},{GC.CollectionCount(1)},{GC.CollectionCount(2)}) " +
            $"heap={GC.GetTotalMemory(false)}{suffix}");
    }

    public static void Mark(string phase, string detail = "")
    {
        if (!Enabled)
            return;
        string suffix = detail.Length > 0 ? " " + detail : string.Empty;
        GD.Print($"[PerfProbe] t={Clock.Elapsed.TotalMilliseconds:0.0} phase={phase} " +
            $"gc=({GC.CollectionCount(0)},{GC.CollectionCount(1)},{GC.CollectionCount(2)}) " +
            $"heap={GC.GetTotalMemory(false)}{suffix}");
    }
}
