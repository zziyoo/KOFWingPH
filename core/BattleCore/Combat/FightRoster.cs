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
    /// 每次攻击实际扣血前调用一次。传入原生结算后的整数伤害和当前归属席位。
    /// 双方倍率合乘后一次四舍五入，正伤害至少为 1。零倍率可归零，自损不参与。
    /// </summary>
    public int ScaleAttackDamage(int attacker, int defender, int damage)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        int outgoing = Fighter(attacker).OutgoingDamageUnits;
        int incoming = Fighter(defender).IncomingDamageUnits;
        const long divisor = (long)FighterDefinition.MultiplierScale * FighterDefinition.MultiplierScale;
        long product = (long)outgoing * incoming;
        if (attacker == defender || product == divisor || damage == 0)
            return damage;
        if (product == 0)
            return 0;

        // 三个非负 Int32 的乘积小于 2^93。只在返回整数伤害时检查溢出。
        Int128 scaled = ((Int128)damage * product + divisor / 2) / divisor;
        return Math.Max(1, checked((int)scaled));
    }

    /// <summary>空配置：双方都没有指令与招式（等价于阶段 01–03 的默认行为）。</summary>
    public static FightRoster CreateEmpty() => new(
        new FighterDefinition("EmptyP1", Array.Empty<Commands.CommandDefinition>(),
            Array.Empty<MoveDefinition>()),
        new FighterDefinition("EmptyP2", Array.Empty<Commands.CommandDefinition>(),
            Array.Empty<MoveDefinition>()));
}
