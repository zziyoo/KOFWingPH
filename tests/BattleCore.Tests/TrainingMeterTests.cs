using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class TrainingMeterTests
{
    private sealed class Practice
    {
        private readonly FightRoster _roster;
        private readonly BattleSimulation _simulation;
        public readonly TrainingMeterHistory Meter = new();
        public BattleState State { get; private set; }

        public Practice(MoveDefinition action, MoveDefinition? follow = null, int separation = 62)
        {
            var moves = follow is null ? new[] { action } : new[] { action, follow };
            var fighter = new FighterDefinition("Test", moves.Select(m => new CommandDefinition(m.CommandId, [],
                m == action ? InputBits.LightPunch : InputBits.HeavyPunch)).ToArray(), moves);
            _roster = new FightRoster(fighter, fighter);
            _simulation = new BattleSimulation(_roster);
            State = new BattleState(30, [FighterState.Create(0, 1000, -separation / 2, Facing.Right),
                FighterState.Create(1, 1000, separation / 2, Facing.Left)], BattleState.CurrentStateVersion);
        }

        public MeterFrame Tick(InputBits p1 = 0, InputBits p2 = 0)
        {
            var step = _simulation.Step(State, new FrameInput(State.Frame, p1, p2));
            var observed = new PresentationFrame(1, State.Frame, State, step.State, step.Events);
            Meter.Observe(observed, _roster);
            Meter.Observe(observed, _roster); // presenting a committed frame again must not extend the graph
            State = step.State;
            return Meter.Latest;
        }
    }

    private static AttackDefinition Strike(int start = 0, int end = int.MaxValue, int group = 0, int stop = 0,
        HitDefExecution? retained = null) => new(40, 40, 70, 100, start, end, damage: 12,
            hitstunFrames: 10, blockstunFrames: 4, contactGroup: group, hitstopFrames: stop, retainedHitDef: retained);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContactAndHitPauseUseDifferentCommitsAndAdvantageUsesBothActualReturns(bool guard)
    {
        var practice = new Practice(new("punch", "A", 2, 2, 3, attacks: [Strike(stop: 2)]));
        var block = guard ? InputBits.Right : InputBits.None;
        Assert.Equal(MeterPhase.Startup, practice.Tick(InputBits.LightPunch, block).P1.Phase);
        Assert.Equal(2, practice.Tick(p2: block).P1.Run);
        var impact = practice.Tick(p2: block);
        Assert.True(impact.P1.Has(MeterMark.Contact));
        Assert.Equal(MeterPhase.Active, impact.P1.Phase);
        Assert.Equal(guard ? MeterPhase.Block : MeterPhase.Hit, impact.P2.Phase);
        Assert.False(impact.P2.Frozen);
        Assert.Null(practice.Meter.AdvantageP1);
        for (int i = 1; i <= 2; i++)
        {
            var pause = practice.Tick();
            Assert.True(pause.P1.Has(MeterMark.HitPause));
            Assert.True(pause.P2.Has(MeterMark.HitPause));
            Assert.Equal(i, pause.P1.Run);
        }
        int? first = null, second = null;
        for (int i = 0; i < 15; i++)
        {
            var frame = practice.Tick();
            Assert.False(frame.P1.Frozen);
            if (practice.State.Fighter(0).LogicState == FighterLogicState.Standing) first ??= frame.Frame;
            if (practice.State.Fighter(1).LogicState == FighterLogicState.Standing) second ??= frame.Frame;
        }
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(second - first, practice.Meter.AdvantageP1);
        Assert.Equal(20, practice.Meter.Count);
    }

    [Fact]
    public void DelayedHitDefAndConsumedGroupsDoNotPaintTheWholeActiveState()
    {
        var practice = new Practice(new("double", "A", 1, 7, 2, attacks:
            [Strike(0, 3, 1, retained: new("late", [3])), Strike(5, 6, 2)]));
        practice.Tick(InputBits.LightPunch);
        var frames = Enumerable.Range(0, 7).Select(_ => practice.Tick()).ToArray();
        Assert.Equal(new[] { 33, 36 }, frames.Where(x => x.P1.Phase == MeterPhase.Active).Select(x => x.Frame));
        Assert.Equal(new[] { 33, 36 }, frames.Where(x => x.P1.Has(MeterMark.Contact)).Select(x => x.Frame));
        Assert.Equal(MeterPhase.Recovery, frames[3].P1.Phase);
        for (int i = 0; i < 15; i++) practice.Tick();
        Assert.Equal(10 - 4, practice.Meter.AdvantageP1);
    }

    [Fact]
    public void ProjectileContactSurvivesRemovalWithoutExtendingOwnerRecovery()
    {
        var practice = new Practice(new("wave", "A", 1, 1, 1,
            projectiles: [new("ball", new AttackDefinition(0, 36, 5, 12, hitstunFrames: 8), 8)]), separation: 160);
        practice.Tick(InputBits.LightPunch);
        Assert.Equal(MeterPhase.Active, practice.Tick().P1.Phase);
        var flight = Enumerable.Range(0, 30).Select(_ => practice.Tick()).ToArray();
        Assert.Contains(flight, x => x.P1.Has(MeterMark.Projectile) && x.P1.Phase == MeterPhase.Ready);
        var impact = Assert.Single(flight, x => x.P1.Has(MeterMark.Contact));
        Assert.Equal(MeterPhase.Ready, impact.P1.Phase);
        Assert.True(impact.P1.Has(MeterMark.Projectile));
        Assert.Equal(MeterPhase.Hit, impact.P2.Phase);
        Assert.Equal(8, practice.Meter.AdvantageP1);
        Assert.False(practice.Meter.Latest.P1.Has(MeterMark.Projectile));
    }

    [Fact]
    public void RejectedShotAtEntityCapIsNotAnotherActiveFrame()
    {
        var practice = new Practice(new("wave", "A", 1, 1, 1,
            projectiles: [new("ball", new AttackDefinition(0, 36, 5, 12), 1, maxAlive: 1)]), separation: 160);
        practice.Tick(InputBits.LightPunch);
        Assert.Equal(MeterPhase.Active, practice.Tick().P1.Phase);
        practice.Tick();
        practice.Tick();
        practice.Tick(InputBits.LightPunch);
        var retry = practice.Tick().P1;
        Assert.Equal(1, practice.State.Fighter(0).ProjectileSpawnMask);
        Assert.Single(practice.State.Projectiles);
        Assert.True(retry.Has(MeterMark.Projectile));
        Assert.NotEqual(MeterPhase.Active, retry.Phase);
    }

    [Fact]
    public void ActualCancelIsMarkedOnItsSourceTickAndAbandonsPendingAdvantage()
    {
        var practice = new Practice(new("source", "A", 1, 3, 3, attacks: [Strike()],
            cancels: [new("target", 2, 2, requiresHitConfirm: true)]), new("target", "C", 1, 2, 1));
        practice.Tick(InputBits.LightPunch);
        Assert.False(practice.Tick().P1.Has(MeterMark.Cancel));
        var frame = practice.Tick(InputBits.HeavyPunch);
        Assert.Equal("target", practice.State.Fighter(0).MoveId);
        Assert.True(frame.P1.Has(MeterMark.Cancel));
        Assert.Equal(MeterPhase.Startup, frame.P1.Phase);
        for (int i = 0; i < 15; i++) practice.Tick();
        Assert.False(practice.Meter.Measuring);
        Assert.Null(practice.Meter.AdvantageP1);
    }

    [Fact]
    public void SuperPauseMarksOnlyFrozenSeatsAndInvulnerabilityUsesTheMoveClock()
    {
        var practice = new Practice(new("super", "A", 6, 1, 1, superPause: new(3, 1), invulnerableFrames: 2));
        var start = practice.Tick(InputBits.LightPunch);
        Assert.True(start.P1.Has(MeterMark.Invulnerable));
        Assert.False(start.P2.Frozen);
        var free = practice.Tick();
        Assert.False(free.P1.Frozen);
        Assert.True(free.P2.Has(MeterMark.WorldPause));
        for (int i = 0; i < 2; i++)
        {
            var stopped = practice.Tick();
            Assert.True(stopped.P1.Has(MeterMark.WorldPause));
            Assert.True(stopped.P1.Has(MeterMark.Invulnerable));
            Assert.True(stopped.P2.Has(MeterMark.WorldPause));
        }
        var resumed = practice.Tick();
        Assert.False(resumed.P1.Has(MeterMark.Invulnerable));
        Assert.False(resumed.P2.Frozen);
    }

    [Fact]
    public void HistoryIsBoundedAndResetCannotCarryFramesIntoAnotherPractice()
    {
        var practice = new Practice(new("idle", "A", 1, 2, 3));
        for (int i = 0; i < 300; i++) practice.Tick();
        Assert.Equal(300, practice.Meter.Latest.P1.Run);
        Assert.Equal(329, practice.Meter.Latest.Frame);
        Assert.Equal(160, practice.Meter.Count);
        Assert.Equal(170, practice.Meter.FromEnd(159).Frame);
        practice.Meter.Reset();
        Assert.Equal(0, practice.Meter.Count);
        Assert.Equal(1, practice.Tick().P2.Run);
    }

    [Fact]
    public void SameMoveStartupCancelStartsANewRunOnlyForTheAttackingSeat()
    {
        var practice = new Practice(new("source", "A", 5, 1, 2,
            cancels: [new("source", 2, 2, MoveCancelPhases.Startup, allowWhiff: true, allowSameMove: true)]));
        practice.Tick(InputBits.LightPunch);
        Assert.Equal(2, practice.Tick().P1.Run);
        var transition = practice.Tick(InputBits.LightPunch);
        Assert.Equal("source", practice.State.Fighter(0).MoveId);
        Assert.Equal(transition.Frame, practice.State.Fighter(0).MoveStartedFrame);
        Assert.True(transition.P1.Has(MeterMark.Cancel));
        Assert.Equal(MeterPhase.Startup, transition.P1.Phase);
        Assert.Equal(1, transition.P1.Run);
        Assert.Equal(3, transition.P2.Run);
        Assert.Equal(2, practice.Tick().P1.Run);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ImmediateJumpOnFirstFreeTickDoesNotDelayFrameAdvantage(int jumper)
    {
        var practice = new Practice(new("punch", "A", 1, 2, 3, attacks: [Strike()]));
        practice.Tick(InputBits.LightPunch);
        var impact = practice.Tick();
        Assert.True(impact.P1.Has(MeterMark.Contact));
        int? takeoff = null;
        for (int i = 1; i <= 10; ++i)
        {
            var frame = practice.Tick(jumper == 0 ? InputBits.Up : 0, jumper == 1 ? InputBits.Up : 0);
            if (practice.State.Fighter(jumper).LogicState == FighterLogicState.PreJump)
                takeoff ??= frame.Frame;
        }
        Assert.Equal(impact.Frame + (jumper == 0 ? 5 : 10), takeoff);
        Assert.Equal(5, practice.Meter.AdvantageP1);
    }

    [Fact]
    public void TechableGrabHasOneCaptureTickThenBothActionClocksFreezeUntilSettlement()
    {
        var practice = new Practice(new("grab", "A", 1, 2, 4, throws: [new("hold", 70)]));
        practice.Tick(InputBits.LightPunch);
        var capture = practice.Tick();
        Assert.NotNull(practice.State.PendingThrow);
        Assert.Equal(MeterPhase.Active, capture.P1.Phase);
        Assert.False(capture.P1.Frozen || capture.P1.Has(MeterMark.Contact));
        int elapsed = practice.State.Fighter(0).MoveElapsedFrames;
        for (int i = 1; i <= 2; ++i)
        {
            var held = practice.Tick();
            Assert.Equal(elapsed, practice.State.Fighter(0).MoveElapsedFrames);
            Assert.True(held.P1.Frozen && held.P2.Frozen);
            Assert.Equal(i, held.P1.Run);
            Assert.Equal(i == 2, held.P1.Has(MeterMark.Contact));
        }
        Assert.Null(practice.State.PendingThrow);
        var resumed = practice.Tick();
        Assert.False(resumed.P1.Frozen || resumed.P2.Frozen);
        Assert.Equal(MeterPhase.Recovery, resumed.P1.Phase);
    }
}
