namespace NewKOF;

/// <summary>Player camera only. Geometry is in world units; impact uses 720p logical pixels.</summary>
internal sealed class PlayerCameraMotion
{
    // A stage chooses one framing from the legal playfield, not the players'
    // distance, action, or proximity to a wall. The current stance outline
    // extends 34-36 world units past the collision origin; reserve 38 so the
    // resting fighter is near the edge without chopping off the rear foot.
    private const double StandingInset = 38;
    private const double MinimumArenaHeight = 250;
    private const double BoardLockDistance = 56;
    private const double NormalScrollingView = 430;
    private const double MinimumWideMapFraction = .81;
    private const double FitTransition = 54;
    private double _frameCenterX;
    private double _frameWidth;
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

        // Choose one normal lens per stage. Being at a wall or in the air does not
        // affect it. Only when the two players genuinely spread almost across the
        // stage can that lens no longer show both; start fitting them gradually.
        double normal = Math.Min(fullWidth, Math.Max(NormalScrollingView, fullWidth * MinimumWideMapFraction));
        var leftFighter = Math.Min(p1X, p2X);
        var rightFighter = Math.Max(p1X, p2X);
        double minimumFit = Math.Min(fullWidth, rightFighter - leftFighter + 2 * StandingInset);
        double progress = Math.Clamp((minimumFit - normal + FitTransition) / (2 * FitTransition), 0, 1);
        double desiredWidth = Math.Clamp(Math.Max(minimumFit, normal + FitTransition * progress * progress),
            normal, fullWidth);
        double dt = Math.Clamp(delta, 0, .1);
        bool start = snap || !_frameInitialized;
        double width = start ? desiredWidth
            : Approach(_frameWidth, desiredWidth, 12, dt);
        // An immediate visibility clamp is a safety net for training teleports,
        // not a wall zoom. The early soft fit normally reaches it before needed.
        width = Math.Clamp(width, Math.Max(normal, minimumFit), fullWidth);

        // Keep the window within the old static arena footprint. A smaller moving
        // crop never exposes artwork outside that image. Stage layer deltas still
        // determine their own parallax under this movement.
        double arenaTravel = Math.Max(0, (fullWidth - width) / 2);
        double half = width / 2;
        double visibleLeft = Math.Max(stageCenter - arenaTravel, rightFighter + StandingInset - half);
        double visibleRight = Math.Min(stageCenter + arenaTravel, leftFighter - StandingInset + half);
        double midpoint = (leftFighter + rightFighter) / 2;
        if (visibleLeft > visibleRight)
            visibleLeft = visibleRight = Math.Clamp(midpoint, stageCenter - arenaTravel, stageCenter + arenaTravel);
        double low = Math.Max(visibleLeft, cameraLeft);
        double high = Math.Min(visibleRight, cameraRight);
        // A custom stage can author camera bounds that don't cover its fighters.
        // Prefer keeping both fighters visible over enforcing those bounds.
        if (low > high)
            (low, high) = (visibleLeft, visibleRight);
        double targetX = Math.Clamp(presentedMidpoint ?? midpoint, low, high);
        double center = start ? targetX
            : Math.Clamp(Approach(_frameCenterX, targetX, 16, dt), visibleLeft, visibleRight);

        _frameInitialized = true;
        _frameCenterX = center;
        _frameWidth = width;
        return (center, width / aspect, width);
    }

    private static double Approach(double current, double target, double speed, double dt)
    {
        if (dt <= 0)
            return current;
        double next = target + (current - target) * Math.Exp(-speed * dt);
        return Math.Abs(next - target) < .002 ? target : next;
    }

    // One bounded sample between committed neutral travel ticks. This interpolates
    // horizontal placement only; never predict uncommitted movement or blend sprite poses.
    public static double SampleGroundX(double before, double after, double elapsedOverTick) =>
        before + (after - before) * Math.Clamp(elapsedOverTick, 0, 1);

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
