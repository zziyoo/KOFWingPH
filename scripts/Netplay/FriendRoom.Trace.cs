using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using NewKOF.BattleCore.Netplay;

namespace NewKOF.Netplay;

public sealed partial class FriendRoom
{
    private TickTrace? _trace, _tick;
    private bool _noShots;
    private double _warmJitMs;

    private void BeginTick(long start, bool crossingStart = false)
    {
        _tick = null;
        if (_trace == null || _phase is not (Phase.Playing or Phase.Sealing) ||
            (_phase == Phase.Playing && !crossingStart && Now < _startAt)) return;
        _tick = _trace;
        _tick.Begin(start, _round, _session, _link!);
    }

    private void EndTick()
    {
        if (_tick == null) return;
        _tick.End(_link!, _phase);
    }

    // One real main-loop update, including those with zero or several logic steps.
    // Rendering runs later. Write each sample on the next update (or on close).
    // Time categories overlap: don't add confirmation, SHA or replay to update.
    private sealed class TickTrace : IDisposable
    {
        private readonly StreamWriter _file, _wire;
        // Do not introduce an extra synchronous file write inside a measured callback.
        // The traces are emitted after the last PostDraw. Position is the logical
        // FileStream offset after RecordFrame, not a disk flush or a durability claim.
        private readonly record struct AdvanceSpan(int Round, int Sample, long Prepare, long Begin, long End);
        private readonly record struct CommitSpan(int Round, int Frame, long Enter, long Record,
            long Recorded, long Position, long Send, long End);
        private readonly List<AdvanceSpan> _advances = new(2400);
        private readonly List<CommitSpan> _commits = new(2400);
        private readonly string _folder;
        private CommitSpan _commit;
        public void Advanced(int round, int sample, long prepare, long begin) =>
            _advances.Add(new(round, sample, prepare, begin, Stopwatch.GetTimestamp()));
        public void Recorded(int round, int frame, long start, long record, long position) =>
            _commit = new(round, frame, start, record, Stopwatch.GetTimestamp(), position, 0, 0);
        public void BeforeHashSend() => _commit = _commit with { Send = Stopwatch.GetTimestamp() };
        public void AfterHashSend() => _commits.Add(_commit with { End = Stopwatch.GetTimestamp() });
        private long _seq;
        private int _entryNext, _entryConfirmed, _entryVerified, _polledConfirmed;
        private bool _freed;
        private double _check, _summary, _transition;
        public void CheckBarrier(double ms) => _check += ms;
        public void Transition(double ms) => _transition += ms;
        public void Summary(double ms) => _summary += ms;

        // Stopwatch uses a shared QPC epoch for the two Windows loopback processes.
        // Godot time is process-relative, and is also the clock used by Repair.
        public void Wire(bool send, int channel, DuelPacket packet)
        {
            long qpc = Stopwatch.GetTimestamp();
            _wire.WriteLine(FormattableString.Invariant(
                $"{++_seq},{qpc},{Godot.Time.GetTicksUsec()},{(send ? "tx" : "rx")},{channel},{packet.Round},{packet.Op},{packet.Frame},{packet.Value:X16}"));
        }

        private RollbackSession _atEntry = null!;
        private double _published, _witness;
        private long? _cpuStart;
        private double? _cpuMs;

        // Kernel + user scheduled time, in 100 ns units. Windows accounts in coarse
        // increments. Use only for long tails and totals, not sub-millisecond timing.
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentThread();

        [DllImport("kernel32.dll")]
        private static extern bool GetThreadTimes(IntPtr thread, out long created, out long exited,
            out long kernel, out long user);

        private static long? ThreadTicks() => OperatingSystem.IsWindows() &&
            GetThreadTimes(GetCurrentThread(), out _, out _, out long kernel, out long user) ? kernel + user : null;
        private int _round, _frame, _confirmed, _verified, _count, _sent, _received, _first, _copy;
        private double _period, _poll, _flush, _elapsed, _confirm, _hash, _batch, _view, _rtt;
        private double _jit, _gc, _betweenGc, _betweenJit;
        private long _start, _beforeFlush, _allocated, _bytes;
        private TimeSpan _gcStart, _jitStart, _lastGc, _lastJit;
        private double? _render, _post;
        private bool _pending;
        private Phase _exit;
        private string _blocked = "none";

        public TickTrace(string folder)
        {
            _folder = folder;
            _wire = new StreamWriter(Path.Combine(folder, "wire.csv"), false,
                new System.Text.UTF8Encoding(false), 65536);
            _wire.WriteLine("seq,qpc,localUs,dir,channel,round,op,frame,value");
            _file = new StreamWriter(Path.Combine(folder, "ticks.csv"), append: false,
                encoding: new System.Text.UTF8Encoding(false), bufferSize: 65536);
            _file.WriteLine("round,next,confirmed,verified,periodMs,updateMs,pollApplyMs,flushMs,commits,confirmMs,hashMs,batchMs,sceneMs,renderMs,postMs,jitMs,gcMs,betweenJitMs,betweenGcMs,mainBytes,rttMs,blocked,repairsSent,repairsReceived,repairFirst,copyFirst,threadCpuMs,confirmedViewMs,witnessMs,qpc,qpcHz,entryNext,entryConfirmed,entryVerified,pollConfirmed,unblocked,barrierMs,summaryMs,transitionMs,exitPhase");
        }

        public void Begin(long start, int round, RollbackSession session, FriendLink link)
        {
            _cpuStart = ThreadTicks();
            _atEntry = session;
            var gc = GC.GetTotalPauseDuration();
            var jit = JitInfo.GetCompilationTime(true);
            _allocated = GC.GetAllocatedBytesForCurrentThread();
            Write();
            _entryNext = session.NextFrame;
            _entryConfirmed = session.ConfirmedFrame;
            _entryVerified = session.VerifiedFrame;
            _check = _summary = _transition = 0;
            _published = _witness = 0;
            bool same = _round == round && _start != 0;
            _period = same ? Stopwatch.GetElapsedTime(_start, start).TotalMilliseconds : 0;
            _betweenGc = same ? (gc - _lastGc).TotalMilliseconds : 0;
            _betweenJit = same ? (jit - _lastJit).TotalMilliseconds : 0;
            _gcStart = gc;
            _jitStart = jit;
            _round = round;
            _start = start;
            _confirm = _hash = _batch = _view = 0;
            _render = _post = null;
            _count = 0;
            _sent = link.RepairsSent;
            _received = link.RepairsReceived;
            _first = link.Delivery.RepairFirst;
            _copy = link.Delivery.CopyFirst;
            // Reason sampling could not advance at entry, before this poll resolves any gaps.
            _blocked = session.ConfirmedState.Round.IsFinished ? "terminalHash" :
                session.CanAdvance ? "none" : session.CurrentState.Round.IsFinished ? "predictionEnd" :
                session.NextFrame - session.ConfirmedState.Frame >= session.MaxRollback ? "inputs" : "hashes";
        }

        public void Polled()
        {
            _poll = Elapsed(_start);
            _polledConfirmed = _atEntry.ConfirmedFrame;
            _freed = _blocked != "none" && _atEntry.CanAdvance;
        }
        public void BeforeFlush() => _beforeFlush = Stopwatch.GetTimestamp();
        public void Commit(double ms) { _confirm += ms; _count++; }
        public void Hash(double ms) => _hash += ms;
        public void Replay(double ms) => _batch += ms;
        public void Scene(double ms) => _view += ms;

        public void Published(double ms, double witness)
        {
            _published += ms;
            _witness += witness;
        }

        public void End(FriendLink link, Phase phase)
        {
            _flush = Elapsed(_beforeFlush);
            _elapsed = Elapsed(_start);
            _lastJit = JitInfo.GetCompilationTime(true);
            _lastGc = GC.GetTotalPauseDuration();
            _jit = (_lastJit - _jitStart).TotalMilliseconds;
            _gc = (_lastGc - _gcStart).TotalMilliseconds;
            _bytes = GC.GetAllocatedBytesForCurrentThread() - _allocated;
            _sent = link.RepairsSent - _sent;
            _received = link.RepairsReceived - _received;
            _first = link.Delivery.RepairFirst - _first;
            _copy = link.Delivery.CopyFirst - _copy;
            // A final hash and Seal in a single Poll may already have opened another round.
            _frame = _atEntry.NextFrame;
            _confirmed = _atEntry.ConfirmedFrame;
            _verified = _atEntry.VerifiedFrame;
            _cpuMs = (ThreadTicks() - _cpuStart) / 10000d;
            _rtt = link.Rtt;
            _pending = true;
            _exit = phase;
        }

        public void PostDraw(double renderMs)
        {
            if (!_pending || _post != null) return;
            _render = renderMs;
            _post = Elapsed(_start);
        }

        private void Write()
        {
            if (!_pending) return;
            _file.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"{_round},{_frame},{_confirmed},{_verified},{_period:F4},{_elapsed:F4},{_poll:F4},{_flush:F4},{_count},{_confirm:F4},{_hash:F4},{_batch:F4},{_view:F4},{_render:F4},{_post:F4},{_jit:F4},{_gc:F4},{_betweenJit:F4},{_betweenGc:F4},{_bytes},{_rtt:F2},{_blocked},{_sent},{_received},{_first},{_copy},{_cpuMs:F4},{_published:F4},{_witness:F4},{_start},{Stopwatch.Frequency},{_entryNext},{_entryConfirmed},{_entryVerified},{_polledConfirmed},{(_freed ? 1 : 0)},{_check:F4},{_summary:F4},{_transition:F4},{_exit}"));
            _pending = false;
        }

        public void Dispose()
        {
            Write();
            _file.Dispose();
            _wire.Dispose();
            using var advances = new StreamWriter(Path.Combine(_folder, "advances.csv"));
            advances.WriteLine("round,sample,prepare,begin,end");
            foreach (var x in _advances)
                advances.WriteLine(FormattableString.Invariant($"{x.Round},{x.Sample},{x.Prepare},{x.Begin},{x.End}"));
            using var commits = new StreamWriter(Path.Combine(_folder, "commits.csv"));
            commits.WriteLine("round,frame,enter,record,recorded,position,send,end");
            foreach (var x in _commits)
                commits.WriteLine(FormattableString.Invariant(
                    $"{x.Round},{x.Frame},{x.Enter},{x.Record},{x.Recorded},{x.Position},{x.Send},{x.End}"));
        }
    }
}
