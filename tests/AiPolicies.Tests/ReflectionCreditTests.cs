using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.AiPolicies.ReflectionStudy;
using static NewKOF.BattleCore.Simulation.BattleEventType;

namespace NewKOF.AiPolicies.Tests;

public sealed class ReflectionCreditTests
{
    [Theory]
    [InlineData("ShortBox", 0, 0, 40)]
    [InlineData("Original", 1, 1, 40)]
    [InlineData("Boost", 1, 1, 60)]
    [InlineData("Mirror", 1, 0, 60)]
    [InlineData("Clash", 0, 0, 0)]
    [InlineData("Destroy", 0, 0, 0)]
    [InlineData("Capped", 1, 1, 60)]
    [InlineData("Reset", 2, 0, 40)]
    [InlineData("Rally", 2, 0, 50)]
    [InlineData("ReturnClash", 1, 0, 0)]
    [InlineData("Guard", 1, 1, 0)]
    [InlineData("Knockout", 1, 1, 35)]
    public void CommittedEdgesIdentifyLastResponseEvenWhenOwnershipReturnsToCaster(
        string name, int turns, int owner, int paid)
    {
        var scenario = Enum.Parse<Scenario>(name);
        var trial = Play(scenario);
        var baseline = new CreditRound(trial.Roster);
        var audit = new CreditRound(trial.Roster, reflections: true);
        var simulation = new BattleSimulation(trial.Roster);
        var initial = trial.Frames[0].Before;
        Assert.Empty(initial.Projectiles);
        foreach (var (before, step) in trial.Frames)
        {
            var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(before));
            var replay = simulation.Step(restored, step.Input);
            CreditAudit.CheckShadow(step, replay);
            baseline.Push(before, step);
            audit.Push(restored, replay);
        }
        var events = trial.Frames.SelectMany(f => f.Step.Events).ToArray();
        var end = trial.Frames[^1].Step.State;
        Assert.Equal(turns, events.Count(e => e.Type == ProjectileReflected));
        Assert.Equal(turns, audit.ConfirmedTurns);
        Assert.Equal(scenario is Scenario.Clash or Scenario.ReturnClash ? 1 : 0, audit.Clashes);
        Assert.Equal(scenario == Scenario.Destroy ? 1 : 0, events.Count(e => e.Type == ProjectileDestroyed));
        Assert.Equal(scenario == Scenario.Guard ? 1 : 0, audit.Seats[owner].ProjectileGuards);
        Assert.Equal(scenario == Scenario.Knockout, end.Round.IsFinished);
        if (end.Round.IsFinished)
        {
            Assert.Equal(owner, end.Round.WinnerFighterId);
            Assert.Single(events, e => e.Type == Knockout);
            Assert.Single(events, e => e.Type == RoundEnded);
        }
        Assert.Equal(paid, initial.Fighter(1 - owner).Health - end.Fighter(1 - owner).Health);
        Assert.Equal(turns == 0 ? 0 : paid, baseline.Seats.Sum(s => s.UnresolvedDamage));
        Assert.Equal(0, audit.Seats[1 - owner].Dealt);
        Assert.Equal(paid, audit.Seats[owner].ProjectileDamage);
        Assert.Equal(paid, audit.Seats[owner].CommandDamage);
        Assert.All(audit.Seats, s =>
        {
            Assert.Equal(0, s.UnresolvedDamage);
            Assert.Equal(0, s.BlockDamage);
            Assert.Equal(s.Starts, s.Commands);
            Assert.Equal(s.Births, s.BoundBirths);
        });
        if (scenario == Scenario.Destroy) Assert.Equal("ProjectileDestroyed", Assert.Single(audit.Flags).Key);
        else Assert.Empty(audit.Flags);
        if (turns == 0 || paid == 0)
        {
            Assert.Empty(audit.Returns);
            return;
        }
        var debit = Assert.Single(audit.Returns);
        Assert.Equal(new MoveKey(scenario == Scenario.Mirror ? 1 : 0, 0, "Fireball"), debit.Cast);
        Assert.Equal(new MoveKey(owner, turns == 1 ? 15 : 25, "Reflect"), debit.Response);
        Assert.Equal((1, turns, paid), (debit.Entity, debit.Turns, debit.Amount));
        var hit = Assert.Single(events, e => e.Type == ProjectileHit);
        Assert.Null(hit.ProjectileId); // For this path only the accepted contact box carries the ID.
        Assert.Equal(owner, hit.SourceFighterId);
        Assert.Equal(paid, hit.Amount);
    }

    [Fact]
    public void TurningAndCancellingInOneTickDoesNotProveCommittedOwnership()
    {
        var trial = Play(Scenario.TurnClash);
        var ledger = new CreditRound(trial.Roster, reflections: true);
        foreach (var (before, step) in trial.Frames) ledger.Push(before, step);
        var (prior, result) = Assert.Single(trial.Frames, f => f.Step.Events.Any(e => e.Type == ProjectileClash));
        Assert.Equal(2, prior.Projectiles.Count);
        Assert.All(prior.Projectiles, p => Assert.Equal(0, p.OwnerFighterId));
        var turn = Assert.Single(result.Events, e => e.Type == ProjectileReflected);
        var clash = Assert.Single(result.Events, e => e.Type == ProjectileClash);
        var anchor = Assert.Single(result.EventAnchors, a => a.EventId == clash.EventId);
        Assert.True(turn.EventId < clash.EventId);
        Assert.Equal(1, turn.ProjectileId);
        Assert.Equal(new int?[] { 1, 2 }, new[] { anchor.ProjectileId, anchor.OtherProjectileId }.Order());
        Assert.Empty(result.State.Projectiles);
        Assert.Equal(0, ledger.ConfirmedTurns);
        Assert.Equal("turnAndClashSameTick", Assert.Single(ledger.Flags).Key);
        Assert.Empty(ledger.Returns);
        Assert.All(ledger.Seats, seat => Assert.Equal(0, seat.Dealt));
    }

    public enum Fault { LostActivation, LostTurn, BadOwner, WrongEntity, WrongType, MissingBox,
        DuplicateBox, BadGeometry, WrongHitId, BadAmount, LostSecondTurn }

    [Theory]
    [InlineData(Fault.LostActivation)]
    [InlineData(Fault.LostTurn)]
    [InlineData(Fault.BadOwner)]
    [InlineData(Fault.WrongEntity)]
    [InlineData(Fault.WrongType)]
    [InlineData(Fault.MissingBox)]
    [InlineData(Fault.DuplicateBox)]
    [InlineData(Fault.BadGeometry)]
    [InlineData(Fault.WrongHitId)]
    [InlineData(Fault.BadAmount)]
    [InlineData(Fault.LostSecondTurn)]
    public void CorruptingOneWitnessNeverFallsBackToFirstLaunch(Fault fault)
    {
        bool twice = fault == Fault.LostSecondTurn;
        var trial = Play(twice ? Scenario.Rally : Scenario.Boost);
        var ledger = new CreditRound(trial.Roster, reflections: true);
        var type = fault switch
        {
            Fault.LostActivation => MoveStarted,
            Fault.LostTurn or Fault.BadOwner or Fault.WrongEntity or Fault.WrongType or Fault.LostSecondTurn
                => ProjectileReflected,
            _ => ProjectileHit
        };
        var witness = trial.Frames.SelectMany(f => f.Step.Events).Last(e => e.Type == type);
        foreach (var (before, step) in trial.Frames)
        {
            if (before.Frame != witness.Frame) { ledger.Push(before, step); continue; }
            var replacement = fault switch
            {
                Fault.LostActivation or Fault.LostTurn or Fault.LostSecondTurn => witness with { Type = AttackActive },
                Fault.BadOwner => witness with { SourceFighterId = witness.TargetFighterId },
                Fault.WrongEntity or Fault.WrongHitId => witness with { ProjectileId = 2 },
                Fault.WrongType => witness with { MoveId = "unrelated" },
                Fault.BadAmount => witness with { Amount = witness.Amount + 1 },
                _ => witness
            };
            IReadOnlyList<AttackContactBox> boxes = fault switch
            {
                Fault.MissingBox => [],
                Fault.DuplicateBox => [step.ContactBoxes[0], step.ContactBoxes[0]],
                Fault.BadGeometry => [step.ContactBoxes[0] with { Box = default }],
                _ => step.ContactBoxes
            };
            var changed = new BattleStepResult(step.FrameBefore, step.FrameAfter, step.Input, step.State,
                step.Contacts, step.Events.Select(e => e == witness ? replacement : e).ToArray(),
                step.EventAnchors, boxes, step.ObjectContacts, step.TargetAcquisitions);
            Assert.Throws<InvalidDataException>(() => CreditAudit.CheckShadow(step, changed));
            ledger.Push(before, changed);
        }
        Assert.NotEmpty(ledger.Flags);
        Assert.Empty(ledger.Returns);
        Assert.Equal(twice ? 50 : 60, ledger.Seats.Sum(s => s.UnresolvedDamage));
        Assert.All(ledger.Seats, s => Assert.Equal(0, s.MoveDamage));
    }

    [Theory]
    [InlineData(15, false)]
    [InlineData(25, true)]
    public void RewindDiscardsPredictedHitAndRebuildsCommittedSuffixOnce(int rewind, bool second)
    {
        var trial = Play(second ? Scenario.Rally : Scenario.Boost);
        var sim = new BattleSimulation(trial.Roster);
        var checkpoint = BattleCheckpoint.Write(trial.Frames[rewind].Before);
        var prediction = BattleCheckpoint.Read(checkpoint);
        while (prediction.Frame < trial.Frames.Count)
            prediction = sim.Step(prediction, new FrameInput(prediction.Frame, 0, 0)).State;
        Assert.Equal(1000, prediction.Fighter(second ? 1 : 0).Health);
        Assert.Equal(second ? 940 : 960, prediction.Fighter(second ? 0 : 1).Health);

        var ledger = new CreditRound(trial.Roster, reflections: true);
        foreach (var (before, step) in trial.Frames.Take(rewind)) ledger.Push(before, step);
        var state = BattleCheckpoint.Read(checkpoint);
        foreach (var (_, committed) in trial.Frames.Skip(rewind))
        {
            var replay = sim.Step(state, committed.Input);
            CreditAudit.CheckShadow(committed, replay);
            ledger.Push(state, replay);
            Assert.Throws<InvalidDataException>(() => ledger.Push(state, replay));
            state = replay.State;
        }
        var debit = Assert.Single(ledger.Returns);
        Assert.Equal((rewind, second ? 50 : 60), (debit.Response.Frame, debit.Amount));
        Assert.Equal(debit.Amount, ledger.Seats.Sum(s => s.Dealt));
        Assert.Empty(ledger.Flags);
    }
}
