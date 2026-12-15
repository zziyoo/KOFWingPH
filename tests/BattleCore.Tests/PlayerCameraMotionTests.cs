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
    public void WidensOnlyForOppositeWallSeparationAndKeepsBothFootprintsVisible()
    {
        var camera = new PlayerCameraMotion();
        const double aspect = 16d / 9;
        var start = camera.ResolveFrame(-235, 235, -75, 75, -35, 35, aspect, true, 1d / 60);
        var prev = start;
        for (var x = 38; x <= 235; x += 3)
        {
            var now = camera.ResolveFrame(-235, 235, -75, 75, -x, x, aspect, true, 1d / 60);
            Assert.Equal(0, now.CenterX, 7);
            Assert.True(x + 34 <= now.Width / 2 + 1e-6);
            Assert.InRange(now.Width - prev.Width, -1e-6, 6.01);
            if (x <= 150) Assert.Equal(start.Width, now.Width, 7);
            prev = now;
        }
        var wall = camera.ResolveFrame(-235, 235, -75, 75, -235, 235, aspect, true, 1d / 60);
        Assert.Equal(546, wall.Width, 7);
        Assert.Equal(0, wall.CenterX, 7);
        Assert.InRange((wall.Width / 2 - 235 - 34) * 1280 / wall.Width, 9, 10);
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
    public void PresentedMidpointDoesNotOverrideTheActualPairVisibilityClamp(
        double p1, double p2, double smoothedMidpoint)
    {
        var camera = new PlayerCameraMotion();
        const double aspect = 16d / 9;
        var shot = camera.ResolveFrame(-235, 235, -75, 75, p1, p2, aspect, true,
            1d / 165, snap: true, presentedMidpoint: smoothedMidpoint);
        Assert.InRange(p1 + 34, shot.CenterX - shot.Width / 2, shot.CenterX + shot.Width / 2);
        Assert.InRange(p2 + 34, shot.CenterX - shot.Width / 2, shot.CenterX + shot.Width / 2);
        Assert.InRange(p1 - 34, shot.CenterX - shot.Width / 2, shot.CenterX + shot.Width / 2);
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
