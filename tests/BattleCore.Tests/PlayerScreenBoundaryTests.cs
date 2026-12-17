using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class PlayerScreenBoundaryTests
{
    private const double Aspect = 16d / 9;

    [Fact]
    public void WingFollowHalvesRemainingTravelInOneReferenceTick()
    {
        var camera = new PlayerCameraMotion();
        var start = camera.ResolveFrame(-235, 235, -75, 75, -70, 70, Aspect, true, 0);
        var step = camera.ResolveFrame(-235, 235, -75, 75, -50, 90, Aspect, true, 1d / 35);
        Assert.Equal(10d, step.CenterX, 7);
        Assert.Equal(start.Width, step.Width);
        Assert.Equal(step, camera.ResolveFrame(-235, 235, -75, 75, 65, 185, Aspect, true, 0));
    }

    [Theory]
    [InlineData(35, -1)]
    [InlineData(60, 1)]
    [InlineData(165, -1)]
    public void FullSeparatedPairCanTravelTogetherWithoutLosingARearFoot(int hz, int sign)
    {
        var camera = new PlayerCameraMotion();
        for (int i = 0; i <= hz; i++)
        {
            double mid = sign * 50d * i / hz;
            var frame = camera.ResolveFrame(-235, 235, -75, 75, mid - 183.13, mid + 183.13,
                Aspect, true, 1d / hz);
            Assert.Equal(442.26, frame.Width, 7);
            Assert.Equal(mid, frame.CenterX, 7);
            Assert.True(mid - 183.13 - 36 >= frame.CenterX - frame.Width / 2);
            Assert.True(mid + 183.13 + 36 <= frame.CenterX + frame.Width / 2);
        }
    }

    private static StageDefinition Scrolling() => StageDefinition.CreatePlayerArena(-235, 235, 60, true);

    [Theory]
    [InlineData(235, 75)]
    [InlineData(285, 125)]
    [InlineData(310, 150)]
    [InlineData(340, 180)]
    [InlineData(380, 220)]
    public void ScreenLimitsMatchEveryShippedScrollingSpanWithoutChangingTheStage(int wall, int track)
    {
        var stage = StageDefinition.CreatePlayerArena(-wall, wall, 60, true);
        var lens = new PlayerCameraMotion().ResolveFrame(-wall, wall, -track, track, -70, 70, Aspect, true, 0);
        Assert.Equal((FixedPoint)(-wall), stage.MinX);
        Assert.Equal((FixedPoint)wall, stage.MaxX);
        Assert.InRange(lens.Width - 76 - stage.MaximumFighterSeparation!.Value.ToDouble(), -1e-9, 1.0 / 65536);
        Assert.Null(StageDefinition.CreatePlayerArena(-190, 190, 60, false).MaximumFighterSeparation);
        Assert.Null(new StageDefinition(-wall, wall, 0, 60).MaximumFighterSeparation);
    }

    [Theory]
    [InlineData(0, -200, 1, 220)]
    [InlineData(-180, 180, -190, 191)]
    [InlineData(-100, 235, -145, 235)]
    [InlineData(-235, 100, -235, 144)]
    [InlineData(-100, 100, 220, -235)]
    public void RejectedOutwardTravelIsIndependentOfSeatOrderAndFacing(int a, int b, int x, int y)
    {
        var stage = Scrolling();
        var move = stage.LimitScreenTravel(a, b, x, y);
        var swap = stage.LimitScreenTravel(b, a, y, x);
        var mirror = stage.LimitScreenTravel(-a, -b, -x, -y);
        Assert.Equal((move.Second, move.First), swap);
        Assert.Equal((-move.First, -move.Second), mirror);
        Assert.True(Math.Abs((move.Second - move.First).RawValue) <= stage.MaximumFighterSeparation!.Value.RawValue);
        if (a == x) Assert.Equal((FixedPoint)a, move.First);
        if (b == y) Assert.Equal((FixedPoint)b, move.Second);
        Assert.Equal(x < y, move.First < move.Second);
    }

    [Fact]
    public void AtScreenEdgeCommonTravelRemainsLegalButRetreatCannotDragAnIdleOpponent()
    {
        var stage = Scrolling();
        var limit = stage.MaximumFighterSeparation!.Value;
        FixedPoint a = -175, b = a + limit;
        Assert.Equal((a, b), stage.LimitScreenTravel(a, b, a - 6, b));
        Assert.Equal((a, b), stage.LimitScreenTravel(a, b, a, b + 8));
        Assert.Equal((a, b), stage.LimitScreenTravel(a, b, a - 4, b + 5));
        Assert.Equal((a + 6, b + 6), stage.LimitScreenTravel(a, b, a + 6, b + 6));
        Assert.Equal((a + 4, b + 4), stage.LimitScreenTravel(a, b, a + 4, b + 9));
        Assert.Equal((a + 4, b - 4), stage.LimitScreenTravel(a, b, a + 4, b - 4));
        Assert.Equal((b, a), stage.LimitScreenTravel(a, b, b, a));
    }

    [Theory]
    [InlineData(-235, 195, -40)]
    [InlineData(-195, 235, 40)]
    [InlineData(-235, 235, 0)]
    public void IllegalLegacySpreadReturnsToViewBeforeNextCombatStep(int x1, int x2, int oldMidpoint)
    {
        var stage = Scrolling();
        var simulation = new BattleSimulation(stage: stage);
        var before = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, x1, Facing.Right),
            FighterState.Create(1, 1000, x2, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
        var after = simulation.Step(before, FrameInput.Empty(0)).State;
        double left = after.Fighter(0).PositionX.ToDouble(), right = after.Fighter(1).PositionX.ToDouble();
        var frame = new PlayerCameraMotion().ResolveFrame(-235, 235, -75, 75, left, right,
            Aspect, true, 1d / 165, snap: true, presentedMidpoint: oldMidpoint);
        Assert.Equal(442.26, frame.Width, 7);
        Assert.True(left - 38 >= frame.CenterX - frame.Width / 2 - 1e-6);
        Assert.True(right + 38 <= frame.CenterX + frame.Width / 2 + 1e-6);
        Assert.Equal((FixedPoint)x1, before.Fighter(0).PositionX);
        Assert.Equal((FixedPoint)x2, before.Fighter(1).PositionX);
    }

    [Fact]
    public void AirKnockbackStopsAtScreenEdgeWithoutDraggingARivalOrCancellingTheFall()
    {
        var stage = Scrolling();
        var sim = new BattleSimulation(stage: stage);
        var before = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -180, Facing.Right) with
            {
                LogicState = FighterLogicState.AirHitstun, PositionY = 24,
                VelocityX = -16, VelocityY = 3, LandingKnockdownFrames = 8, LandingWakeupFrames = 5,
            },
            FighterState.Create(1, 1000, 180, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
        var after = sim.Step(before, FrameInput.Empty(0)).State;
        Assert.Equal(stage.MaximumFighterSeparation!.Value, after.Fighter(1).PositionX - after.Fighter(0).PositionX);
        Assert.Equal((FixedPoint)180, after.Fighter(1).PositionX);
        Assert.True(after.Fighter(0).PositionY > before.Fighter(0).PositionY);
    }

    [Fact]
    public void RealMovementCanStillReachEitherWallAndReplaysFromASaturatedSnapshot()
    {
        var stage = Scrolling();
        var sim = new BattleSimulation(stage: stage);
        var state = BattleState.CreateDefault();
        var camera = new PlayerCameraMotion();
        BattleState? replay = null;
        bool reachedLeft = false, reachedRight = false;
        for (int frame = 0; frame < 800; frame++)
        {
            var p1 = frame < 180 || frame >= 430 ? InputBits.Left : InputBits.Right;
            var p2 = frame < 430 ? InputBits.Right : InputBits.Left;
            var input = new FrameInput(frame, p1, p2);
            if (frame == 160) replay = state;
            state = sim.Step(state, input).State;
            if (replay != null)
            {
                replay = sim.Step(replay, input).State;
                Assert.Equal(state.Fighter(0), replay.Fighter(0));
                Assert.Equal(state.Fighter(1), replay.Fighter(1));
            }
            FixedPoint a = state.Fighter(0).PositionX, b = state.Fighter(1).PositionX;
            if (frame == 160) Assert.InRange((b - a).ToDouble(), 366.25995, 366.26);
            var lens = camera.ResolveFrame(-235, 235, -75, 75, a.ToDouble(), b.ToDouble(), Aspect, true, 1d / 60);
            Assert.Equal(442.26, lens.Width, 7);
            Assert.True(a.ToDouble() - 38 >= lens.CenterX - lens.Width / 2 - 1e-6);
            Assert.True(b.ToDouble() + 38 <= lens.CenterX + lens.Width / 2 + 1e-6);
            reachedLeft |= a == stage.MinX;
            reachedRight |= b == stage.MaxX;
        }
        Assert.True(reachedLeft && reachedRight);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void ThrowPushStopsAtScreenBoundaryInEitherDirection(int sign)
    {
        var stage = Scrolling();
        var fighter = new FighterDefinition("Test",
            [new CommandDefinition("5D", [], InputBits.HeavyKick)],
            [new MoveDefinition("Grab", "5D", 2, 3, 4,
                throws: [new ThrowDefinition("Throw", range: 100, damage: 60, knockdownFrames: 12,
                    wakeupFrames: 8, pushDistance: 300, hitstopFrames: 0, techable: false)])]);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter), stage);
        var state = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -180 * sign, sign > 0 ? Facing.Right : Facing.Left),
            FighterState.Create(1, 1000, -100 * sign, sign > 0 ? Facing.Left : Facing.Right),
        }, BattleState.CreateDefault().StateVersion);
        for (int i = 0; i < 3; i++)
            state = sim.Step(state, new FrameInput(i, i == 0 ? InputBits.HeavyKick : InputBits.None, InputBits.None)).State;
        Assert.Equal((FixedPoint)(-180 * sign), state.Fighter(0).PositionX);
        Assert.Equal(stage.MaximumFighterSeparation!.Value, (state.Fighter(1).PositionX - state.Fighter(0).PositionX) * sign);
        Assert.Equal(940, state.Fighter(1).Health);
    }
}
