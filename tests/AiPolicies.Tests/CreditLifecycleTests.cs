using NewKOF.AiExchange;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.AiPolicies.Tests.CreditBoundaryTests;

namespace NewKOF.AiPolicies.Tests;

public sealed class CreditLifecycleTests
{
    private const InputBits Fire = InputBits.LightKick;

    private sealed class World
    {
        public BattleState State = BattleState.CreateDefault();
        public readonly CreditRound Audit = new(KaiMirror());
        public readonly BattleSimulation Core = new(KaiMirror());

        public BattleStepResult Tick(InputBits left = 0, InputBits right = 0)
        {
            var next = Core.Step(State, new(State.Frame, left, right));
            Audit.Push(State, next);
            State = next.State;
            return next;
        }

        public void Birth(bool both = false)
        {
            Tick();
            Tick(Fire, both ? Fire : 0);
            while (State.Frame < 18 && State.Projectiles.Count == 0) Tick();
            Assert.Equal(both ? 2 : 1, State.Projectiles.Count);
        }

        public void Reposition(Func<ProjectileState, ProjectileState> update) =>
            State = new(State.Frame, State.Fighters, State.StateVersion,
                projectiles: State.Projectiles.Select(update).ToArray(), nextProjectileId: State.NextProjectileId);
    }

    [Fact]
    public void ReplacementDuringHitIsInvisibleToCountsButBindsBothIds()
    {
        var probe = new World();
        probe.Birth();
        int birth = probe.State.Frame;
        while (probe.State.Frame < 100 && probe.State.Projectiles.Count > 0) probe.Tick();
        int press = 1 + probe.State.Frame - birth;
        var w = new World();
        while (w.State.Frame < 100)
        {
            int f = w.State.Frame;
            var before = w.State;
            var step = w.Tick(f == 1 || f == press ? Fire : 0);
            if (w.State.Frame != probe.State.Frame) continue;
            int oldId = Assert.Single(before.Projectiles).ProjectileId;
            Assert.NotEqual(oldId, Assert.Single(w.State.Projectiles).ProjectileId);
            Assert.Equal(oldId, Assert.Single(step.ContactBoxes).ProjectileId);
        }
        Assert.Equal(1, w.Audit.Replacements);
        Assert.Equal(2, w.Audit.Seats[0].BoundBirths);
        Assert.Equal(2, w.Audit.Seats[0].ProjectileHits);
        Assert.Equal(80, w.Audit.Seats[0].ProjectileDamage);
        Assert.Empty(w.Audit.Flags);
    }

    [Fact]
    public void BothShotsClashAndRestoredAnchorPairMustMatch()
    {
        var w = new World();
        w.Birth(both: true);
        while (w.State.Frame < 60 && w.State.Projectiles.Count > 0)
        {
            var before = w.State;
            var step = w.Tick();
            if (!step.Events.Any(e => e.Type == BattleEventType.ProjectileClash)) continue;
            var replay = w.Core.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(before)), step.Input);
            CreditAudit.CheckShadow(step, replay);
            Assert.Single(step.EventAnchors);
            var missing = new BattleStepResult(step.FrameBefore, step.FrameAfter, step.Input, step.State,
                events: step.Events, contactBoxes: step.ContactBoxes);
            Assert.Throws<InvalidDataException>(() => CreditAudit.CheckShadow(step, missing));
            Assert.Throws<InvalidDataException>(() => w.Audit.Push(before, replay));
        }
        Assert.Equal(1, w.Audit.Clashes);
        Assert.Empty(w.Audit.Flags);
        Assert.All(w.Audit.Seats, s => Assert.Equal((1, 0), (s.BoundBirths, s.Dealt)));
    }

    [Fact]
    public void SyntheticCrossingShotsSettleBothSeatsOnTheSameTick()
    {
        var w = new World();
        w.Birth(both: true);
        // Synthetic positions after crossing. The actual core computes both contacts and HP.
        w.Reposition(p => p with { PositionX = w.State.Fighter(1 - p.OwnerFighterId).PositionX - p.VelocityX });
        var step = w.Tick();
        Assert.Equal(2, step.Events.Count(e => e.Type == BattleEventType.ProjectileHit));
        Assert.Equal(2, step.ContactBoxes.Select(b => b.ProjectileId).Distinct().Count());
        Assert.All(w.Audit.Seats, s => Assert.Equal((40, 40), (s.Dealt, s.ProjectileDamage)));
        Assert.Empty(w.Audit.Flags);
        var missing = new BattleStepResult(step.FrameBefore, step.FrameAfter, step.Input, step.State,
            events: step.Events, eventAnchors: step.EventAnchors);
        Assert.Throws<InvalidDataException>(() => CreditAudit.CheckShadow(step, missing));
    }

    [Fact]
    public void SyntheticOwnershipChangeNeverPaysTheOriginalCasterOrTheNewOwner()
    {
        var w = new World();
        w.Birth();
        w.Reposition(p => p with
        {
            OwnerFighterId = 1, DefinitionOwnerFighterId = 0, ReflectionCount = 1,
            VelocityX = -p.VelocityX, PositionX = w.State.Fighter(0).PositionX + p.VelocityX
        });
        var step = w.Tick();
        Assert.Equal(1, Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileHit).SourceFighterId);
        Assert.Equal(40, w.Audit.Seats[1].UnresolvedDamage);
        Assert.All(w.Audit.Seats, s => Assert.Equal(0, s.MoveDamage));
        Assert.Contains("untrustedEntity", w.Audit.Flags.Keys);
    }

    [Fact]
    public void ExpiryRejectedSecondSpawnAndStageExitAreNotHits()
    {
        var w = new World();
        w.State = new(0, [FighterState.Create(0, 1000, -580, Facing.Right),
            FighterState.Create(1, 1000, 580, Facing.Left)], BattleState.CurrentStateVersion);
        w.Birth();
        while (w.State.Frame < 110) w.Tick(w.State.Frame == 30 ? Fire : 0);
        var seat = w.Audit.Seats[0];
        Assert.Equal((2, 1, 1, 0), (seat.Starts, seat.Births, seat.Expired, seat.Dealt));
        Assert.Empty(w.Audit.Flags);

        var miss = new World();
        miss.Birth();
        miss.Reposition(p => p with { PositionX = FixedPoint.FromInt(639) });
        miss.Tick();
        Assert.Equal((1, 0), (miss.Audit.Seats[0].OutOfBounds, miss.Audit.Seats[0].Dealt));
        Assert.Empty(miss.Audit.Flags);
    }

    [Fact]
    public void GuardStunIsNotDamageAndKoCreditsOnlyRemainingHp()
    {
        var guard = new World();
        guard.Birth();
        while (guard.State.Frame < 80 && guard.State.Projectiles.Count > 0)
            guard.Tick(0, InputBits.Down | InputBits.Right);
        Assert.Equal((1, 0), (guard.Audit.Seats[0].ProjectileGuards, guard.Audit.Seats[0].Dealt));
        var ko = new World();
        ko.State = new(0, [ko.State.Fighter(0), ko.State.Fighter(1) with { Health = 7 }],
            BattleState.CurrentStateVersion);
        ko.Birth();
        while (ko.State.Frame < 80 && ko.State.Projectiles.Count > 0) ko.Tick();
        Assert.Equal((7, 7), (ko.Audit.Seats[0].Dealt, ko.Audit.Seats[0].ProjectileDamage));
        Assert.Empty(ko.Audit.Flags);
    }

    [Fact]
    public void SupersededHitIsNotCreditedAfterRestoringAndCorrectingGuard()
    {
        var w = new World();
        w.Birth();
        byte[] snapshot = BattleCheckpoint.Write(w.State);
        var speculative = BattleCheckpoint.Read(snapshot);
        while (speculative.Frame < 80 && speculative.Projectiles.Count > 0)
            speculative = w.Core.Step(speculative, new(speculative.Frame, 0, 0)).State;
        Assert.Equal(960, speculative.Fighter(1).Health);

        // The only suffix submitted to the ledger is the corrected, committed one.
        w.State = BattleCheckpoint.Read(snapshot);
        while (w.State.Frame < 80 && w.State.Projectiles.Count > 0)
            w.Tick(0, InputBits.Down | InputBits.Right);
        Assert.Equal(1000, w.State.Fighter(1).Health);
        var seat = w.Audit.Seats[0];
        Assert.Equal((1, 1, 0, 0), (seat.Births, seat.ProjectileGuards, seat.ProjectileHits, seat.MoveDamage));
    }

    private sealed class Script : IInputSource
    {
        public FrameInput Prepare(int frame) => new(frame, frame == 1 ? Fire : 0, 0);
        public void Commit(FrameInput input) { }
    }

    [Fact]
    public void RoundResetReusesIdsButOldCommittedFileDoesNotInventPolicyBlocks()
    {
        var game = Exchange.Capture(new Duel("Kai", "Kai", 5), _ => new Script());
        var report = CreditAudit.Read(game.Encode());
        Assert.Equal(2, report.Rounds);
        Assert.True(report.InFlightRestores >= 2);
        var seat = report.Seats[0];
        Assert.Equal((2, 80, 80, 0), (seat.BoundBirths, seat.MoveDamage, seat.CommandDamage, seat.BlockDamage));
        Assert.Empty(report.Flags);
        Assert.Throws<InvalidDataException>(() => BlockTrace.Replay(EdgePlan.Lesson(0, "Kai", 0),
            new EdgeModel(), 45, 1, game.Reinforcement(0).Take(300)));
    }
}
