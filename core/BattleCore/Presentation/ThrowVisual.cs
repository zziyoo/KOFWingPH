using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Presentation;

/// <summary>Shared projection of the authoritative grab for both fighters in one bout.</summary>
public sealed class ThrowVisual
{
    private PendingThrow? _pending;
    private ThrowLock? _lock;
    private ThrowTimeline? _lastTimeline;
    private int _releasedBy = -1;
    private int _instance = -1;
    private string? _move;
    private string? _throwerClip;
    private int _frame = -1;
    private int _throwReleaseTarget = -1;
    private int _throwReleaseFrame = -1;
    private string? _throwReleaseClip;

    public void Observe(BattleState state, IReadOnlyList<BattleEvent> events)
    {
        _pending = state.PendingThrow;
        _lock = state.ThrowLock;
        _frame = state.Frame;
        if (_lock is not null)
            _lastTimeline = _lock.Timeline;
        if (_releasedBy >= 0 && !IsReleasedMove(state.Fighter(_releasedBy)))
        {
            _releasedBy = -1;
            _throwerClip = null;
        }
        if (_throwReleaseTarget >= 0 &&
            (state.Fighter(_throwReleaseTarget).LogicState != FighterLogicState.AirHitstun ||
             state.Frame - _throwReleaseFrame > 120))
            _throwReleaseTarget = -1;
        foreach (var e in events)
        {
            if (e.Type == BattleEventType.ThrowRelease && _lastTimeline is not null)
            {
                _throwReleaseTarget = e.TargetFighterId;
                _throwReleaseFrame = e.Frame;
                _throwReleaseClip = _lastTimeline.TargetReleaseClip;
                continue;
            }
            if (e.Type == BattleEventType.ThrowTech)
            {
                _throwReleaseTarget = -1;
                continue;
            }
            if (e.Type != BattleEventType.ThrowHit)
                continue;
            FighterState source = state.Fighter(e.SourceFighterId);
            if (source.IsInMove && source.MoveId == e.MoveId)
            {
                _releasedBy = source.Id;
                _instance = source.MoveStartedFrame;
                _move = source.MoveId;
                _throwerClip = _lock?.Timeline.AttackerHoldClip ?? _lastTimeline?.AttackerHoldClip;
            }
        }
    }

    public string? Clip(FighterState fighter)
    {
        if (_pending?.Thrower == fighter.Id)
            return "throw_hold";
        if (_pending?.Target == fighter.Id)
            return "throw_caught";
        if (_lock?.Thrower == fighter.Id)
            return _lock.Timeline.AttackerHoldClip;
        if (_lock?.Target == fighter.Id)
            return _lock.Timeline.TargetCaptureClip;
        if (_throwReleaseTarget == fighter.Id && _throwReleaseClip is not null &&
            fighter.LogicState == FighterLogicState.AirHitstun && _frame >= _throwReleaseFrame)
            return _throwReleaseClip;
        return IsReleasedMove(fighter) ? _throwerClip ?? "throw_release" : null;
    }

    private bool IsReleasedMove(FighterState fighter) => fighter.Id == _releasedBy &&
        fighter.IsInMove && fighter.MoveStartedFrame == _instance && fighter.MoveId == _move;

    public void Reset()
    {
        _pending = null;
        _lock = null;
        _lastTimeline = null;
        _releasedBy = -1;
        _instance = -1;
        _move = null;
        _throwerClip = null;
        _frame = -1;
        _throwReleaseTarget = -1;
        _throwReleaseFrame = -1;
        _throwReleaseClip = null;
    }
}
