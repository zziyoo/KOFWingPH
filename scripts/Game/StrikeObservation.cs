using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;

namespace NewKOF.Game;

internal enum StrikeStatus
{
    None, HitOnlyReady, SegmentSpent, HitLocked, HitOrBlockReady, ContactLocked,
    SourceLatched, AirRestricted, MissingHistory
}

// A post-commit observation of one geometric attack box. Read the receiver's history,
// not the attacker's cancel confirms. A ready box is not a prediction of a hit.
internal readonly record struct StrikeObservation(StrikeStatus Status, int Group, int Segment)
{
    public bool Available => Status is StrikeStatus.HitOnlyReady or StrikeStatus.HitOrBlockReady;

    public static StrikeObservation ForBox(FighterState actor, FighterState target, AttackDefinition attack)
    {
        int group = attack.ContactGroup, segment = attack.ContactSegment;
        bool same = target.LastHitAttackStartFrame == actor.MoveStartedFrame;
        var ready = segment > 0 ? StrikeStatus.HitOnlyReady : StrikeStatus.HitOrBlockReady;
        if (attack.RespectsAirFollowupRestriction && target.LaunchReaction?.RestrictsAirFollowupFrom(actor.Id) == true)
            ready = StrikeStatus.AirRestricted;
        if (!same) return new(ready, group, segment);

        // Mirror BattleSimulation.ContactHistory without touching simulation or snapshot data.
        // In HitOnly the high bit is the whole-move hit lock. A block only spends a segment.
        uint mask = group == 0 ? 0x80000000u : 1u << (group - 1);
        bool locked = (target.LastHitContactGroups & mask) != 0;
        if (segment > 0)
        {
            if (target.SettledContactSegments is not uint spent)
                return new(StrikeStatus.MissingHistory, group, segment);
            if (locked) return new(StrikeStatus.HitLocked, group, segment);
            if ((spent & (1u << (segment - 1))) != 0)
                return new(StrikeStatus.SegmentSpent, group, segment);
        }
        else
        {
            // Legacy group zero is consumed by the matching start stamp alone.
            if (group == 0 || locked) return new(StrikeStatus.ContactLocked, group, segment);
            if (actor.SourceAction is { MoveId: not null } source && source.MoveId == actor.MoveId &&
                source.StartedFrame == actor.MoveStartedFrame && source.ContactEpoch == target.LastHitContactEpoch)
                return new(StrikeStatus.SourceLatched, group, segment);
        }
        return new(ready, group, segment);
    }

    public static StrikeObservation ForMove(FighterState actor, FighterState target,
        FighterDefinition definition, MoveDefinition? move)
    {
        if (move is null) return default;
        StrikeObservation first = default;
        foreach (var box in FighterBoxes.GetActiveHitboxesWithIndex(actor, definition))
        {
            var strike = ForBox(actor, target, move.Attacks[box.AttackIndex]);
            // A spent box must not mask a simultaneous live box. The per-box audit
            // keeps all reasons, even when the strip only has room for one.
            if (strike.Available) return strike;
            if (first.Status == StrikeStatus.None) first = strike;
        }
        return first;
    }
}
