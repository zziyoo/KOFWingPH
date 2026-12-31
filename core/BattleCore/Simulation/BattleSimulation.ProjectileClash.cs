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
        var first = InteractionBoxes(a, da, reflect: false);
        var second = InteractionBoxes(b, db, reflect: false);
        x = y = FixedPoint.Zero;
        if (first.Count == 0 || second.Count == 0) return false;
        for (int i = 0; i < first.Count; i++)
            if (second.Intersects(first[i], touch: false))
            {
                x = (a.PositionX + b.PositionX) / 2;
                y = (a.PositionY + b.PositionY) / 2;
                return true;
            }

        // A fresh span, birth or change of owner has no earlier trajectory under
        // this geometry. Historical shots without explicit boxes use endpoints.
        if (!explicitBox || !first.Continuous || !second.Continuous ||
            redirected.Contains(a.ProjectileId) || redirected.Contains(b.ProjectileId))
            return false;
        for (int i = 0; i < first.Count; i++)
            for (int j = 0; j < second.Count; j++)
                if (Crossing(a, da, first[i], b, db, second[j], out x, out y))
                    return true;
        return false;
    }

    private static bool Crossing(ProjectileState a, ProjectileDefinition da, FixedRect left,
        ProjectileState b, ProjectileDefinition db, FixedRect right, out FixedPoint x, out FixedPoint y)
    {
        x = y = FixedPoint.Zero;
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

        // An ordinary first flight can start inside an untested overlap. If both
        // definitions opted into age-zero clash, that overlap has already been paid.
        static bool HadPreviousTick(ProjectileState p, ProjectileDefinition d) =>
            d.LifetimeFrames - p.RemainingLifetime > 1 ||
            d.Interaction?.ClashSpans?[0].FirstFrame == 0 || d.HasInteractionHitDefAtBirth;
        if (startedInside && HadPreviousTick(a, da) && HadPreviousTick(b, db)) return false;

        // Anchor feedback at the middle of the crossing, not past the other wave.
        var t = (FixedPoint.FromFraction(enter, enterDen) + FixedPoint.FromFraction(exit, exitDen)) / 2;
        x = (a.PositionX + b.PositionX - (a.VelocityX + b.VelocityX) * t) / 2;
        y = (a.PositionY + b.PositionY - (a.VelocityY + b.VelocityY) * t) / 2;
        return true;
    }
}
