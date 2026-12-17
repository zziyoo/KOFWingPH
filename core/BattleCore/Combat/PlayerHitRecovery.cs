using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

internal static class PlayerHitRecovery
{
    // World units per 60 Hz tick. Automatic rolls inherit the previous trajectory,
    // but not a launcher's full terminal plunge. Manual AirTechProfile stays authored.
    internal static readonly FixedPoint AutomaticAirTechMaxFallSpeed = FixedPoint.FromInt(4);

    // Existing State 5201 / AIR 5200 evidence and five-tick latch (Stage 24).
    // Only GroundTech is read for an unscripted fall that successfully rolls.
    internal static readonly LaunchReactionProfile GroundRoll = new(
        4, FixedPoint.FromFraction(3, 4), 3, FixedPoint.FromFraction(1, 2), 13, 25, 8, 3, 2,
        groundTech: new GroundTechProfile(5, 28, 16, 8, FixedPoint.FromFraction(85, 100)));

    internal static GroundTechProfile DefaultGroundTech => GroundRoll.GroundTech!;

    // The existing no-art geometric fall makes one turn over the imported roll length.
    internal static int AutomaticAirTechFallbackFrames => DefaultGroundTech.DurationFrames;

    internal static bool Pressed(GroundTechProfile tech, InputBits now, InputBits held)
    {
        InputBits edges = now & ~held & tech.Buttons;
        return tech.RequireAllButtonEdges ? edges == tech.Buttons : (now & tech.Buttons) == tech.Buttons && edges != 0;
    }

    internal static int AdvanceTechInput(int remaining, bool pressed, GroundTechProfile profile) =>
        remaining > 0 ? remaining - 1 : pressed ? profile.InputBufferFrames : 0;

    internal static bool IsOrdinaryNormal(FighterDefinition definition, MoveDefinition move)
    {
        if (move.Attacks.Count == 0 || move.Projectiles.Count != 0 || move.Throws.Count != 0 ||
            move.IsFollowUp || move.GuardCancel is not null || move.MaxMode is not null ||
            move.SuperPause is not null || move.SuperTier != SuperTier.None || move.PowerCost != 0 ||
            move.PowerCostInMaxMode.HasValue || move.RequiresMaxMode)
            return false;
        CommandDefinition? input = definition.Commands.FirstOrDefault(c => c.CommandId == move.CommandId);
        if (input is null || input.ChargeHoldFrames > 0 || (input.RequiredButtons & DirectionResolver.AttackButtons) != input.RequiredButtons ||
            System.Numerics.BitOperations.PopCount((uint)input.RequiredButtons) != 1)
            return false;
        return input.DirectionSequence.Count == 0 ||
            input.DirectionSequence is [CommandDirection.Neutral] ||
            move.AllowedFrom == MoveAllowedStates.Crouching && input.DirectionSequence is [CommandDirection.Down];
    }

    internal static LaunchReactionProfile? ApplyGroundTechPermission(
        LaunchReactionProfile? profile, bool production, bool forceKnockdown)
    {
        if (!production || profile is null)
            return profile;
        return profile.WithGroundTech(forceKnockdown ? null : profile.GroundTech ?? DefaultGroundTech);
    }
}
