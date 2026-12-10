namespace NewKOF.BattleCore.Combat;

/// <summary>
/// 状态级免疫类型（原版 <c>NotHitBy SCA</c> 的 NewKOF 等价表达）。
/// 历史 <see cref="MoveDefinition.InvulnerableFrames"/> 只覆盖打击与飞行道具，
/// 新窗口可显式包含投技。
/// </summary>
[Flags]
public enum HitImmunity
{
    None = 0,
    Strike = 1,
    Throw = 2,
    Projectile = 4,
    All = Strike | Throw | Projectile,
}

/// <summary>
/// 招式内的免疫窗口（按有效招式 tick，含两端）。用于原版
/// <c>NotHitBy SCA</c> 的在起手/生效阶段的时间窗，而不是整招前缀。
/// </summary>
public sealed class MoveInvulnerabilityWindow
{
    public MoveInvulnerabilityWindow(int firstFrame, int lastFrame, HitImmunity immunity)
    {
        if (firstFrame < 0)
            throw new ArgumentOutOfRangeException(nameof(firstFrame), firstFrame, "免疫窗口首帧不能为负。");
        if (lastFrame < firstFrame)
            throw new ArgumentException($"免疫窗口末帧 {lastFrame} 不能小于首帧 {firstFrame}。", nameof(lastFrame));
        if (immunity == HitImmunity.None || (immunity & ~HitImmunity.All) != 0)
            throw new ArgumentOutOfRangeException(nameof(immunity), immunity, "免疫窗口必须声明至少一种有效类型。");

        FirstFrame = firstFrame;
        LastFrame = lastFrame;
        Immunity = immunity;
    }

    public int FirstFrame { get; }
    public int LastFrame { get; }
    public HitImmunity Immunity { get; }

    public bool Covers(int tick, HitImmunity kind) =>
        tick >= FirstFrame && tick <= LastFrame && (Immunity & kind) != 0;
}
