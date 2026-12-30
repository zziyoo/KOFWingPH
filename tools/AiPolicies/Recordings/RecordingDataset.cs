using System.Text.Json.Serialization;
using NewKOF.AiExchange;
using NewKOF.BattleCore;
using NewKOF.BattleCore.State;
using NewKOF.Game;

namespace NewKOF.AiPolicies;

public enum DatasetSplit { Train, Validation, Test }
public sealed class DatasetConflictException(string reason) : Exception(reason);

public sealed record IndexedRound(int Round, int FirstFrame, int Frames, int MaskedFrames);
public sealed record IndexedMatch(string FileSha256, string SetupSha256, string GroupSha256, uint DamageSeed,
    string EvidenceSha256, string EvaluationSha256, int FirstSample, int Frames, IReadOnlyList<IndexedRound> Rounds)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PrioritySha256 { get; internal init; }
}
public sealed record DatasetPartition(string Split, int Groups, int Samples, IReadOnlyList<IndexedMatch> Matches);
public sealed record DatasetIndex(int Version, uint? Seed, IReadOnlyList<DatasetPartition> Partitions,
    string IndexSha256)
{
    public int RecordingVersion => LocalMatchFile.Schema;
    public int CoreVersion => BattleCoreInfo.CoreVersion;
    public int StateVersion => BattleState.CurrentStateVersion;
    public int Hz => BattleCoreInfo.LogicFrameRate;
    public int LedgerVersion => RewardLedger.Version;
    public string WeightsSha256 => RewardWeights.Zero.Sha256;
    public string ActorIdentity => "unknown";
    public string PlayerActionLabels => "unavailable";
    public string ConfirmationHistory => "unavailable";
}

/// <summary>In-memory snapshot of explicitly selected, validated complete recordings.
/// Each partition is ordered by file SHA-256, round, logic frame, then seat.</summary>
public sealed class RecordingDataset
{
    internal const int MaxFrames = 65536;
    private const long MaxBytes = 32L * 1024 * 1024;
    private sealed record Game(Selection Selection, RecordingReport Report, RecordingSample[] Rows);
    private readonly IReadOnlyList<RecordingSample>[] _samples = new IReadOnlyList<RecordingSample>[3];
    public DatasetIndex Index { get; }

    public IReadOnlyList<RecordingSample> Samples(DatasetSplit split) =>
        Enum.IsDefined(split) ? _samples[(int)split] : throw new ArgumentOutOfRangeException(nameof(split));

    public static RecordingDataset Open(string manifestPath, string? expectedIndexSha256 = null)
    {
        if (expectedIndexSha256 != null) DatasetManifest.Digest(expectedIndexSha256);
        var data = new RecordingDataset(DatasetManifest.Read(manifestPath));
        if (expectedIndexSha256 != null && expectedIndexSha256 != data.Index.IndexSha256)
            throw new DatasetConflictException("Dataset index changed.");
        return data;
    }

    private RecordingDataset(DatasetManifest manifest)
    {
        var games = new SortedDictionary<string, Game>(StringComparer.Ordinal);
        var groups = new RecordingGroups();
        long bytes = 0;
        int frames = 0;
        foreach (var entry in manifest.Entries)
        {
            var file = new FileInfo(Path.Combine(manifest.Directory, entry.Name));
            if (file.LinkTarget != null) throw new InvalidDataException("Recording link.");
            long length = file.Length;
            if (length <= 0 || length > MaxBytes - bytes) throw new InvalidDataException("Input byte limit.");
            bytes += length;
            // Read every alias before deduplicating. A manifest hash is not evidence of file contents.
            var loaded = LocalMatchFile.Load(manifest.Directory, entry.Name, out string sha);
            if (sha != entry.Sha256 || loaded.Header.Configuration != entry.SetupSha256)
                throw new DatasetConflictException("File or setup pin mismatch.");
            if (games.TryGetValue(sha, out var prior))
            {
                if (entry.Split != prior.Selection.Split || entry.GroupWith != prior.Selection.GroupWith)
                    throw new DatasetConflictException("Conflicting assignments for identical content.");
                continue;
            }
            frames += loaded.Rounds.Sum(r => r.Frames.Length);
            if (frames > MaxFrames) throw new InvalidDataException("Dataset frame limit.");
            var game = RecordingEvaluation.FromLoaded(loaded, sha);
            var report = game.Evaluate();
            var rows = new RecordingSample[2 * report.Rewards.Frames];
            for (int seat = 0; seat < 2; seat++)
            {
                int i = 0;
                foreach (var row in game.Samples(seat)) rows[2 * i++ + seat] = row;
                if (2 * i != rows.Length) throw new InvalidDataException("Incomplete seat.");
            }
            groups.Add(sha, report, rows);
            games.Add(sha, new(entry, report, rows));
        }

        foreach (var (sha, game) in games)
            if (game.Selection.GroupWith is { } relative) groups.Join(sha, relative);
        var assigned = new Dictionary<string, (string Group, DatasetSplit Split)>(StringComparer.Ordinal);
        foreach (var family in games.Keys.GroupBy(groups.Root))
        {
            // SortedDictionary supplies a canonical order independent of filenames and manifest order.
            string group = RecordingGroups.GroupHash(family);
            var split = manifest.Seed is uint seed
                ? RecordingGroups.Assign(seed, group) : games[family.First()].Selection.Split!.Value;
            foreach (string sha in family)
            {
                if (games[sha].Selection.Split is { } requested && requested != split)
                    throw new DatasetConflictException("Related matches cannot cross partitions.");
                assigned.Add(sha, (group, split));
            }
        }

        var partitions = new List<DatasetPartition>();
        foreach (var split in Enum.GetValues<DatasetSplit>())
        {
            var matches = new List<IndexedMatch>();
            var samples = new List<RecordingSample>();
            foreach (var (sha, game) in games)
            {
                var (group, target) = assigned[sha];
                if (target != split) continue;
                var r = game.Report.Rewards;
                var rounds = game.Report.Rounds.Select(x =>
                    new IndexedRound(x.Round, x.OpeningInputs, x.Frames, x.MaskedFrames)).ToArray();
                matches.Add(new(sha, r.Source.SetupSha256, group, r.Source.DamageSeed!.Value,
                    r.EvidenceSha256, r.EvaluationSha256, samples.Count, r.Frames, Array.AsReadOnly(rounds))
                    { PrioritySha256 = game.Report.Priority?.Sha256 });
                samples.AddRange(game.Rows);
            }
            _samples[(int)split] = samples.AsReadOnly();
            partitions.Add(new(split.ToString().ToLowerInvariant(), matches.DistinctBy(g => g.GroupSha256).Count(),
                samples.Count, matches.AsReadOnly()));
        }
        var index = new DatasetIndex(1, manifest.Seed, partitions.AsReadOnly(), "");
        Index = index with { IndexSha256 = Wire.Hash(Wire.Json(index)) };
    }
}
