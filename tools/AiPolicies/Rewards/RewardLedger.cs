using System.Collections.ObjectModel;
using NewKOF.AiExchange;
using NewKOF.BattleCore;

namespace NewKOF.AiPolicies;

public sealed record RewardSource(string Kind, string Id, string Sha256, string SetupSha256,
    uint? PolicySeed, uint? DamageSeed, int? ExchangeVersion, int StateVersion);
public readonly record struct RewardFact(int Round, int Frame, int Seat, RewardTerm Term, int Units)
{
    public long Points(RewardWeights weights) => checked((long)Units * weights[Term]);
}
public sealed record RewardLine(long Units, long Points);
public sealed record SeatEvaluation(long Score, int UnassignedOutgoingDamage, int ResponsesWithoutConfirmedTurn,
    IReadOnlyDictionary<string, RewardLine> Lines);
public sealed record RewardReport(RewardSource Source, int Frames, int RoundsEnded, bool MatchEnded,
    IReadOnlyDictionary<string, int> Diagnostics, string EvidenceSha256, string WeightsSha256,
    IReadOnlyDictionary<string, int> Weights, SeatEvaluation P1, SeatEvaluation P2, string EvaluationSha256)
{
    public int Version => RewardLedger.Version;
    public int CoreVersion => BattleCoreInfo.CoreVersion;
    public int Hz => BattleCoreInfo.LogicFrameRate;
    public string PlayerActionLabels => "unavailable";
    public string InvalidActionIntent => "unknown";
}

/// <summary>Committed facts can be evaluated repeatedly. No player label or external event file is accepted.</summary>
public sealed class RewardLedger
{
    public const int Version = 1;
    public IReadOnlyList<RewardFact> Facts { get; }
    public RewardSource Source { get; }
    public string EvidenceSha256 { get; }
    private readonly int _frames, _rounds;
    private readonly bool _finished;
    private readonly IReadOnlyDictionary<string, int> _flags;
    private readonly int[] _unknown, _unconfirmed;

    internal RewardLedger(RewardSource source, int frames, int rounds, bool finished,
        List<RewardFact> facts, SortedDictionary<string, int> flags, int[] unknown, int[] unconfirmed)
    {
        Source = source;
        (_frames, _rounds, _finished) = (frames, rounds, finished);
        Facts = Array.AsReadOnly(facts.ToArray());
        _flags = new ReadOnlyDictionary<string, int>(new SortedDictionary<string, int>(flags, StringComparer.Ordinal));
        _unknown = unknown.ToArray();
        _unconfirmed = unconfirmed.ToArray();
        EvidenceSha256 = Wire.Hash(Wire.Json(new { Version, BattleCoreInfo.CoreVersion, BattleCoreInfo.LogicFrameRate,
            Source, frames, rounds, finished, Facts, diagnostics = _flags, unknown = _unknown, unconfirmed = _unconfirmed }));
    }

    public static RewardLedger ReadExchange(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is 0 or > Wire.MaxBytes) throw new InvalidDataException();
        return ReadOwned(bytes.ToArray());
    }

    // Reverify against the current schema and expiry even if the caller retained a verified match.
    public static RewardLedger ReadMatch(VerifiedMatch game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return ReadOwned(game.Encode());
    }

    internal static RewardLedger ReadOwned(byte[] data)
    {
        var builder = new RewardBuilder();
        var report = CreditAudit.Read(data, builder);
        return builder.Finish(report.Flags);
    }

    public RewardReport Evaluate(RewardWeights? weights = null)
    {
        weights ??= RewardWeights.Zero;
        SeatEvaluation Seat(int seat)
        {
            var totals = new long[Enum.GetValues<RewardTerm>().Length];
            foreach (var fact in Facts)
                if (fact.Seat == seat)
                    totals[(int)fact.Term] = checked(totals[(int)fact.Term] + fact.Units);
            var lines = new Dictionary<string, RewardLine>();
            long score = 0;
            foreach (var term in Enum.GetValues<RewardTerm>())
            {
                long units = totals[(int)term], points = checked(units * weights[term]);
                score = checked(score + points);
                lines.Add(term.ToString(), new(units, points));
            }
            return new(score, _unknown[seat], _unconfirmed[seat], new ReadOnlyDictionary<string, RewardLine>(lines));
        }
        var first = Seat(0);
        var second = Seat(1);
        string digest = Wire.Hash(Wire.Json(new { Version, EvidenceSha256, weights.Sha256, first, second }));
        return new(Source, _frames, _rounds, _finished, _flags, EvidenceSha256, weights.Sha256,
            weights.AsMap(), first, second, digest);
    }
}
