using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Optional AI usage context flags. Empty/None means all contexts.</summary>
[Flags]
public enum AiMoveContext
{
    None = 0,
    Neutral = 1 << 0,
    Punish = 1 << 1,
    Combo = 1 << 2,
    AntiAir = 1 << 3,
    Zoning = 1 << 4,
    Defense = 1 << 5,
    Okizeme = 1 << 6,
}

/// <summary>
/// Optional per-move AI tuning. All values are hints only: the controller still emits ordinary
/// input and the formal combat rules remain authoritative. Missing hints derive from move data.
/// </summary>
public sealed record MoveAiHints(
    double Weight,
    int Risk,
    bool AllowActive,
    double? MinDistance,
    double? MaxDistance,
    int ComboPriority,
    AiMoveContext Contexts);

/// <summary>Optional character-level AI hints. Null hints mean pure automatic derivation.</summary>
public sealed class FighterAiHints
{
    public FighterAiHints(FixedPoint? preferredDistance, IReadOnlyDictionary<string, MoveAiHints>? moves = null)
    {
        if (preferredDistance is { } distance && (distance <= FixedPoint.Zero || distance > FixedPoint.FromInt(640)))
            throw new ArgumentOutOfRangeException(nameof(preferredDistance), "AI preferredDistance must be in (0, 640].");
        PreferredDistance = preferredDistance;
        var copy = new Dictionary<string, MoveAiHints>(StringComparer.Ordinal);
        if (moves is not null)
            foreach (var pair in moves.OrderBy(p => p.Key, StringComparer.Ordinal))
                copy.Add(pair.Key, pair.Value);
        Moves = copy;
    }

    public FixedPoint? PreferredDistance { get; }
    public IReadOnlyDictionary<string, MoveAiHints> Moves { get; }
}
