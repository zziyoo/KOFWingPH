using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Presentation;

/// <summary>Only presentation. The fallback never edits the authoritative anchor or hitboxes.</summary>
public readonly record struct AirTechPose(string? SpriteClip, int Tick, float FallbackRotationDegrees)
{
    public static AirTechPose? Resolve(FighterState fighter, bool hasAirRoll, bool hasGroundRoll)
    {
        if (fighter.RecoveryAfterHit.AutomaticAirTechTicks <= 0)
            return null;
        int tick = fighter.RecoveryAfterHit.AutomaticAirTechTicks - 1;
        // Prefer this fighter's own authored roll. An unbound preview can visibly tumble
        // using its own pose. One turn over the imported roll's length is cosmetic only.
        string? clip = hasAirRoll ? "launch_AirTech" : hasGroundRoll ? "launch_Tech" : null;
        int delay = PlayerHitRecovery.DefaultGroundTech.DurationFrames;
        float angle = 360f * Math.Min(tick + 1, delay) / delay;
        if (fighter.Facing == Facing.Left)
            angle = -angle;
        return new AirTechPose(clip, tick, angle);
    }
}
