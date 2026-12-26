using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public enum RootThrowBody { Hold, Fall, OwnHit }
public sealed record RootThrowRoute(int IssuerState, int Hold, int TransferTime, int Fall, int Self);
public sealed record RootThrowCursor(int ReceiverSeat, int LibrarySeat, int StateNumber,
    int Time, bool Pending, int Ticks, int Frozen, bool Returned, bool Released);

/// <summary>Immutable settlement plus the separately clocked root-state program.
/// The host supplies freeze, downward ground contact and eventual hit exit.
/// Ordinary BattleSimulation must not advance this isolated program's settlement.</summary>
public sealed class SourceRootThrowExecution
{
    internal SourceRootThrowExecution(BattleState contact, RootThrowCursor cursor, SourceRootThrowProgram owner)
        => (Contact, RootThrow, Owner) = (contact, cursor, owner);

    internal SourceRootThrowProgram Owner { get; }
    internal BattleState Contact { get; }
    public RootThrowCursor RootThrow { get; }
    public SourceTargetRelation? Target => RootThrow.Released ? null : Contact.SourceTargets!.Single();
    public int Frame => checked(Contact.Frame + RootThrow.Ticks);
    public RootThrowBody Body => Owner.Resolve(RootThrow.LibrarySeat, RootThrow.StateNumber);
}

public sealed partial class SourceRootThrowPair
{
    public SourceRootThrowProgram Link(RootThrowRoute route,
        IReadOnlyDictionary<int, RootThrowBody> left, IReadOnlyDictionary<int, RootThrowBody> right)
        => new(_roster.Player1.FighterId, _roster.Player2.FighterId, _move, _hitId, _round, route, left, right);
}

public sealed class SourceRootThrowProgram
{
    private readonly Dictionary<int, RootThrowBody>[] _libraries;
    private readonly RootThrowRoute _route;
    private readonly int _hitId, _round;
    private readonly string _pair;
    private readonly string _move;

    internal SourceRootThrowProgram(string leftId, string rightId, string move, int hitId, int round,
        RootThrowRoute route, IReadOnlyDictionary<int, RootThrowBody> left, IReadOnlyDictionary<int, RootThrowBody> right)
    {
        if (route.TransferTime is <= 0 or > 600 || route.IssuerState <= 0 || route.Hold <= 0 ||
            route.Fall <= 0 || route.Self < 0 ||
            new[] { route.IssuerState, route.Hold, route.Fall, route.Self }.Distinct().Count() != 4)
            throw new ArgumentException("Expected a finite hold, transfer and own-state exit.");
        _libraries = [new(left), new(right)];
        _move = move;
        _hitId = hitId;
        _round = round;
        _route = route;
        _pair = JsonSerializer.Serialize(new { leftId, rightId, move, hitId, round, route,
            libraries = _libraries.Select(lib => lib.OrderBy(x => x.Key).ToArray()) });
    }

    internal RootThrowBody Resolve(int seat, int number) =>
        _libraries[seat].TryGetValue(number, out var body) ? body :
        throw new NotSupportedException("Missing state in the selected root library.");

    public SourceRootThrowExecution Start(BattleStepResult settlement)
    {
        var hit = settlement.Events.Single(e => e.Type == BattleEventType.ThrowHit);
        var link = Relation(settlement.State);
        if (hit.MoveId != _move || hit.Frame != link.AcquiredFrame || hit.SourceFighterId != link.AttackerSeat ||
            hit.TargetFighterId != link.TargetSeat || hit.Amount != 0 || hit.ProjectileId != null || hit.SourceObjectId != null)
            throw new ArgumentException("Grab does not match the live root pair.");
        return new(settlement.State, Cursor(link, 0, 0, false, false), this);
    }

    private SourceTargetRelation Relation(BattleState contact)
    {
        SourceTargetRelations.Validate(contact);
        if (contact.SourceTargets is not { Count: 1 } rows || contact.SourceTargetSelection != true ||
            contact.SourceTargetRoundSerial != _round || contact.SourceObjects != null || contact.Projectiles.Count != 0 ||
            contact.PendingThrow != null || contact.ThrowLock != null || contact.Round.IsFinished ||
            rows[0].HitId != _hitId || rows[0].AcquiredFrame != contact.Frame - 1 ||
            rows[0].AttackerInstanceId != 0 || rows[0].TargetInstanceId != 0)
            throw new ArgumentException("Expected a fresh root acquisition in this round.");
        var link = rows[0];
        if (SourceTargetRelations.SelectForController(contact, link.Attacker, _hitId).Single() != link.Target ||
            Resolve(link.AttackerSeat, _route.Hold) != RootThrowBody.Hold ||
            Resolve(link.AttackerSeat, _route.Fall) != RootThrowBody.Fall ||
            Resolve(link.TargetSeat, _route.Self) != RootThrowBody.OwnHit)
            throw new NotSupportedException("Wrong donor program or missing receiver SelfState.");
        return link;
    }

    // Time zero of the fall executes on the TargetState tick. Return is a separate
    // library transition. It does not drop the target until the receiver exits H.
    private RootThrowCursor Cursor(SourceTargetRelation link, int ticks, int frozen, bool returned, bool released)
    {
        if (ticks < 0 || ticks > 4096 || frozen < 0 || frozen > ticks || released && !returned)
            throw new ArgumentException("Invalid transfer clock or release.");
        int age = ticks - frozen;
        if (age <= _route.TransferTime && (frozen != 0 || returned) || returned && age <= _route.TransferTime + 1)
            throw new ArgumentException("Unreachable root phase.");
        bool falling = age > _route.TransferTime;
        return new(link.TargetSeat, returned ? link.TargetSeat : link.AttackerSeat,
            returned ? _route.Self : falling ? _route.Fall : _route.Hold,
            returned ? 1 : falling ? age - _route.TransferTime : age,
            ticks == 0, ticks, frozen, returned, released);
    }

    public SourceRootThrowExecution Advance(SourceRootThrowExecution state, bool paused = false,
        bool landed = false, bool issuerInterrupted = false)
    {
        Check(state);
        var c = state.RootThrow;
        if (c.Returned || issuerInterrupted || paused && landed ||
            (paused || landed) && state.Body != RootThrowBody.Fall)
            throw new NotSupportedException("Unproved interruption, phase or simultaneous host edges.");
        return new(state.Contact, Cursor(state.Target!, c.Ticks + 1, c.Frozen + (paused ? 1 : 0), landed, false), this);
    }

    public SourceRootThrowExecution ExitHit(SourceRootThrowExecution state)
    {
        Check(state);
        if (!state.RootThrow.Returned || state.RootThrow.Released)
            throw new InvalidOperationException("Exit requires the returned live hit relation.");
        return new(state.Contact, state.RootThrow with { Released = true }, this);
    }

    private void Check(SourceRootThrowExecution state)
    {
        if (state.Owner != this) throw new ArgumentException("Use the matching pair or restore its checkpoint.");
    }

    private sealed record Wire(int Version, string Pair, byte[] Contact, RootThrowCursor RootThrow);

    public byte[] Write(SourceRootThrowExecution state)
    {
        Check(state);
        return JsonSerializer.SerializeToUtf8Bytes(new Wire(1, _pair, BattleCheckpoint.Write(state.Contact), state.RootThrow));
    }

    public SourceRootThrowExecution Read(ReadOnlySpan<byte> bytes)
    {
        var wire = JsonSerializer.Deserialize<Wire>(bytes) ?? throw new JsonException();
        if (wire.Version != 1 || wire.Pair != _pair || wire.RootThrow is not {} c || wire.Contact is null)
            throw new JsonException("Different or incomplete root pair.");
        var anchor = BattleCheckpoint.Read(wire.Contact);
        var expected = Cursor(Relation(anchor), c.Ticks, c.Frozen, c.Returned, c.Released);
        var restored = new SourceRootThrowExecution(anchor, expected, this);
        if (expected != c || !bytes.SequenceEqual(Write(restored)))
            throw new JsonException("Inconsistent root contact or borrowed state.");
        return restored;
    }
}
