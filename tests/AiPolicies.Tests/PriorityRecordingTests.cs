using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;
using static NewKOF.AiPolicies.RewardTerm;

namespace NewKOF.AiPolicies.Tests;

public sealed partial class RecordingEvaluationTests
{
    private const string Strong = "339AF3295A3FA53296F8999288B22FFF0782F88128CC3BAA27D5DB8157E28C7E";
    private const string Equal = "563A5E6EB68CF306833A1E57094F60D7AE85FD65FA1B9C9CD8AC782675EC3BAD";

    private static LocalMatchHeader PriorityHeader(string setup) =>
        new("ContactGroupExampleA", "ContactGroupExampleB", "compat-arena", setup, 1337, 2, 5, 99, null);

    [Fact]
    public void EvenReboundRulesAndPublicNamesCannotAuthorizeOtherSetups()
    {
        var h = PriorityHeader(Strong);
        var p = new RecordingProfile(h);
        Assert.Equal(h, p.Header);
        Assert.Equal("302568ED0DA575E6FAE45EBACE1D98A8B9DF90E91E8F455259D12D7C2FDCDBE2", p.FirstHash);
        Assert.Equal("BBD8EF8D88FCA0AD48FD359FC7173DA6FEEAA2E6C0D7E6CA262E5200D84DD1F9", p.SecondHash);
        foreach (var invalid in new[]
        {
            h with { Configuration = "" }, h with { Player1 = "Private" }, h with { Player2 = h.Player1 },
            h with { Stage = RecordingProfile.Tower }, h with { Seconds = 98 }, h with { DamageSeed = 13 },
            h with { Wins = 1 }, h with { MaxRounds = 4 }, h with { ActionBuffer = 0 },
            h.Bind(p.FirstHash, p.SecondHash, p.Roster, 31, p.Stage),
            (h with { DamageSeed = 17 }).Bind(p.FirstHash, p.SecondHash, p.Roster, 30, p.Stage),
            h.Bind(p.FirstHash, new string('A', 64), p.Roster, 30, p.Stage)
        }) Assert.Throws<InvalidDataException>(() => new RecordingProfile(invalid));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void EqualClashVanishesAtBirthAndAnotherRoundPaysOnlyTheActualReturn(int caster)
    {
        var profile = new RecordingProfile(PriorityHeader(Equal));
        var tape = Play(profile, (round, f) =>
        {
            if (round == 1 && f == 0) return new(f, HeavyPunch, HeavyPunch);
            if (round == 2 && f == 0) return Swap(f, HeavyPunch, None, caster);
            if (round == 2 && f == 4) return Swap(f, None, HeavyKick, caster);
            return Swap(f, None, f >= 56 && f % 14 == 0 ? LightKick : None, caster);
        });
        var file = PinFile("duel.nkmr", tape);
        var data = RecordingDataset.Open(Manifest([file]));
        var match = RecordingEvaluation.Open(PathFor(file.File));
        var summary = match.Evaluate();
        var priority = Assert.IsType<PrioritySummary>(summary.Priority);
        Assert.Equal((1, 1), (priority.Clashes, priority.Reflections));
        Assert.Equal(priority.Sha256, Assert.Single(data.Index.Partitions[0].Matches).PrioritySha256);
        Assert.Equal(0L, summary.Rewards.P1.Score);
        Assert.Equal(0L, summary.Rewards.P2.Score);
        Assert.Empty(summary.Rewards.Diagnostics);
        var rows = data.Samples(DatasetSplit.Train);
        Assert.All(rows, row => Assert.Null(row.PlayerActionLabel));
        var trades = rows.Where(r => r.Before.Round == 1).SelectMany(r => r.Priority).ToArray();
        Assert.Equal(2, trades.Length);
        Assert.Equal(trades[0].EventId, trades[1].EventId);
        Assert.All(trades, f =>
        {
            Assert.Equal((1, f.Seat + 1, 2 - f.Seat, 1), (f.Frame, f.ProjectileId, f.OtherProjectileId, f.PointsBefore));
            Assert.Null(f.PointsAfter);
        });
        var turn = Assert.Single(rows.Where(r => r.Before.Round == 2).SelectMany(r => r.Priority));
        Assert.Equal((1, caster, caster, 1 - caster, 1), (turn.ProjectileId, turn.DefinitionSeat,
            turn.PreviousOwner, turn.Seat, turn.PointsAfter));
        var facts = rows.SelectMany(r => r.Facts).ToArray();
        var debit = Assert.Single(facts, f => f.Term == ReturnDamage);
        Assert.Equal((2, 1 - caster, 45), (debit.Round, debit.Seat, debit.Units));
        Assert.Equal(turn.Frame, debit.Frame);
        Assert.Equal(new RewardFact(2, turn.Frame, 1 - caster, OwnershipChanges, 1),
            Assert.Single(facts, f => f.Term == OwnershipChanges));
        Assert.Contains(new RewardFact(2, debit.Frame, caster, Taken, 45), facts);
        Assert.DoesNotContain(facts, f => f.Term == OrdinaryDamage && f.Frame == debit.Frame);
    }

    [Fact]
    public void TimeoutClearsAnUntouchedOrbWithoutAContactOrAnExpiry()
    {
        var profile = new RecordingProfile(PriorityHeader(Strong));
        var credit = new CreditRound(profile);
        var initial = profile.Session(_ => { }).CurrentBattleState!;
        var state = new BattleState(0, initial.Fighters, initial.StateVersion, roundTimerRemainingFrames: 10);
        var sim = new BattleSimulation(profile.Roster, profile.Stage, playRoundEndOutro: true);
        for (int i = 0; i < 10; i++)
        {
            var step = sim.Step(state, new(i, i == 0 ? HeavyPunch : None, None));
            if (i == 9) Assert.True(Assert.Single(state.Projectiles).RemainingLifetime > 1);
            credit.Push(state, step);
            state = step.State;
        }
        Assert.Equal(RoundEndReason.TimeOverDraw, state.Round.Reason);
        Assert.Empty(state.Projectiles);
        Assert.Empty(credit.Flags);
        Assert.Equal((1, 0, 0, 0), (credit.Seats[0].BoundBirths, credit.Seats[0].Dealt,
            credit.Seats[0].Expired, credit.Clashes));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AContactLatchCannotPayAgainAndGuardStunIsNotDamage(bool guard)
    {
        var profile = new RecordingProfile(PriorityHeader(Equal));
        var match = profile.Session(_ => { });
        var credit = new CreditRound(profile);
        int? contact = null;
        for (int i = 0; i < 20; i++)
        {
            var before = match.CurrentBattleState!;
            match.StepExact(1, f => new(f, f == 0 ? HeavyPunch : None, guard && f >= 10 ? Down | Right : None));
            var step = match.CurrentRound!.LastCommittedStep!;
            credit.Push(before, step);
            if (contact.HasValue) Assert.Empty(step.State.Projectiles);
            if (step.Events.Any(e => e.Type is BattleEventType.ProjectileBlocked or BattleEventType.ProjectileHit))
            {
                Assert.Null(contact);
                contact = i;
                Assert.True(Assert.Single(step.State.Projectiles).HasContact);
                Assert.Equal(guard ? 2 : 30, Assert.Single(step.Events, e =>
                    e.Type is BattleEventType.ProjectileBlocked or BattleEventType.ProjectileHit).Amount);
            }
        }
        Assert.NotNull(contact);
        var seat = credit.Seats[0];
        Assert.Equal(guard ? (3, 0, 3) : (30, 30, 0), (seat.Dealt, seat.ProjectileDamage, seat.UnresolvedDamage));
        Assert.Empty(credit.Returns);
    }

    [Theory]
    [InlineData("box")]
    [InlineData("order")]
    [InlineData("owner")]
    [InlineData("latch")]
    public void SameTickReturnRequiresOrderedContactAndCommittedLatch(string fault)
    {
        var profile = new RecordingProfile(PriorityHeader(Equal));
        var match = profile.Session(_ => { });
        var credit = new CreditRound(profile);
        for (int i = 0; i <= 6; i++)
        {
            var before = match.CurrentBattleState!;
            match.StepExact(1, f => new(f, f == 0 ? HeavyPunch : None, f == 4 ? HeavyKick : None));
            var step = match.CurrentRound!.LastCommittedStep!;
            if (i < 6)
            {
                credit.Push(before, step);
                continue;
            }
            var state = step.State;
            var events = step.Events.ToArray();
            Assert.Equal(new[] { BattleEventType.ProjectileReflected, BattleEventType.ProjectileHit },
                events.Select(e => e.Type));
            if (fault == "order")
                (events[0], events[1]) = (events[1] with { EventId = events[0].EventId },
                    events[0] with { EventId = events[1].EventId });
            if (fault == "owner") events[1] = events[1] with { SourceFighterId = 0, TargetFighterId = 1 };
            if (fault == "latch")
                state = new(state.Frame, state.Fighters, state.StateVersion, state.Round,
                    [state.Projectiles.Single() with { HasContact = false }], state.NextProjectileId,
                    state.RoundTimerRemainingFrames);
            var bad = new BattleStepResult(i, i + 1, step.Input, state, step.Contacts, events,
                step.EventAnchors, fault == "box" ? [] : step.ContactBoxes);
            Assert.Throws<InvalidDataException>(() => credit.Push(before, bad));
            Assert.Empty(credit.Returns);
        }
    }

    [Theory]
    [InlineData(1, "missing")]
    [InlineData(1, "swap")]
    [InlineData(1, "position")]
    [InlineData(1, "budget")]
    [InlineData(5, "scale")]
    [InlineData(5, "turn")]
    [InlineData(35, "budget")]
    public void PriorityProofRejectsLostOrContradictoryProvenance(int at, string fault)
    {
        var profile = new RecordingProfile(PriorityHeader(Strong));
        var credit = new CreditRound(profile);
        var match = profile.Session(_ => { });
        var session = match.CurrentRound!;
        for (int i = 0; i <= at; i++)
        {
            var before = session.CurrentState;
            match.StepExact(1, f => f switch
            {
                0 or 34 => new(f, HeavyPunch, HeavyPunch),
                4 => new(f, None, HeavyKick),
                _ => FrameInput.Empty(f)
            });
            var step = session.LastCommittedStep!;
            if (i != at)
            {
                credit.Push(before, step);
                continue;
            }
            var state = step.State;
            var events = step.Events;
            var anchors = step.EventAnchors;
            if (fault == "missing") anchors = [];
            if (fault == "swap") anchors = [anchors.Single() with { ProjectileId = 2, OtherProjectileId = 1 }];
            if (fault == "position") anchors = [anchors.Single() with { X = 19 }];
            if (fault == "turn") events = events.Where(e => e.Type != BattleEventType.ProjectileReflected).ToArray();
            if (fault is "budget" or "scale")
            {
                var p = Assert.Single(state.Projectiles);
                var bad = fault == "budget" ? p with { RemainingClashHits = 1 } :
                    p with { ReflectionDamageUnits = 1_500_001 };
                state = new(state.Frame, state.Fighters, state.StateVersion, state.Round, [bad],
                    state.NextProjectileId, state.RoundTimerRemainingFrames);
            }
            var altered = new BattleStepResult(i, i + 1, step.Input, state, step.Contacts, events, anchors, step.ContactBoxes);
            Assert.Throws<InvalidDataException>(() => CreditAudit.CheckShadow(step, altered));
            Assert.Throws<InvalidDataException>(() => credit.Push(before, altered));
        }
    }
}
