using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Source-authored permission and recovery motion. Omitted means no air tech.</summary>
public sealed record AirTechProfile
{
    public AirTechProfile(InputBits buttons, int minimumReactionFrames, FixedPoint minimumHeight,
        int durationFrames, int protectionFrames, FixedPoint horizontalSpeed,
        FixedPoint upwardSpeed, FixedPoint gravity, bool descendingOnly = false)
    {
        const InputBits attacks = InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch | InputBits.HeavyKick;
        if (buttons == InputBits.None || (buttons & ~attacks) != 0)
            throw new ArgumentOutOfRangeException(nameof(buttons));
        if (minimumReactionFrames is < 0 or > 600 || durationFrames is < 1 or > 600 ||
            protectionFrames < 0 || protectionFrames > durationFrames)
            throw new ArgumentOutOfRangeException(nameof(durationFrames));
        if (minimumHeight < FixedPoint.Zero || minimumHeight > FixedPoint.FromInt(8192) ||
            horizontalSpeed < FixedPoint.Zero || horizontalSpeed > FixedPoint.FromInt(48) ||
            upwardSpeed < FixedPoint.Zero || upwardSpeed > FixedPoint.FromInt(48) ||
            gravity <= FixedPoint.Zero || gravity > FixedPoint.FromInt(MovementDefinition.MaxGravityUnits))
            throw new ArgumentOutOfRangeException(nameof(gravity));
        Buttons = buttons;
        MinimumReactionFrames = minimumReactionFrames;
        MinimumHeight = minimumHeight;
        DurationFrames = durationFrames;
        ProtectionFrames = protectionFrames;
        HorizontalSpeed = horizontalSpeed;
        UpwardSpeed = upwardSpeed;
        Gravity = gravity;
        DescendingOnly = descendingOnly;
    }

    public InputBits Buttons { get; }
    public int MinimumReactionFrames { get; }
    public FixedPoint MinimumHeight { get; }
    public int DurationFrames { get; }
    public int ProtectionFrames { get; }
    public FixedPoint HorizontalSpeed { get; }
    public FixedPoint UpwardSpeed { get; }
    public FixedPoint Gravity { get; }
    public bool DescendingOnly { get; }
}
