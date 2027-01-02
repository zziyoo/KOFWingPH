using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class PlayerCameraMotionTests
{
    [Theory]
    [InlineData(-190, 190, 1280, 720)]
    [InlineData(-235, 235, 1280, 720)]
    [InlineData(-190, 190, 1024, 576)]
    [InlineData(-190, 190, 1600, 900)]
    [InlineData(-190, 190, 1024, 768)]
    public void FixedLensShowsBothStandingWallSilhouettesNearTheVisibleEdges(
        double left, double right, double width, double height)
    {
        const double idleOverhang = 34; // The two playable Terry profiles' inward-facing stance.
        double aspect = width / height;
        double zoom = height / PlayerCameraMotion.ArenaHeight(left, right, aspect);
        double middle = (left + right) / 2;
        double leftMargin = width / 2 + (left - idleOverhang - middle) * zoom;
        double rightMargin = width / 2 - (right + idleOverhang - middle) * zoom;
        Assert.InRange(leftMargin, 2 * height / 720, 12 * height / 720);
        Assert.InRange(rightMargin, 2 * height / 720, 12 * height / 720);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void HitPulseIsShortDirectionalAndDoesNotAccumulate(int intensity)
    {
        var camera = new PlayerCameraMotion();
        camera.TriggerImpact(intensity);
        camera.TriggerImpact(1);
        var values = Enumerable.Range(0, 12).Select(_ =>
        {
            camera.TickImpact();
            return camera.ImpactPixels;
        }).ToArray();
        Assert.Equal(intensity, values.Max(), 6);
        Assert.Equal(2, values.Select((v, i) => v > 0 && (i == 0 || values[i-1] == 0)).Count(b => b));
        Assert.All(values, v => Assert.InRange(v, 0, intensity));
        Assert.All(values.Skip(6), v => Assert.Equal(0, v));
    }


    [Theory]
    [InlineData(-190, -185, true)]
    [InlineData(-134, 40, true)]
    [InlineData(-133.99, 40, false)]
    [InlineData(10, 190, true)]
    [InlineData(40, -190, true)]
    [InlineData(0, 40, false)]
    public void ActualStageLimitsStillDriveImpactSuppression(double first, double second, bool edge) =>
        Assert.Equal(edge, PlayerCameraMotion.IsNearStageEdge(-190, 190, first, second));

    [Theory]
    [InlineData(-190, 190, 0)]
    [InlineData(-235, 235, 0)]
    [InlineData(-193, 237, 22)]
    public void ArenaCenterComesOnlyFromItsTwoPhysicalWalls(double left, double right, double center) =>
        Assert.Equal(center, PlayerCameraMotion.ArenaCenterX(left, right));

    [Fact]
    public void FixedTrainingFrameShowsANormalJumpAndLeavesRoomBelowTheFloor()
    {
        double height = PlayerCameraMotion.ArenaHeight(-190, 190, 16d / 9);
        double zoom = 720 / height;
        double floor = 360 + PlayerCameraMotion.ArenaAboveGround(height) * zoom;
        Assert.InRange(floor, 610, 655);
        Assert.InRange(floor - 200 * zoom, 35, 720); // Ordinary jump + head height.
        Assert.InRange(floor + 24 * zoom, 0, 720);   // Lower edge of grounded recovery poses.
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void WalkingTogetherShowsDifferentSceneryWithoutChangingTheLensAtTheBoard(int sign)
    {
        var camera = new PlayerCameraMotion();
        const double aspect = 16d / 9;
        var start = camera.ResolveFrame(-235, 235, -75, 75, -31, 31, aspect, true, 1d / 60);
        var prev = start;
        for (var x = 1; x <= 204; ++x)
        {
            var now = camera.ResolveFrame(-235, 235, -75, 75, sign * (x - 31), sign * (x + 31),
                aspect, true, 1d / 60);
            Assert.InRange((now.CenterX - prev.CenterX) * sign, -1e-6, 1.1);
            Assert.Equal(start.Width, now.Width, 7);
            Assert.Equal(648, 360 + PlayerCameraMotion.ArenaAboveGround(now.Height) * 720 / now.Height, 6);
            prev = now;
        }
        Assert.InRange(prev.CenterX * sign, 50, 54);
        Assert.InRange(1280 / prev.Width, 2.85, 2.93);
    }

    [Fact]
    public void OppositeWallSeparationNeverChangesTheLens()
    {
        var camera = new PlayerCameraMotion();
        const double aspect = 16d / 9;
        var start = camera.ResolveFrame(-235, 235, -75, 75, -35, 35, aspect, true, 1d / 60);
        var prev = start;
        for (var x = 38; x <= 235; x += 3)
        {
            var now = camera.ResolveFrame(-235, 235, -75, 75, -x, x, aspect, true, 1d / 60);
            Assert.Equal(0, now.CenterX, 7);
            Assert.Equal(start.Width, now.Width, 7);
            prev = now;
        }
        var wall = camera.ResolveFrame(-235, 235, -75, 75, -235, 235, aspect, true, 1d / 60);
        Assert.Equal(start.Width, wall.Width, 7);
        Assert.Equal(0, wall.CenterX, 7);
        Assert.True(wall.Width < 2 * (235 + 34));
        // Arbitrary old snapshots cannot widen the presentation lens. New live
        // movement is kept inside it by the stage's screen boundary.
        var stage = NewKOF.BattleCore.Simulation.StageDefinition.CreatePlayerArena(-235, 235, 60, true);
        Assert.True(stage.MaximumFighterSeparation!.Value.ToDouble() + 2 * 38 <= wall.Width);
    }

    [Fact]
    public void PrecisionTrainingGridKeepsItsFixedWallFraming()
    {
        var camera = new PlayerCameraMotion();
        const double aspect = 16d / 9;
        var left = camera.ResolveFrame(-190, 190, -30, 30, -190, -130, aspect, false, 1d / 60);
        var right = camera.ResolveFrame(-190, 190, -30, 30, 130, 190, aspect, false, 1d / 60);
        Assert.Equal(left, right);
        Assert.Equal(456, left.Width, 7);
        Assert.Equal(0, left.CenterX, 7);
    }

    [Fact]
    public void ImportedTrainingUsesSameStageFrameAtBothWalls()
    {
        var camera=new PlayerCameraMotion();
        var a=camera.ResolveImportedFrame(-190,190,-30,30,-190,-130,false,1d/60,960,540);
        var b=camera.ResolveImportedFrame(-190,190,-30,30,130,190,false,1d/60,960,540);
        Assert.Equal(a,b);
        Assert.Equal(960d/456,a.Unit,7);
        Assert.Equal(486,a.Ground,7);
        Assert.Equal(0,a.CenterX,7);
    }

    [Theory]
    [InlineData(1.0, 1.0)]
    [InlineData(0.8, 1.0)]
    [InlineData(1.25, 1.0)]
    [InlineData(1.0, 0.6)]
    [InlineData(0.8, 0.6)]
    public void ScrollingStageLayerKeepsTheSamePixelPhaseWithLessThanHalfPixelAdjustment(
        double outputScale, double parallax)
    {
        double pixelsPerWorld = 2.8942251 * outputScale;
        for (int x = -180; x <= 180; x++)
        {
            double travel = x * .457;
            double correction = PlayerCameraMotion.StageRasterOffsetX(travel, parallax, pixelsPerWorld);
            double movementPixels = (-travel * parallax + correction) * pixelsPerWorld;
            Assert.Equal(Math.Round(movementPixels), movementPixels, 9);
            Assert.InRange(Math.Abs(correction * pixelsPerWorld), 0, .50000001);
        }
        Assert.Equal(0, PlayerCameraMotion.StageRasterOffsetX(24, 0, pixelsPerWorld));
        Assert.Equal(0, PlayerCameraMotion.StageRasterOffsetX(0, parallax, pixelsPerWorld));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(-7)]
    public void NeutralGroundTravelKeepsEvenSubtickMovementWithoutExtrapolating(double velocity)
    {
        const double first = 80;
        var samples = Enumerable.Range(0, 13)
            .Select(i => PlayerCameraMotion.SampleGroundX(
                first + velocity * (i / 3), first + velocity * (i / 3 + 1), (i % 3) / 3d)).ToArray();
        foreach (var (before, after) in samples.Zip(samples.Skip(1)))
            Assert.Equal(velocity / 3, after - before, 10);
        Assert.Equal(first, PlayerCameraMotion.SampleGroundX(first, first + velocity, -0.1));
        Assert.Equal(first + velocity, PlayerCameraMotion.SampleGroundX(first, first + velocity, 1.1));
    }

    [Theory]
    [InlineData(-235, 195, -40)]
    [InlineData(-195, 235, 40)]
    public void PresentedMidpointTracksWithinStageCropWithoutVisibilityZoom(
        double p1, double p2, double smoothedMidpoint)
    {
        var camera = new PlayerCameraMotion();
        const double aspect = 16d / 9;
        var shot = camera.ResolveFrame(-235, 235, -75, 75, p1, p2, aspect, true,
            1d / 165, snap: true, presentedMidpoint: smoothedMidpoint);
        Assert.Equal(smoothedMidpoint, shot.CenterX, 7);
        Assert.Equal(442.26, shot.Width, 7);
    }

    [Fact]
    public void HittingOrEnteringAStageEdgeClearsBothNewAndOldPulses()
    {
        var camera = new PlayerCameraMotion();
        camera.TriggerImpact(4);
        camera.TickImpact();
        Assert.Equal(4, camera.ImpactPixels);
        camera.TriggerImpact(3);
        camera.TickImpact(nearStageEdge: true);
        Assert.Equal(0, camera.ImpactPixels);

        // A late entry during catch-up, a multi-hit at the wall, then motion off the wall.
        camera.TriggerImpact(4);
        camera.TickImpact(nearStageEdge: true);
        for (int i = 0; i < 9; i++)
        {
            camera.TickImpact();
            Assert.Equal(0, camera.ImpactPixels);
        }
        camera.TriggerImpact(3);
        camera.TickImpact();
        Assert.Equal(3, camera.ImpactPixels);
    }

    [Fact]
    public void LightHitReplacesOldHeavyTailAndResetCancelsPendingImpact()
    {
        var camera = new PlayerCameraMotion();
        camera.TriggerImpact(100);
        camera.TickImpact();
        Assert.Equal(4, camera.ImpactPixels);
        camera.TriggerImpact(1);
        camera.TickImpact();
        Assert.Equal(1, camera.ImpactPixels);
        camera.TriggerImpact(4);
        camera.Reset();
        camera.TickImpact();
        Assert.Equal(0, camera.ImpactPixels);
    }
}


public sealed class PlayerCameraTravelTests
{
    private const double Aspect = 16d / 9;
    private static readonly StageDefinition Stage = StageDefinition.CreatePlayerArena(-235, 235, 60, true);

    private static BattleState[] RunAgainstBackdash(bool nearEdge, int direction)
    {
        var movement = new MovementDefinition(FixedPoint.FromFraction(811, 256),
            FixedPoint.FromFraction(811, 256), 4, 8, 14, FixedPoint.FromFraction(31, 50), 3,
            advancedMovement: new AdvancedMovementDefinition(FixedPoint.FromFraction(1573, 256),
                3, 3, 14, 10, 10, FixedPoint.FromFraction(21, 5), FixedPoint.FromFraction(31, 50),
                FixedPoint.FromFraction(9, 10), 3, 3, 12, FixedPoint.FromFraction(3, 2)));
        FighterDefinition Fighter(string id) => new(id, [], [], movement: movement);
        var sim = new BattleSimulation(new FightRoster(Fighter("Runner"), Fighter("Retreat")), Stage);
        var samples = new BattleState[44];
        samples[0] = new BattleState(0,
        [
            FighterState.Create(0, 1000, direction * (nearEdge ? -196 : -52), direction > 0 ? Facing.Right : Facing.Left),
            FighterState.Create(1, 1000, direction * (nearEdge ? 169 : 52), direction > 0 ? Facing.Left : Facing.Right),
        ], BattleState.CurrentStateVersion);
        int dashTap = nearEdge ? 1 : 8;
        InputBits horizontal = direction > 0 ? InputBits.Right : InputBits.Left;
        for (int i = 0; i < samples.Length - 1; i++)
        {
            InputBits p1 = i == 1 || i >= 3 ? horizontal : InputBits.None;
            InputBits p2 = i == dashTap || i == dashTap + 2 ? horizontal : InputBits.None;
            samples[i + 1] = sim.Step(samples[i], new FrameInput(i, p1, p2)).State;
        }
        Assert.Contains(samples, f => f.Fighter(0).LogicState == FighterLogicState.Running &&
            f.Fighter(1).LogicState == FighterLogicState.BackDash && f.Fighter(1).PositionY > FixedPoint.Zero);
        Assert.Contains(samples, f => f.Fighter(1).LogicState == FighterLogicState.BackDashLanding);
        return samples;
    }

    [Theory]
    [InlineData(120, -1)]
    [InlineData(144, 1)]
    [InlineData(165, -1)]
    [InlineData(240, 1)]
    public void RunningSpriteDoesNotStepBackAndForthDuringTheOpponentsBackdash(int hz, int direction)
    {
        var states = RunAgainstBackdash(nearEdge: false, direction);
        var camera = new PlayerCameraMotion();
        double previousScreen = 0;
        int samplesChecked = 0;
        for (int i = 0; i < 31 * hz / 60; i++)
        {
            double tick = i * 60d / hz;
            int frame = (int)tick;
            var current = states[frame];
            var (x, y) = PlayerCameraMotion.SampleHorizontalTravel(
                states[Math.Max(0, frame - 1)], current, Stage, tick - frame, highRefresh: true)
                ?? (current.Fighter(0).PositionX.ToDouble(), current.Fighter(1).PositionX.ToDouble());
            var lens = camera.ResolveFrame(-235, 235, -75, 75, x, y, Aspect, true, 1d / hz);
            double onScreen = (x - lens.CenterX) * 1280 / lens.Width;
            if (frame is >= 11 and <= 29)
            {
                // The authentic first launch can briefly outrun the running player,
                // but must not produce >1px alternating back-slips on render-only frames.
                Assert.True((onScreen - previousScreen) * direction >= -1,
                    $"Render {i} (logic {frame}): runner slipped {(onScreen - previousScreen) * direction:F2}px");
                samplesChecked++;
            }
            previousScreen = onScreen;
        }
        Assert.True(samplesChecked >= 30);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void RunAndBackdashScrollTogetherAlongTheScreenLimitAndIntoTheRealWall(int direction)
    {
        var states = RunAgainstBackdash(nearEdge: true, direction);
        var camera = new PlayerCameraMotion();
        const int hz = 165;
        double previousCamera = 0;
        int boundarySamples = 0, intoWallSamples = 0;
        for (int i = 0; i < 31 * hz / 60; i++)
        {
            double tick = i * 60d / hz;
            int frame = (int)tick;
            var previous = states[Math.Max(0, frame - 1)];
            var current = states[frame];
            var sample = PlayerCameraMotion.SampleHorizontalTravel(previous, current, Stage,
                tick - frame, highRefresh: true);
            var (x, y) = sample ?? (current.Fighter(0).PositionX.ToDouble(), current.Fighter(1).PositionX.ToDouble());
            var lens = camera.ResolveFrame(-235, 235, -75, 75, x, y, Aspect, true, 1d / hz);
            Assert.Equal(442.26, lens.Width, 7);
            Assert.True(Math.Min(x, y) - 38 >= lens.CenterX - lens.Width / 2 - .000001);
            Assert.True(Math.Max(x, y) + 38 <= lens.CenterX + lens.Width / 2 + .000001);

            double cameraPx = 1280 * lens.CenterX / lens.Width;
            var oldSpan = Math.Abs((previous.Fighter(1).PositionX - previous.Fighter(0).PositionX).ToDouble());
            var span = Math.Abs((current.Fighter(1).PositionX - current.Fighter(0).PositionX).ToDouble());
            if (oldSpan > 366.25 && span > 366.25 &&
                current.Fighter(1).PositionX != previous.Fighter(1).PositionX)
            {
                Assert.InRange(Math.Abs(cameraPx - previousCamera), 4, 8);
                boundarySamples++;
            }
            if (frame > 0 && current.Fighter(1).PositionX == (FixedPoint)(235 * direction) &&
                current.Fighter(1).LogicState == FighterLogicState.BackDash &&
                current.Fighter(0).PositionX != previous.Fighter(0).PositionX)
            {
                Assert.NotNull(sample);
                intoWallSamples++;
            }
            previousCamera = cameraPx;
        }
        Assert.True(boundarySamples >= 6);
        Assert.True(intoWallSamples >= 3);
    }

    [Fact]
    public void Fixed60HzDoesNotLagTheCommittedFighterPositions()
    {
        var samples = RunAgainstBackdash(nearEdge: false, 1);
        for (int f = 1; f < samples.Length; f++)
            Assert.Null(PlayerCameraMotion.SampleHorizontalTravel(samples[f - 1], samples[f], Stage, .5, highRefresh: false));
    }

    [Fact]
    public void CombatTransitionsAndPositionDiscontinuitiesUseCommittedPositions()
    {
        var a = FighterState.Create(0, 1000, -50, Facing.Right);
        var b = FighterState.Create(1, 1000, 70, Facing.Left);
        BattleState At(int frame, FighterState first, FighterState second, SuperPauseState pause = default,
            ScriptedPauseState scriptedPause = default) => new(frame, [first, second], BattleState.CurrentStateVersion,
                superPause: pause, scriptedPause: scriptedPause);
        var before = At(3, a, b);
        a = a with { PositionX = -45 };
        Assert.NotNull(PlayerCameraMotion.SampleHorizontalTravel(before, At(4, a, b), Stage, .5, true));
        foreach (var broken in new[]
        {
            b with { Facing = Facing.Right },
            b with { HitstopRemainingFrames = 1 },
            b with { PositionX = 100 },
            b with { LogicState = FighterLogicState.Hitstun, StunRemainingFrames = 4 },
            b with { LogicState = FighterLogicState.AirHitstun, PositionY = 4 },
            b with { LogicState = FighterLogicState.AirAttack, PositionY = 4, MoveId = "jA", PhaseRemainingFrames = 3, JumpKind = JumpKind.HighJump, MoveStartedFrame = 4 },
            b with { LogicState = FighterLogicState.Startup, MoveId = "5A", PhaseRemainingFrames = 3, MoveStartedFrame = 4 },
        })
            Assert.Null(PlayerCameraMotion.SampleHorizontalTravel(before, At(4, a, broken), Stage, .5, true));

        Assert.Null(PlayerCameraMotion.SampleHorizontalTravel(before, At(5, a, b), Stage, .5, true));
        Assert.Null(PlayerCameraMotion.SampleHorizontalTravel(before, At(4, a, b, new SuperPauseState(0, 4, 0)), Stage, .5, true));
        Assert.Null(PlayerCameraMotion.SampleHorizontalTravel(before,
            At(4, a, b, scriptedPause: new ScriptedPauseState(1, 0, true)), Stage, .5, true));
    }

    private static readonly MovementDefinition JumpMovement = new(
        walkForwardSpeed: FixedPoint.FromFraction(811, 256),
        walkBackwardSpeed: FixedPoint.FromFraction(811, 256),
        preJumpFrames: FixedPoint.FromInt(3),
        shortHopInitialVelocity: FixedPoint.FromInt(4),
        highJumpInitialVelocity: FixedPoint.FromInt(8),
        jumpGravity: FixedPoint.FromInt(1),
        horizontalJumpSpeed: FixedPoint.FromInt(2),
        advancedMovement: new AdvancedMovementDefinition(
            runForwardSpeed: FixedPoint.FromFraction(1573, 256),
            runStartupFrames: 3, runStopFrames: 3, runMinimumFrames: 14,
            doubleTapWindowFrames: 10,
            backDashHorizontalSpeed: FixedPoint.FromInt(10),
            backDashVerticalSpeed: FixedPoint.FromInt(4),
            backDashGravity: FixedPoint.FromInt(1),
            backDashHorizontalRetention: FixedPoint.FromFraction(9, 10),
            backDashStartupFrames: 3, backDashLandingFrames: 3,
            downPrefixWindowFrames: 12,
            hyperJumpHorizontalMultiplier: FixedPoint.FromFraction(3, 2)));

    private static FighterDefinition JumpFighter(string id) =>
        new(id, Array.Empty<NewKOF.BattleCore.Commands.CommandDefinition>(),
            Array.Empty<MoveDefinition>(), movement: JumpMovement);

    private static InputBits JumpInput(JumpKind kind, int tick, InputBits direction) => kind switch
    {
        JumpKind.HighJump => InputBits.Up | direction,
        JumpKind.ShortHop => tick == 0 ? InputBits.Up | direction : direction,
        JumpKind.HyperHop => tick == 0 ? InputBits.Down : tick == 1 ? InputBits.Up | direction : direction,
        JumpKind.SuperJump => tick == 0 ? InputBits.Down : InputBits.Up | direction,
        _ => InputBits.None,
    };

    [Theory]
    [InlineData(JumpKind.ShortHop, 1)]
    [InlineData(JumpKind.ShortHop, -1)]
    [InlineData(JumpKind.HighJump, 1)]
    [InlineData(JumpKind.HighJump, -1)]
    [InlineData(JumpKind.HyperHop, 1)]
    [InlineData(JumpKind.HyperHop, -1)]
    [InlineData(JumpKind.SuperJump, 1)]
    [InlineData(JumpKind.SuperJump, -1)]
    public void JumpArcsKeepSubTickHorizontalSamplingFromTakeoffThroughLanding(JumpKind kind, int side)
    {
        var sim = new BattleSimulation(new FightRoster(JumpFighter("Jumper"), JumpFighter("Dummy")), Stage);
        Facing facing = side > 0 ? Facing.Right : Facing.Left;
        InputBits direction = facing == Facing.Right ? InputBits.Right : InputBits.Left;
        // Near the wall: the jumper sits close to the board; the dummy stays clear of the jump path.
        BattleState state = new(0,
        [
            FighterState.Create(0, 1000, side * 180, facing),
            FighterState.Create(1, 1000, side * -100, facing == Facing.Right ? Facing.Left : Facing.Right),
        ], BattleState.CurrentStateVersion);
        var states = new List<BattleState> { state };
        const int warmup = 30;
        for (int tick = 0; tick < warmup + 100; tick++)
        {
            InputBits p1 = tick < warmup ? InputBits.None : JumpInput(kind, tick - warmup, direction);
            state = sim.Step(state, new FrameInput(state.Frame, p1, InputBits.None)).State;
            states.Add(state);
        }
        int takeoff = states.FindIndex(f => f.Fighter(0).LogicState == FighterLogicState.Airborne);
        Assert.True(takeoff > warmup);
        if (kind is JumpKind.HyperHop or JumpKind.SuperJump)
            Assert.True(states[takeoff].Fighter(0).JumpKind == kind,
                $"expected {kind}, got {states[takeoff].Fighter(0).JumpKind}");
        int landing = states.FindIndex(takeoff, f => f.Fighter(0).LogicState != FighterLogicState.Airborne);
        Assert.True(landing > takeoff);
        int airTicks = 0;
        for (int f = takeoff; f < landing; f++)
        {
            Assert.Equal(kind, states[f].Fighter(0).JumpKind);
            if (states[f].Fighter(0).PositionX == states[f - 1].Fighter(0).PositionX) continue;
            Assert.NotNull(PlayerCameraMotion.SampleHorizontalTravel(states[f - 1], states[f], Stage, .5, true));
            airTicks++;
        }
        Assert.True(airTicks >= 5);
        // Takeoff and landing ticks keep interpolating too, so the sprite does not take a whole-tick step.
        Assert.NotNull(PlayerCameraMotion.SampleHorizontalTravel(states[takeoff - 1], states[takeoff], Stage, .5, true));
        Assert.NotNull(PlayerCameraMotion.SampleHorizontalTravel(states[landing - 1], states[landing], Stage, .5, true));
        Assert.Null(PlayerCameraMotion.SampleHorizontalTravel(states[takeoff - 1], states[takeoff], Stage, .5, false));
    }

    [Fact]
    public void NeutralJumpDoesNotSuspendTheOtherFightersOrCameraGroundSample()
    {
        var a = FighterState.Create(0, 1000, -40, Facing.Right) with
        {
            LogicState = FighterLogicState.Airborne, PositionY = 6,
            JumpKind = JumpKind.HighJump, VelocityX = FixedPoint.Zero,
        };
        var b = FighterState.Create(1, 1000, 40, Facing.Left) with
        {
            LogicState = FighterLogicState.Running, PositionX = 34,
        };
        BattleState At(int frame, FighterState first, FighterState second) => new(frame, [first, second], BattleState.CurrentStateVersion);
        var sample = PlayerCameraMotion.SampleHorizontalTravel(At(3, a with { PositionX = -40 }, b with { PositionX = 40 }),
            At(4, a, b), Stage, .5, true);
        Assert.NotNull(sample);
        Assert.Equal(37, sample!.Value.P2, 7);
        Assert.Equal(-40, sample.Value.P1, 7);
        // Authored air motion and air attacks remain on committed coordinates.
        Assert.Null(PlayerCameraMotion.SampleHorizontalTravel(At(3, a, b with { PositionX = 40 }),
            At(4, a with { AuthoredAirMotion = true }, b), Stage, .5, true));
        Assert.Null(PlayerCameraMotion.SampleHorizontalTravel(At(3, a, b with { PositionX = 40 }),
            At(4, a with { LogicState = FighterLogicState.AirAttack, MoveId = "jA", PhaseRemainingFrames = 3, MoveStartedFrame = 4 }, b), Stage, .5, true));
    }
}
