using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>An authored takeoff and landing inside a committed attack instance.</summary>
public sealed class MoveAirMotion
{
    public MoveAirMotion(int takeoffFrame, int landingFrame, FixedPoint forwardVelocity,
        FixedPoint upwardVelocity, FixedPoint gravity, FixedPoint horizontalRetention, bool clampAtGround = false)
    {
        if (takeoffFrame < 0 || landingFrame <= takeoffFrame)
            throw new ArgumentOutOfRangeException(nameof(landingFrame));
        FixedPoint velocityLimit = MovementDefinition.MaxJumpVelocityUnits;
        if (forwardVelocity < -velocityLimit || forwardVelocity > velocityLimit ||
            upwardVelocity <= FixedPoint.Zero || upwardVelocity > velocityLimit)
            throw new ArgumentOutOfRangeException(nameof(upwardVelocity));
        if (gravity <= FixedPoint.Zero || gravity > (FixedPoint)MovementDefinition.MaxGravityUnits)
            throw new ArgumentOutOfRangeException(nameof(gravity));
        if (horizontalRetention < FixedPoint.Zero || horizontalRetention > FixedPoint.One)
            throw new ArgumentOutOfRangeException(nameof(horizontalRetention));
        // 位移在起飞后第 n 个自由 tick 的总和 = (n+1)·u − g·n(n+1)/2，因此「落地帧前穿地」
        // 严格等价于 2u < g·n。等号（2u == g·n）表示最后一个空中 tick 恰好到达 Y=0：
        // 原版 1210 正是这种末帧（F57 高度 0、StateType=A、下落速度 10.5 保留），
        // 落地动作由脚本在下一个 tick 显式转换，而不是由积分提前触发。
        var freeMotionTicks = (long)landingFrame - takeoffFrame - 1;
        if (!clampAtGround && 2 * (Int128)upwardVelocity.RawValue < (Int128)gravity.RawValue * freeMotionTicks)
            throw new ArgumentException("The configured flight crosses the floor before its landing frame.");

        TakeoffFrame = takeoffFrame;
        LandingFrame = landingFrame;
        ForwardVelocity = forwardVelocity;
        UpwardVelocity = upwardVelocity;
        Gravity = gravity;
        HorizontalRetention = horizontalRetention;
        ClampAtGround = clampAtGround;
    }

    public int TakeoffFrame { get; }
    public int LandingFrame { get; }
    public FixedPoint ForwardVelocity { get; }
    public FixedPoint UpwardVelocity { get; }
    public FixedPoint Gravity { get; }
    public FixedPoint HorizontalRetention { get; }
    /// <summary>Keep the scripted air state until LandingFrame, with nonnegative height.</summary>
    public bool ClampAtGround { get; }
    public bool InFlight(int frame) => frame >= TakeoffFrame && frame < LandingFrame;
}
