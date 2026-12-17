using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

/// <summary>Production automatic air roll and AB eligibility for an unscripted hit-induced fall.</summary>
public readonly record struct HitRecoveryState(
    int AutomaticAirTechTicks = 0, int GroundTechInputTicks = 0, bool ForcedKnockdown = false)
{
    internal bool IsValidFor(FighterState fighter) => this == default ||
        fighter.LogicState == FighterLogicState.AirHitstun && fighter.LaunchReaction is null &&
        AutomaticAirTechTicks >= 0 && GroundTechInputTicks is >= 0 and <= 60 &&
        (AutomaticAirTechTicks > 0
            ? GroundTechInputTicks == 0 && !ForcedKnockdown && fighter.LandingKnockdownFrames == 0
            : fighter.LandingKnockdownFrames > 0 && (!ForcedKnockdown || GroundTechInputTicks == 0));
}
