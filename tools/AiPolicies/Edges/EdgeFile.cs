using System.Text.Json;
using NewKOF.AiExchange;
using LocalFile = NewKOF.AiExchange.Program;

namespace NewKOF.AiPolicies;

internal static class EdgeFile
{
    private const int Limit = 1024 * 1024;
    private static readonly string Context = Wire.Hash(Wire.Json(new
    {
        timing = "command-start-throw-priority-v1", actions = MoveScripts.Names,
        rules = new[] { 5, 15 }.Select(seconds => Setup.Create(new("Kai", "Rei", seconds), null).Header).ToArray()
    }));
    private sealed record Body(string Format, int Version, string Context, EdgeModel Model);
    private sealed record Document(Body Body, string Sha256);

    public static byte[] Encode(EdgeModel model)
    {
        var body = new Body("NewKOF.AiPolicies", 3, Context, model);
        return Wire.Json(new Document(body, Wire.Hash(Wire.Json(body))));
    }

    public static EdgeModel Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is 0 or > Limit) throw new InvalidDataException();
        var doc = JsonSerializer.Deserialize<Document>(bytes, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
            MaxDepth = 8
        });
        var m = doc?.Body?.Model;
        static bool Valid(int[][]? table, int rows, int lo, int hi) =>
            table?.Length == rows && table.All(row => row?.Length == MoveScripts.Count &&
                row.All(v => v >= lo && v <= hi));
        if (m == null || !Valid(m.Votes, MoveScripts.Keys * 8, 0, 1000000) ||
            !Valid(m.Q, MoveScripts.Keys, -30000000, 30000000) || !Valid(m.Visits, MoveScripts.Keys, 0, 1000000) ||
            !bytes.SequenceEqual(Encode(m))) throw new InvalidDataException("Invalid policy.");
        return m;
    }

    public static EdgeModel Load(string path)
    {
        using var file = File.OpenRead(LocalFile.Local(path));
        if (file.Length is <= 0 or > Limit) throw new InvalidDataException();
        byte[] bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        if (file.ReadByte() != -1) throw new InvalidDataException();
        return Decode(bytes);
    }

    public static Weights Control(string path)
    {
        var w = PolicyFile.Load(path);
        if (Wire.Hash(PolicyFile.Encode(w)) != "DC55EF7AEB7994255907507A2A58BC9C625F7C98749E5884004DDB4A958A8516")
            throw new InvalidDataException("Expected frozen v2 control.");
        return w;
    }
}
