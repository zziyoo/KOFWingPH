using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// 原版 Clsn3/Clsn2 玩家推挤的可选兼容配置（阶段 32）。
///
/// <para><b>启用方式</b>：只在一名角色的 <c>FighterDefinition</c> 上配置该对象不会改变任何行为；
/// 只有对局双方都配置时，整场对局才改用原版推挤规则。混用配置保持既有 D73/D94 规则，
/// 且结果与 P1/P2 座位无关（规则是双方对称谓词）。</para>
///
/// <para><b>证据</b>：Ikemen GO <c>CharList.pushDetection</c> 使用 <c>getClsnWorld(3)</c>
/// （站/蹲/空中/倒地尺寸盒）做 X/Y 重叠判定，并在双方 Clsn2 有重叠时按重叠宽度推开；
/// 空中尺寸盒的垂直范围沿用 <c>size.height</c>。未导入 weight/pushfactor 时按等权 50/50
/// 分摊（Terry 原版未配置 weight/pushfactor，默认均为 1）。</para>
/// </summary>
public sealed class OriginalPushDefinition
{
    /// <summary>尺寸盒高度上限（健全性边界）。</summary>
    public const int MaxHeightUnits = 8192;

    /// <param name="height">原版 <c>size.height</c>（世界单位，&gt; 0）：站/蹲/空中尺寸盒的垂直高度。</param>
    /// <param name="airCrossoverClearance">可选：空中角色脚底低于该高度时不得水平越过对手身位。
    /// null / 0 = 保持历史行为（只按尺寸盒 Y 重叠推挤）。</param>
    /// <param name="wallKnockbackTransfer">可选：受击/防御击退被场地边界挡住时，把未能应用的
    /// 位移转给攻击方（攻击方被向后推开）。false = 保持历史行为。</param>
    /// <exception cref="ArgumentOutOfRangeException">高度不在 (0, 8192] 内。</exception>
    public OriginalPushDefinition(FixedPoint height, FixedPoint? airCrossoverClearance = null,
        bool wallKnockbackTransfer = false, bool sweepAirCrossover = false)
    {
        if (height <= FixedPoint.Zero || height > FixedPoint.FromInt(MaxHeightUnits))
            throw new ArgumentOutOfRangeException(nameof(height), height,
                $"原版推挤尺寸盒高度必须在 (0, {MaxHeightUnits}] 内。");
        if (airCrossoverClearance is { } clearance &&
            (clearance < FixedPoint.Zero || clearance > FixedPoint.FromInt(MaxHeightUnits)))
            throw new ArgumentOutOfRangeException(nameof(airCrossoverClearance), clearance,
                $"空中越身高度必须在 [0, {MaxHeightUnits}] 内。");
        Height = height;
        AirCrossoverClearance = airCrossoverClearance is { } value && value > FixedPoint.Zero ? value : null;
        WallKnockbackTransfer = wallKnockbackTransfer;
        SweepAirCrossover = sweepAirCrossover;
    }

    /// <summary>尺寸盒高度（角色原点到盒顶）。</summary>
    public FixedPoint Height { get; }

    /// <summary>空中越身所需的最低脚底高度；null = 不启用低空身位限制。</summary>
    public FixedPoint? AirCrossoverClearance { get; }

    /// <summary>Use swept body and hurtbox geometry to prevent only real air-to-ground tunnelling.</summary>
    public bool SweepAirCrossover { get; }

    /// <summary>击退被墙挡住时是否把未应用位移转给攻击方；false = 历史行为。</summary>
    public bool WallKnockbackTransfer { get; }
}
