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

/// <summary>
/// Extra detail for --perf-probe. Process-to-process wall intervals include
/// frame limiting, GC and scheduler stalls; they are not GPU execution times.
/// Preserve the original first-90 and one-second probes for historical comparisons.
/// </summary>
internal sealed class BattleFrameProbe
{
    private readonly long[] _ticks = new long[120];
    private readonly Rid _viewport;
    private readonly bool _render;
    private long _last;
    private int _entry, _size, _count;
    private string _stage = "";

    public BattleFrameProbe(Rid viewport)
    {
        _viewport = viewport;
        // RenderingServer queries can synchronize the render thread. Use a separate
        // diagnostic run; do not contaminate the R17 FPS/latency acceptance run.
        _render = DisplayServer.GetName() != "headless" && OS.GetCmdlineUserArgs().Contains("--perf-render");
        if (_render)
            RenderingServer.ViewportSetMeasureRenderTime(_viewport, true);
    }

    public void Start(long timestamp)
    {
        _entry++;
        _count = 0;
        _last = timestamp;
        if (_render) RenderSnapshot();
    }

    public void Frame(long now, bool paused, int logic)
    {
        if (_last == 0) return;
        string stage = _count == 0 ? "transition" :
            paused && logic == 0 ? "opening" :
            !paused && logic > 0 ? "active" : "other";
        if (_size == _ticks.Length || stage != _stage)
            Flush();
        _stage = stage;
        _ticks[_size++] = now - _last;
        _last = now;
        _count++;
        if (_render && (_count <= 3 || _count % 30 == 0))
            RenderSnapshot();
    }

    public void Finish()
    {
        if (_last == 0) return;
        Flush();
        GD.Print($"[R17Frames] entry={_entry} count={_count}");
        _last = 0;
    }

    private void Flush()
    {
        if (_size == 0) return;
        GD.Print($"[R17Frames] entry={_entry} stage={_stage} hz={Stopwatch.Frequency} " +
            $"ticks={string.Join(",", _ticks.Take(_size))}");
        _size = 0;
    }

    private void RenderSnapshot()
    {
        // GPU results may lag the viewport. Pipeline counters are cumulative;
        // compare to sample 0 (before entering), never add them as durations.
        GD.Print($"[R17Render] entry={_entry} sample={_count} " +
            $"processMs={Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.000} " +
            $"setupMs={RenderingServer.GetFrameSetupTimeCpu():0.000} " +
            $"viewportCpuMs={RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewport):0.000} " +
            $"viewportGpuMs={RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport):0.000} " +
            $"canvas={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsCanvas)} " +
            $"draw={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsDraw)} " +
            $"textureBytes={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed)}");
    }
}
