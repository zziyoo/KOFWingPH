using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class HyperJumpAfterimageTests
{
    private static readonly AdvancedMovementDefinition Advanced = new(
        runForwardSpeed: FixedPoint.FromInt(4),
        runStartupFrames: 2, runStopFrames: 2, runMinimumFrames: 4,
        doubleTapWindowFrames: 10,
        backDashHorizontalSpeed: FixedPoint.FromInt(10),
        backDashVerticalSpeed: FixedPoint.FromInt(4),
        backDashGravity: FixedPoint.FromInt(1),
        backDashHorizontalRetention: FixedPoint.FromFraction(1, 2),
        backDashStartupFrames: 1, backDashLandingFrames: 2,
        downPrefixWindowFrames: 12,
        hyperJumpHorizontalMultiplier: FixedPoint.FromFraction(3, 2));

    private static FighterDefinition Fighter(string id) => new(
        id, Array.Empty<CommandDefinition>(), Array.Empty<MoveDefinition>(),
        movement: new MovementDefinition(
            walkForwardSpeed: FixedPoint.FromInt(2),
            walkBackwardSpeed: FixedPoint.FromInt(1),
            preJumpFrames: FixedPoint.FromInt(3),
            shortHopInitialVelocity: FixedPoint.FromInt(4),
            highJumpInitialVelocity: FixedPoint.FromInt(8),
            jumpGravity: FixedPoint.FromInt(1),
            horizontalJumpSpeed: FixedPoint.FromInt(2),
            advancedMovement: Advanced));

    private static InputBits Direction(Facing facing, bool forward)
    {
        bool right = facing == Facing.Right ? forward : !forward;
        return right ? InputBits.Right : InputBits.Left;
    }

    private static InputBits JumpInput(JumpKind kind, int tick, InputBits direction) => kind switch
    {
        JumpKind.HighJump => InputBits.Up | direction,
        JumpKind.ShortHop => tick == 0 ? InputBits.Up | direction : direction,
        JumpKind.HyperHop => tick == 0 ? InputBits.Down : tick == 1 ? InputBits.Up | direction : direction,
        JumpKind.SuperJump => tick == 0 ? InputBits.Down : InputBits.Up | direction,
        _ => InputBits.None,
    };

    [Theory]
    [InlineData(JumpKind.ShortHop, 0)]
    [InlineData(JumpKind.HighJump, 0)]
    [InlineData(JumpKind.HyperHop, 1)]
    [InlineData(JumpKind.HyperHop, -1)]
    [InlineData(JumpKind.SuperJump, 1)]
    [InlineData(JumpKind.SuperJump, -1)]
    public void OnlyHyperJumpsEmitAfterimages(JumpKind kind, int direction)
    {
        // Direction is applied relative to P1's right-facing start: +1 forward, -1 back.
        var sim = new BattleSimulation(new FightRoster(Fighter("P1"), Fighter("P2")));
        BattleState state = BattleState.CreateDefault();
        var controller = new HyperJumpAfterimageController();
        InputBits dir = direction > 0 ? InputBits.Right : InputBits.Left;
        int emitted = 0;
        bool sawAir = false;
        for (int tick = 0; tick <= 100; tick++)
        {
            InputBits input = tick >= 8 && tick < 60
                ? JumpInput(kind, tick - 8, dir) : InputBits.None;
            state = sim.Step(state, new FrameInput(state.Frame, input, InputBits.None)).State;
            FighterState p1 = state.Fighter(0);
            bool hyper = HyperJumpAfterimageController.IsHyperJump(p1);
            if (p1.LogicState == FighterLogicState.Airborne && p1.JumpKind == kind)
                sawAir = true;
            if (controller.ShouldSample(0, state.Frame, p1))
            {
                emitted++;
                Assert.True(hyper);
                controller.AddSample(0, state.Frame, p1.PositionX.ToDouble(), p1.PositionY.ToDouble(),
                    p1.Facing, p1.JumpKind, "jump_hop", state.Frame);
            }
        }
        Assert.True(sawAir, $"jump {kind} never reached Airborne");
        if (kind is JumpKind.HyperHop or JumpKind.SuperJump)
            Assert.True(emitted >= 2, $"expected a trail, got {emitted}");
        else
            Assert.Equal(0, emitted);
    }

    [Fact]
    public void GhostOpacitiesAre75_50_25ByRecencyAndLastTwelveFramesPerSample()
    {
        var controller = new HyperJumpAfterimageController();
        var first = controller.AddSample(0, 5, -10.25, 6, Facing.Right, JumpKind.HyperHop, "jump_hop", 3);
        Assert.Equal(1, controller.GhostCount);
        Assert.Equal(-10.25, first.PositionX);
        Assert.Equal(6, first.PositionY);
        Assert.Equal(Facing.Right, first.Facing);
        Assert.Equal(JumpKind.HyperHop, first.JumpKind);
        Assert.Equal("jump_hop", first.Clip);
        Assert.Equal(3, first.VisualFrame);
        Assert.Equal(0.75, controller.OpacityAt(0), 5);

        // A lone ghost stays at 75% until its own 12-frame lifetime ends (no linear fade).
        controller.Advance(6d / 60d);
        Assert.Equal(1, controller.GhostCount);
        Assert.Equal(0.75, controller.OpacityAt(0), 5);
        controller.Advance(5d / 60d);
        Assert.Equal(1, controller.GhostCount);
        Assert.Equal(0.75, controller.OpacityAt(0), 5);
        controller.Advance(1d / 60d);
        Assert.Equal(0, controller.GhostCount);

        // Indices are insertion order (oldest -> newest): newest 75%, middle 50%, oldest 25%.
        for (int i = 1; i <= 3; i++)
            controller.AddSample(0, 10 + i * 4, i, i, Facing.Right, JumpKind.HyperHop, "jump_hop", i);
        Assert.Equal(new[] { 0.25, 0.50, 0.75 },
            Enumerable.Range(0, 3).Select(i => controller.OpacityAt(i)).ToArray());
        controller.Advance(10d / 60d);
        Assert.Equal(new[] { 0.25, 0.50, 0.75 },
            Enumerable.Range(0, 3).Select(i => controller.OpacityAt(i)).ToArray());

        // Adding a fourth evicts only seat 0's oldest; the promoted ranks update immediately.
        controller.AddSample(0, 26, 4, 4, Facing.Left, JumpKind.SuperJump, "jump_hop", 4);
        Assert.Equal(3, controller.GhostCount);
        Assert.Equal(new[] { 2, 3, 4 }, Enumerable.Range(0, controller.GhostCount)
            .Select(i => controller.SampleAt(i).VisualFrame).ToArray());
        Assert.Equal(new[] { 0.25, 0.50, 0.75 },
            Enumerable.Range(0, 3).Select(i => controller.OpacityAt(i)).ToArray());
        Assert.All(Enumerable.Range(0, controller.GhostCount), i =>
            Assert.Equal(0, controller.SampleAt(i).Seat));

        // Seat 1 has its own rank ladder independent of seat 0.
        controller.AddSample(1, 20, 40, 5, Facing.Left, JumpKind.HyperHop, "jump_hop", 9);
        Assert.Equal(4, controller.GhostCount);
        Assert.Equal(0.75, controller.OpacityAt(3), 5);
        Assert.Equal(3, Enumerable.Range(0, controller.GhostCount).Count(i => controller.SampleAt(i).Seat == 0));

        controller.Advance(HyperJumpAfterimageController.LifetimeSeconds);
        Assert.Equal(0, controller.GhostCount);
    }

    [Theory]
    [InlineData(JumpKind.HyperHop, true)]
    [InlineData(JumpKind.SuperJump, true)]
    [InlineData(JumpKind.HighJump, false)]
    [InlineData(JumpKind.ShortHop, false)]
    public void AirAttackSamplingContinuesOnlyForHyperJumps(JumpKind kind, bool keepsEmitting)
    {
        var controller = new HyperJumpAfterimageController();
        FighterState air = FighterState.Create(0, 1000, 0, Facing.Right) with
        {
            LogicState = FighterLogicState.Airborne, PositionY = 40,
            JumpKind = kind, VelocityX = FixedPoint.Zero,
        };
        Assert.True(HyperJumpAfterimageController.IsHyperJump(air) == (kind is JumpKind.HyperHop or JumpKind.SuperJump));
        Assert.Equal(keepsEmitting, controller.ShouldSample(0, 10, air));
        if (keepsEmitting)
            controller.AddSample(0, 10, 0, 40, Facing.Right, kind, "jump_hop", 1);

        // Pressing any punch/kick switches Airborne -> AirAttack: trail must keep sampling.
        FighterState attack = air with
        {
            LogicState = FighterLogicState.AirAttack,
            MoveId = "TerryAirBlowback650",
            MoveStartedFrame = 12,
            PhaseRemainingFrames = 20,
        };
        Assert.False(controller.ShouldSample(0, 11, attack));
        Assert.False(controller.ShouldSample(0, 13, attack));
        Assert.Equal(keepsEmitting, controller.ShouldSample(0, 14, attack));

        if (keepsEmitting)
        {
            controller.AddSample(0, 14, 4, 38, Facing.Right, kind, "air_attack", 2);
            controller.AddSample(0, 18, 8, 36, Facing.Right, kind, "air_attack", 4);
            Assert.Equal(3, controller.GhostCount);
            Assert.Equal(new[] { 0.25, 0.50, 0.75 },
                Enumerable.Range(0, 3).Select(i => controller.OpacityAt(i)).ToArray());
        }
        else
        {
            Assert.Equal(0, controller.GhostCount);
        }

        // Landing or hitstop still stops emission immediately.
        Assert.False(controller.ShouldSample(0, 22, attack with { HitstopRemainingFrames = 3 }));
        Assert.False(controller.ShouldSample(0, 23, attack with { LogicState = FighterLogicState.Standing, PositionY = 0 }));
    }

    [Theory]
    [InlineData(JumpKind.HyperHop, true)]
    [InlineData(JumpKind.HyperHop, false)]
    [InlineData(JumpKind.SuperJump, true)]
    [InlineData(JumpKind.SuperJump, false)]
    public void BothSeatsAndBothHyperJumpDirectionsKeepIndependentTrails(JumpKind kind, bool forward)
    {
        var sim = new BattleSimulation(new FightRoster(Fighter("P1"), Fighter("P2")));
        BattleState state = BattleState.CreateDefault();
        var controller = new HyperJumpAfterimageController();
        int[] emitted = { 0, 0 };
        for (int tick = 0; tick <= 80; tick++)
        {
            int local = tick - 8;
            InputBits p1 = local is >= 0 and <= 40
                ? JumpInput(kind, local, Direction(Facing.Right, forward)) : InputBits.None;
            InputBits p2 = local is >= 0 and <= 40
                ? JumpInput(kind, local, Direction(Facing.Left, forward)) : InputBits.None;
            state = sim.Step(state, new FrameInput(state.Frame, p1, p2)).State;
            for (int seat = 0; seat < 2; seat++)
            {
                FighterState fighter = state.Fighter(seat);
                if (!controller.ShouldSample(seat, state.Frame, fighter))
                    continue;
                emitted[seat]++;
                controller.AddSample(seat, state.Frame, fighter.PositionX.ToDouble(), fighter.PositionY.ToDouble(),
                    fighter.Facing, fighter.JumpKind, "jump_hop", state.Frame);
                Assert.Equal(kind, fighter.JumpKind);
            }
            controller.Advance(1d / 60d);
            Assert.True(Enumerable.Range(0, controller.GhostCount).Count(i => controller.SampleAt(i).Seat == 0) <= 3);
            Assert.True(Enumerable.Range(0, controller.GhostCount).Count(i => controller.SampleAt(i).Seat == 1) <= 3);
        }
        Assert.True(emitted[0] >= 1);
        Assert.True(emitted[1] >= 1);
        // Samples keep the facing at sample time: P1 faces Right, P2 faces Left.
        for (int i = 0; i < controller.GhostCount; i++)
        {
            AfterimageSample sample = controller.SampleAt(i);
            Assert.Equal(sample.Seat == 0 ? Facing.Right : Facing.Left, sample.Facing);
        }
    }

    [Fact]
    public void FacingSwitchAndCameraMovementDoNotRewriteCapturedSamples()
    {
        var controller = new HyperJumpAfterimageController();
        var beforeSwitch = controller.AddSample(0, 10, -20, 8, Facing.Right, JumpKind.HyperHop, "jump_hop", 4);
        // A later jump after changing sides uses the new facing; earlier ghost stays untouched.
        controller.Advance(4d / 60d);
        var afterSwitch = controller.AddSample(0, 30, 35, 5, Facing.Left, JumpKind.SuperJump, "jump_hop", 2);
        Assert.Equal(Facing.Right, controller.SampleAt(0).Facing);
        Assert.Equal(beforeSwitch.PositionX, controller.SampleAt(0).PositionX);
        Assert.Equal(Facing.Left, controller.SampleAt(1).Facing);
        Assert.Equal(afterSwitch.PositionX, controller.SampleAt(1).PositionX);
        Assert.True(controller.OpacityAt(0) < controller.OpacityAt(1));

        // Move the follow camera while the ghost is alive; sampled coordinates stay absolute world positions.
        var camera = new NewKOF.PlayerCameraMotion();
        double lastCenter = camera.ResolveFrame(-235, 235, -75, 75, -40, 40, 16d / 9, true,
            1d / 60, snap: true).CenterX;
        for (int i = 0; i < 6; i++)
        {
            var frame = camera.ResolveFrame(-235, 235, -75, 75, -40 + i * 4, 40 + i * 4, 16d / 9, true, 1d / 60);
            lastCenter = frame.CenterX;
            controller.Advance(1d / 60d);
        }
        Assert.True(lastCenter > 0);
        Assert.Equal(2, controller.GhostCount);
        Assert.Equal(-20, controller.SampleAt(0).PositionX);
        Assert.Equal(Facing.Right, controller.SampleAt(0).Facing);
        Assert.Equal(35, controller.SampleAt(1).PositionX);
        Assert.Equal(5, controller.SampleAt(1).PositionY);
        Assert.Equal(Facing.Left, controller.SampleAt(1).Facing);
    }

    [Fact]
    public void ConsecutiveHyperJumpsStartFreshTrailsAndResetClearsEverything()
    {
        var sim = new BattleSimulation(new FightRoster(Fighter("P1"), Fighter("P2")));
        BattleState state = BattleState.CreateDefault();
        var controller = new HyperJumpAfterimageController();
        int firstJump = 0, secondJump = 0;
        for (int tick = 0; tick <= 90; tick++)
        {
            int local = tick < 30 ? tick - 6 : tick - 55;
            InputBits input = local is >= 0 and <= 25
                ? JumpInput(JumpKind.HyperHop, local, InputBits.Right) : InputBits.None;
            state = sim.Step(state, new FrameInput(state.Frame, input, InputBits.None)).State;
            FighterState p1 = state.Fighter(0);
            if (!controller.ShouldSample(0, state.Frame, p1)) continue;
            if (state.Frame < 40) firstJump++;
            else secondJump++;
            controller.AddSample(0, state.Frame, p1.PositionX.ToDouble(), p1.PositionY.ToDouble(),
                p1.Facing, p1.JumpKind, "jump_hop", state.Frame);
            Assert.True(Enumerable.Range(0, controller.GhostCount)
                .Count(i => controller.SampleAt(i).Seat == 0) <= 3);
        }
        Assert.True(firstJump >= 1);
        Assert.True(secondJump >= 1);

        controller.Reset();
        Assert.Equal(0, controller.GhostCount);
        // Repeated render callbacks for the same logic frame must not duplicate a sample.
        FighterState air = FighterState.Create(0, 1000, 0, Facing.Right) with
        {
            LogicState = FighterLogicState.Airborne, PositionY = 10,
            JumpKind = JumpKind.HyperHop, VelocityX = FixedPoint.Zero,
        };
        Assert.True(controller.ShouldSample(0, 50, air));
        Assert.False(controller.ShouldSample(0, 50, air));
        Assert.False(controller.ShouldSample(0, 51, air with { HitstopRemainingFrames = 1 }));
    }
}
