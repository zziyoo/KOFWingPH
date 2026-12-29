using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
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
