using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.State;

namespace NewKOF.AiExchange;

internal sealed record FighterRef(string Id, string Sha256);
internal sealed record Rules(int Wins, int MaxRounds, int Seconds, bool Timeout, string Stage,
    bool Outro, bool PlayerRecovery, uint DamageSeed);
internal sealed record Header(string Format, int Version, int CoreVersion, int StateVersion,
    int PolicyVersion, int FeatureVersion, int Hz, FighterRef P1, FighterRef P2, Rules Rules,
    string Source, uint? Seed, DateOnly? ValidThrough);
internal sealed record Footer(MatchResult Result, string Sha256);

internal sealed record Setup(Header Header, FightRoster Roster, MatchRules Rules)
{
    private static (FighterRef, FighterDefinition) Load(string id)
    {
        if (id is not ("Kai" or "Rei")) throw new InvalidDataException("Unsupported fighter.");
        using var stream = typeof(Setup).Assembly.GetManifestResourceStream($"fighters/{id}.json")
            ?? throw new InvalidOperationException("Missing bundled fighter.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        string json = reader.ReadToEnd().ReplaceLineEndings("\n");
        var definition = FighterDataLoader.Load(json, id + ".json");
        if (definition.FighterId != id) throw new InvalidDataException("Definition identity mismatch.");
        return (new(id, Wire.Hash(Encoding.UTF8.GetBytes(json))), definition);
    }

    public static Setup Create(Duel duel, uint? seed)
    {
        if (duel.Seconds is not (5 or 15 or 99) || seed == 0)
            throw new InvalidDataException("Expected 5, 15 or 99 seconds and a nonzero AI seed.");
        if (duel.ValidThrough < DateOnly.FromDateTime(DateTime.UtcNow))
            throw new InvalidDataException("Expired exchange.");
        var (p1, first) = Load(duel.P1);
        var (p2, second) = Load(duel.P2);
        var rules = new MatchRules(roundTimeSeconds: duel.Seconds);
        var spec = new Rules(rules.RoundsToWin, rules.MaxRounds, rules.RoundTimeSeconds,
            rules.EnableTimeout, "core-default", false, false, DamageScriptState.DefaultSeed);
        var header = new Header("NewKOF.AiExchange", 1, BattleCoreInfo.CoreVersion,
            BattleState.CurrentStateVersion, AiPolicyState.FormatVersion, 1, BattleCoreInfo.LogicFrameRate,
            p1, p2, spec, seed.HasValue ? "hard-offensive/expert-defensive" : "committed",
            seed, duel.ValidThrough);
        return new(header, new FightRoster(first, second), rules);
    }

    public static Setup Validate(Header h)
    {
        if (h.P1 == null || h.P2 == null || h.Rules == null) throw new InvalidDataException("Incomplete header.");
        var setup = Create(new(h.P1.Id, h.P2.Id, h.Rules.Seconds, h.ValidThrough), h.Seed);
        if (setup.Header != h) throw new InvalidDataException("Stale or incompatible exchange header.");
        return setup;
    }
}

internal static class Wire
{
    internal const int MaxBytes = 64 * 1024 * 1024;
    private const int MaxLine = 2048;
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 8
    };

    internal static string Hash(ReadOnlySpan<byte> data) => Convert.ToHexString(SHA256.HashData(data));
    internal static byte[] Json<T>(T item) => JsonSerializer.SerializeToUtf8Bytes(item, Options);

    private static void Line<T>(Stream stream, T item)
    {
        byte[] line = Json(item);
        if (line.Length > MaxLine) throw new InvalidDataException("Row limit exceeded.");
        stream.Write(line);
        stream.WriteByte((byte)'\n');
    }

    public static byte[] Encode(Header header, Step[] steps, MatchResult result)
    {
        using var stream = new MemoryStream();
        Line(stream, header);
        foreach (var step in steps) Line(stream, step.Row);
        string digest = Hash(stream.GetBuffer().AsSpan(0, (int)stream.Length));
        Line(stream, new Footer(result, digest));
        return stream.ToArray();
    }

    // Only canonical DTOs cross the boundary. Re-encoding catches duplicate
    // properties and implicit defaults, including fields with a zero value.
    private static T Read<T>(ReadOnlySpan<byte> line) where T : class
    {
        var item = JsonSerializer.Deserialize<T>(line, Options);
        if (item is null || !line.SequenceEqual(Json(item)))
            throw new InvalidDataException("Non-canonical exchange row.");
        return item;
    }

    public static (Setup Setup, List<FrameRow> Rows, Footer Footer) Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length is 0 or > MaxBytes || data[^1] != '\n')
            throw new InvalidDataException("Invalid exchange length or terminator.");
        try
        {
            int tail = data[..^1].LastIndexOf((byte)'\n') + 1;
            if (tail == 0 || data.Length - tail - 1 > MaxLine) throw new InvalidDataException("Missing footer.");
            var footer = Read<Footer>(data[tail..^1]);
            if (footer.Result == null || footer.Sha256 != Hash(data[..tail]))
                throw new InvalidDataException("Exchange digest mismatch.");
            var body = data[..tail];
            var setup = Setup.Validate(Read<Header>(Next(ref body)));
            int limit = setup.Rules.MaxRounds * setup.Rules.RoundTimerFrames;
            var rows = new List<FrameRow>();
            while (!body.IsEmpty)
            {
                if (rows.Count >= limit) throw new InvalidDataException("Too many frames.");
                rows.Add(Read<FrameRow>(Next(ref body)));
            }
            if (footer.Result.Frames != rows.Count) throw new InvalidDataException("Frame count mismatch.");
            return (setup, rows, footer);
        }
        catch (JsonException)
        {
            throw new InvalidDataException("Malformed exchange JSON.");
        }
    }

    private static ReadOnlySpan<byte> Next(ref ReadOnlySpan<byte> body)
    {
        int end = body.IndexOf((byte)'\n');
        if (end is < 1 or > MaxLine) throw new InvalidDataException("Invalid row length.");
        var row = body[..end];
        body = body[(end + 1)..];
        return row;
    }
}
