using System.Diagnostics;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Netplay;

/// <summary>Frame is the zero-based input index. Hash covers the state AFTER that input.
/// Input preserves the actual pair even when the simulation masks inputs during a KO outro.</summary>
public readonly record struct RollbackConfirmation(
    int Frame, ulong Hash, FrameInput Input, BattleState Before, BattleStepResult Step);

public readonly record struct RollbackTiming(int Frame, double Milliseconds);
public readonly record struct RemoteSample(int Frame, InputBits Bits);
public readonly record struct RollbackBatch(int StartFrame, int Length, double Milliseconds,
    long AllocatedBytes, int Gen0, int Gen1, int Gen2, double PauseMilliseconds, double JitMilliseconds);

/// <summary>
/// Single-threaded, one round per instance. The caller owns the fixed 60 Hz clock and transport.
/// Only Confirmed may drive one-shot effects or scoring. CurrentState is speculative and may rewind.
/// </summary>
public sealed class RollbackSession
{
    public const int MaxInputDelay = 8;
    public const int MaxWindow = 24;
    public const int History = 128;
    public const int MaxLead = 64;
    public const int MaxFrame = 1_000_000;
    public const InputBits AllowedInputs = InputBits.Up | InputBits.Down | InputBits.Left |
        InputBits.Right | DirectionResolver.AttackButtons | InputBits.Taunt;

    // A larger, cheap ring retains delayed local inputs, future packets and hash receipts.
    // Its inclusive live interval [sampleCount - History, sampleCount + MaxLead] never aliases.
    private struct Receipt
    {
        public int Frame;
        public InputBits Local;
        public InputBits? Remote;
        public InputBits UsedRemote;
        public ulong? LocalHash;
        public ulong? PeerHash;
    }

    private readonly record struct Snapshot(RollbackCheckpoint Before, FrameInput Input, BattleStepResult Step);

    private readonly BattleSimulation _simulation;
    private readonly bool _requirePeerHashes;
    private readonly Receipt[] _receipts = new Receipt[History + MaxLead + 1];
    private readonly Snapshot[] _snapshots;
    private readonly RollbackTiming[] _timings;

    // A replay may encounter an earlier speculative KO. Keep the already transmitted samples
    // until the KO is confirmed or corrected, so the same frame never gets sampled twice.
    private int _sampleCount;
    private bool _publishing;

    public RollbackSession(BattleSimulation simulation, BattleState initialState, int localSeat,
        int inputDelay = 2, int maxRollback = 8, bool requirePeerHashes = false)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(initialState);
        if (simulation.Roster.FrozenReplayInputs)
            throw new ArgumentException("Historical replay rules are offline only.", nameof(simulation));
        if (initialState.RootThrow != null || initialState.ImportedThrow != null || initialState.NormalThrow != null
            || initialState.SourceAdmittedRoute != null || initialState.Fighters.Any(f =>
                f.SourceActualNeutralHost != null || f.SourceRugalOwnedHost != null))
            throw new ArgumentException("Linked source programs are offline only.", nameof(initialState));
        if (initialState.Frame != 0 || initialState.Round.IsFinished)
            throw new ArgumentException("Start rollback at frame zero of a live round.", nameof(initialState));
        if (localSeat is not (0 or 1))
            throw new ArgumentOutOfRangeException(nameof(localSeat));
        if (inputDelay is < 0 or > MaxInputDelay)
            throw new ArgumentOutOfRangeException(nameof(inputDelay));
        if (maxRollback is < 1 or > MaxWindow)
            throw new ArgumentOutOfRangeException(nameof(maxRollback));

        _simulation = simulation;
        _requirePeerHashes = requirePeerHashes;
        _snapshots = new Snapshot[maxRollback];
        _timings = new RollbackTiming[maxRollback];
        CurrentState = ConfirmedState = initialState;
        LocalSeat = localSeat;
        InputDelay = inputDelay;
        MaxRollback = maxRollback;
        for (int frame = 0; frame < inputDelay; frame++)
            At(frame).Remote = InputBits.None; // both peers agree on the neutral prefix
    }

    /// <summary>Read the corrected speculative suffix for reversible graphics only.</summary>
    public BattleStepResult SpeculativeStep(int frame)
    {
        if (frame <= ConfirmedFrame || frame >= NextFrame)
            throw new ArgumentOutOfRangeException(nameof(frame));
        return _snapshots[frame % MaxRollback].Step;
    }

    public int LocalSeat { get; }
    public int InputDelay { get; }
    public int MaxRollback { get; }
    public int NextFrame => CurrentState.Frame;
    public BattleState CurrentState { get; private set; }
    public BattleState ConfirmedState { get; private set; }
    public int ConfirmedFrame => ConfirmedState.Frame - 1;
    public int VerifiedFrame { get; private set; } = -1;
    public string? Error { get; private set; }
    public int RollbackCount { get; private set; }
    public int ReplayedFrames { get; private set; }
    public int LastRollbackLength { get; private set; }
    public int MaxRollbackLength { get; private set; }
    public double ReplayMilliseconds { get; private set; }
    public double MaxReplayFrameMilliseconds { get; private set; }

    public bool CanAdvance => Error is null && !CurrentState.Round.IsFinished
        && NextFrame - ConfirmedState.Frame < MaxRollback
        && (!_requirePeerHashes || NextFrame - (VerifiedFrame + 1) < History);
    public bool IsWaiting => Error is null && !CanAdvance && !ConfirmedState.Round.IsFinished;

    /// <summary>Published in order exactly once per confirmed input pair, never while resimulating.</summary>
    public event Action<RollbackConfirmation>? Confirmed;

    /// <summary>Optional diagnostics only. Timings are delivered after the entire replay.</summary>
    public event Action<RollbackTiming>? Replayed;
    public event Action<RollbackBatch>? ReplayedBatch;
    public event Action<double>? HashMeasured;
    /// <summary>Wall time per committed step, including hashing, verification and observers.</summary>
    public event Action<double>? ConfirmationMeasured;

    /// <summary>
    /// Call once per budgeted tick. On success send the sample with the PRE-call NextFrame + InputDelay.
    /// A stalled call consumes neither a local input nor a simulation tick. Poll transport while stalled.
    /// </summary>
    public bool TryAdvance(InputBits sample)
    {
        EnsureNotPublishing();
        if (!CanAdvance) return false;
        int target = NextFrame + InputDelay;
        if (target > MaxFrame) return Fail("Round frame limit reached.");
        if ((sample & ~AllowedInputs) != 0) return Fail($"Invalid local input at frame {target}.");
        At(target).Local = sample;
        Simulate();
        _sampleCount = NextFrame;
        return ConfirmReady();
    }

    /// <summary>Accept immutable remote input, including reordered and repeated packets.
    /// Only the missing prefix prevents confirmation. A changed prediction repairs the whole suffix.</summary>
    public bool ReceiveInput(int frame, InputBits bits) => ReceiveInputs([new RemoteSample(frame, bits)]);

    /// <summary>Install a whole poll's receipts before replaying. A burst spanning the window
    /// must only pay for the suffix once, even for overlapping, out-of-order bundles.</summary>
    public bool ReceiveInputs(ReadOnlySpan<RemoteSample> samples)
    {
        EnsureNotPublishing();
        if (Error != null) return false;
        int earliest = NextFrame;
        foreach (var (frame, bits) in samples)
        {
            if (!ValidFrame(frame)) return false;
            if ((bits & ~AllowedInputs) != 0) return Fail($"Invalid remote input at frame {frame}.");
            if (frame < _sampleCount - History) continue;
            ref Receipt receipt = ref At(frame);
            if (receipt.Remote is { } known)
            {
                if (known != bits) return Fail($"Conflicting input at frame {frame}.");
                continue;
            }
            receipt.Remote = bits;
            if (frame < earliest && receipt.UsedRemote != bits) earliest = frame;
        }
        if (earliest < NextFrame) ReplayFrom(earliest);
        return ConfirmReady();
    }

    /// <summary>Hash packets may race input packets. Compare as soon as both hashes exist,
    /// even if an earlier verification is still outstanding.</summary>
    public bool ReceiveHash(int frame, ulong hash)
    {
        EnsureNotPublishing();
        if (!ValidFrame(frame)) return false;
        if (frame < _sampleCount - History) return true;
        ref Receipt receipt = ref At(frame);
        if (receipt.PeerHash is { } known)
            return known == hash || Fail($"Conflicting hash at frame {frame}.");
        receipt.PeerHash = hash;
        return Verify(frame);
    }

    private ref Receipt At(int frame)
    {
        ref Receipt slot = ref _receipts[frame % _receipts.Length];
        if (slot.Frame != frame) slot = new Receipt { Frame = frame };
        return ref slot;
    }

    private void Simulate()
    {
        int frame = NextFrame;
        ref Receipt receipt = ref At(frame);
        // Hold the last value in *frame order*. A future packet must never leak backwards.
        InputBits remote = receipt.Remote ?? (frame == 0 ? InputBits.None : At(frame - 1).UsedRemote);
        FrameInput input = LocalSeat == 0
            ? new FrameInput(frame, receipt.Local, remote)
            : new FrameInput(frame, remote, receipt.Local);
        BattleStepResult step = _simulation.Step(CurrentState, input);
        receipt.UsedRemote = remote;
        _snapshots[frame % MaxRollback] = new Snapshot(new RollbackCheckpoint(CurrentState), input, step);
        CurrentState = step.State;
    }

    private void ReplayFrom(int frame)
    {
        var batch = ReplayedBatch;
        long allocated = 0;
        int gen0 = 0, gen1 = 0, gen2 = 0;
        TimeSpan paused = default, compiled = default;
        if (batch != null)
        {
            allocated = GC.GetAllocatedBytesForCurrentThread();
            gen0 = GC.CollectionCount(0);
            gen1 = GC.CollectionCount(1);
            gen2 = GC.CollectionCount(2);
            paused = GC.GetTotalPauseDuration();
            compiled = System.Runtime.JitInfo.GetCompilationTime(true);
        }
        long batchStart = Stopwatch.GetTimestamp();
        CurrentState = _snapshots[frame % MaxRollback].Before.State;
        int count = 0;
        while (NextFrame < _sampleCount && !CurrentState.Round.IsFinished)
        {
            long start = Stopwatch.GetTimestamp();
            Simulate();
            double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            ReplayMilliseconds += elapsed;
            MaxReplayFrameMilliseconds = Math.Max(MaxReplayFrameMilliseconds, elapsed);
            _timings[count++] = new RollbackTiming(NextFrame - 1, elapsed);
        }

        RollbackCount++;
        ReplayedFrames += count;
        LastRollbackLength = count;
        MaxRollbackLength = Math.Max(MaxRollbackLength, count);
        if (batch != null)
            Publish(batch, new RollbackBatch(frame, count, Stopwatch.GetElapsedTime(batchStart).TotalMilliseconds,
                GC.GetAllocatedBytesForCurrentThread() - allocated, GC.CollectionCount(0) - gen0,
                GC.CollectionCount(1) - gen1, GC.CollectionCount(2) - gen2,
                (GC.GetTotalPauseDuration() - paused).TotalMilliseconds,
                (System.Runtime.JitInfo.GetCompilationTime(true) - compiled).TotalMilliseconds));
        if (Replayed is { } observer)
            for (int i = 0; i < count; i++) Publish(observer, _timings[i]);
    }

    private bool ConfirmReady()
    {
        while (ConfirmedState.Frame < NextFrame)
        {
            int frame = ConfirmedState.Frame;
            ref Receipt receipt = ref At(frame);
            if (receipt.Remote is null) break;
            var measureCommit = ConfirmationMeasured;
            long begin = measureCommit != null ? Stopwatch.GetTimestamp() : 0;
            Snapshot snapshot = _snapshots[frame % MaxRollback];
            ConfirmedState = snapshot.Step.State;
            var measure = HashMeasured;
            long start = measure != null ? Stopwatch.GetTimestamp() : 0;
            ulong hash = RollbackCheckpoint.ComputeHash(ConfirmedState);
            if (measure != null) Publish(measure, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            receipt.LocalHash = hash;
            if (!Verify(frame)) return false;
            if (Confirmed is { } observer)
                Publish(observer, new RollbackConfirmation(frame, hash, snapshot.Input, snapshot.Before.State, snapshot.Step));
            if (measureCommit != null)
                Publish(measureCommit, Stopwatch.GetElapsedTime(begin).TotalMilliseconds);
        }
        return true;
    }

    private bool Verify(int frame)
    {
        ref Receipt receipt = ref At(frame);
        if (receipt.LocalHash is { } local && receipt.PeerHash is { } remote && local != remote)
            return Fail($"Desync at frame {frame}: local {local:X16}, peer {remote:X16}.");
        // Without required peer hashes (offline harness), an old missing hash can expire.
        // Never mark it verified or let an expired lookup overwrite a newer receipt.
        if (VerifiedFrame + 1 < _sampleCount - History) return true;
        while (VerifiedFrame < ConfirmedFrame && At(VerifiedFrame + 1).PeerHash.HasValue)
            VerifiedFrame++;
        return true;
    }

    private bool ValidFrame(int frame) => Error is null &&
        (frame >= 0 && frame <= MaxFrame && frame <= _sampleCount + MaxLead
            || Fail($"Out-of-range frame {frame} (sample count {_sampleCount})."));

    private bool Fail(string message)
    {
        Error ??= message;
        return false;
    }

    private void EnsureNotPublishing()
    {
        if (_publishing) throw new InvalidOperationException("Cannot re-enter rollback from an observer.");
    }

    private void Publish<T>(Action<T> observer, T data)
    {
        _publishing = true;
        try { observer(data); }
        catch
        {
            Fail("Rollback observer failed.");
            throw;
        }
        finally { _publishing = false; }
    }
}
