using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.State;

namespace NewKOF.O2;

public static class ProtocolOne
{
    private sealed class StoredNames : JsonNamingPolicy
    {
        public override string ConvertName(string name) => $"<{name}>k__BackingField";
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = new StoredNames(),
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static ulong ComputeHash(ReadOnlySpan<byte> fields)
    {
        var state = JsonSerializer.Deserialize<BattleState>(fields, Options);
        if (state is not { StateVersion: 29 })
            throw new InvalidDataException("O2 requires v29 state.");
        // Require a lossless transfer of every private and public field, including
        // nulls, enum payloads, list order and nested nullable structs.
        if (!fields.SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(state, Options)))
            throw new InvalidDataException("O2 state did not round-trip.");
        return BattleCheckpoint.ComputeHash(state);
    }
}
