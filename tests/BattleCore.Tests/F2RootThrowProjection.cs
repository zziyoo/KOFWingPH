using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;

using NewKOF.BattleCore.Simulation;

// The original F2 differential probe is retained verbatim in behavior for the
// old tests only. No probe or externally clocked advance ships in BattleCore.
namespace NewKOF.BattleCore.Tests;

public enum RootThrowBody { Hold, Fall, OwnHit }
public sealed record RootThrowRoute(int IssuerState, int Hold, int LifeTime, int TransferTime,
    int IssuerDuration, int Fall, int Self);
public sealed record RootThrowCursor(int ReceiverSeat, int LibrarySeat, int StateNumber,
    int Time, bool Pending, int Ticks, int Frozen, bool Returned, bool Released,
    int ContactGameTime, int IssuerState, int IssuerTime, int Pause, int NextPause, bool RoundOver);

/// <summary>Immutable settlement plus the separately clocked root-state program.
/// The host supplies the round boundary, downward ground contact and eventual hit exit.
/// Ordinary BattleSimulation must not advance this isolated program's settlement.</summary>
public sealed class F2RootThrowProjection
{
    internal F2RootThrowProjection(BattleState contact, RootThrowCursor cursor, SourceRootThrowProgram owner)
        => (Contact, RootThrow, Owner) = (contact, cursor, owner);

    internal SourceRootThrowProgram Owner { get; }
    internal BattleState Contact { get; }
    public RootThrowCursor RootThrow { get; }
    public SourceTargetRelation? Target => RootThrow.Released ? null : Contact.SourceTargets!.Single();
    public int Frame => checked(Contact.Frame + RootThrow.Ticks);
    public RootThrowBody Body => Owner.Resolve(RootThrow.LibrarySeat, RootThrow.StateNumber);
}

internal static class F2PairProbe
{
    public static SourceRootThrowProgram Link(this SourceRootThrowPair pair, RootThrowRoute route,
        IReadOnlyDictionary<int, RootThrowBody> left, IReadOnlyDictionary<int, RootThrowBody> right)
        => new(pair, pair.Definition.Left, pair.Definition.Right, pair.Definition.Move, pair.Definition.Hit, pair.Definition.Round, route, left, right);
}

public sealed class SourceRootThrowProgram
{
    private readonly Dictionary<int, RootThrowBody>[] _libraries;
    private readonly RootThrowRoute _route;
    private readonly int _hitId, _round;
    private readonly string _pair;
    private readonly string _move;

    public SourceRootThrowPair Pair { get; }

    internal SourceRootThrowProgram(SourceRootThrowPair pair, string leftId, string rightId, string move, int hitId, int round,
        RootThrowRoute route, IReadOnlyDictionary<int, RootThrowBody> left, IReadOnlyDictionary<int, RootThrowBody> right)
    {
        if (route.LifeTime < 1 || route.TransferTime <= route.LifeTime + 1L ||
            route.IssuerDuration > 600 || route.IssuerDuration <= route.TransferTime + 24L ||
            route.IssuerState <= 0 || route.Hold <= 0 ||
            route.Fall <= 0 || route.Self < 0 ||
            new[] { route.IssuerState, route.Hold, route.Fall, route.Self }.Distinct().Count() != 4)
            throw new ArgumentException("Expected a finite hold, transfer and own-state exit.");
        Pair = pair;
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

    public F2RootThrowProjection Start(RootThrowStep settlement, int contactGameTime)
    {
        if (settlement.Owner != Pair) throw new ArgumentException("Settlement belongs to another root pair.");
        var hit = settlement.Events.Single(e => e.Type == BattleEventType.ThrowHit);
        var link = Relation(settlement.State);
        if (hit.MoveId != _move || hit.Frame != link.AcquiredFrame || hit.SourceFighterId != link.AttackerSeat ||
            hit.TargetFighterId != link.TargetSeat || hit.Amount != 0 || hit.ProjectileId != null || hit.SourceObjectId != null)
            throw new ArgumentException("Grab does not match the live root pair.");
        return new(settlement.State, Cursor(link, contactGameTime, 0, false, false), this);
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
        if (contact.Fighter(link.AttackerSeat).MoveId != _move ||
            contact.Fighter(link.TargetSeat).LogicState != FighterLogicState.Knockdown)
            throw new ArgumentException("Settlement no longer identifies this grab.");
        if (SourceTargetRelations.SelectForController(contact, link.Attacker, _hitId).Single() != link.Target ||
            Resolve(link.AttackerSeat, _route.Hold) != RootThrowBody.Hold ||
            Resolve(link.AttackerSeat, _route.Fall) != RootThrowBody.Fall ||
            Resolve(link.TargetSeat, _route.Self) != RootThrowBody.OwnHit)
            throw new NotSupportedException("Wrong donor program or missing receiver SelfState.");
        return link;
    }

    // Time zero of the fall executes on the TargetState tick. Return is a separate
    // library transition. It does not drop the target until the receiver exits H.
    private RootThrowCursor Cursor(SourceTargetRelation link, int gameTime, int ticks, bool roundOver, bool released)
    {
        if (gameTime < 0 || gameTime > int.MaxValue - 1024 ||
            ticks < 0 || ticks > _route.IssuerDuration + 13 || roundOver && ticks < _route.LifeTime + 2)
            throw new ArgumentException("Invalid transfer clock or round boundary.");
        if (roundOver && (gameTime & 1) == 0)
            throw new NotSupportedException("No evidence for shifted lethal contact.");

        // Recompute just the short Pause window, including any queued freeze.
        // A Pause issued by the falling receiver takes effect NEXT frame.
        int frozen = 0, pause = 0, next = 0;
        if (!roundOver)
        {
            for (int i = _route.TransferTime + 1; i <= ticks; i++)
            {
                pause = next;
                if (pause > 0)
                {
                    frozen++;
                    next--;
                    continue;
                }
                int fallTime = i - 1 - frozen - _route.TransferTime;
                if (fallTime >= 12) break;
                if ((gameTime + i) % 2 == 0) next = 2;
            }
        }
        int age = ticks - frozen;
        bool returned = age == _route.IssuerDuration + 1;
        if (age > _route.IssuerDuration + 1 || released && !returned)
            throw new ArgumentException("Invalid transfer clock or release.");
        bool falling = age > _route.TransferTime;
        return new(link.TargetSeat, returned ? link.TargetSeat : link.AttackerSeat,
            returned ? _route.Self : falling ? _route.Fall : _route.Hold,
            returned ? 1 : falling ? age - _route.TransferTime : age,
            ticks == 0, ticks, frozen, returned, released, gameTime,
            returned ? 0 : _route.IssuerState, returned ? 1 : age, pause, next, roundOver);
    }

    public F2RootThrowProjection Advance(F2RootThrowProjection state, bool landed = false,
        bool issuerInterrupted = false, bool roundEnded = false)
    {
        Check(state);
        var c = state.RootThrow;
        if (c.Returned || issuerInterrupted || roundEnded && c.Ticks != _route.LifeTime + 1)
            throw new NotSupportedException("Unproved interruption, phase or round exit.");
        var next = Cursor(state.Target!, c.ContactGameTime, c.Ticks + 1, c.RoundOver || roundEnded, false);
        if (landed != next.Returned)
            throw new NotSupportedException("Only a descending landing coincident with issuer exit was observed.");
        return new(state.Contact, next, this);
    }

    public F2RootThrowProjection ExitHit(F2RootThrowProjection state)
    {
        Check(state);
        if (!state.RootThrow.Returned || state.RootThrow.Released)
            throw new InvalidOperationException("Exit requires the returned live hit relation.");
        return new(state.Contact, state.RootThrow with { Released = true }, this);
    }

    private void Check(F2RootThrowProjection state)
    {
        if (state.Owner != this) throw new ArgumentException("Use the matching pair or restore its checkpoint.");
    }

    private sealed record Wire(int Version, string Pair, byte[] Contact, RootThrowCursor RootThrow);

    public byte[] Write(F2RootThrowProjection state)
    {
        Check(state);
        return JsonSerializer.SerializeToUtf8Bytes(new Wire(1, _pair, BattleCheckpoint.Write(state.Contact), state.RootThrow));
    }

    public F2RootThrowProjection Read(ReadOnlySpan<byte> bytes)
    {
        var wire = JsonSerializer.Deserialize<Wire>(bytes) ?? throw new JsonException();
        if (wire.Version != 1 || wire.Pair != _pair || wire.RootThrow is not {} c || wire.Contact is null)
            throw new JsonException("Different or incomplete root pair.");
        var anchor = BattleCheckpoint.Read(wire.Contact);
        var expected = Cursor(Relation(anchor), c.ContactGameTime, c.Ticks, c.RoundOver, c.Released);
        var restored = new F2RootThrowProjection(anchor, expected, this);
        if (expected != c || !bytes.SequenceEqual(Write(restored)))
            throw new JsonException("Inconsistent root contact or borrowed state.");
        return restored;
    }
}
