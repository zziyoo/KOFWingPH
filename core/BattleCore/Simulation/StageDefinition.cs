using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Simulation;

/// <summary>
/// 场地配置（阶段 05B，D70；05 专项补修订正）：水平边界、地面高度与双人最小中心间距。
///
/// <para><b>世界坐标（D63）</b>：X 向右为正，Y 向上为正，地面高度为
/// <see cref="GroundY"/>。<b>当前场地模型只支持统一的 Y=0 平地</b>——构造期拒绝任何非零
/// <see cref="GroundY"/>（05 专项补修 P2：此前非零值可被接受，但落地判定/出生高度/
/// 状态校验/Godot 显示全部以 Y=0 为基准，会产生双重权威地面高度）。
/// 将来需要多高度平台、斜坡或地形时，再统一扩展出生位置、积分、落地与状态校验。</para>
///
/// <para><b>构造期校验</b>：MinX &lt; MaxX；最小间距 ≥ 0 且 ≤ 场地宽度；
/// GroundY 必须为 0——非法配置构造期失败，不进入模拟。</para>
/// </summary>
public sealed class StageDefinition
{
    /// <param name="minX">左边界（世界单位，含）。</param>
    /// <param name="maxX">右边界（世界单位，含）。</param>
    /// <param name="groundY">地面高度（<b>必须为 0</b>；非零值构造期拒绝，见类型说明）。</param>
    /// <param name="minimumFighterSeparation">双人最小中心间距（世界单位，≥ 0）。</param>
    /// <param name="maximumFighterSeparation">固定镜头可容纳的最大中心距。未指定则只使用物理墙。</param>
    /// <exception cref="ArgumentOutOfRangeException">边界倒置或间距为负。</exception>
    /// <exception cref="ArgumentException">间距超过场地宽度，或 GroundY 非零。</exception>
    public StageDefinition(FixedPoint minX, FixedPoint maxX, FixedPoint groundY, FixedPoint minimumFighterSeparation,
        FixedPoint? maximumFighterSeparation = null)
    {
        if (minX >= maxX)
            throw new ArgumentOutOfRangeException(nameof(minX), minX,
                $"左边界（{minX}）必须小于右边界（{maxX}）。");
        if (minimumFighterSeparation < FixedPoint.Zero)
            throw new ArgumentOutOfRangeException(nameof(minimumFighterSeparation), minimumFighterSeparation,
                "双人最小中心间距不能为负。");
        if (minimumFighterSeparation > maxX - minX)
            throw new ArgumentException(
                $"双人最小中心间距（{minimumFighterSeparation}）不能超过场地宽度（{maxX - minX}）。");
        if (groundY != FixedPoint.Zero)
            throw new ArgumentException(
                $"当前场地模型只支持统一的地面高度 0，收到 {groundY}。" +
                "高低差地形（平台/斜坡）需要同步扩展出生位置、积分、落地与状态校验，属后续阶段。",
                nameof(groundY));

        if (maximumFighterSeparation is { } limit && (limit < minimumFighterSeparation || limit > maxX - minX))
            throw new ArgumentOutOfRangeException(nameof(maximumFighterSeparation), limit,
                "屏幕最大间距必须在最小间距与场地宽度之间。");

        MaximumFighterSeparation = maximumFighterSeparation;
        MinX = minX;
        MaxX = maxX;
        GroundY = groundY;
        MinimumFighterSeparation = minimumFighterSeparation;
    }

    /// <summary>左边界（世界单位，含）。</summary>
    public FixedPoint MinX { get; }

    /// <summary>右边界（世界单位，含）。</summary>
    public FixedPoint MaxX { get; }

    /// <summary>地面高度（世界单位；<b>恒为 0</b>——构造期强制，见类型说明）。</summary>
    public FixedPoint GroundY { get; }

    /// <summary>双人最小中心间距（世界单位；仅双方都在地面时强制，D71）。</summary>
    public FixedPoint MinimumFighterSeparation { get; }

    /// <summary>只限本帧向外运动，不取代地图两端的物理墙。历史研究场地默认关闭。</summary>
    public FixedPoint? MaximumFighterSeparation { get; }

    // Shared authored lens, in world units. The simulation never reads a render
    // transform, window size, interpolation state, or elapsed wall time.
    public const int StandingInset = 38;
    public const int NormalScrollingView = 430;
    public const int WideMapPercent = 81;

    public static StageDefinition CreatePlayerArena(int left, int right, int minimumSeparation, bool scroll)
    {
        int span = checked(right - left);
        long viewHundredths = Math.Max(100L * NormalScrollingView, (span + 2L * StandingInset) * WideMapPercent);
        FixedPoint? limit = scroll && viewHundredths < 100L * (span + 2L * StandingInset)
            ? FixedPoint.FromFraction(viewHundredths - 200L * StandingInset, 100) : null;
        return new StageDefinition(left, right, FixedPoint.Zero, minimumSeparation, limit);
    }

    /// <summary>
    /// Wing-style opposing screen edges, solved simultaneously from both movement
    /// candidates. Only outward travel pays for excess separation; no pull on a
    /// stationary or frozen rival. Shared translation, side changes and closing
    /// movement are legal. No extra mutable camera state is needed for rollback.
    /// </summary>
    public (FixedPoint First, FixedPoint Second) LimitScreenTravel(
        FixedPoint before1, FixedPoint before2, FixedPoint next1, FixedPoint next2)
    {
        if (MaximumFighterSeparation is not { } limit)
            return (next1, next2);

        bool reversed = next1 > next2;
        var (left, right) = reversed ? (next2, next1) : (next1, next2);
        long excess = (right - left - limit).RawValue;
        if (excess <= 0)
            return (next1, next2);

        var (oldLeft, oldRight) = reversed ? (before2, before1) : (before1, before2);
        long outwardLeft = Math.Max(0L, (oldLeft - left).RawValue);
        long outwardRight = Math.Max(0L, (right - oldRight).RawValue);
        long total = checked(outwardLeft + outwardRight);
        if (excess > total)
        {
            // Import/teleport with an already illegal starting span. Recenter
            // inside the existing pair; never move either beyond a physical wall.
            left += FixedPoint.FromRaw(excess / 2);
            right = left + limit;
        }
        else
        {
            // Round both rejected shares up: at most one Q16 unit of slack and
            // exactly the same answer after seat exchange or horizontal mirror.
            long Trim(long delta) => (long)(((Int128)excess * delta + total - 1) / total);
            left += FixedPoint.FromRaw(Trim(outwardLeft));
            right -= FixedPoint.FromRaw(Trim(outwardRight));
        }
        return reversed ? (right, left) : (left, right);
    }

    /// <summary>
    /// 默认演示场地：X ∈ [-640, 640]（与 1280 宽的 Godot 视口对齐）、地面 0、
    /// 最小中心间距 60（色块宽 60，相接即止）。
    /// </summary>
    public static StageDefinition CreateDefault(FixedPoint? minimumFighterSeparation = null) => new(
        minX: -640,
        maxX: 640,
        groundY: FixedPoint.Zero,
        minimumFighterSeparation: minimumFighterSeparation ?? FixedPoint.FromInt(60));

    /// <summary>把 X 钳制到场地边界内（含边界；持续顶墙输入不会穿墙、不反弹）。</summary>
    public FixedPoint ClampX(FixedPoint x) =>
        x < MinX ? MinX : (x > MaxX ? MaxX : x);
}
