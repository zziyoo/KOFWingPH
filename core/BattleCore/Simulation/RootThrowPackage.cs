using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

// A linked image, never an instruction to load a fighter or resolve a file.
// All state references are local except the transfer body's SelfState export.
public sealed record RootThrowPackage(int Format, bool Hidden, int Round, int Edge, int Spawn, int Gap,
    ThrowBank Left, ThrowBank Right)
{
    public static RootThrowPackage Read(ReadOnlySpan<byte> bytes)
    {
        var tree = JsonNode.Parse(bytes) ?? throw new JsonException("Empty package.");
        var pair = tree.Deserialize<RootThrowPackage>() ?? throw new JsonException("Missing package.");
        if (!JsonNode.DeepEquals(tree, JsonSerializer.SerializeToNode(pair)))
            throw new JsonException("Unexpected or missing field in root package.");
        pair.Validate();
        return pair;
    }

    public ThrowBank Bank(int seat) => seat switch
    {
        0 => Left, 1 => Right, _ => throw new ArgumentOutOfRangeException(nameof(seat))
    };

    internal void Validate()
    {
        if (Format != 1 || !Hidden || Round <= 0 || Edge is < 32 or > 3000 ||
            Spawn < 1 || Spawn > Edge || Gap < 1 || Gap > Spawn * 2 ||
            Left == null || Right == null || Left.Key == Right.Key)
            throw new ArgumentException("Expected a hidden, versioned pair of distinct banks.");
        foreach (int seat in new[] { 0, 1 })
        {
            var bank = Bank(seat);
            if (bank.Entry is not {} g || bank.Sequence is not { Bind: {} bind, Debit: {} debit } seq ||
                bank.Transfer is not {} transfer || bank.Own is not {} own ||
                !Label(bank.Key) || !Label(own.Slot) || transfer.Slot != Bank(1-seat).Own?.Slot ||
                bank.MaxLife is < 1 or > 1_000_000 || bank.Life < 1 || bank.Life > bank.MaxLife ||
                bank.Defense is < 1 or > 10000 || g.HitId < 0 || g.P1 != seq.Action || g.P2 != seq.Hold ||
                g.Startup is < 1 or > 120 || g.Recovery is < 1 or > 120 ||
                g.Range < Gap || g.Range > Math.Min(2 * Edge, ThrowDefinition.MaxRangeUnits) ||
                seq.Target != transfer.Number || !Ticks(seq.TargetAt) || !Ticks(transfer.ReturnAt) ||
                bind.At < 0 || bind.At >= seq.TargetAt || bind.Duration < 1 ||
                bind.Duration > seq.TargetAt - bind.At || bind.X < Gap || bind.X > 2 * Edge ||
                bind.Y is < 0 or > 300 || debit.At < bind.At || debit.At >= seq.TargetAt ||
                debit.Request is < -1_000_000 or >= 0 || debit.Pause is < 0 or > 60 ||
                !Ticks(own.Down) || !Ticks(own.RiseTicks))
                throw new ArgumentException("Unlinked or unsupported root route.");
            int[] ids = [g.Number, g.P1, g.P2, seq.Target, own.Landing, own.Rise, own.KO];
            if (ids.Any(id => id < 0) || ids.Distinct().Count() != ids.Length)
                throw new ArgumentException("Invalid or ambiguous bank-local state number.");
        }

        static bool Label(string value) => value is { Length: > 0 and <= 48 } &&
            value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
        static bool Ticks(int value) => value is > 0 and <= 600;
    }

    internal FighterState SpawnRoot(int seat)
    {
        var bank = Bank(seat);
        return FighterState.Create(seat, bank.MaxLife, seat == 0 ? -Spawn : Spawn,
            seat == 0 ? Facing.Right : Facing.Left) with { Health = bank.Life };
    }

    public BattleSession Open(bool hidden, BattleState? restore = null)
    {
        if (!hidden) throw new ArgumentException("Hidden pair only.");
        Validate();
        var state = restore ?? new BattleState(0, [SpawnRoot(0), SpawnRoot(1)],
            BattleState.CurrentStateVersion) { ImportedThrow = new(this) };
        if (state.ImportedThrow is not {} match || match.Package != this)
            throw new ArgumentException("Restore needs the exact linked banks and round.");
        match.Validate(state);
        return new BattleSession(state, simulation: BattleSimulation.ForPackage(this));
    }
}

public sealed record ThrowEntry(int Number, int HitId, int Startup, int Recovery, int Range, int P1, int P2);
public sealed record ThrowBindOp(int At, int Duration, int X, int Y);
public sealed record ThrowDebitOp(int At, int Request, bool Kill, int Pause);
public sealed record ThrowSequence(int Action, int Hold, ThrowBindOp Bind, ThrowDebitOp Debit, int TargetAt, int Target);
public sealed record ThrowTransfer(int Number, int ReturnAt, string Slot);
public sealed record ThrowReturn(string Slot, int Landing, int Down, int Rise, int RiseTicks, int KO);

public sealed record ThrowBank(string Key, int MaxLife, int Life, int Defense, ThrowEntry Entry,
    ThrowSequence Sequence, ThrowTransfer Transfer, ThrowReturn Own)
{
    internal string Move => FormattableString.Invariant($"root-{Entry.Number}");

    internal FighterDefinition Fighter() => new(Key,
        [new("grab", [], InputBits.HeavyKick)],
        [new(Move, "grab", Entry.Startup, 1, Entry.Recovery, throws: [
            new("contact", Entry.Range, techable: false, targetStates: ThrowTargetStates.Standing)])]);
}
