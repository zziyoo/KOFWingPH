using NewKOF.AiExchange;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.AiPolicies.Tests;

public sealed class CreditBoundaryTests
{
    public enum Fault { None, MissingBox, DuplicateBox, WrongProjectileId, Reflected, Underreported, Overreported }

    internal static FightRoster KaiMirror()
    {
        using var stream = typeof(Exchange).Assembly.GetManifestResourceStream("fighters/Kai.json")
            ?? throw new InvalidOperationException("Missing bundled Kai definition.");
        var kai = FighterDataLoader.Load(stream, "Kai.json");
        return new FightRoster(kai, kai);
    }

    private static List<(BattleState Before, BattleStepResult Step)> FireOnce()
    {
        var simulation = new BattleSimulation(KaiMirror());
        var state = BattleState.CreateDefault();
        var trace = new List<(BattleState Before, BattleStepResult Step)>();
        while (state.Frame < 120)
        {
            // Kai's public 5C is a single LightKick edge followed by release.
            var p1 = state.Frame == 1 ? InputBits.LightKick : InputBits.None;
            var step = simulation.Step(state, new FrameInput(state.Frame, p1, InputBits.None));
            trace.Add((state, step));
            if (step.Events.Any(e => e.Type == BattleEventType.ProjectileHit)) return trace;
            state = step.State;
        }
        throw new InvalidOperationException("Kai's 5C did not hit the stationary target.");
    }

    private static BattleStepResult Copy(BattleStepResult step, IReadOnlyList<BattleEvent>? events = null,
        IReadOnlyList<AttackContactBox>? boxes = null) =>
        new(step.FrameBefore, step.FrameAfter, step.Input, step.State, contacts: step.Contacts,
            events: events ?? step.Events, eventAnchors: step.EventAnchors, contactBoxes: boxes ?? step.ContactBoxes,
            objectContacts: step.ObjectContacts, targetAcquisitions: step.TargetAcquisitions);

    [Theory]
    [InlineData(Fault.None)]
    [InlineData(Fault.MissingBox)]
    [InlineData(Fault.DuplicateBox)]
    [InlineData(Fault.WrongProjectileId)]
    [InlineData(Fault.Reflected)]
    [InlineData(Fault.Underreported)]
    [InlineData(Fault.Overreported)]
    public void OnlyUnambiguousConservedProjectileDamageEarnsMoveCredit(Fault fault)
    {
        var trace = FireOnce();
        var (before, step) = trace[^1];
        var start = Assert.Single(trace.SelectMany(x => x.Step.Events), e => e.Type == BattleEventType.MoveStarted);
        Assert.Equal("Fireball", start.MoveId);
        var projectile = Assert.Single(before.Projectiles);
        var hit = Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileHit);
        var box = Assert.Single(step.ContactBoxes);
        Assert.Equal((0, 1, projectile.TypeId), (hit.SourceFighterId, hit.TargetFighterId, hit.MoveId));
        Assert.Equal((0, start.MoveId), (box.AttackerSeat, box.MoveId));
        Assert.Equal(projectile.ProjectileId, box.ProjectileId);
        Assert.False(box.Blocked);
        int damage = before.Fighter(1).Health - step.State.Fighter(1).Health;
        Assert.True(damage > 1);
        Assert.Equal(damage, hit.Amount);

        if (fault == Fault.Reflected)
        {
            // An earlier reflection must invalidate this identity even on a later clean hit frame.
            int index = trace.FindIndex(x => x.Step.Events.Count == 0 &&
                x.Before.Projectiles.Any(p => p.ProjectileId == projectile.ProjectileId));
            Assert.InRange(index, 0, trace.Count - 2);
            var (prior, flight) = trace[index];
            var reflection = new BattleEvent(prior.Frame, prior.Frame * BattleEvent.MaxEventsPerFrame,
                BattleEventType.ProjectileReflected, 1, 0, projectile.TypeId, 0)
                { ProjectileId = projectile.ProjectileId };
            trace[index] = (prior, Copy(flight, events: [reflection]));
        }

        BattleStepResult ReplaceHit(BattleEvent replacement) =>
            Copy(step, events: step.Events.Select(e => e == hit ? replacement : e).ToArray());
        trace[^1] = (before, fault switch
        {
            Fault.MissingBox => Copy(step, boxes: []),
            Fault.DuplicateBox => Copy(step, boxes: [box, box]),
            Fault.WrongProjectileId => ReplaceHit(hit with { ProjectileId = projectile.ProjectileId + 1 }),
            Fault.Underreported => ReplaceHit(hit with { Amount = damage - 1 }),
            Fault.Overreported => ReplaceHit(hit with { Amount = damage + 1 }),
            _ => step
        });

        var ledger = new CreditRound(KaiMirror());
        foreach (var frame in trace) ledger.Push(frame.Before, frame.Step);
        var seat = ledger.Seats[0];
        Assert.Equal(damage, seat.Dealt);
        Assert.Equal(0, seat.BlockDamage);
        Assert.Equal(fault == Fault.None ? damage : 0, seat.MoveDamage);
        Assert.Equal(fault == Fault.None ? 0 : damage, seat.UnresolvedDamage);
        if (fault == Fault.None) Assert.Equal(damage, seat.ProjectileDamage);
    }
}
