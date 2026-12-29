using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF;

internal readonly record struct PaletteSample(PaletteRule Rule, int Age);

/// One cursor per body. A collision writes after the current sample. A character
/// controller writes before it. Pausing holds even a just-expired last sample.
internal sealed class PaletteClock
{
    private PaletteRule? _rule;
    private int _nextAge;
    internal PaletteSample? Shown { get; private set; }

    internal void Write(PaletteRule rule)
    {
        _rule = rule.Time == 0 ? null : rule;
        _nextAge = 0;
    }

    internal void Step()
    {
        Shown = _rule is null ? null : new PaletteSample(_rule, _nextAge++);
        if (_rule?.Time == _nextAge) _rule = null;
    }

    internal void Clear()
    {
        _rule = null;
        Shown = null;
        _nextAge = 0;
    }
}

/// Only accepts complete, ordered, confirmed presentation frames. Frame admission
/// also deduplicates empty ticks. A seek/preview never synthesizes a new event.
internal sealed class CombatVisualClock(CombatVisualPlan plan)
{
    private readonly PaletteClock[] _body = [new(), new()];
    private readonly PaletteSample?[] _preview = new PaletteSample?[2];
    private readonly Queue<PresentationFrame> _poses = new();
    private readonly int[] _recovery = new int[2];
    internal int RecoveryController(int seat) => _recovery[seat];
    private int _scope, _last = -1;
    internal BattleState? Pose { get; private set; }
    internal PaletteSample? Sample(int seat) => _preview[seat] ?? _body[seat].Shown;
    internal int FocusSeat { get; private set; }
    internal int FocusTicks { get; private set; }
    internal int Pending => _poses.Count;

    internal void Preview(int seat, PaletteSample? sample)
    {
        if (sample is { } s && (s.Age < 0 || s.Rule.Time >= 0 && s.Age >= s.Rule.Time))
            throw new ArgumentOutOfRangeException(nameof(sample));
        _preview[seat] = sample;
    }

    internal void Reset()
    {
        Clear();
        _scope = 0;
        _last = -1;
    }

    internal void Clear()
    {
        foreach (var body in _body) body.Clear();
        Array.Clear(_preview);
        Array.Clear(_recovery);
        _poses.Clear();
        Pose = null;
        FocusTicks = 0;
    }

    internal bool Confirm(in PresentationFrame frame)
    {
        if (frame.Scope < _scope || frame.Scope == _scope && frame.LogicFrame <= _last) return false;
        if (frame.Scope != _scope) Clear();
        _scope = frame.Scope;
        _last = frame.LogicFrame;
        _poses.Enqueue(frame);
        return true;
    }

    internal bool Next(out PresentationFrame frame)
    {
        frame = default;
        if (!_poses.TryPeek(out var first)) return false;
        // Only the immutable, already decided KO outro permits a delayed pose.
        // Twelve half-speed ticks, then twelve at 1.5x. A short outro flushes
        // immediately. Never feed this delayed cursor back to simulation or HUD.
        if (plan.Direction.KoSlow && first.StateAfter.RoundOutro.IsActive &&
            !_poses.Last().StateAfter.Round.IsFinished)
        {
            int age = _last - first.StateAfter.RoundOutro.StartFrame;
            int lag = Math.Max(0, Math.Min(age + 1, 24 - age) / 2);
            if (_poses.Count <= lag) return false;
        }
        frame = _poses.Dequeue();
        Pose = frame.StateAfter;
        return true;
    }

    // Terry common_kof.cns: both Time=0 controllers write time=1 with identity
    // parameters. Discard the old cursor and render I2 directly for that tick.
    // AirTech uses a different action here and never implies source state 5210.
    private static int RecoveryEdge(string fighter, FighterState old, FighterState current)
    {
        if (fighter is not ("TerryStrongRisingTackle" or "TerryStrongRisingTackleMode1" or "TerryStrongRisingTackleMode2") ||
            current.Health <= 0 || current.LaunchReaction is not { Ticks: 1 } next ||
            old.LaunchReaction is not { } prior) return 0;
        return (prior.Phase, next.Phase) switch
        {
            (LaunchReactionPhase.Lying, LaunchReactionPhase.Wakeup) => 5120,
            (LaunchReactionPhase.Rise or LaunchReactionPhase.Fall, LaunchReactionPhase.Tech)
                when prior.GroundCrossed && next.Profile.GroundTech != null => 5201,
            _ => 0
        };
    }

    internal void Project(in PresentationFrame frame, string p1, string p2, bool maxPaused)
    {
        if (frame.StateAfter.Round.IsFinished)
        {
            Clear();
            return;
        }
        var before = frame.StateBefore;
        bool worldPaused = maxPaused || before.ScriptedPause.IsActive;
        bool Frozen(int seat) => worldPaused || before.SuperPause.Frozen(seat);
        if (FocusTicks > 0 && !Frozen(FocusSeat)) FocusTicks--;
        for (int seat = 0; seat < 2; seat++)
        {
            foreach (var e in frame.Events)
                if (e.Type == BattleEventType.MoveStarted && e.SourceFighterId == seat &&
                    plan.Find(seat == 0 ? p1 : p2, e) is { } self)
                    _body[seat].Write(self);
            _recovery[seat] = Frozen(seat) ? 0 : RecoveryEdge(seat == 0 ? p1 : p2,
                before.Fighter(seat), frame.StateAfter.Fighter(seat));
            if (_recovery[seat] != 0) _body[seat].Clear();
            if (!Frozen(seat)) _body[seat].Step(); // ordinary HitPause deliberately still steps
        }
        int previous = -1;
        foreach (var e in frame.Events)
        {
            if (e.Type is not (BattleEventType.Hit or BattleEventType.ProjectileHit) ||
                e.SourceFighterId is not (0 or 1) || e.TargetFighterId is not (0 or 1) ||
                e.EventId <= previous) continue;
            previous = e.EventId;
            FocusSeat = e.TargetFighterId;
            FocusTicks = 15;
            if (plan.Find(e.SourceFighterId == 0 ? p1 : p2, e) is { Time: > 0 } hit)
                _body[FocusSeat].Write(hit);
        }
    }
}
