using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

// A single root-owned 1100 slot on the fixed 320-wide stage. Cursor only
// tracks removal AIR. Flight uses the invariant 8110 attack box instead.
internal sealed record CommandProjectileTail(int Status, int Action, int Cursor, bool Released)
{
    internal static readonly CommandProjectileTail Flying = new(0, 8110, 0, false);
    private const int Hit = 1, Offscreen = 3;
    private const int Edge = 160 + 50; // Screen half-width + explicit projedgebound.
    private const int Duration = 1 + 2 + 2 + 3 + 3 + 7 + 10;

    internal bool CanCollide => this == Flying;

    internal static bool InsideScreenBound(FixedPoint x) => x >= -Edge && x <= Edge;

    // Contact is recorded after movement and before the tick, with the old
    // action still installed. The contact transaction consumes the one hit.
    internal CommandProjectileTail Contact() => CanCollide
        ? this with { Status = Hit }
        : throw new InvalidOperationException("Already spent 1100 slot.");

    // cueDraw can be skipped. The 28th draw makes the slot eligible for
    // release at the next update, not during the draw itself.
    internal CommandProjectileTail Draw()
    {
        if (Released || Action != 8111) return this;
        if (Status is not (Hit or Offscreen) || Cursor is < 0 or >= Duration)
            throw new InvalidOperationException("Invalid removal draw.");
        return this with { Cursor = Cursor + 1 };
    }

    internal CommandProjectileTail Advance(CommandLaunchState flight, out CommandLaunchState moved)
    {
        if (Released || Status is not (0 or Hit or Offscreen) ||
            (Action == 8110 ? Status == Offscreen || Cursor != 0 :
                Action != 8111 || Status == 0 || Cursor is < 0 or > Duration) ||
            flight.Projectile is not { Id: 1100, Animation: 8110, Y: 1, Priority: 10 } p ||
            p.RemainingHits != (Status == Hit ? 0 : 1) || flight.Age < 0 ||
            p.Owner is not (0 or 1) || p.Facing != (p.Owner == 0 ? Facing.Right : Facing.Left) ||
            flight.Effect.Owner != p.Owner)
            throw new InvalidOperationException("Invalid 1100 slot, owner or removal state.");

        // Native update tests the *incoming* position, using strict bounds.
        // In this fixed view the stage limit cannot precede the screen edge.
        if (CanCollide && InsideScreenBound(p.X))
        {
            moved = flight with { Age = checked(flight.Age + 1),
                Projectile = p with { X = p.X + 4 * (int)p.Facing } };
            return this;
        }
        if (Cursor == Duration)
        {
            // Free precedes the physical tick. No final +1, move or collision.
            moved = flight with { Projectile = p with { Id = int.MinValue } };
            return this with { Released = true, Action = -1 };
        }

        // Omitted projremanim inherits projhitanim. Both remove with zero
        // velocity. Offscreen keeps the unspent hit but AIR 8111 has no Clsn1.
        moved = flight with { Age = checked(flight.Age + 1) };
        return this with { Status = CanCollide ? Offscreen : Status, Action = 8111 };
    }
}
