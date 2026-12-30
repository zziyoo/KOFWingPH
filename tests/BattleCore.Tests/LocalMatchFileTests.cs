using System.Security.Cryptography;
using NewKOF.BattleCore.Input;
using NewKOF.Game;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class LocalMatchFileTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("NewKOF-match-").FullName;
    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static LocalMatchFile Game() => new(
        new("P1", "P2", "s-1", "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF",
            0x1234ABCD, 2, 3, 99, null),
        [
            new([new(0, InputBits.Right, InputBits.Left)],
                [new(new(1, InputBits.LightPunch | InputBits.HeavyPunch, InputBits.Taunt),
                    Enumerable.Range(0, 32).Select(i => (byte)i).ToArray())]),
            new([], [new(new(0, InputBits.None, (InputBits)511), Enumerable.Repeat((byte)255, 32).ToArray())])
        ]);

    private string SavedPath()
    {
        Game().Save(_directory);
        return Assert.Single(Directory.GetFiles(_directory));
    }

    [Fact]
    public void ReplayLibraryListsLocalGamesOnlyNewestFirst()
    {
        Assert.Empty(LocalMatchFile.List(Path.Combine(_directory, "missing")));
        File.WriteAllText(Path.Combine(_directory, "practice.json"), "{}");
        File.WriteAllText(Path.Combine(_directory, "interrupted.tmp"), "");
        for (int i = 0; i < 101; ++i)
        {
            string path = Path.Combine(_directory, $"game_{i}.nkmr");
            File.WriteAllText(path, "incompatible");
            File.SetLastWriteTimeUtc(path, DateTime.UnixEpoch.AddDays(20000 + i));
        }
        Assert.Equal(Enumerable.Range(1, 100).Reverse().Select(i => $"game_{i}.nkmr"),
            LocalMatchFile.List(_directory));
    }

    [Fact]
    public void RepeatedSavesKeepOldFilesAndRoundTripBothSeatsAndRoundLocalClocks()
    {
        string path = SavedPath();
        Assert.EndsWith(".nkmr", path);
        byte[] payload = File.ReadAllBytes(path);
        // Independent Python struct.pack little-endian v1 fixture, including two round headers.
        Assert.Equal(233, payload.Length);
        Assert.Equal("A350464D6365383100F2225F7503D17D3415BB55C943AD48286CAF12E46FFB25",
            Convert.ToHexString(payload.AsSpan(^32..)));
        var game = Game();
        var second = game with { Header = game.Header with { DamageSeed = 0, ActionBuffer = 12 } };
        second.Save(_directory);
        Assert.Equal(2, Directory.GetFiles(_directory).Length);
        Assert.Equal(payload, File.ReadAllBytes(path));
        var read = LocalMatchFile.Load(_directory, Path.GetFileName(path));
        Assert.Equal(game.Header, read.Header);
        Assert.Equal(2, read.Rounds.Length);
        for (int r = 0; r < 2; ++r)
        {
            Assert.Equal(game.Rounds[r].Opening, read.Rounds[r].Opening);
            var first = Assert.Single(read.Rounds[r].Frames);
            Assert.Equal(game.Rounds[r].Frames[0].Input, first.Input);
            Assert.Equal(game.Rounds[r].Frames[0].Digest, first.Digest);
        }
        var other = Assert.Single(LocalMatchFile.List(_directory), n => n != Path.GetFileName(path));
        Assert.Equal(second.Header, LocalMatchFile.Load(_directory, other).Header);
    }

    [Fact]
    public void MaxOpeningAndCommittedLengthsAreIndependentAndRoundTrip()
    {
        var game = Game();
        game.Rounds[1] = new(Enumerable.Range(0, 11).Select(FrameInput.Empty).ToArray(),
            Enumerable.Range(11, 36000).Select(i => new LocalMatchFrame(FrameInput.Empty(i), new byte[32])).ToArray());
        game.Save(_directory);
        var read = LocalMatchFile.Load(_directory, Assert.Single(LocalMatchFile.List(_directory)));
        Assert.Equal(11, read.Rounds[1].Opening.Length);
        Assert.Equal(36010, read.Rounds[1].Frames[^1].Input.Frame);
    }

    [Fact]
    public void InvalidInMemoryDataCannotPublishPartialOrUnreadableFiles()
    {
        var game = Game();
        var header = game.Header;
        foreach (var invalid in new[] { header with { Player1 = "../x" }, header with { Player2 = "" },
                     header with { Stage = new string('a', 65) }, header with { Configuration = "A" },
                     header with { ActionBuffer = -1 }, header with { ActionBuffer = 255 },
                     header with { Wins = 257 }, header with { MaxRounds = 259 }, header with { Seconds = 355 } })
            Assert.Throws<InvalidDataException>(() => (game with { Header = invalid }).Save(_directory));
        var first = game.Rounds[0];
        var frame = first.Frames[0];
        foreach (var invalid in new[] { new LocalMatchRound([], []), first with { Opening = new FrameInput[12] },
                     first with { Frames = new LocalMatchFrame[36001] }, first with { Opening = [FrameInput.Empty(1)] },
                     first with { Frames = [frame with { Input = FrameInput.Empty(0) }] },
                     first with { Frames = [frame with { Input = new(1, InputBits.None, InputBits.SourceZ) }] },
                     first with { Frames = [frame with { Digest = new byte[31] }] },
                     first with { Frames = [frame with { Digest = new byte[33] }] } })
            Assert.Throws<InvalidDataException>(() => (game with { Rounds = [first, invalid] }).Save(_directory));
        Assert.Empty(Directory.GetFiles(_directory));
    }

    private static byte[] Recheck(byte[] body) => [..body, ..SHA256.HashData(body)];

    [Theory]
    [InlineData(0, 0)]    // magic
    [InlineData(4, 0)]    // schema
    [InlineData(4, 2)]
    [InlineData(8, 22)]   // core
    [InlineData(12, 30)]  // Hz
    [InlineData(16, 29)]  // legacy state
    [InlineData(20, 0)]   // P1 length
    [InlineData(23, 65)]  // P2 length
    [InlineData(27, 47)]  // stage path separator
    [InlineData(30, 97)]  // lowercase configuration
    [InlineData(98, 0)]   // wins
    [InlineData(98, 6)]
    [InlineData(99, 2)]   // insufficient rounds
    [InlineData(99, 10)]
    [InlineData(100, 0)]  // timer
    [InlineData(100, 100)]
    [InlineData(101, 13)] // action buffer
    [InlineData(102, 0)]  // round count
    [InlineData(102, 4)]
    [InlineData(103, 12)] // opening count
    [InlineData(104, 0)]  // commit count
    [InlineData(105, 255)]
    [InlineData(107, 255)]
    [InlineData(108, 1)]  // opening index
    [InlineData(113, 2)]  // native Start
    [InlineData(115, 4)]  // native SourceC
    [InlineData(116, 0)]  // first commit after opening
    [InlineData(121, 2)]
    [InlineData(123, 8)]
    [InlineData(161, 2)]  // round two must start at zero
    public void FreshChecksumCannotExcuseInvalidHeadersCountsOrInputs(int offset, int value)
    {
        string path = SavedPath();
        byte[] body = File.ReadAllBytes(path)[..^32];
        body[offset] = (byte)value;
        File.WriteAllBytes(path, Recheck(body));
        if (offset < 103)
            Assert.Throws<InvalidDataException>(() => LocalMatchFile.Preview(_directory, Path.GetFileName(path)));
        Assert.Throws<InvalidDataException>(() => LocalMatchFile.Load(_directory, Path.GetFileName(path)));
    }

    [Fact]
    public void RejectsTruncationCorruptionTrailingBytesAndOversizeBeforeReturningAnyRound()
    {
        string path = SavedPath();
        byte[] valid = File.ReadAllBytes(path);
        byte[] corrupt = valid.ToArray();
        corrupt[124] ^= 1; // first state digest
        foreach (var bytes in new[] { Array.Empty<byte>(), valid[..^1], corrupt, Recheck(valid[..^33]),
                     Recheck([..valid[..^32], 0]), valid.Concat(new byte[] { 0 }).ToArray() })
        {
            File.WriteAllBytes(path, bytes);
            Assert.Throws<InvalidDataException>(() => LocalMatchFile.Load(_directory, Path.GetFileName(path)));
            Assert.Equal(bytes, File.ReadAllBytes(path));
        }
        using (var file = File.OpenWrite(path)) file.SetLength(13_000_000);
        Assert.Throws<InvalidDataException>(() => LocalMatchFile.Preview(_directory, Path.GetFileName(path)));
        Assert.Throws<InvalidDataException>(() => LocalMatchFile.Load(_directory, Path.GetFileName(path)));
    }

    [Theory]
    [InlineData("../test.nkmr")]
    [InlineData("subdir\\test.nkmr")]
    [InlineData("/test.nkmr")]
    [InlineData("C:game.nkmr")]
    [InlineData(".nkmr")]
    [InlineData("A.nkmr.tmp")]
    [InlineData("CON.nkmr")]
    public void OnlyLocalReplayFileNamesAreAccepted(string name)
    {
        Assert.Throws<InvalidDataException>(() => LocalMatchFile.Preview(_directory, name));
        Assert.Throws<InvalidDataException>(() => LocalMatchFile.Load(_directory, name));
    }

    [Fact]
    public void DirectoryAndFileLinksCannotRedirectReplayStorage()
    {
        if (OperatingSystem.IsWindows()) return; // Creating Windows symlinks may need elevation.
        string path = SavedPath();
        string alias = Path.Combine(_directory, "alias.nkmr");
        File.CreateSymbolicLink(alias, path);
        Assert.DoesNotContain("alias.nkmr", LocalMatchFile.List(_directory));
        Assert.Throws<InvalidDataException>(() => LocalMatchFile.Preview(_directory, "alias.nkmr"));
        Assert.Throws<InvalidDataException>(() => LocalMatchFile.Load(_directory, "alias.nkmr"));
        string link = Path.Combine(_directory, "link");
        Directory.CreateSymbolicLink(link, _directory);
        Assert.Throws<InvalidDataException>(() => Game().Save(link));
        Assert.Throws<InvalidDataException>(() => LocalMatchFile.Load(link, Path.GetFileName(path)));
        Assert.Equal(2, Directory.GetFiles(_directory).Length);
    }

    [Fact]
    public void MenuPreviewCanReadAValidHeaderButCannotAuthorizeACorruptBody()
    {
        string path = SavedPath();
        byte[] data = File.ReadAllBytes(path);
        data[124] ^= 1;
        File.WriteAllBytes(path, data);
        string name = Path.GetFileName(path);
        var shown = LocalMatchFile.Preview(_directory, name);
        Assert.Equal(Game().Header, shown);
        Assert.Throws<InvalidDataException>(() => LocalMatchFile.Load(_directory, name));
    }

    [Fact]
    public void PreviewRejectsShortHeadersAndFilesTooSmallForClaimedRounds()
    {
        string path = SavedPath();
        byte[] valid = File.ReadAllBytes(path);
        foreach (int length in new[] { 0, 1, 102, 103, 224 })
        {
            File.WriteAllBytes(path, valid[..length]);
            Assert.Throws<InvalidDataException>(() => LocalMatchFile.Preview(_directory, Path.GetFileName(path)));
        }
    }
}
