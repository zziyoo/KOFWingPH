using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.Commands;

/// <summary>Player-only queued-action window, separate from the recognizer's direction and chord history.</summary>
public static class ActionBufferOptions
{
    /// <summary>Eleven subsequent logic ticks at 60 Hz (F is also immediately actionable).</summary>
    public const int DefaultFrames = 11;
    public const int MaximumFrames = 12;

    /// <summary>Author opts in per move. A player ceiling or the blacklist can only shorten the window.
    /// This is the ordinary queued start, never a command/chord lifetime or an authored cancel.</summary>
    public static int EffectiveMoveFrames(MoveDefinition move, int? playerFrames = null)
    {
        ArgumentNullException.ThrowIfNull(move);
        if (playerFrames is < 0 or > MaximumFrames)
            throw new ArgumentOutOfRangeException(nameof(playerFrames));
        if (move.ExcludeFromActionBuffer || move.IsFollowUp || move.GuardCancel is not null)
            return 0;
        return Math.Min(move.ActionBufferFrames ?? 0, playerFrames ?? DefaultFrames);
    }

    internal static bool CanQueue(MoveDefinition move, int? playerFrames, int age = 0)
    {
        int window = EffectiveMoveFrames(move, playerFrames);
        return window > 0 && age <= window;
    }

    // Some chords are only decoded on the first controllable tick. A zero player queue disables
    // *carrying a result*, not the recognizer's chord window. A locked physical gesture still
    // needs author opt-in, so neither missing values nor a blacklist can leak via delayed decode.
    internal static bool AllowsLockedInput(MoveDefinition move, int? playerFrames, BufferedResult result, int frame) =>
        result.Match.RecognizedFrame == frame
            ? EffectiveMoveFrames(move) > 0
            : CanQueue(move, playerFrames, result.ActionAge(frame));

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
