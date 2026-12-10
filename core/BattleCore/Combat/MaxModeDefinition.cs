namespace NewKOF.BattleCore.Combat;

/// <summary>
/// MAX 模式发动配置（原版 State 750 / <c>var(40)</c>）。
///
/// <para>原版依据（固定 B1.5 泰利 98 版）：</para>
/// <list type="bullet">
/// <item><c>Terry.cmd:1290-1300</c>：地面、<c>power &gt;= 1000</c>、<c>var(40) = 0</c> 时进入 750。</item>
/// <item><c>Terry.cns:1979-1987</c>：<c>AnimElem = 3</c> 时 <c>PowerAdd = -1000</c> 且
///       <c>var(40) = 1200</c>。</item>
/// <item><c>Terry.air</c> Action 750：4/2/14/3/4 tick，第三元素从有效 tick 6 开始。</item>
/// </list>
///
/// <para>该配置挂在 <see cref="MoveDefinition"/> 上：资格不满足时输入不被消费；
/// 扣除与计时只在 <see cref="PowerCostFrame"/> 对应的有效招式 tick 发生一次。</para>
/// </summary>
public sealed class MaxModeDefinition
{
    /// <summary>MAX 计时上限（60 秒）；原版 1200 帧 = 20 秒。</summary>
    public const int MaxDurationFrames = 3600;

    public MaxModeDefinition(int powerCost, int powerCostFrame, int durationFrames)
    {
        if (powerCost is < 1 or > 3000)
            throw new ArgumentOutOfRangeException(nameof(powerCost), powerCost,
                "MAX 发动能量消耗必须在 1..3000 内。");
        if (powerCostFrame < 0)
            throw new ArgumentOutOfRangeException(nameof(powerCostFrame), powerCostFrame,
                "MAX 扣能量帧不能为负。");
        if (durationFrames is < 1 or > MaxDurationFrames)
            throw new ArgumentOutOfRangeException(nameof(durationFrames), durationFrames,
                $"MAX 计时必须在 1..{MaxDurationFrames} 帧内。");

        PowerCost = powerCost;
        PowerCostFrame = powerCostFrame;
        DurationFrames = durationFrames;
    }

    /// <summary>发动时扣除的能量（原版 1000）。</summary>
    public int PowerCost { get; }

    /// <summary>扣除能量并置 MAX 计时的有效招式 tick（原版动画第三元素开始帧 = 6）。</summary>
    public int PowerCostFrame { get; }

    /// <summary>MAX 计时帧数（原版 1200）。</summary>
    public int DurationFrames { get; }
}
