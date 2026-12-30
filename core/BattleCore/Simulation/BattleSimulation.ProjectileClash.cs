using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    // A fixed author priority cannot supply a missing source balance.
    private static bool UsesSourcePriority(FightRoster roster)
    {
        bool source = false, fixedRules = false;
        for (int seat = 0; seat < 2; seat++)
            foreach (var move in roster.Fighter(seat).Moves)
                foreach (var p in move.Projectiles)
                    if (p.SourcePriorityPoints.HasValue)
                        source = true;
                    else if (ClashEligible(p))
                        fixedRules = true;

        if (source && fixedRules)
            throw new NotSupportedException("Cannot mix fixed and expendable projectile priority in one clash roster.");
        return source;
    }

    // Ikemen GO 5dac5caf: globalCollision, tradeDetection and cancelHits.
    // Two opposing roots, one hit, axis-aligned Clsn2 and zero attacker pause.
    // Positions, ownership, expiry and freeze gates come from the NewKOF step.
    private static void TradeSourceProjectiles(List<ProjectileState> waves,
        List<ProjectileDefinition> defs, bool[] destroyed, HashSet<int> frozen, List<ProjectileEvent> events)
    {
        bool Live(int i, int owner) => !destroyed[i] && waves[i].OwnerFighterId == owner &&
            defs[i].SourcePriorityPoints.HasValue && !frozen.Contains(waves[i].ProjectileId) &&
            HasInteractionHitbox(waves[i], defs[i]);

        // The two modes are mutually exclusive. Reuse the optional snapshot
        // balance only for a reduced point count. Null means full.
        int Points(int i) => waves[i].RemainingClashHits ?? defs[i].SourcePriorityPoints!.Value;

        // Incoming instances have been ordered by creation ID and this
        // tick's births appended. The first seat visits each pair once.
        List<(Int128 Distance, int SourceId, int Index)>? contacts = null;
        for (int i = 0; i < waves.Count; i++)
        {
            if (!Live(i, 0)) continue;
            var a = waves[i];
            var box = ClashBox(a, defs[i]);
            contacts?.Clear();
            for (int j = 0; j < waves.Count; j++)
            {
                if (!Live(j, 1) || !box.IntersectsOrTouches(ClashBox(waves[j], defs[j])))
                    continue;
                // Exact fixed-point distance, with creation order as final tiebreak.
                Int128 dx = (Int128)a.PositionX.RawValue - waves[j].PositionX.RawValue;
                Int128 dy = (Int128)a.PositionY.RawValue - waves[j].PositionY.RawValue;
                (contacts ??= []).Add((checked(dx * dx + dy * dy), defs[j].SourceProjectileId!.Value, j));
            }
            if (contacts is null) continue;
            contacts.Sort();
            int hits = 1;
            foreach (var (_, _, j) in contacts)
            {
                var b = waves[j];
                int left = Points(i);
                int right = Points(j);
                // With one hit the losing side cancels, and the winning side
                // spends one point. A tie cancels both. No damage or meter.
                if (left > right)
                    waves[i] = a with { RemainingClashHits = left - 1 };
                else
                {
                    hits--;
                    destroyed[i] = true;
                }
                if (right > left)
                    waves[j] = b with { RemainingClashHits = right - 1 };
                else
                    destroyed[j] = true;
                events.Add(new ProjectileEvent(BattleEventType.ProjectileClash, 0, 1,
                    MoveId: null, Amount: 0, AnchorX: (a.PositionX + b.PositionX) / 2,
                    AnchorY: (a.PositionY + b.PositionY) / 2, ProjectileId: a.ProjectileId,
                    OtherProjectileId: b.ProjectileId));
                // The reference stops only at negative hits. At zero the outer
                // projectile is cancelled but can still process another candidate.
                if (hits < 0) break;
            }
        }
    }

    private static bool TryProjectileClash(ProjectileState a, ProjectileDefinition da,
        ProjectileState b, ProjectileDefinition db, bool explicitBox, HashSet<int> redirected,
        out FixedPoint x, out FixedPoint y)
    {
        var left = ClashBox(a, da);
        var right = ClashBox(b, db);
        x = y = FixedPoint.Zero;
        if (left.Overlaps(right))
        {
            x = (a.PositionX + b.PositionX) / 2;
            y = (a.PositionY + b.PositionY) / 2;
            return true;
        }

        // Preserve endpoint-only replays. A turn or a new span at this endpoint
        // must never project a different owner, velocity or box into the past.
        if (!explicitBox ||
            redirected.Contains(a.ProjectileId) || redirected.Contains(b.ProjectileId) ||
            !Continuous(a, da) || !Continuous(b, db)) return false;

        static bool Continuous(ProjectileState p, ProjectileDefinition d)
        {
            if (d.Timeline is not { } timeline) return true;
            int age = d.LifetimeFrames - p.RemainingLifetime;
            return timeline.HitAt(age)?.FirstFrame < age;
        }

        // t runs backwards from the current tick. Clip both axes to the SAME open
        // interval of positive overlap. Compare exact fractions, even for subpixel boxes.
        long enter = 0, enterDen = 1, exit = 1, exitDen = 1;
        bool startedInside = true;
        bool Clip(FixedPoint low, FixedPoint high, FixedPoint speed)
        {
            if (speed == FixedPoint.Zero) return low < FixedPoint.Zero && high > FixedPoint.Zero;
            if (speed < FixedPoint.Zero) (low, high, speed) = (-high, -low, -speed);
            startedInside &= low < speed && speed < high;
            if ((Int128)low.RawValue * enterDen > (Int128)enter * speed.RawValue)
                (enter, enterDen) = (low.RawValue, speed.RawValue);
            if ((Int128)high.RawValue * exitDen < (Int128)exit * speed.RawValue)
                (exit, exitDen) = (high.RawValue, speed.RawValue);
            return (Int128)enter * exitDen < (Int128)exit * enterDen;
        }

        if (!Clip(right.MinX - left.MaxX, right.MaxX - left.MinX, b.VelocityX - a.VelocityX) ||
            !Clip(right.MinY - left.MaxY, right.MaxY - left.MinY, b.VelocityY - a.VelocityY))
            return false;

        // Separating pairs already paid at the old endpoint, except on the very first flight.
        if (startedInside && a.RemainingLifetime < da.LifetimeFrames - 1 &&
            b.RemainingLifetime < db.LifetimeFrames - 1) return false;

        // Anchor feedback at the middle of the crossing, not past the other wave.
        var t = (FixedPoint.FromFraction(enter, enterDen) + FixedPoint.FromFraction(exit, exitDen)) / 2;
        x = (a.PositionX + b.PositionX - (a.VelocityX + b.VelocityX) * t) / 2;
        y = (a.PositionY + b.PositionY - (a.VelocityY + b.VelocityY) * t) / 2;
        return true;
    }
}
