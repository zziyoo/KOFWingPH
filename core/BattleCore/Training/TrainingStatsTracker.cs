using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Training;

public enum TrainingMoveOutcome
{
    None,
    Hit,
    Block,
    Whiff,
    Cancel,
    Interrupted,
}

/// <summary>
/// Pure observer over committed presentation frames for training HUD data: damage totals,
/// meter deltas, hit/block/whiff/cancel outcomes and real frame advantage. Frame advantage is
/// measured from the logic frames at which attacker and defender actually regain actionable
/// control after the last contact, never from static startup/recovery numbers.
/// </summary>
public sealed class TrainingStatsTracker
{
    public const int MaxAdvantageWaitFrames = 240;

    private sealed class PendingContact
    {
        public required int Attacker;
        public required int Defender;
        public required bool Blocked;
        public required int ContactFrame;
        public int? AttackerReadyFrame;
        public int? DefenderReadyFrame;
    }

    private readonly PendingContact?[] _pending = new PendingContact?[2];
    private readonly bool[] _inMove = new bool[2];
    private readonly bool[] _moveContacted = new bool[2];
    private readonly bool[] _blockedThisMove = new bool[2];
    private readonly int[] _lastPower = { -1, -1 };

    public int[] LastHitDamage { get; } = new int[2];
    public int[] ComboDamage { get; } = new int[2];
    public int[] TotalDamage { get; } = new int[2];
    public int[] LastPowerSpend { get; } = new int[2];
    public int[] LastPowerGain { get; } = new int[2];
    public int?[] HitAdvantage { get; } = new int?[2];
    public int?[] BlockAdvantage { get; } = new int?[2];
    public TrainingMoveOutcome[] LastOutcome { get; } = new TrainingMoveOutcome[2];
    public int ProcessedFrame { get; private set; } = -1;

    public void Reset()
    {
        Array.Clear(_pending);
        Array.Clear(_inMove);
        Array.Clear(_moveContacted);
        Array.Clear(_blockedThisMove);
        Array.Clear(_lastPower);
        Array.Clear(LastHitDamage);
        Array.Clear(ComboDamage);
        Array.Clear(TotalDamage);
        Array.Clear(LastPowerSpend);
        Array.Clear(LastPowerGain);
        Array.Clear(HitAdvantage);
        Array.Clear(BlockAdvantage);
        Array.Clear(LastOutcome);
        ProcessedFrame = -1;
    }

    public void Observe(PresentationFrame frame)
    {
        BattleState before = frame.StateBefore;
        BattleState after = frame.StateAfter;
        bool[] hitThisFrame = new bool[2];
        bool[] blockThisFrame = new bool[2];
        bool[] moveStartedThisFrame = new bool[2];

        for (int seat = 0; seat < 2; seat++)
        {
            int power = after.Fighter(seat).Power;
            if (_lastPower[seat] >= 0)
            {
                int delta = power - _lastPower[seat];
                if (delta < 0) LastPowerSpend[seat] = -delta;
                else if (delta > 0) LastPowerGain[seat] = delta;
            }
            _lastPower[seat] = power;
        }

        foreach (BattleEvent evt in frame.Events)
        {
            switch (evt.Type)
            {
                case BattleEventType.MoveStarted:
                    {
                        int seat = evt.SourceFighterId;
                        if (seat is not (0 or 1)) break;
                        FighterState previous = before.Fighter(seat);
                        if (previous.IsInMove && previous.MoveId is not null &&
                            !string.Equals(previous.MoveId, evt.MoveId, StringComparison.Ordinal))
                            LastOutcome[seat] = TrainingMoveOutcome.Cancel;
                        else if (_inMove[seat] && !_moveContacted[seat])
                            LastOutcome[seat] = TrainingMoveOutcome.Whiff;
                        _inMove[seat] = true;
                        _moveContacted[seat] = false;
                        _blockedThisMove[seat] = false;
                        moveStartedThisFrame[seat] = true;
                        _pending[seat] = null; // a new action abandons an unresolved prior contact
                        break;
                    }
                case BattleEventType.Hit:
                case BattleEventType.ProjectileHit:
                case BattleEventType.ThrowHit:
                case BattleEventType.ThrowDamage:
                    {
                        int attacker = evt.SourceFighterId;
                        int defender = evt.TargetFighterId;
                        if (attacker is not (0 or 1) || defender is not (0 or 1)) break;
                        LastHitDamage[attacker] = evt.Amount;
                        if (after.Fighter(defender).Combo.Count <= 1)
                            ComboDamage[attacker] = evt.Amount;
                        else
                            ComboDamage[attacker] += evt.Amount;
                        TotalDamage[attacker] += evt.Amount;
                        _moveContacted[attacker] = true;
                        LastOutcome[attacker] = TrainingMoveOutcome.Hit;
                        hitThisFrame[attacker] = true;
                        if (evt.Type is BattleEventType.Hit or BattleEventType.ProjectileHit)
                            BeginContact(attacker, defender, blocked: false, frame.LogicFrame);
                        break;
                    }
                case BattleEventType.Blocked:
                case BattleEventType.ProjectileBlocked:
                    {
                        int attacker = evt.SourceFighterId;
                        int defender = evt.TargetFighterId;
                        if (attacker is not (0 or 1) || defender is not (0 or 1)) break;
                        _moveContacted[attacker] = true;
                        _blockedThisMove[attacker] = true;
                        LastOutcome[attacker] = TrainingMoveOutcome.Block;
                        blockThisFrame[attacker] = true;
                        BeginContact(attacker, defender, blocked: true, frame.LogicFrame);
                        break;
                    }
            }
        }

        for (int seat = 0; seat < 2; seat++)
        {
            FighterState previous = before.Fighter(seat);
            FighterState current = after.Fighter(seat);
            bool wasInMove = _inMove[seat];
            if (wasInMove && !current.IsInMove)
            {
                if (!_moveContacted[seat] && !hitThisFrame[seat] && !blockThisFrame[seat])
                {
                    bool interrupted = current.LogicState is FighterLogicState.Hitstun
                        or FighterLogicState.AirHitstun or FighterLogicState.Blockstun
                        or FighterLogicState.AirBlockstun or FighterLogicState.Knockdown
                        or FighterLogicState.Wakeup or FighterLogicState.Airborne;
                    LastOutcome[seat] = interrupted
                        ? TrainingMoveOutcome.Interrupted
                        : TrainingMoveOutcome.Whiff;
                }
                _inMove[seat] = false;
            }
            if (moveStartedThisFrame[seat])
                continue;

            PendingContact? pending = _pending[seat];
            if (pending is null) continue;
            if (frame.LogicFrame - pending.ContactFrame > MaxAdvantageWaitFrames)
            {
                _pending[seat] = null;
                continue;
            }
            if (pending.AttackerReadyFrame is null && IsActionable(current))
                pending.AttackerReadyFrame = after.Frame;
            if (pending.DefenderReadyFrame is null && IsActionable(after.Fighter(pending.Defender)))
                pending.DefenderReadyFrame = after.Frame;
            if (pending.AttackerReadyFrame is { } attackerReady && pending.DefenderReadyFrame is { } defenderReady)
            {
                int advantage = defenderReady - attackerReady;
                if (pending.Blocked) BlockAdvantage[seat] = advantage;
                else HitAdvantage[seat] = advantage;
                _pending[seat] = null;
            }
            else if (pending.AttackerReadyFrame is null && current.IsInMove &&
                     !string.Equals(current.MoveId, previous.MoveId, StringComparison.Ordinal))
            {
                // Attacker canceled into another move before recovering: the old contact cannot
                // yield a standalone advantage number; the next contact will compute its own.
                _pending[seat] = null;
            }
        }
        ProcessedFrame = frame.LogicFrame;
    }

    private void BeginContact(int attacker, int defender, bool blocked, int contactFrame)
    {
        if (blocked) BlockAdvantage[attacker] = null;
        else HitAdvantage[attacker] = null;
        _pending[attacker] = new PendingContact
        {
            Attacker = attacker, Defender = defender, Blocked = blocked, ContactFrame = contactFrame
        };
    }

    private static bool IsActionable(FighterState fighter) =>
        fighter.LogicState is FighterLogicState.Standing or FighterLogicState.Crouching;
}
