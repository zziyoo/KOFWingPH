using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;

namespace NewKOF;

/// <summary>Player camera only. Geometry is in world units; impact uses 720p logical pixels.</summary>
internal sealed class PlayerCameraMotion
{
    // A stage chooses one framing from the legal playfield, not the players'
    // distance, action, or proximity to a wall. The current stance outline
    // extends 34-36 world units past the collision origin; reserve 38 so the
    // resting fighter is near the edge without chopping off the rear foot.
    private const double StandingInset = StageDefinition.StandingInset;
    private const double MinimumArenaHeight = 250;
    private const double BoardLockDistance = 56;
    private const double NormalScrollingView = StageDefinition.NormalScrollingView;
    private const double MinimumWideMapFraction = StageDefinition.WideMapPercent / 100d;
    private const double WingReferenceHz = 35;
    private double _frameCenterX;
    private bool _frameInitialized;

    public (double CenterX, double Height, double Width) ResolveFrame(double stageLeft, double stageRight,
        double cameraLeft, double cameraRight, double p1X, double p2X, double aspect,
        bool scroll, double delta, bool snap = false, double? presentedMidpoint = null)
    {
        double fullHeight = ArenaHeight(stageLeft, stageRight, aspect);
        double fullWidth = fullHeight * aspect;
        double stageCenter = ArenaCenterX(stageLeft, stageRight);
        if (!scroll)
            return (stageCenter, fullHeight, fullWidth);

        // The stage owns allowed separation at the fixed logical aspect. Do not
        // change the lens based on fighter distance, wall contact or movement.
        double width = Math.Min(fullWidth, Math.Max(NormalScrollingView, fullWidth * MinimumWideMapFraction));
        double dt = Math.Clamp(delta, 0, .1);
        bool start = snap || !_frameInitialized;

        // Keep the window within the old static arena footprint. A smaller moving
        // crop never exposes artwork outside that image. Stage layer deltas still
        // determine their own parallax under this movement.
        double arenaTravel = Math.Max(0, (fullWidth - width) / 2);
        double visibleLeft = stageCenter - arenaTravel;
        double visibleRight = stageCenter + arenaTravel;
        double midpoint = (p1X + p2X) / 2;
        double low = Math.Max(visibleLeft, cameraLeft), high = Math.Min(visibleRight, cameraRight);
        if (low > high)
            (low, high) = (visibleLeft, visibleRight);
        // Wing's normal camera halves the remaining error per 35 Hz tick.
        // Integrate that same decay over render time without Flash's integer jitter.
        double targetX = Math.Clamp(presentedMidpoint ?? midpoint, low, high);
        double center = start ? targetX : Approach(_frameCenterX, targetX, dt);

        // Even a perfectly legal pair can outrun a lagging camera. Constrain only
        // the residual lag; at maximum separation both edges travel with the pair.
        // The stage crop always takes priority over narrower custom tracking limits.
        double safeHalfWidth = width / 2 - StandingInset;
        double safeLeft = Math.Max(visibleLeft, Math.Max(p1X, p2X) - safeHalfWidth);
        double safeRight = Math.Min(visibleRight, Math.Min(p1X, p2X) + safeHalfWidth);
        center = safeLeft <= safeRight
            ? Math.Clamp(center, safeLeft, safeRight)
            : targetX; // uncommitted diagnostic/legacy spread outside the stage contract

        _frameInitialized = true;
        _frameCenterX = center;
        return (center, width / aspect, width);
    }

    // Source actors use the same authored stage lens as the regular battle scene.
    public (double CenterX,double Unit,double Ground) ResolveImportedFrame(double stageLeft,double stageRight,
        double cameraLeft,double cameraRight,double p1X,double p2X,bool scroll,double delta,double width,double height,bool snap=false)
    {
        var frame=ResolveFrame(stageLeft,stageRight,cameraLeft,cameraRight,p1X,p2X,width/height,scroll,delta,snap);
        var unit=height/frame.Height;
        return (frame.CenterX,unit,height*.5+ArenaAboveGround(frame.Height)*unit);
    }

    private static double Approach(double current, double target, double dt)
    {
        if (dt <= 0)
            return current;
        double next = target + (current - target) * Math.Pow(.5, WingReferenceHz * dt);
        return Math.Abs(next - target) < .002 ? target : next;
    }

    // One bounded sample between committed neutral travel ticks. This interpolates
    // horizontal placement only; never predict uncommitted movement or blend sprite poses.
    public static double SampleGroundX(double before, double after, double elapsedOverTick) =>
        before + (after - before) * Math.Clamp(elapsedOverTick, 0, 1);


    public static (double P1, double P2)? SampleHorizontalTravel(BattleState before, BattleState after,
        StageDefinition stage, double elapsedOverTick, bool highRefresh)
    {
        if (!highRefresh || before.Frame + 1 != after.Frame || after.Round.IsFinished ||
            after.SuperPause.IsActive || after.ScriptedPause.IsActive)
            return null;

        var a = before.Fighter(0);
        var b = before.Fighter(1);
        var nextA = after.Fighter(0);
        var nextB = after.Fighter(1);
        // Interpolating between two committed in-bounds pairs is safe, including
        // the tick a fighter reaches a wall. Dropping the sample there would
        // advance both actors by a whole tick on one render frame.
        static bool InBounds(FighterState f, StageDefinition arena) =>
            f.PositionX >= arena.MinX && f.PositionX <= arena.MaxX;

        if (!InBounds(a, stage) || !InBounds(b, stage) ||
            !InBounds(nextA, stage) || !InBounds(nextB, stage) ||
            !ContinuousHorizontalTravel(a, nextA) || !ContinuousHorizontalTravel(b, nextB) ||
            (a.PositionX == nextA.PositionX && b.PositionX == nextB.PositionX))
            return null;

        return (SampleGroundX(a.PositionX.ToDouble(), nextA.PositionX.ToDouble(), elapsedOverTick),
            SampleGroundX(b.PositionX.ToDouble(), nextB.PositionX.ToDouble(), elapsedOverTick));
    }

    private static bool ContinuousHorizontalTravel(FighterState before, FighterState after)
    {
        // Only X is sampled here; the current tick still supplies Y and the sprite
        // pose. Backdash's low hop, pre-jump and locked-speed arc jumps all have
        // committed horizontal speed without mid-flight control; combat states
        // (attacks, hitstun, authored air motion) keep their exact coordinates.
        static bool Locomotion(FighterState f) => f.HitstopRemainingFrames == 0 &&
            (f.LogicState == FighterLogicState.BackDash ||
             (f.LogicState is FighterLogicState.Standing or FighterLogicState.Running or
                FighterLogicState.RunStop or FighterLogicState.BackDashLanding or
                FighterLogicState.PreJump) && f.PositionY.RawValue == 0);
        static bool JumpArc(FighterState f) => f.HitstopRemainingFrames == 0 &&
            f.LogicState == FighterLogicState.Airborne && !f.AuthoredAirMotion && f.MoveId is null &&
            f.JumpKind is JumpKind.ShortHop or JumpKind.HighJump or
                JumpKind.HyperHop or JumpKind.SuperJump;

        return (Locomotion(before) || JumpArc(before)) && (Locomotion(after) || JumpArc(after)) &&
            before.Facing == after.Facing &&
            Math.Abs((before.PositionX - after.PositionX).ToDouble()) <= 12;
    }


    public static double ArenaHeight(double minX, double maxX, double aspect) =>
        Math.Max(MinimumArenaHeight, (maxX - minX + 2 * StandingInset) / aspect);

    public static double ArenaCenterX(double minX, double maxX) => (minX + maxX) / 2;

    // Frame ground at 90% height to leave room above for ordinary jumps.
    public static double ArenaAboveGround(double viewHeight) => .4 * viewHeight;

    // Pin the background's projected translation to output pixels, not world
    // units. Camera tracking and foreground coordinates remain continuous; only
    // sampling phase changes for a scrolling nearest-neighbor background.
    public static double StageRasterOffsetX(double travel, double layerDelta, double pixelsPerWorld)
    {
        if (!(pixelsPerWorld > 0))
            return 0;
        double projectedTravel = travel * layerDelta * pixelsPerWorld;
        return (projectedTravel - Math.Round(projectedTravel)) / pixelsPerWorld;
    }

    public static bool IsNearStageEdge(double minX, double maxX, double firstX, double secondX) =>
        Math.Min(firstX, secondX) - minX <= BoardLockDistance ||
        maxX - Math.Max(firstX, secondX) <= BoardLockDistance;

    // Two short single-axis beats like Wing's Stage_shake, only away from the board.
    private static readonly double[] Pulse = { 1, .65, 0, 0, .45, .25 };
    private int _nextImpact;
    private int _strength;
    private int _elapsed;
    public double ImpactPixels { get; private set; }

    public void TriggerImpact(int level) => _nextImpact = Math.Max(_nextImpact, Math.Clamp(level, 0, 4));
    public void TickImpact(bool nearStageEdge = false)
    {
        if (nearStageEdge)
        {
            ClearImpact();
            return;
        }
        if (_nextImpact > 0)
        {
            _strength = _nextImpact;
            _elapsed = _nextImpact = 0;
        }
        ImpactPixels = _elapsed < Pulse.Length ? _strength * Pulse[_elapsed++] : 0;
    }

    public void ClearImpact()
    {
        _elapsed = _strength = _nextImpact = 0;
        ImpactPixels = 0;
    }

    public void Reset()
    {
        _frameInitialized = false;
        ClearImpact();
    }
}
