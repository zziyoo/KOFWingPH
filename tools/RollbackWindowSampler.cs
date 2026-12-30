// Optional external sampler for our own two Windows game windows.
// No global hooks, input capture, changes to timer resolution, or elevation.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

public sealed class RollbackWindowSampler : IDisposable
{
    // Packed DWM_TIMING_INFO in dwmapi.h. Only fields before cRefreshFrame are read.
    // Windows 8.1+ requires HWND=NULL. These are desktop-wide, never per-game Presents.
    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 292)]
    private struct Timing
    {
        public uint Size, RateN, RateD;
        public long RefreshPeriod;
        public uint ComposeN, ComposeD;
        public long VBlank, Refresh;
        public uint DXRefresh;
        public long Compose, Frame;
        public uint DXPresent;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetCompositionTimingInfo(IntPtr hwnd, ref Timing info);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    private readonly ManualResetEvent _stop = new ManualResetEvent(false);
    private readonly Thread _worker;
    private readonly string _folder;
    private readonly int[] _pids;

    public RollbackWindowSampler(string folder, int first, int second)
    {
        _folder = folder;
        _pids = new[] { first, second };
        _worker = new Thread(Sample) { IsBackground = true, Name = "Rollback window telemetry" };
        _worker.Start();
    }

    private delegate bool Visit(IntPtr hwnd, IntPtr context);
    [DllImport("user32.dll")]
    private static extern bool EnumWindows(Visit callback, IntPtr context);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int size);

    // Process.MainWindowHandle skips hidden windows. The original launcher uses
    // WindowStyle.Hidden. Match our own Godot window, never the driver's dummy HWND.
    private static IntPtr FindWindow(int id)
    {
        IntPtr result = IntPtr.Zero;
        EnumWindows((hwnd, _) => {
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid != id) return true;
            var name = new System.Text.StringBuilder(128);
            if (GetClassName(hwnd, name, name.Capacity) == 0 || name.ToString() != "Engine") return true;
            result = hwnd;
            return false;
        }, IntPtr.Zero);
        return result;
    }

    private static string Snapshot(Process process, ref IntPtr hwnd)
    {
        long begin = Stopwatch.GetTimestamp();
        process.Refresh();
        if (hwnd == IntPtr.Zero) hwnd = FindWindow(process.Id);
        if (hwnd == IntPtr.Zero) return begin + ",,,,,";
        uint id = GetWindowThreadProcessId(hwnd, out var pid);
        if (id == 0 || pid != process.Id) return begin + ",,,,,";
        // A sampled state cannot distinguish every deschedule or identify the caller.
        var t = process.Threads.Cast<ProcessThread>().FirstOrDefault(t => t.Id == id);
        if (t == null) return begin + ",,,,,";
        var state = t.ThreadState;
        string reason = state == System.Diagnostics.ThreadState.Wait ? t.WaitReason.ToString() : "";
        long ticks = t.TotalProcessorTime.Ticks;
        return $"{begin},{Stopwatch.GetTimestamp()},{id},{state},{reason},{ticks}";
    }

    private void Sample()
    {
        try
        {
            using var a = Process.GetProcessById(_pids[0]);
            using var b = Process.GetProcessById(_pids[1]);
            using var log = new StreamWriter(Path.Combine(_folder, "windows.csv"), false,
                new System.Text.UTF8Encoding(false), 32768);
            log.WriteLine("hz,p1Begin,p1End,p1Tid,p1State,p1Reason,p1Cpu100ns,p2Begin,p2End,p2Tid,p2State,p2Reason,p2Cpu100ns,dwmBegin,dwmEnd,hresult,composeQpc,vblankQpc,desktopPresent,desktopFrame");
            IntPtr windowA = IntPtr.Zero, windowB = IntPtr.Zero;
            while (!_stop.WaitOne(10) && !a.HasExited && !b.HasExited)
            {
                var first = Snapshot(a, ref windowA);
                var second = Snapshot(b, ref windowB);
                Timing clock = new Timing { Size = (uint)Marshal.SizeOf<Timing>() };
                long at = Stopwatch.GetTimestamp();
                int hr = DwmGetCompositionTimingInfo(IntPtr.Zero, ref clock);
                long end = Stopwatch.GetTimestamp();
                string counters = hr == 0 ? $"{clock.Compose},{clock.VBlank},{clock.DXPresent},{clock.Frame}" : ",,,";
                log.WriteLine($"{Stopwatch.Frequency},{first},{second},{at},{end},{hr},{counters}");
            }
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(_folder, "windows-error.txt"), ex.ToString());
        }
    }

    public void Dispose()
    {
        _stop.Set();
        _worker.Join();
        _stop.Dispose();
    }
}
