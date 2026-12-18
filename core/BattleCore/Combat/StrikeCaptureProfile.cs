using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Leads from an actually landed air strike through a bind to a ground-only finisher.</summary>
public sealed record StrikeCaptureProfile
{
    public StrikeCaptureProfile(int firstHitTick, FixedPoint airOffsetX, FixedPoint airOffsetY,
        FixedPoint groundOffsetX, int groundTicks, string attackerClip, string targetClip, string targetGroundClip)
    {
        if (firstHitTick < 1 || groundTicks is < 1 or > 600 ||
            airOffsetY < FixedPoint.Zero || airOffsetY > FixedPoint.FromInt(150) ||
            airOffsetX < FixedPoint.Zero || airOffsetX > FixedPoint.FromInt(150) ||
            groundOffsetX < FixedPoint.Zero || groundOffsetX > FixedPoint.FromInt(150) ||
            string.IsNullOrWhiteSpace(attackerClip) || string.IsNullOrWhiteSpace(targetClip) ||
            string.IsNullOrWhiteSpace(targetGroundClip))
            throw new ArgumentException("Invalid air-strike capture configuration.");
        FirstHitTick = firstHitTick;
        AirOffsetX = airOffsetX;
        AirOffsetY = airOffsetY;
        GroundOffsetX = groundOffsetX;
        GroundTicks = groundTicks;
        AttackerClip = attackerClip;
        TargetClip = targetClip;
        TargetGroundClip = targetGroundClip;
    }

    public int FirstHitTick { get; }
    public FixedPoint AirOffsetX { get; }
    public FixedPoint AirOffsetY { get; }
    public FixedPoint GroundOffsetX { get; }
    public int GroundTicks { get; }
    public string AttackerClip { get; }
    public string TargetClip { get; }
    public string TargetGroundClip { get; }
}
