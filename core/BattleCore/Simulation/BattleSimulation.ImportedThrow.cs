using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    private RootThrowPackage? _import { get; init; }

    internal static BattleSimulation ForPackage(RootThrowPackage pair) =>
        new(new FightRoster(pair.Left.Fighter(), pair.Right.Fighter()),
            new StageDefinition(-pair.Edge, pair.Edge, 0, pair.Gap)) { _import = pair };

    private BattleStepResult StepImported(BattleState state, FrameInput input)
    {
        if (state.Frame != input.Frame || state.Round.IsFinished || state.ImportedThrow is not {} match ||
            match.Package != _import)
            throw new ArgumentException("Incorrect frame, route or completed round.");
        match.Validate(state);
        if (match.Body is {} body) return StepBorrowed(state, input, match, body);
        for (int seat = 0; seat < 2; seat++)
            if (input.ForPlayer(seat) is not (0 or InputBits.Left or InputBits.Right or InputBits.HeavyKick))
                throw new NotSupportedException("Only ground movement and the linked entry are supported.");
        var pair = match.Package;
        var result = SourceRootThrowPair.SettleRoots(
            StepOrdinary(state with { ImportedThrow = null }, input), pair.Round,
            seat => (pair.Bank(seat).Move, pair.Bank(seat).Entry.HitId));
        var next = result.State;
        if (next.SourceTargets is { Count: > 0 } links)
        {
            var link = links.Single();
            int a = link.AttackerSeat, b = link.TargetSeat;
            var actor = next.Fighter(a);
            var victim = next.Fighter(b);
            if (state.Fighter(b).LogicState != FighterLogicState.Standing ||
                victim.LogicState != FighterLogicState.Knockdown || victim.Health != state.Fighter(b).Health ||
                victim.LastThrowStartFrame != actor.MoveStartedFrame)
                throw new NotSupportedException("No standing root settlement.");
            var contact = new RootThrowContact(pair.Round, link.AcquiredFrame, actor.MoveStartedFrame,
                a, b, link.HitId!.Value, match.Count(b) + 1, victim.Health, actor.PositionX, victim.PositionX);
            var bindX = contact.From + (a == 0 ? 1 : -1) * pair.Bank(a).Sequence.Bind.X;
            if (bindX < -pair.Edge || bindX > pair.Edge)
                throw new NotSupportedException("No authored response to an obstructed binding.");
            match = match with {
                LeftReceived = match.LeftReceived + (b == 0 ? 1 : 0),
                RightReceived = match.RightReceived + (b == 1 ? 1 : 0)
            };
            next = ProjectImported(next, match, ImportedThrowBody.At(pair, contact, input.Frame), next.Fighters);
        }
        else next = next with { ImportedThrow = match };
        next.ImportedThrow!.Validate(next);
        return new(result.FrameBefore, result.FrameAfter, input, next, result.Contacts, result.Events,
            result.EventAnchors, result.ContactBoxes, result.ObjectContacts, result.TargetAcquisitions);
    }

    private BattleStepResult StepBorrowed(BattleState state, FrameInput input, ImportedThrowRound match,
        ImportedThrowBody old)
    {
        if (input.ForPlayer(0) != 0 || input.ForPlayer(1) != 0)
            throw new NotSupportedException("No authored interrupt or escape while the body runs.");
        var g = old.Contact;
        var pair = match.Package;
        var next = ImportedThrowBody.At(pair, g, input.Frame, old.Paid);
        var fighters = state.Fighters.ToArray();
        for (int i = 0; i < fighters.Length; i++)
        {
            var f = fighters[i];
            var def = _roster.Fighter(i);
            var recognition = f.RecognitionState.Advance(input.ForPlayer(i), f.Facing, state.Frame, i,
                def.Commands, def.UseCommandPriority, globalPaused: old.PauseRemaining > 0, actionInputLocked: true);
            fighters[i] = f with { Recognition = recognition };
        }
        var events = new List<BattleEvent>();
        void Emit(BattleEventType kind, int amount = 0, int? target = null) =>
            events.Add(new BattleEvent(state.Frame, checked(state.Frame * BattleEvent.MaxEventsPerFrame + events.Count),
                kind, g.Issuer, target ?? g.Receiver, pair.Bank(g.Issuer).Move, amount) { ThrowId = "contact" });

        if (next.Paid is {} paid && old.Paid == null) Emit(BattleEventType.ThrowDamage, paid.Applied);
        if (old.Retained && !next.Retained) Emit(BattleEventType.ThrowRelease);
        var projected = ProjectImported(state, match, next, fighters);
        if (projected.Round.IsFinished)
        {
            Emit(BattleEventType.Knockout);
            Emit(BattleEventType.RoundEnded, (int)projected.Round.Outcome, -1);
        }
        projected.ImportedThrow!.Validate(projected);
        return new(state.Frame, projected.Frame, input, projected, events: events.AsReadOnly());
    }

    private static BattleState ProjectImported(BattleState basis, ImportedThrowRound match,
        ImportedThrowBody body, IReadOnlyList<FighterState> fighters)
    {
        int frame = basis.Frame + (body.Phase == BorrowPhase.Pending ? 0 : 1);
        var outcome = body.Phase == BorrowPhase.Knockout
            ? RoundState.ForOutcome(body.Contact.Issuer == 0 ? RoundOutcome.P1Win : RoundOutcome.P2Win)
            : RoundState.InProgress;
        return new BattleState(frame, fighters.Select(f => body.Project(match.Package, f)).ToArray(),
            basis.StateVersion, outcome) {
            ImportedThrow = match with { Body = body.Phase == BorrowPhase.Finished ? null : body },
            SourceTargets = body.Retained ? basis.SourceTargets : null,
            SourceTargetedBy = body.Retained ? basis.SourceTargetedBy : null,
            SourceTargetRoundSerial = body.Retained ? basis.SourceTargetRoundSerial : null,
            SourceTargetSelection = body.Retained ? basis.SourceTargetSelection : null
        };
    }
}
