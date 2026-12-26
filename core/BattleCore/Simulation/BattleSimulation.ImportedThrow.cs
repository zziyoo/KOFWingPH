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
        var pair = match.Package;
        var result = SourceRootThrowPair.SettleRoots(
            StepOrdinary(state with { ImportedThrow = null }, input), pair.Round,
            seat => (pair.Bank(seat).Move, pair.Bank(seat).Entry.HitId));
        var next = result.State;
        if (next.SourceTargets is { Count: > 0 })
            throw new NotSupportedException("Settled root ThrowHit has no linked state executor.");
        next = next with { ImportedThrow = match };
        return new(result.FrameBefore, result.FrameAfter, input, next, result.Contacts, result.Events,
            result.EventAnchors, result.ContactBoxes, result.ObjectContacts, result.TargetAcquisitions);
    }
}

public sealed record ImportedThrowRound(RootThrowPackage Package)
{
    internal void Validate(BattleState state)
    {
        Package.Validate();
        if (state.RootThrow != null || state.SourceTargets != null || state.SourceObjects != null ||
            state.Projectiles.Count != 0 || state.Round.IsFinished)
            throw new ArgumentException("Only neutral linked root sessions are supported.");
    }
}
