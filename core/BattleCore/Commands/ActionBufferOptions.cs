namespace NewKOF.BattleCore.Commands;

/// <summary>Player-only queued-action window, separate from the recognizer's direction and chord history.</summary>
public static class ActionBufferOptions
{
    /// <summary>Eleven subsequent logic ticks at 60 Hz (F is also immediately actionable).</summary>
    public const int DefaultFrames = 11;
    public const int MaximumFrames = 12;

    internal static int? EffectiveFrames(CommandDefinition command, int? playerFrames)
    {
        if (playerFrames is null or 0)
            return playerFrames;

        // Character-authored root/helper reservations are special rules, not the ordinary queue.
        // An explicit player zero above opts out of their queue as well, without changing parsing.
        return command.BufferPolicy is not null || command.ReserveGroundInput
            ? null : playerFrames;
    }
}
