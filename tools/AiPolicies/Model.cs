using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.AiExchange;
using LocalFile = NewKOF.AiExchange.Program;

namespace NewKOF.AiPolicies;

// Data only. The fingerprint binds the protocol, both public definition hashes,
// fixed timer and rules. Bump Version on action, feature, training or reward changes.
internal static class Model
{
    private const int Version = 1;
    private const int MaxBytes = 1024 * 1024;
    internal sealed record Payload(string Format, int Version, string Context, Tables Tables);
    internal sealed record Document(Payload Payload, string Sha256);
    private static readonly string Context = Wire.Hash(Wire.Json(
        Setup.Create(new("Kai", "Rei", Arena.Seconds), null).Header));
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 8
    };

    public static byte[] Encode(Tables tables)
    {
        var body = new Payload("NewKOF.AiPolicies", Version, Context, tables);
        return Wire.Json(new Document(body, Wire.Hash(Wire.Json(body))));
    }

    public static Tables Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is 0 or > MaxBytes) throw new InvalidDataException();
        var table = JsonSerializer.Deserialize<Document>(bytes, Options)?.Payload?.Tables;
        if (table?.Imitation?.Length != Features.Count || table.Majority?.Length != Features.Count ||
            table.Q?.Length != Features.Count ||
            table.Q.Any(row => row?.Length != Actions.Count || row.Any(q => q is < -30000000 or > 30000000)))
            throw new InvalidDataException("Invalid policy dimensions or values.");
        foreach (var bits in table.Imitation.Concat(table.Majority)) Features.Orient(bits, 1);
        // Canonical regeneration checks every header field, checksum and duplicate key.
        if (!bytes.SequenceEqual(Encode(table))) throw new InvalidDataException("Incompatible policy.");
        return table;
    }

    public static Tables Load(string name)
    {
        using var file = File.OpenRead(LocalFile.Local(name));
        if (file.Length is <= 0 or > MaxBytes) throw new InvalidDataException();
        byte[] bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        if (file.ReadByte() != -1) throw new InvalidDataException();
        return Decode(bytes);
    }
}
