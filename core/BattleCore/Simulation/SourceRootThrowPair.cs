using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed class RootThrowStep
{
    internal RootThrowStep(SourceRootThrowPair owner, BattleState state, IReadOnlyList<BattleEvent> events)
        => (Owner, State, Events) = (owner, state, events);
    internal SourceRootThrowPair Owner { get; }
    public BattleState State { get; }
    public IReadOnlyList<BattleEvent> Events { get; }
}

/// <summary>Hidden one-on-one contact boundary. Never registers moves on a roster.
/// Only the scoped caller may consume a capture. It is not an ordinary strike or Helper.</summary>
public sealed partial class SourceRootThrowPair
{
    private readonly FightRoster _roster;
    private readonly BattleSimulation _contact;
    private readonly string _move;
    private readonly int _hitId;
    private readonly int _round;
    internal (string Left, string Right, string Move, int Hit, int Round) Definition =>
        (_roster.Player1.FighterId, _roster.Player2.FighterId, _move, _hitId, _round);

    public SourceRootThrowPair(FightRoster roster, string move, int hitId, int round, bool hidden)
    {
        if (!hidden || hitId < 0 || round < 1 || string.IsNullOrWhiteSpace(move))
            throw new ArgumentException("A hidden, named root-only contact and round are required.");
        foreach (var fighter in new[] { roster.Player1, roster.Player2 })
        {
            if (fighter.Moves.Count != 1 || fighter.Moves[0] is not { } m || m.MoveId != move ||
                m.Throws.Count != 1 || m.Throws[0] is not { Techable: false, Damage: 0, Timeline: null, HitstopFrames: 0 } ||
                m.Throws[0].TargetStates != ThrowTargetStates.Standing || m.Throws[0].PushDistance != default ||
                m.Projectiles.Count != 0 || m.Reversals.Count != 0 || m.Attacks.Count != 0 ||
                m.StrikeCapture is not null || m.SourceProgram is not null)
                throw new NotSupportedException("Expected a single isolated zero-damage root grab.");
        }
        _move = move;
        _roster = roster;
        _hitId = hitId;
        _round = round;
        _contact = new BattleSimulation(roster);
    }

    public RootThrowStep StepToContact(BattleState state, FrameInput input)
    {
        if (state.SourceTargets is not null || state.SourceTargetedBy is not null || state.SourceTargetSelection != null ||
            state.SourceObjects is not null || state.Projectiles.Count != 0 ||
            state.SourceOpening is not null || state.SourceRandom is not null || state.RoundTimerRemainingFrames != null ||
            state.ScriptedPause.IsActive || state.SuperPause.IsActive || state.RoundOutro.IsActive ||
            state.Fighter(0).Id != 0 || state.Fighter(1).Id != 1 ||
            state.PendingThrow is not null || state.ThrowLock is not null || state.Round.IsFinished ||
            state.SourceTargetRoundSerial is int serial && serial != _round)
            throw new NotSupportedException("Capture requires a fresh pair with no other live target domain.");
        var result = Settle(_contact.Step(state, input));
        return new(this, result.State, result.Events);
    }

    internal BattleStepResult Settle(BattleStepResult result) =>
        SettleRoots(result, _round, _ => (_move, _hitId));

    internal static BattleStepResult SettleRoots(BattleStepResult result, int round,
        Func<int, (string Move, int Hit)> resolve)
    {
        var hits = result.Events.Where(e => e.Type == BattleEventType.ThrowHit).ToArray();
        if (hits.Length == 0) return result;
        var hit = hits.Single();
        int seat = hit.SourceFighterId;
        if (seat is not (0 or 1) || hit.SourceObjectId != null || hit.ProjectileId != null || hit.Amount != 0 ||
            hit.TargetFighterId != 1-seat || result.State.Round.IsFinished || hit.Frame != result.FrameBefore)
            throw new NotSupportedException("Unexpected settlement in the isolated root pair.");
        var route = resolve(seat);
        if (hit.MoveId != route.Move) throw new NotSupportedException("Unlinked throw contact.");
        var next = result.State with { SourceTargetRoundSerial = round, SourceTargetSelection = true };
        var link = new SourceTargetRelation(SourceTargetIdentity.Root(next, seat),
            SourceTargetIdentity.Root(next, 1-seat), hit.Frame) { HitId = route.Hit, SelectionOrder = 0 };
        next = next with { SourceTargets = SourceTargetRelations.Forward([link]),
            SourceTargetedBy = SourceTargetRelations.Reverse([link]) };
        SourceTargetRelations.Validate(next);
        return new(result.FrameBefore,result.FrameAfter,result.Input,next,result.Contacts,result.Events,
            result.EventAnchors,result.ContactBoxes,result.ObjectContacts,result.TargetAcquisitions, result.ProjectileRemovals);
    }
}
