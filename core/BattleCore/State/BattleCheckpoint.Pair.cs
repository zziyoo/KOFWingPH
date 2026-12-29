using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Simulation;

namespace NewKOF.BattleCore.State;

public static partial class BattleCheckpoint
{
    // Neither simulator may consume the other simulator's fighters. Pair two
    // independent, synchronized sessions at a rollback boundary instead.
    internal static byte[] WritePair(BattleState dispatch, BattleState throws)
    {
        RequirePair(dispatch, throws);
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            Schema = "Q1/Pair", Frame = dispatch.Frame,
            Dispatch = JsonNode.Parse(Write(dispatch)), Throws = JsonNode.Parse(Write(throws))
        });
    }

    internal static (BattleState Dispatch, BattleState Throws) ReadPair(
        ReadOnlySpan<byte> bytes, RealThrowProgram? program = null, NormalThrowProgram? normal = null)
    {
        var node = JsonNode.Parse(bytes)?.AsObject() ?? throw new JsonException("Missing pair.");
        if (node.Count != 4 || (string?)node["Schema"] != "Q1/Pair"
            || node["Dispatch"] is not JsonObject d || node["Throws"] is not JsonObject f)
            throw new JsonException("Incomplete or unknown checkpoint pair.");
        var dispatch = Read(JsonSerializer.SerializeToUtf8Bytes(d));
        var throws = ReadLinked(JsonSerializer.SerializeToUtf8Bytes(f), program, normal);
        if ((int?)node["Frame"] != dispatch.Frame)
            throw new JsonException("Wrong paired frame.");
        RequirePair(dispatch, throws);
        return (dispatch, throws);
    }

    private static void RequirePair(BattleState dispatch, BattleState throws)
    {
        string? schema = SchemaFor(throws);
        if (dispatch.Frame != throws.Frame ||
            !IsDispatch(SchemaFor(dispatch)) ||
            (schema?.StartsWith("Q1/F/", StringComparison.Ordinal) != true &&
             schema?.StartsWith("Q3/F/", StringComparison.Ordinal) != true))
            throw new JsonException("Expected synchronized dispatch and throw owners.");
    }
}
