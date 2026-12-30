using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Input;
using NewKOF.Game;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;
using static NewKOF.AiPolicies.DatasetSplit;

namespace NewKOF.AiPolicies.Tests;

// Share the live MatchSession fixture and writer with the single-file tests.
public sealed partial class RecordingEvaluationTests
{
    private sealed record Pin(string File, string Sha256, string SetupSha256,
        string? Split = "train", string? GroupWith = null);
    private string PathFor(string name) => Path.Combine(_temp, name);

    private Pin PinFile(string name, LocalMatchFile tape)
    {
        string path = PathFor(name);
        File.Move(Save(tape), path);
        return new(name, Hash(File.ReadAllBytes(path)), tape.Header.Configuration);
    }

    private string Manifest(Pin[] files, uint? seed = null)
    {
        string path = PathFor("files.json");
        File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(new { version = 1, files, seed },
            new JsonSerializerOptions(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull }));
        return path;
    }

    private static LocalMatchFile Short(int tick, int seat = 0, InputBits keys = Right,
        uint seed = 15731, int intro = 0)
    {
        var config = new RecordingProfile(Profile().Header with { DamageSeed = seed });
        return Play(config, (_, i) => Swap(i, i == tick ? keys : None, None, seat), null, intro);
    }

    [Fact]
    public void SplitIndexIsStableAcrossNamesOrderAndDuplicateContents()
    {
        Pin a = PinFile("a.nkmr", Short(3));
        Pin copy = PinFile("another.nkmr", Short(3));
        Pin b = PinFile("b.nkmr", Short(5)) with { Split = "validation" };
        Pin c = PinFile("c.nkmr", Short(9)) with { Split = "test" };
        Assert.Equal(a.Sha256, copy.Sha256);
        var data = RecordingDataset.Open(Manifest([a, b, c]));
        var key = data.Index.IndexSha256;
        var repeat = RecordingDataset.Open(Manifest([c, copy, b, copy, a]), key);
        Assert.Equal(key, repeat.Index.IndexSha256);
        Assert.All(data.Index.Partitions, p =>
        {
            Assert.Equal((1, 120), (p.Groups, p.Samples));
            Assert.Equal(0, Assert.Single(p.Matches).FirstSample);
        });
        Assert.Equal(new[] { a.Sha256, b.Sha256, c.Sha256 }, Enum.GetValues<DatasetSplit>()
            .Select(split => repeat.Samples(split)[0].FileSha256));
        Assert.Equal("unknown", data.Index.ActorIdentity);
        Assert.Equal("unavailable", data.Index.PlayerActionLabels);
        Assert.Equal(RewardWeights.Zero.Sha256, data.Index.WeightsSha256);
        Assert.Throws<DatasetConflictException>(() => RecordingDataset.Open(Manifest([b, c]), key));
        Assert.Throws<DatasetConflictException>(() => RecordingDataset.Open(Manifest([a with { Split = "test" }, b, c]), key));
        Assert.Throws<ArgumentOutOfRangeException>(() => data.Samples((DatasetSplit)4));
        Assert.Throws<NotSupportedException>(() => ((IList<RecordingSample>)data.Samples(Test)).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<DatasetPartition>)data.Index.Partitions).Clear());
    }

    [Fact]
    public void EachAliasMustMatchItsPinBeforeDeduplicationAndSnapshotsDoNotReopenFiles()
    {
        var a = PinFile("a.nkmr", Short(7));
        var b = PinFile("b.nkmr", Short(7));
        var index = RecordingDataset.Open(Manifest([a, b]));
        Assert.Throws<DatasetConflictException>(() => RecordingDataset.Open(Manifest([a, b with { Split = "test" }])));
        Assert.Throws<DatasetConflictException>(() => RecordingDataset.Open(Manifest([a, a with { Split = "validation" }])));
        Assert.Throws<DatasetConflictException>(() => RecordingDataset.Open(Manifest([a, b with { GroupWith = a.Sha256 }])));
        Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(Manifest([a with { GroupWith = new string('0', 64) }])));
        File.Copy(Save(Short(18)), PathFor(b.File), overwrite: true);
        Assert.Throws<DatasetConflictException>(() => RecordingDataset.Open(Manifest([a, b])));
        File.WriteAllBytes(PathFor(b.File), [1, 2]);
        Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(Manifest([a, b])));
        Assert.Equal(120, index.Samples(Train).Count);
        Assert.Equal(Right, index.Samples(Train)[14].Submitted);
    }

    [Theory]
    [InlineData(0, Left | Down | Taunt)]
    [InlineData(1, Right | Down | Taunt)]
    [InlineData(1, Left | Down | Taunt)]
    [InlineData(1, Left | Right | Down | Taunt)]
    public void SeatMirrorsGroupAcrossIntroAndSeedChanges(int seat, InputBits opposite)
    {
        var original = opposite.HasFlag(Left | Right) ? opposite : Right | Down | Taunt;
        Pin a = PinFile("a.nkmr", Short(2, 0, original));
        Pin b = PinFile("b.nkmr", Short(2, seat, opposite, uint.MaxValue, 11));
        Assert.NotEqual(a.Sha256, b.Sha256);
        Assert.Throws<DatasetConflictException>(() => RecordingDataset.Open(Manifest([a, b with { Split = "test" }])));
        var split = RecordingDataset.Open(Manifest([a, b])).Index.Partitions[0];
        Assert.Equal((2, 1, 240), (split.Matches.Count, split.Groups, split.Samples));
        Assert.Equal(new[] { 0, 120 }, split.Matches.Select(r => r.FirstSample));
        Assert.Equal(split.Matches[0].GroupSha256, split.Matches[1].GroupSha256);
    }

    [Fact]
    public void FullRoundsBindTransitivelyAcrossMatchesButNotFrameByFrameFlips()
    {
        var a = PinFile("a.nkmr", Short(8));
        var bridge = PinFile("bridge.nkmr", Play(Profile(wins: 2), (round, i) =>
            new(i, i == 8 * round ? Right : None, None), null, 0, 2, 11));
        var c = PinFile("c.nkmr", Short(24, 1, Left));
        var separate = RecordingDataset.Open(Manifest([a, c with { Split = "test" }]));
        Assert.Equal(120, separate.Samples(Test).Count);
        Assert.Throws<DatasetConflictException>(() =>
            RecordingDataset.Open(Manifest([a, bridge, c with { Split = "test" }])));
        var together = RecordingDataset.Open(Manifest([a, bridge, c]));
        Assert.Equal(1, together.Index.Partitions[0].Groups);
        Assert.Equal(600, together.Samples(Train).Count);
        Pin x = PinFile("x.nkmr", Play(Profile(), (_, i) => new(i, i is 6 or 7 ? Left : None, None)));
        Pin y = PinFile("y.nkmr", Play(Profile(), (_, i) => new(i, i == 6 ? Left : i == 7 ? Right : None, None)));
        Assert.Equal(2, RecordingDataset.Open(Manifest([x, y])).Index.Partitions[0].Groups);
    }

    [Fact]
    public void SeededGroupsAreRepeatableAndNeverSplitAnExplicitRelation()
    {
        Pin a = PinFile("a.nkmr", Short(1)) with { Split = null };
        Pin b = PinFile("b.nkmr", Short(7)) with { Split = null, GroupWith = a.Sha256 };
        Pin c = PinFile("c.nkmr", Short(19)) with { Split = null, GroupWith = b.Sha256 };
        var first = RecordingDataset.Open(Manifest([a, b, c], 0));
        var second = RecordingDataset.Open(Manifest([c, b, a], 0));
        Assert.Equal(first.Index.IndexSha256, second.Index.IndexSha256);
        Assert.NotEqual(first.Index.IndexSha256, RecordingDataset.Open(Manifest([a, b, c], 1)).Index.IndexSha256);
        var used = Assert.Single(first.Index.Partitions, p => p.Samples != 0);
        Assert.Equal((1, 3, 360), (used.Groups, used.Matches.Count, used.Samples));
        Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(Manifest([a, b])));
        Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(Manifest([a with { Split = "train" }], 0)));
    }

    [Fact]
    public void SamplesRespectIntroRoundAndKoMaskBoundaries()
    {
        var tape = Play(Profile(wins: 2, seconds: 20), (_, i) => i < 25 ? new(i, Right, Left) :
            new(i, i % 14 == 0 ? LightKick : Down, Down), null, 2, 11);
        var pin = PinFile("ko.nkmr", tape);
        var data = RecordingDataset.Open(Manifest([pin]));
        var rows = data.Samples(Train);
        var original = RecordingEvaluation.Open(PathFor(pin.File));
        var match = Assert.Single(data.Index.Partitions[0].Matches);
        Assert.Equal(original.Evaluate().Rewards.EvaluationSha256, match.EvaluationSha256);
        Assert.Equal(2 * tape.Rounds.Sum(r => r.Frames.Length), rows.Count);
        Assert.Equal(new[] { 2, 11 }, match.Rounds.Select(r => r.FirstFrame));
        Assert.Equal(4, rows.Count(r => r.RoundEnded));
        Assert.Equal(2, rows.Count(r => r.MatchEnded));
        Assert.Contains(rows, row => row.InOutro && row.Submitted != row.Effective);
        Assert.Equal(rows.Count, rows.DistinctBy(r => (r.FileSha256, r.Before.Round, r.Before.Frame, r.Seat)).Count());
        Assert.All(rows, row => Assert.Null(row.PlayerActionLabel));
        for (int seat = 0; seat < 2; seat++)
        {
            int i = seat;
            foreach (var expected in original.Samples(seat))
            {
                var row = rows[i];
                Assert.Equal(expected with { Facts = row.Facts }, row);
                Assert.Equal(expected.Facts.ToArray(), row.Facts.ToArray());
                i += 2;
            }
        }
    }

    [Fact]
    public void RejectOverBudgetTraversalOrSymlinkBeforeReadingMatches()
    {
        Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(Manifest([])));
        var a = PinFile("a.nkmr", Short(0));
        Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(Manifest(Enumerable.Repeat(a, 65).ToArray())));
        foreach (string invalid in new[] { "../a.nkmr", "*/a.nkmr", "C:\\a.nkmr", "file://a.nkmr", "a.json" })
            Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(Manifest([a with { File = invalid }])));
        string path = Manifest([a]);
        File.WriteAllText(path, new string(' ', 65537));
        Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(path));
        var malformed = System.Text.Encoding.UTF8.GetBytes("{\"version\":1,\"files\":[{\"file\":\"a.nkmr\"}]}");
        malformed[Array.IndexOf(malformed, (byte)'a')] = 0x90;
        File.WriteAllBytes(path, malformed);
        Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(path));
        if (OperatingSystem.IsLinux())
        {
            File.CreateSymbolicLink(PathFor("link.nkmr"), PathFor(a.File));
            Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(Manifest([a with { File = "link.nkmr" }])));
            File.CreateSymbolicLink(PathFor("link.json"), Manifest([a]));
            Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(PathFor("link.json")));
        }
    }

    [Fact]
    public void ChangingBothSubmittedLanesDuringKoCannotSeparateIdenticalEffectiveSequences()
    {
        var trace = new List<ReflectionStudy.Frame>();
        var profile = Profile(seconds: 20);
        FrameInput Inputs(int i) => i < 25 ? new(i, Right, Left) :
            new(i, i % 14 == 0 ? LightKick : Down, Down);
        var tape = Play(profile, (_, i) => Inputs(i), trace);
        int masked = trace.FindIndex(t => t.Before.RoundOutro.IsActive);
        Assert.True(masked > 0);
        var altered = Play(profile, (_, i) => i < masked ? Inputs(i) : new(i, HeavyPunch, LightPunch));
        var a = PinFile("natural.nkmr", tape);
        var b = PinFile("held.nkmr", altered);
        Assert.NotEqual(a.Sha256, b.Sha256);
        for (int seat = 0; seat < 2; seat++)
        {
            var first = tape.Rounds[0].Frames[masked].Input.ForPlayer(seat);
            Assert.NotEqual(first, altered.Rounds[0].Frames[masked].Input.ForPlayer(seat));
        }
        Assert.Throws<DatasetConflictException>(() =>
            RecordingDataset.Open(Manifest([a, b with { Split = "test" }])));
        var together = RecordingDataset.Open(Manifest([a, b]));
        var rows = together.Samples(Train);
        Assert.Equal(rows.Take(rows.Count / 2).Select(r => r.Effective),
            rows.Skip(rows.Count / 2).Select(r => r.Effective));
    }

    [Fact]
    public void CorrectManifestPinsCannotAuthorizeAChangedConfigurationOrOldRecordingVersion()
    {
        var tape = Short(3);
        var invalid = PinFile("changed.nkmr", tape with
            { Header = tape.Header with { Configuration = new string('A', 64) } });
        Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(Manifest([invalid])));
        var pin = PinFile("v0.nkmr", tape);
        var bytes = File.ReadAllBytes(PathFor(pin.File));
        bytes[4] = 0;
        System.Security.Cryptography.SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32)).CopyTo(bytes, bytes.Length - 32);
        File.WriteAllBytes(PathFor(pin.File), bytes);
        Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(Manifest([pin with { Sha256 = Hash(bytes) }])));
    }

    [Fact]
    public void RefuseOversizedFrameCountsBeforeSimulatingUntrustedContents()
    {
        var tape = Short(1);
        var rows = Enumerable.Range(0, 32769)
            .Select(i => new LocalMatchFrame(FrameInput.Empty(i), new byte[32])).ToArray();
        var round = new LocalMatchRound([], rows);
        var oversized = PinFile("too-long.nkmr", new(Profile(wins: 2).Header, [round, round]));
        var error = Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(Manifest([oversized])));
        Assert.Equal("Dataset frame limit.", error.Message);
        var pin = PinFile("too-large.nkmr", tape);
        using (var stream = File.OpenWrite(PathFor(pin.File))) stream.SetLength(32 * 1024 * 1024 + 1);
        error = Assert.Throws<InvalidDataException>(() => RecordingDataset.Open(Manifest([pin])));
        Assert.Equal("Input byte limit.", error.Message);
    }
}
