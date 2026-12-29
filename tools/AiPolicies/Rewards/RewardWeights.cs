using System.Collections.ObjectModel;
using System.Text.Json;
using NewKOF.AiExchange;

namespace NewKOF.AiPolicies;

// Contacts can occur without settlement. OrdinaryDamage and ReturnDamage are
// disjoint. Taken includes even the HP loss with no proven move attribution.
public enum RewardTerm
{
    OrdinaryDamage, ReturnDamage, Taken, HitContacts, Guards, OwnershipChanges,
    Knockouts, KnockedOut, DoubleKO, RoundResult, MatchResult,
    DirectionConflicts, UnfrozenFrames, FrozenFrames
}

public sealed class RewardWeights
{
    private readonly int[] _weights = new int[Enum.GetValues<RewardTerm>().Length];
    public static RewardWeights Zero { get; } = new();
    public string Sha256 { get; }
    public int this[RewardTerm term] => _weights[(int)term];

    public RewardWeights(params (RewardTerm Term, int Weight)[] entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var seen = new HashSet<RewardTerm>();
        foreach (var (term, weight) in entries)
        {
            if (!Enum.IsDefined(term) || !seen.Add(term) || weight is < -1000 or > 1000)
                throw new ArgumentException("Invalid or duplicate reward term.");
            _weights[(int)term] = weight;
        }
        Sha256 = Wire.Hash(Wire.Json(new { version = 1, weights = AsMap() }));
    }

    internal IReadOnlyDictionary<string, int> AsMap() =>
        new ReadOnlyDictionary<string, int>(Enum.GetValues<RewardTerm>().ToDictionary(t => t.ToString(), t => this[t]));

    public static RewardWeights Parse(ReadOnlyMemory<byte> json)
    {
        if (json.Length is 0 or > 4096) throw new InvalidDataException("Invalid configuration length.");
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 2 });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 2 ||
            !root.TryGetProperty("version", out var v) || v.ValueKind != JsonValueKind.Number ||
            !v.TryGetInt32(out int version) || version != 1 ||
            !root.TryGetProperty("weights", out var weights) || weights.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Expected a v1 weights object.");
        var pairs = new List<(RewardTerm, int)>();
        foreach (var p in weights.EnumerateObject())
        {
            if (!Enum.TryParse<RewardTerm>(p.Name, out var term) || term.ToString() != p.Name ||
                p.Value.ValueKind != JsonValueKind.Number || !p.Value.TryGetInt32(out int value))
                throw new InvalidDataException("Unknown term or invalid weight.");
            pairs.Add((term, value));
        }
        return new(pairs.ToArray());
    }
}
