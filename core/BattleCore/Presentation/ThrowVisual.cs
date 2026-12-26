using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Presentation;

/// <summary>Shared projection of the authoritative grab for both fighters in one bout.</summary>
public sealed class ThrowVisual
{
    /// <summary>Detach speculative pose clocks. Referenced timeline data is immutable.</summary>
    public ThrowVisual Fork() => (ThrowVisual)MemberwiseClone();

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

    private StrikeCaptureProfile? _strikeVisual;
    private int _strikeSource = -1;
    private int _strikeGroundTarget = -1;
    private string? _strikeGroundClip;

    public void Observe(BattleState state, IReadOnlyList<BattleEvent> events, FightRoster? roster = null)
    {
        _pending = state.PendingThrow;
        _lock = state.ThrowLock;
        _frame = state.Frame;
        if (_strikeSource != -1 && state.Fighter(1-_strikeSource).LogicState == FighterLogicState.Knockdown)
        {
            _strikeGroundTarget = 1-_strikeSource;
            _strikeGroundClip = _strikeVisual?.TargetGroundClip;
        }
        if (_strikeGroundTarget >= 0 && state.Fighter(_strikeGroundTarget).LogicState != FighterLogicState.Knockdown)
            _strikeGroundTarget = -1;
        _strikeSource = -1;
        _strikeVisual = null;
        if (_lock is null && roster is not null)
            for (int i = 0; i < 2; i++)
                if (state.Fighter(1-i).LogicState == FighterLogicState.Thrown &&
                    roster.Fighter(i).FindMoveByIdOrNull(state.Fighter(i).MoveId)?.StrikeCapture is { } profile)
                {
                    _strikeSource = i;
                    _strikeVisual = profile;
                    break;
                }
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
        if (_strikeVisual is { } authored)
        {
            if (fighter.Id == _strikeSource) return authored.AttackerClip;
            if (fighter.Id == 1-_strikeSource) return authored.TargetClip;
        }
        if (fighter.Id == _strikeGroundTarget) return _strikeGroundClip;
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
        _strikeVisual = null;
        _strikeSource = -1;
        _strikeGroundTarget = -1;
        _strikeGroundClip = null;
    }
}
