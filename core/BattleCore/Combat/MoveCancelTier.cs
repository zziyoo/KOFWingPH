using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// 取消层级（数值越小越低）：低级招式可取消更高级招式。
/// 轻攻击 &lt; 重攻击（含站CD）&lt; 特殊技（6A/3C）&lt; 必杀技 &lt; 超必杀 &lt; 潜在超必杀（预留）。
/// </summary>
public enum MoveCancelTier
{
    /// <summary>不参与普通技/必杀层级（投技、AB 回避、系统动作等）。</summary>
    None = 0,
    LightAttack = 1,
    HeavyAttack = 2,
    CommandNormal = 3,
    Special = 4,
    Super = 5,

    /// <summary>潜在超必杀（预留槽位，对应 <see cref="SuperTier.Potential"/>；招式尚未实装）。</summary>
    PotentialSuper = 6,
}

public static class MoveCancelTiers
{
    private const InputBits LightButtons = InputBits.LightPunch | InputBits.LightKick;
    private const InputBits HeavyButtons = InputBits.HeavyPunch | InputBits.HeavyKick;
    private const InputBits AttackButtons = LightButtons | HeavyButtons;

    public static MoveCancelTier Classify(MoveDefinition move, CommandDefinition? command)
    {
        ArgumentNullException.ThrowIfNull(move);
        // Exclude system actions first, even if they have a power cost.
        if (move.IsFollowUp || move.GuardCancel is not null || move.MaxMode is not null ||
            command?.RequiredButtons == InputBits.Taunt)
            return MoveCancelTier.None;
        if (move.SuperTier == SuperTier.Potential)
            return MoveCancelTier.PotentialSuper;
        if (IsSuper(move))
            return MoveCancelTier.Super;
        if (command is null || move.Throws.Count > 0)
            return MoveCancelTier.None;

        InputBits buttons = command.RequiredButtons & AttackButtons;
        bool singleButton = buttons is InputBits.LightPunch or InputBits.LightKick
            or InputBits.HeavyPunch or InputBits.HeavyKick;
        if (!singleButton)
            return command.RequiredButtons == HeavyButtons && command.ChargeHoldFrames == 0 &&
                command.DirectionSequence.All(d => d is CommandDirection.Neutral or CommandDirection.Back or CommandDirection.Forward)
                ? MoveCancelTier.HeavyAttack
                : MoveCancelTier.None;

        IReadOnlyList<CommandDirection> dirs = command.DirectionSequence;
        if (command.ChargeHoldFrames > 0)
            return MoveCancelTier.Special;

        if (dirs.Count == 0 || dirs.All(d => d == CommandDirection.Neutral) ||
            (move.AllowedFrom == MoveAllowedStates.Crouching && dirs is [CommandDirection.Down]))
            return buttons is InputBits.LightPunch or InputBits.LightKick
                ? MoveCancelTier.LightAttack : MoveCancelTier.HeavyAttack;

        if (dirs.Count == 1 && dirs[0] != CommandDirection.Down &&
            move.Projectiles.Count == 0 && (move.AllowedFrom & MoveAllowedStates.Airborne) == 0)
            return MoveCancelTier.CommandNormal;

        return (move.AllowedFrom & (MoveAllowedStates.Standing | MoveAllowedStates.Crouching)) != 0
            ? MoveCancelTier.Special
            : MoveCancelTier.None;
    }

    private static bool IsSuper(MoveDefinition move) =>
        move.PowerCost > 0 || move.RequiresMaxMode || move.PowerCostInMaxMode is not null ||
        move.SuperPause is not null || move.SuperTier is SuperTier.Normal or SuperTier.Max;
}
