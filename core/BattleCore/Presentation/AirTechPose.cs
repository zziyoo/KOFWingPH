using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Presentation;

/// <summary>Only presentation. The fallback never edits the authoritative anchor or hitboxes.</summary>
public readonly record struct AirTechPose(string? SpriteClip, int Tick, float FallbackRotationDegrees)
{
    public const string AuthoredSpriteClip = "launch_AirTech";

    public static AirTechPose? Resolve(FighterState fighter, bool hasAirRoll, bool hasGroundRoll,
        int? authoredFrames = null, bool repeats = false)
    {
        if (fighter.RecoveryAfterHit.AutomaticAirTechTicks <= 0)
            return null;
        int tick = fighter.RecoveryAfterHit.AutomaticAirTechTicks - 1;
        // Prefer this fighter's own authored roll. An unbound preview can visibly tumble
        // using its own pose. One turn over the imported roll's length is cosmetic only.
        string? clip = hasAirRoll ? AuthoredSpriteClip : null;
        int delay = authoredFrames ?? PlayerHitRecovery.AutomaticAirTechFallbackFrames;
        float angle = tick < delay - 1 ? 360f * (tick + 1) / delay : 0f;
        // An automatic roll plays just once. A non-looping AIR clip can reach
        // its own terminal hold; a cyclic source stays on its final finite pose.
        if (repeats && authoredFrames.HasValue)
            tick = Math.Min(tick, Math.Max(0, authoredFrames.Value - 1));
        if (fighter.Facing == Facing.Left)
            angle = -angle;
        return new AirTechPose(clip, tick, angle);
    }
}
