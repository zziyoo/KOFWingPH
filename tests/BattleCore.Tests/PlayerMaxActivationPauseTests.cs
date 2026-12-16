using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class PlayerMaxActivationPauseTests
{
    private const string Burst = "TerryMaxActivate750";
    private const int FreezeTicks = 9;
    private const InputBits Abc = InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch;

    [Theory]
    [InlineData("default", 0)]
    [InlineData("mode2", 1)]
    public void StagePositionsProjectilesAndRoundTimerFreezeFromTheFirstBurstFrame(string mode, int seat)
    {
        FighterDefinition f = Profile(mode);
        var sim = new BattleSimulation(new FightRoster(f, f));
        BattleState state = Initial();
        FighterState[] fighters = state.Fighters.ToArray();
        int other = 1 - seat;
        fighters[other] = fighters[other] with { LogicState = FighterLogicState.Airborne,
            JumpKind = JumpKind.HighJump, PositionY = FixedPoint.FromInt(55),
            VelocityX = FixedPoint.FromInt(3), VelocityY = FixedPoint.FromInt(-4) };
        var wave = f.FindMoveById(Wave(mode))!;
        var projectile = Assert.Single(wave.Projectiles);
        var entity = new ProjectileState(1, other, projectile.ProjectileTypeId, wave.MoveId,
            FixedPoint.FromInt(seat == 0 ? 30 : -30), FixedPoint.Zero, FixedPoint.FromInt(seat == 0 ? -4 : 4),
            FixedPoint.Zero, projectile.LifetimeFrames, fighters[other].Facing);
        state = new BattleState(state.Frame, fighters, state.StateVersion,
            projectiles: new[] { entity }, nextProjectileId: 2, roundTimerRemainingFrames: 5);
        for (int tick = 0; tick < FreezeTicks; tick++)
        {
            var result = sim.Step(state, Input(state.Frame, seat, tick == 0 ? Abc : InputBits.None));
            state = result.State;
            Assert.Equal(5, state.RoundTimerRemainingFrames);
            Assert.Equal(entity, Assert.Single(state.Projectiles));
            Assert.Equal(fighters[other].PositionX, state.Fighter(other).PositionX);
            Assert.Equal(fighters[other].PositionY, state.Fighter(other).PositionY);
            Assert.Equal(fighters[other].VelocityY, state.Fighter(other).VelocityY);
            Assert.Equal(Burst, state.Fighter(seat).MoveId);
            Assert.Equal(tick, state.Fighter(seat).MoveElapsedFrames);
            Assert.Equal(tick < 6 ? 2000 : 1000, state.Fighter(seat).Power);
            Assert.True(BattleSimulation.IsMoveInvulnerable(f, state.Fighter(seat), HitImmunity.All));
        }
        state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
        Assert.Equal(4, state.RoundTimerRemainingFrames);
        Assert.NotEqual(fighters[other].PositionY, state.Fighter(other).PositionY);
        Assert.NotEqual(entity, Assert.Single(state.Projectiles));
        Assert.False(BattleSimulation.IsMoveInvulnerable(f, state.Fighter(seat), HitImmunity.All));
        Assert.False(BattleSimulation.IsMaxActivationScreenFrozen(new FightRoster(f, f), state));
    }

    [Theory]
    [InlineData("default", 0, true)]
    [InlineData("mode2", 1, true)]
    [InlineData("default", 1, false)]
    [InlineData("mode2", 0, false)]
    public void ARealMotionCanCrossTheFreezeAndAnEarlyTapSurvivesUntilTheFirstLegalAction(
        string mode, int burstSeat, bool crossFromBefore)
    {
        FighterDefinition f = Profile(mode, optInWave: true);
        var sim = new BattleSimulation(new FightRoster(f, f));
        BattleState state = Initial();
        InputBits burstForward = burstSeat == 0 ? InputBits.Right : InputBits.Left;
        InputBits foeForward = burstSeat == 0 ? InputBits.Left : InputBits.Right;
        var events = new List<BattleEvent>();
        for (int tick = -3; tick <= 53; tick++)
        {
            InputBits self = tick switch
            {
                0 => Abc, 1 => InputBits.Down, 2 => InputBits.Down | burstForward,
                3 => burstForward | InputBits.LightPunch, _ => InputBits.None,
            };
            if (!crossFromBefore)
                self = tick switch { 0 => Abc, 2 => InputBits.LightKick, _ => InputBits.None };
            InputBits other = (tick - (crossFromBefore ? 0 : 3)) switch
            {
                -2 => InputBits.Down, -1 => InputBits.Down | foeForward,
                0 => foeForward | InputBits.LightPunch, _ => InputBits.None,
            };
            var result = sim.Step(state, Input(state.Frame, burstSeat, self, other));
            events.AddRange(result.Events);
            state = result.State;
        }
        var starts = events.Where(e => e.Type == BattleEventType.MoveStarted).ToArray();
        int begin = Assert.Single(starts, e => e.MoveId == Burst).Frame;
        BattleEvent enemy = Assert.Single(starts, e => e.SourceFighterId != burstSeat);
        Assert.Equal(Wave(mode), enemy.MoveId);
        Assert.Equal(begin + FreezeTicks, enemy.Frame);
        BattleEvent owner = Assert.Single(starts, e => e.SourceFighterId == burstSeat && e.MoveId != Burst);
        if (crossFromBefore) Assert.Equal(Wave(mode), owner.MoveId);
        else Assert.StartsWith("TerryStandLightKick", owner.MoveId);
        Assert.Equal(begin + 27, owner.Frame);
    }

    [Fact]
    public void ASecondActionAlreadyInStartupDoesNotResolveOrAgeOnTheOpeningFrame()
    {
        FighterDefinition f = Profile("default");
        var sim = new BattleSimulation(new FightRoster(f, f));
        MoveDefinition jab = f.FindMoveById("TerryStandLightPunch205")!;
        BattleState first = Initial();
        var close = first.Fighters.ToArray();
        close[0] = close[0] with { PositionX = FixedPoint.FromInt(-17) };
        close[1] = close[1] with { PositionX = FixedPoint.FromInt(17), MoveId = jab.MoveId,
            LogicState = FighterLogicState.Startup, MoveStartedFrame = first.Frame + 1 - jab.StartupFrames,
            MoveElapsedFrames = jab.StartupFrames - 1, PhaseRemainingFrames = 1 };
        first = new BattleState(first.Frame, close, first.StateVersion);
        BattleState state = first;
        for (int t = 0; t < FreezeTicks; t++)
        {
            var step = sim.Step(state, Input(state.Frame, 0, t == 0 ? Abc : InputBits.None));
            state = step.State;
            Assert.DoesNotContain(step.Events, e => e.Type is BattleEventType.AttackActive or BattleEventType.Hit);
            Assert.Equal(close[1].MoveElapsedFrames, state.Fighter(1).MoveElapsedFrames);
            Assert.Equal(1000, state.Fighter(0).Health);
        }
        var thawed = sim.Step(state, FrameInput.Empty(state.Frame));
        Assert.Contains(thawed.Events, e => e.Type == BattleEventType.AttackActive);
        Assert.Contains(thawed.Events, e => e.Type == BattleEventType.Hit && e.TargetFighterId == 0);
        var punished = thawed.State.Fighter(0);
        Assert.Equal(1015, punished.Power); // MAX still spends 1000; receiver gains 15 for the jab.
        Assert.Equal(1197, punished.MaxModeRemainingFrames);
        Assert.False(BattleSimulation.IsMoveInvulnerable(f, punished, HitImmunity.All));
        var next = sim.Step(thawed.State, FrameInput.Empty(thawed.State.Frame)).State.Fighter(0);
        Assert.Equal(1015, next.Power);
        Assert.Equal(1196, next.MaxModeRemainingFrames);
    }

    [Theory]
    [InlineData("default", 0)]
    [InlineData("mode2", 1)]
    public void AnAlreadyRecognizedButtonIsNotErasedByTheFirstFreezeFrame(string mode, int burstSeat)
    {
        FighterDefinition f = Profile(mode);
        var sim = new BattleSimulation(new FightRoster(f, f));
        BattleState state = Initial();
        int other = 1 - burstSeat;
        var original = state.Fighters.ToArray();
        original[other] = original[other] with { HitstopRemainingFrames = 1 };
        state = new BattleState(state.Frame, original, state.StateVersion);
        state = sim.Step(state, Input(state.Frame, burstSeat, InputBits.None, InputBits.HeavyKick)).State;
        Assert.Contains(state.Fighter(other).RecognitionState.Buffer, e => !e.Consumed && e.Match.CommandId == "5D");
        int begin = state.Frame;
        for (int t = 0; t < FreezeTicks; t++)
        {
            var step = sim.Step(state, Input(state.Frame, burstSeat, t == 0 ? Abc : InputBits.None));
            Assert.DoesNotContain(step.Events, e => e.Type == BattleEventType.MoveStarted && e.SourceFighterId == other);
            state = step.State;
        }
        var thawed = sim.Step(state, FrameInput.Empty(state.Frame));
        var started = Assert.Single(thawed.Events, e => e.Type == BattleEventType.MoveStarted && e.SourceFighterId == other);
        Assert.Equal(begin + FreezeTicks, started.Frame);
        Assert.StartsWith("TerryStandHeavyKick", started.MoveId);
    }

    [Fact]
    public void HeldAbcDoesNotAttackAndFreshPostFreezeInputWaitsForNaturalBurstRecovery()
    {
        FighterDefinition f = Profile("default");
        var sim = new BattleSimulation(new FightRoster(f, f));
        foreach (int press in new[] { 11, 17 })
        {
            BattleState state = Initial();
            List<BattleEvent> starts = new();
            for (int t = 0; t < 45; t++)
            {
                // Keeping B from ABC is not an edge. Fresh D after the freeze has no cut-in
                // credit: the old 16-tick lead expires, whereas the 10-tick lead fits.
                InputBits bits = t == press ? InputBits.HeavyKick : t switch
                {
                    0 => Abc, 1 or 2 or 3 => InputBits.LightKick, _ => InputBits.None
                };
                var step = sim.Step(state, Input(state.Frame, 0, bits));
                starts.AddRange(step.Events.Where(e => e.Type == BattleEventType.MoveStarted));
                state = step.State;
            }
            if (press == 11)
                Assert.Equal(Burst, Assert.Single(starts).MoveId);
            else
                Assert.Collection(starts,
                    start => { Assert.Equal(Burst, start.MoveId); Assert.Equal(100, start.Frame); },
                    start => { Assert.StartsWith("TerryStandHeavyKick", start.MoveId); Assert.Equal(127, start.Frame); });
            Assert.Equal(1000, state.Fighter(0).Power);
        }
    }

    [Fact]
    public void SimultaneousActivationNeverDoublesTheFreezeOrThePrice()
    {
        FighterDefinition f = Profile("default");
        var roster = new FightRoster(f, f);
        var sim = new BattleSimulation(roster);
        BattleState state = Initial();
        state = new BattleState(state.Frame, state.Fighters, state.StateVersion, roundTimerRemainingFrames: 300);
        for (int t = 0; t <= FreezeTicks; t++)
        {
            var step = sim.Step(state, t == 0 ? new FrameInput(state.Frame, Abc, Abc) : FrameInput.Empty(state.Frame));
            if (t == 0)
                Assert.Equal(new[] {0,1}, step.Events.Where(e => e.Type == BattleEventType.MoveStarted)
                    .Select(e => e.SourceFighterId));
            state = step.State;
            Assert.Equal(t < FreezeTicks, BattleSimulation.IsMaxActivationScreenFrozen(roster, state));
            Assert.Equal(t < FreezeTicks ? 300 : 299, state.RoundTimerRemainingFrames);
            foreach (FighterState fighter in state.Fighters)
            {
                Assert.Equal(Burst, fighter.MoveId);
                Assert.Equal(t, fighter.MoveElapsedFrames);
                Assert.Equal(t < 6 ? 2000 : 1000, fighter.Power);
                Assert.Equal(t < 6 ? 0 : 1200 - (t - 6), fighter.MaxModeRemainingFrames);
            }
        }
    }

    [Theory]
    [InlineData("default", 0)]
    [InlineData("mode2", 1)]
    public void TheOtherPlayerCanUseAStoredPressAfterItsPreExistingRecovery(string mode, int burstSeat)
    {
        FighterDefinition f = Profile(mode);
        var sim = new BattleSimulation(new FightRoster(f, f));
        BattleState first = Initial();
        int other = 1 - burstSeat;
        var fighters = first.Fighters.ToArray();
        MoveDefinition jab = f.FindMoveById("TerryStandLightPunch205")!;
        fighters[other] = fighters[other] with { MoveId = jab.MoveId, LogicState = FighterLogicState.Recovery,
            MoveStartedFrame = first.Frame-(jab.TotalFrames-8), MoveElapsedFrames = jab.TotalFrames-8,
            PhaseRemainingFrames = 8 };
        BattleState state = new BattleState(first.Frame, fighters, first.StateVersion);
        List<BattleEvent> starts = new();
        for (int t = 0; t < 29; t++)
        {
            var result = sim.Step(state, Input(state.Frame, burstSeat, t == 0 ? Abc : InputBits.None,
                t == 1 ? InputBits.HeavyKick : InputBits.None));
            state = result.State;
            starts.AddRange(result.Events.Where(e => e.Type == BattleEventType.MoveStarted && e.SourceFighterId == other));
        }
        BattleEvent started = Assert.Single(starts);
        Assert.StartsWith("TerryStandHeavyKick", started.MoveId);
        Assert.Equal(first.Frame+FreezeTicks+7, started.Frame);
    }

    private static BattleState Initial() => new(100, new[] {
        FighterState.Create(0, 1000, -125, Facing.Right) with { Power = 2000 },
        FighterState.Create(1, 1000, 125, Facing.Left) with { Power = 2000 },
    }, BattleState.CurrentStateVersion);

    private static FrameInput Input(int frame, int seat, InputBits own, InputBits other = InputBits.None) =>
        seat == 0 ? new FrameInput(frame, own, other) : new FrameInput(frame, other, own);

    private static string Wave(string mode) => mode == "default" ? "TerryPowerWave1000" : "TerryPowerWave1050";

    private static FighterDefinition Profile(string mode, bool optInWave = false)
    {
        string p = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "data", "characters", $"terry98-mvp-d-{mode}", $"{mode}.fighter.json"));
        return optInWave ? QueuedMoveFixture.Load(p, Wave(mode)) : FighterDataLoader.Load(File.ReadAllText(p), p);
    }
}
