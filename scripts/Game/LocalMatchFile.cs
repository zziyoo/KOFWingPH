using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.Game;

internal sealed record LocalMatchHeader(string Player1, string Player2, string Stage, string Configuration,
    uint DamageSeed, int Wins, int MaxRounds, int Seconds, int? ActionBuffer)
{
    // The v1 witness uses the empty configuration and default JSON casing.
    internal LocalMatchHeader Bind(string p1Data, string p2Data, FightRoster roster,
        float startHalfDistance, StageDefinition bounds)
    {
        var header = this with { Configuration = "" };
        var configuration = JsonSerializer.SerializeToUtf8Bytes(new
        {
            header, p1Data, p2Data,
            p1Tech = roster.AirTechAnimationFramesFor(0), p2Tech = roster.AirTechAnimationFramesFor(1),
            StartHalfDistance = startHalfDistance, left = bounds.MinX.RawValue, right = bounds.MaxX.RawValue,
            floor = bounds.GroundY.RawValue, minimum = bounds.MinimumFighterSeparation.RawValue,
            maximum = bounds.MaximumFighterSeparation?.RawValue
        });
        return header with { Configuration = Convert.ToHexString(SHA256.HashData(configuration)) };
    }
}
internal sealed record LocalMatchFrame(FrameInput Input, byte[] Digest);
internal sealed record LocalMatchRound(FrameInput[] Opening, LocalMatchFrame[] Frames);

/// <summary>Local 1v1 input log. Each round begins at frame zero. Opening inputs
/// precede simulation commits, so only committed frames carry a state digest.</summary>
internal sealed record LocalMatchFile(LocalMatchHeader Header, LocalMatchRound[] Rounds)
{
    public const int MaxFramesPerRound = 36000;
    public const int Schema = 1;
    private const int DigestSize = 32, MaxOpening = 11, MaxId = 64, ListLimit = 100;
    private const int InputSize = 8, FrameSize = InputSize + DigestSize;
    private const int MaxBytes = 20 + 3 * (1 + MaxId) + 64 + 4 + 5 +
        9 * (5 + MaxOpening * InputSize + MaxFramesPerRound * FrameSize) + DigestSize;

    private static void Require([DoesNotReturnIf(false)] bool valid)
    {
        if (!valid) throw new InvalidDataException("Invalid or incompatible NewKOF match replay.");
    }

    private static bool IdChar(char c) => char.IsAsciiLetterOrDigit(c) || c is '-' or '_';
    private static bool Id(string value) => value is { Length: > 0 and <= MaxId } && value.All(IdChar);

    private static bool ReplayName(string name)
    {
        if (name is not { Length: > 5 and <= 85 } || !name.EndsWith(".nkmr", StringComparison.Ordinal))
            return false;
        string stem = name[..^5];
        if (!stem.All(IdChar)) return false;
        string upper = stem.ToUpperInvariant();
        if (upper is "CON" or "NUL" or "AUX" or "PRN") return false;
        return !(upper.Length == 4 && (upper[..3] is "COM" or "LPT") && char.IsAsciiDigit(upper[3]));
    }

    private static void CheckDirectory(string directory) =>
        Require((File.GetAttributes(Path.TrimEndingDirectorySeparator(directory)) &
            (FileAttributes.Directory | FileAttributes.ReparsePoint)) == FileAttributes.Directory);

    // Only enumerate names. Even corrupt or incompatible local files can be selected for diagnosis.
    public static string[] List(string directory)
    {
        try
        {
            CheckDirectory(directory);
            var newest = new SortedSet<(DateTime Time, string Name)>(
                Comparer<(DateTime Time, string Name)>.Create((a, b) => a.Time != b.Time
                    ? a.Time.CompareTo(b.Time) : string.CompareOrdinal(a.Name, b.Name)));
            foreach (var file in new DirectoryInfo(directory).EnumerateFiles())
            {
                if (!ReplayName(file.Name) || (file.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                newest.Add((file.LastWriteTimeUtc, file.Name));
                if (newest.Count > ListLimit) newest.Remove(newest.Min);
            }
            return newest.Reverse().Select(entry => entry.Name).ToArray();
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return []; }
    }

    private static void CheckHeader(LocalMatchHeader h, int rounds)
    {
        Require(h is not null && Id(h.Player1) && Id(h.Player2) && Id(h.Stage));
        Require(h.Configuration is { Length: 64 } && h.Configuration.All(char.IsAsciiHexDigitUpper));
        Require(h.Wins is >= 1 and <= 5 && h.MaxRounds >= 2 * h.Wins - 1 && h.MaxRounds <= 9 &&
            h.Seconds is >= 1 and <= 99 && h.ActionBuffer is null or >= 0 and <= ActionBufferOptions.MaximumFrames &&
            rounds >= 1 && rounds <= h.MaxRounds);
    }

    private static void CheckCounts(int opening, int count) =>
        Require(opening is >= 0 and <= MaxOpening && count is >= 1 and <= MaxFramesPerRound);

    private static void CheckInput(FrameInput input, int frame) =>
        Require(input.Frame == frame && (ushort)(input.Player1 | input.Player2) <= 0x1ff);

    public void Save(string directory)
    {
        using var body = new MemoryStream();
        using (var writer = new BinaryWriter(body, Encoding.ASCII, leaveOpen: true))
        {
            Require(Rounds is not null);
            CheckHeader(Header, Rounds.Length);
            writer.Write("NKMR"u8);
            writer.Write(Schema);
            writer.Write(BattleCoreInfo.CoreVersion);
            writer.Write(BattleCoreInfo.LogicFrameRate);
            writer.Write(BattleState.CurrentStateVersion);
            foreach (string id in new[] { Header.Player1, Header.Player2, Header.Stage })
            {
                writer.Write((byte)id.Length);
                writer.Write(Encoding.ASCII.GetBytes(id));
            }
            writer.Write(Encoding.ASCII.GetBytes(Header.Configuration));
            writer.Write(Header.DamageSeed);
            writer.Write((byte)Header.Wins);
            writer.Write((byte)Header.MaxRounds);
            writer.Write((byte)Header.Seconds);
            writer.Write((byte)(Header.ActionBuffer ?? byte.MaxValue));
            writer.Write((byte)Rounds.Length);
            foreach (var round in Rounds)
            {
                Require(round is { Opening: not null, Frames: not null });
                CheckCounts(round.Opening.Length, round.Frames.Length);
                writer.Write((byte)round.Opening.Length);
                writer.Write(round.Frames.Length);
                int index = 0;
                void WriteInput(FrameInput input)
                {
                    CheckInput(input, index++);
                    writer.Write(input.Frame);
                    writer.Write((ushort)input.Player1);
                    writer.Write((ushort)input.Player2);
                }
                foreach (var input in round.Opening) WriteInput(input);
                foreach (var frame in round.Frames)
                {
                    Require(frame?.Digest is { Length: DigestSize });
                    WriteInput(frame.Input);
                    writer.Write(frame.Digest);
                }
            }
        }

        Directory.CreateDirectory(directory);
        CheckDirectory(directory);
        string utc = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff", CultureInfo.InvariantCulture);
        string path = Path.Combine(directory, $"{utc}-{Guid.NewGuid():N}.nkmr");
        string temp = path + ".tmp";
        var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (output)
            {
                var data = body.GetBuffer().AsSpan(0, (int)body.Length);
                output.Write(data);
                output.Write(SHA256.HashData(data));
                output.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: false);
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }

    private static string CheckedPath(string directory, string fileName)
    {
        Require(ReplayName(fileName));
        CheckDirectory(directory);
        string path = Path.Combine(directory, fileName);
        Require((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) == 0);
        return path;
    }

    private static int BodyLength(FileStream file)
    {
        long length = file.Length;
        Require(length is > DigestSize and <= MaxBytes);
        return (int)length - DigestSize;
    }

    private static LocalMatchHeader ReadHeader(BinaryReader reader, int bodyLength, out int roundCount)
    {
        Require(reader.ReadBytes(4).AsSpan().SequenceEqual("NKMR"u8) && reader.ReadInt32() == Schema &&
            reader.ReadInt32() == BattleCoreInfo.CoreVersion && reader.ReadInt32() == BattleCoreInfo.LogicFrameRate &&
            reader.ReadInt32() == BattleState.CurrentStateVersion);

        string ReadId()
        {
            int size = reader.ReadByte();
            Require(size is >= 1 and <= MaxId);
            return Encoding.ASCII.GetString(reader.ReadBytes(size));
        }
        int? ReadBuffer()
        {
            int value = reader.ReadByte();
            return value == byte.MaxValue ? null : value;
        }
        var header = new LocalMatchHeader(ReadId(), ReadId(), ReadId(), Encoding.ASCII.GetString(reader.ReadBytes(64)),
            reader.ReadUInt32(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), ReadBuffer());
        roundCount = reader.ReadByte();
        CheckHeader(header, roundCount);
        // Even a one-frame round needs a count pair and a committed input + digest.
        Require(bodyLength - reader.BaseStream.Position >= roundCount * (5 + FrameSize));
        return header;
    }

    /// <summary>Menu metadata only. A valid header does not authorize playback.</summary>
    public static LocalMatchHeader Preview(string directory, string fileName)
    {
        try
        {
            using var file = File.OpenRead(CheckedPath(directory, fileName));
            using var reader = new BinaryReader(file, Encoding.ASCII);
            return ReadHeader(reader, BodyLength(file), out _);
        }
        catch (EndOfStreamException ex) { throw new InvalidDataException("Truncated replay header.", ex); }
    }

    public static LocalMatchFile Load(string directory, string fileName) => Load(directory, fileName, out _);

    // Bind the audit to exactly the bytes decoded, even if the name is later reused.
    internal static LocalMatchFile Load(string directory, string fileName, out string fileSha256)
    {
        try
        {
            using var file = File.OpenRead(CheckedPath(directory, fileName));
            var body = new byte[BodyLength(file)];
            file.ReadExactly(body);
            Span<byte> checksum = stackalloc byte[DigestSize];
            file.ReadExactly(checksum);
            Require(file.ReadByte() == -1 && checksum.SequenceEqual(SHA256.HashData(body)));
            using var reader = new BinaryReader(new MemoryStream(body), Encoding.ASCII);
            var header = ReadHeader(reader, body.Length, out int roundCount);
            var rounds = new LocalMatchRound[roundCount];
            for (int r = 0; r < roundCount; ++r)
            {
                int opening = reader.ReadByte();
                int count = reader.ReadInt32();
                CheckCounts(opening, count);
                Require(body.Length - reader.BaseStream.Position >= opening * InputSize + count * FrameSize);
                var prelude = new FrameInput[opening];
                var frames = new LocalMatchFrame[count];
                FrameInput ReadInput(int index)
                {
                    var input = new FrameInput(reader.ReadInt32(), (InputBits)reader.ReadUInt16(),
                        (InputBits)reader.ReadUInt16());
                    CheckInput(input, index);
                    return input;
                }
                for (int i = 0; i < opening; i++) prelude[i] = ReadInput(i);
                for (int i = 0; i < count; i++)
                    frames[i] = new(ReadInput(opening + i), reader.ReadBytes(DigestSize));
                rounds[r] = new(prelude, frames);
            }
            Require(reader.BaseStream.Position == body.Length);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            hash.AppendData(body);
            hash.AppendData(checksum);
            fileSha256 = Convert.ToHexString(hash.GetHashAndReset());
            return new(header, rounds);
        }
        catch (EndOfStreamException ex) { throw new InvalidDataException("Truncated NewKOF replay.", ex); }
    }
}
