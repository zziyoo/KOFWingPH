using System.Text.Json;
using NewKOF.AiExchange;
using LocalFile = NewKOF.AiExchange.Program;

namespace NewKOF.AiPolicies;

internal static class PolicyFile
{
    private const string Reference = "8080CDC55950C1C4BB248423A560C1E07A179390E3C41E7566389C11C8804D13";
    private const int Limit = 1024 * 1024;
    private static readonly string Context = Wire.Hash(Wire.Json(new
    {
        timing = "ready-mod4",
        rules = new[] { 5, 15 }.Select(seconds => Setup.Create(new("Kai", "Rei", seconds), null).Header).ToArray()
    }));

    private sealed record Body(string Format, int Version, string Context, Weights Weights);
    private sealed record Document(Body Body, string Sha256);

    public static byte[] Encode(Weights weights)
    {
        var body = new Body("NewKOF.AiPolicies", 2, Context, weights);
        return Wire.Json(new Document(body, Wire.Hash(Wire.Json(body))));
    }

    public static Weights Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is 0 or > Limit) throw new InvalidDataException();
        var doc = JsonSerializer.Deserialize<Document>(bytes, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
            MaxDepth = 8
        });
        var w = doc?.Body?.Weights;
        if (w?.Masks?.Length != 4 || w.Masks.Any(row => row?.Length != Features.Count) ||
            w.Q?.Length != Weights.Rows || w.Visits?.Length != Weights.Rows ||
            w.Q.Any(row => row?.Length != Actions.Count || row.Any(v => v is < -30000000 or > 30000000)) ||
            w.Visits.Any(row => row?.Length != Actions.Count || row.Any(v => v is < 0 or > 1000000)))
            throw new InvalidDataException("Invalid policy table.");
        foreach (var row in w.Masks)
            foreach (var mask in row) Features.Orient(mask, 1);
        if (!bytes.SequenceEqual(Encode(w))) throw new InvalidDataException("Incompatible model.");
        return w;
    }

    public static Weights Load(string path)
    {
        using var file = File.OpenRead(LocalFile.Local(path));
        if (file.Length is <= 0 or > Limit) throw new InvalidDataException();
        byte[] bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        if (file.ReadByte() != -1) throw new InvalidDataException();
        return Decode(bytes);
    }

    public static Tables Baseline(string path)
    {
        var table = Model.Load(path);
        if (Wire.Hash(Model.Encode(table)) != Reference) throw new InvalidDataException("Expected frozen v1.");
        return table;
    }
}
