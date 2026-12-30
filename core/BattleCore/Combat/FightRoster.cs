using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// 一场对局的双方角色配置（1v1 固定两名）。纯数据、构造期校验、不可变。
///
/// <para><see cref="CreateEmpty"/> 提供双方「无指令、无招式」的空配置，
/// 保持阶段 01–03 的默认行为（只有输入与帧推进，没有动作）。</para>
/// </summary>
public sealed class FightRoster
{
    private readonly int _p1AirTechAnimationFrames;
    private readonly int _p2AirTechAnimationFrames;

    /// <param name="player1">P1 侧角色配置。</param>
    /// <param name="player2">P2 侧角色配置（镜像对战允许传同一实例）。</param>
    /// <exception cref="ArgumentNullException">任一配置为 null。</exception>
    public FightRoster(FighterDefinition player1, FighterDefinition player2, int? actionBufferFramesOverride = null,
        bool usePlayerRecoveryRules = false, int? p1AirTechAnimationFrames = null, int? p2AirTechAnimationFrames = null)
    {
        Player1 = player1 ?? throw new ArgumentNullException(nameof(player1));
        Player2 = player2 ?? throw new ArgumentNullException(nameof(player2));
        if (actionBufferFramesOverride is < 0 or > ActionBufferOptions.MaximumFrames)
            throw new ArgumentOutOfRangeException(nameof(actionBufferFramesOverride));
        ActionBufferFramesOverride = actionBufferFramesOverride;
        UsePlayerRecoveryRules = usePlayerRecoveryRules;
        if (p1AirTechAnimationFrames < 0)
            throw new ArgumentOutOfRangeException(nameof(p1AirTechAnimationFrames));
        if (p2AirTechAnimationFrames < 0)
            throw new ArgumentOutOfRangeException(nameof(p2AirTechAnimationFrames));
        _p1AirTechAnimationFrames = p1AirTechAnimationFrames ?? PlayerHitRecovery.AutomaticAirTechFallbackFrames;
        _p2AirTechAnimationFrames = p2AirTechAnimationFrames ?? PlayerHitRecovery.AutomaticAirTechFallbackFrames;
    }

    // Stages 14–26 predate both directional C+D exclusivity and spending the
    // tech trigger. This is fixed match configuration, never a mutable global
    // or a player preference, and cannot be combined with live recovery rules.
    public static FightRoster ForFrozenReplay(FighterDefinition player1, FighterDefinition player2) =>
        new(player1, player2) { FrozenReplayInputs = true };

    internal bool FrozenReplayInputs { get; private init; }

    /// <summary>P1 侧角色配置。</summary>
    public FighterDefinition Player1 { get; }

    /// <summary>P2 侧角色配置。</summary>
    public FighterDefinition Player2 { get; }

    /// <summary>Frozen preference for this round/bout; null uses the schema's defaults.</summary>
    public int? ActionBufferFramesOverride { get; }

    /// <summary>Production recovery rules; historical research sessions keep their authored reactions.</summary>
    public bool UsePlayerRecoveryRules { get; }

    /// <summary>Selected character's authored finite roll, frozen when the bout starts.
    /// It controls displacement timing only; a pending air recovery still ends on landing or a valid hit.</summary>
    public int AirTechAnimationFramesFor(int seat) => seat switch
    {
        0 => _p1AirTechAnimationFrames,
        1 => _p2AirTechAnimationFrames,
        _ => throw new ArgumentOutOfRangeException(nameof(seat)),
    };

    public int? ActionBufferFramesFor(int seat) => Fighter(seat).UseStandardActionBuffer
        ? ActionBufferFramesOverride ?? ActionBufferOptions.DefaultFrames : null;

    /// <summary>双方均提供身体宽度时，面对面刚好接触的中心距。</summary>
    public FixedPoint? FacingGroundSeparation =>
        Player1.GroundBodyWidths is { } first && Player2.GroundBodyWidths is { } second
            ? first.Front + second.Front : null;

    /// <summary>按索引取角色配置（0 = P1，1 = P2）。</summary>
    public FighterDefinition Fighter(int index) => index switch
    {
        0 => Player1,
        1 => Player2,
        _ => throw new ArgumentOutOfRangeException(nameof(index), index, "仅支持 1v1（索引 0/1）。"),
    };

    /// <summary>
    /// 计算原生整数伤害经过双方平衡倍率后的值，尚未按剩余体力截断。
    /// 合乘后只四舍五入一次，正伤害在 1..Int32.MaxValue 内。零伤害和自损原样返回。
    /// </summary>
    public int ScaleAttackDamage(int attacker, int defender, int damage) =>
        ScaleAttackDamage(attacker, defender, damage, null);

    private int ScaleAttackDamage(int attacker, int defender, int damage, int? reflectionDamageUnits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        int outgoing = Fighter(attacker).OutgoingDamageUnits;
        int incoming = Fighter(defender).IncomingDamageUnits;
        Int128 divisor = (long)FighterDefinition.MultiplierScale * FighterDefinition.MultiplierScale;
        Int128 product = (long)outgoing * incoming;
        if (reflectionDamageUnits is { } scale)
        {
            product *= scale;
            divisor *= FighterDefinition.MultiplierScale;
        }
        if (attacker == defender || product == divisor || damage == 0)
            return damage;

        // 参数已在加载时严格校验。仅对舍入结果饱和，避免合法的大伤害在转回 int 时溢出。
        Int128 scaled = ((Int128)damage * product + divisor / 2) / divisor;
        return (int)Int128.Clamp(scaled, 1, int.MaxValue);
    }

    /// <summary>
    /// 统一攻击扣血入口。传入去重后的原生伤害，每次有效接触或投技伤害事件只调用一次。
    /// 先缩放再按当前体力算实扣；训练保护与回合裁决在本帧全部攻击结算后处理。
    /// </summary>
    internal (int HealthAfter, int AppliedDamage) SettleAttackDamage(
        int attacker, int defender, int currentHealth, int nativeDamage, int? reflectionDamageUnits = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(currentHealth);
        int applied = Math.Min(currentHealth, ScaleAttackDamage(attacker, defender, nativeDamage, reflectionDamageUnits));
        return (currentHealth - applied, applied);
    }

    /// <summary>空配置：双方都没有指令与招式（等价于阶段 01–03 的默认行为）。</summary>
    public static FightRoster CreateEmpty() => new(
        new FighterDefinition("EmptyP1", Array.Empty<Commands.CommandDefinition>(),
            Array.Empty<MoveDefinition>()),
        new FighterDefinition("EmptyP2", Array.Empty<Commands.CommandDefinition>(),
            Array.Empty<MoveDefinition>()));
}
