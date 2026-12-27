using System.Text.Json;
using NewKOF.BattleCore.Simulation;

namespace NewKOF.BattleCore.State;

public static partial class BattleCheckpoint
{
    // Format describes just the common C checkpoint. RootSchema is a separate,
    // versioned discriminator. Neither branch owns the other's numeric space.
    private static string? SchemaFor(BattleState state) =>
        SchemaFor(state.Fighters, state.RootThrow, state.ImportedThrow);

    private static string? SchemaFor(IEnumerable<FighterState> fighters,
        RootThrowRound? live, ImportedThrowRound? imported)
    {
        bool literal = false, hit = false, reversal = false, helpers = false, commands = false;
        foreach (var fighter in fighters)
        {
            literal |= fighter.SourceLiteral != null;
            hit |= fighter.HitContext != null;
            reversal |= fighter.RootReversal != null;
            helpers |= fighter.RootReversal?.CommandHelpers != null;
            commands |= fighter.RootReversal?.SourceCommands != null;
        }

        // Each of these hosts owns the same two roots. Guessing precedence
        // would silently lose one host's state on the next Step.
        int owners = (literal ? 1 : 0) + (hit ? 1 : 0) + (reversal ? 1 : 0)
            + (live != null ? 1 : 0) + (imported != null ? 1 : 0);
        if (owners > 1 || (helpers && commands))
            throw new JsonException("Ambiguous root checkpoint ownership.");
        if (literal) return "Q1/D/LiteralRoot";
        if (hit) return "Q1/D/HitContext";
        if (commands) return "Q1/D/RootReversal+SourceCommands";
        if (helpers) return "Q1/D/RootReversal+RootCommandHelper";
        if (reversal) return "Q1/D/RootReversal";
        if (imported != null) return "Q1/F/ImportedThrow";
        if (live?.Ledger?.Contract?.ProgramId != null) return "Q1/F/LiveThrow+RootContract+LinkedThrow";
        if (live?.Ledger != null) return "Q1/F/LiveThrow+RootContract";
        return live != null ? "Q1/F/LiveThrow" : null;
    }

    // The negative namespace also prevents a historical reader from treating a
    // tagged root as an ordinary C state when its discriminator is stripped.
    private static Wire Tagged(Wire wire)
    {
        if (wire.RootSchema == null) return wire;
        if (wire.RootSchema.StartsWith("Q1/D/", StringComparison.Ordinal)
            && wire.RootSchema != "Q1/D/LiteralRoot" && wire.Format != Format)
            throw new JsonException("Dispatch host requires the ordinary duel format.");
        return wire with { Format = -wire.Format };
    }

    // Used only to compare a validated payload with its original canonical
    // encoding. Historical numbers alone cannot identify a branch.
    private const long LegacyUnit = 335544320000L;
    private static Wire Historical(Wire current)
    {
        long offset = current.RootSchema switch
        {
            "Q1/D/LiteralRoot" => 335544320000L,
            "Q1/D/HitContext" when current.Format == Format => 671088640000L,
            "Q1/D/RootReversal" when current.Format == Format => 1342177280000L,
            "Q1/D/RootReversal+RootCommandHelper" when current.Format == Format => 4026531840000L,
            "Q1/D/RootReversal+SourceCommands" when current.Format == Format => 6710886400000L,
            "Q1/F/LiveThrow" => 335544320000L,
            "Q1/F/LiveThrow+RootContract" => 1006632960000L,
            "Q1/F/ImportedThrow" => 1342177280000L,
            "Q1/F/LiveThrow+RootContract+LinkedThrow" => 3690987520000L,
            _ => throw new JsonException("No historical encoding for this root shape.")
        };
        return current with { Format = checked(current.Format + offset), RootSchema = null };
    }

    // Historical replay tests can verify the old bytes without selecting
    // the legacy writer for new saves or changing production session state.
    internal static byte[] WriteHistorical(BattleState state)
    {
        var encoded = Write(state);
        var current = Capture(state);
        return current.RootSchema == null ? encoded :
            JsonSerializer.SerializeToUtf8Bytes(Historical(current), Options);
    }
}
