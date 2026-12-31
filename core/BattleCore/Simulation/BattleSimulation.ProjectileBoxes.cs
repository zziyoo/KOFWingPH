using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    // Single boxes use no arrays on the simulation path. Multi-box windows are projected
    // separately, so empty space between two rectangles never becomes a collider.
    private readonly struct ProjectileBoxes
    {
        private readonly FixedRect _single;
        private readonly IReadOnlyList<FixedRect>? _local;
        private readonly FixedPoint _x, _y;
        private readonly Facing _facing;

        public ProjectileBoxes(FixedRect world, bool continuous) =>
            (_single, Count, Continuous) = (world, 1, continuous);

        public ProjectileBoxes(ProjectileBoxSpan span, ProjectileState p, int age)
        {
            _x = p.PositionX;
            _y = p.PositionY;
            _facing = FlightFacing(p);
            _local = span.Boxes;
            Count = span.Boxes.Count;
            Continuous = age > span.FirstFrame;
        }

        public int Count { get; }
        public bool Continuous { get; }
        public FixedRect this[int index] => _local == null ? _single : _local[index].ToWorld(_x, _y, _facing);

        public bool Intersects(FixedRect world, bool touch)
        {
            for (int i = 0; i < Count; i++)
                if (touch ? world.IntersectsOrTouches(this[i]) : world.Overlaps(this[i]))
                    return true;
            return false;
        }
    }

    private static Facing FlightFacing(ProjectileState p) =>
        p.SpawnFacing ?? (p.VelocityX < FixedPoint.Zero ? Facing.Left : Facing.Right);

    private static ProjectileHitSpan? ActiveSpan(ProjectileState p, ProjectileDefinition d)
    {
        if (d.Timeline is not { } timeline) return null;
        int age = d.LifetimeFrames - p.RemainingLifetime;
        return age == 0 && timeline.ContactOnSpawnFrame ? timeline.HitSpans[0] : timeline.HitAt(age);
    }

    private static ProjectileBoxes InteractionBoxes(ProjectileState p, ProjectileDefinition d, bool reflect)
    {
        if (p.Reversed || p.HasContact || p.EntityHitstopRemainingFrames > 0 || p.IsHelperReturn)
            return default;
        var policy = d.Interaction;
        if (reflect && (policy?.Reflectable != true || p.ReflectionCount >= policy.MaxReflections))
            return default;
        int age = d.LifetimeFrames - p.RemainingLifetime;
        var track = reflect ? policy?.ReflectionSpans : policy?.ClashSpans;
        if (track != null)
        {
            // Tracks are validated as ordered and disjoint. No mutable cursor is
            // needed on restore, even for an authoring track with one span per tick.
            int low = 0, high = track.Count - 1;
            while (low <= high)
            {
                int middle = low + (high - low) / 2;
                var span = track[middle];
                if (age < span.FirstFrame) high = middle - 1;
                else if (age > span.LastFrame) low = middle + 1;
                else return new ProjectileBoxes(span, p, age);
            }
            return default;
        }

        // No implicit birth window. The older static policy is active only with the
        // ordinary live shot or the authored HitDef, never inside an animation gap.
        if (age == 0 && d.Timeline?.ContactOnSpawnFrame != true) return default;
        var reflectionBox = reflect ? policy?.ReflectionHitbox : null;
        if (d.Timeline != null)
        {
            if (ActiveSpan(p, d) is not { } span) return default;
            // Native spawn contact activates the first HitDef one tick before
            // its nominal first frame. In that case age 0 -> 1 has a real path.
            return new ProjectileBoxes(EntityHitbox(p, reflectionBox ?? span.ClashHitbox ?? policy?.ClashHitbox ?? span.LocalHitbox),
                age > span.FirstFrame || age == 1 && d.HasInteractionHitDefAtBirth);
        }
        var box = (reflectionBox ?? policy?.ClashHitbox) is { } local
            ? local.ToWorld(p.PositionX, p.PositionY, FlightFacing(p)) : ProjectileBox(p, d);
        return new ProjectileBoxes(box, age > 0);
    }

    /// <summary>World-space contact candidates from committed state, independent of the damaging HitDef.</summary>
    public static IReadOnlyList<FixedRect> ProjectileInteractionBoxesForDisplay(ProjectileState p,
        ProjectileDefinition definition, bool reflection)
    {
        if (!reflection && !ClashEligible(definition) && definition.Interaction?.DestructibleByStrikes != true)
            return Array.Empty<FixedRect>();
        var boxes = InteractionBoxes(p, definition, reflection);
        if (boxes.Count == 0) return Array.Empty<FixedRect>();
        var result = new FixedRect[boxes.Count];
        for (int i = 0; i < result.Length; i++) result[i] = boxes[i];
        return result;
    }

    private static bool MeetsResponse(FighterState actor, MoveReversal response, ProjectileBoxes incoming)
    {
        if (!response.IsActive(actor))
            return false;
        for (int i = 0; i < response.Boxes.Count; i++)
            if (incoming.Intersects(response.WorldBox(actor, i), touch: true))
                return true;
        return false;
    }
}
