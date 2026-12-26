using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>One attack window on the entity clock, measured from spawn at age zero.</summary>
public sealed class ProjectileHitSpan
{
    public ProjectileHitSpan(int firstFrame, int lastFrame, FixedRect localHitbox, AttackDefinition hit,
        int guardDamage = 0, DynamicAttackDamage? dynamicDamage = null, bool contactOnEdge = true,
        FixedPoint? launchGravity = null, LaunchReactionProfile? launchReaction = null,
        FixedRect? clashHitbox = null, bool requiresTargetAheadOfOwner = false,
        LaunchReactionProfile? airLaunchReaction = null)
    {
        ArgumentNullException.ThrowIfNull(hit);
        if (hit.RequiresVar9Clear || hit.SourceHitDefId != 0)
            throw new ArgumentException(
                "Entity span payloads do not support requiresVar9Clear or sourceHitDefId.", nameof(hit));
        if (hit.LaunchReaction?.AirCombo == true)
            throw new ArgumentException("AirCombo is supported only by melee settlement.", nameof(hit));
        if (firstFrame < 1 || lastFrame < firstFrame)
            throw new ArgumentException("Entity hit spans must begin after spawn and have a valid inclusive end.");
        if (localHitbox.MaxX <= localHitbox.MinX || localHitbox.MaxY <= localHitbox.MinY)
            throw new ArgumentException("Entity hitbox must have positive area.", nameof(localHitbox));
        if (guardDamage < 0)
            throw new ArgumentOutOfRangeException(nameof(guardDamage));
        if (clashHitbox is { } collider && (collider.MaxX <= collider.MinX || collider.MaxY <= collider.MinY))
            throw new ArgumentException("Entity clash box must have positive area.", nameof(clashHitbox));
        if (launchGravity is { } gravity && (!hit.Launches || gravity <= FixedPoint.Zero ||
            gravity > FixedPoint.FromInt(MovementDefinition.MaxGravityUnits)))
            throw new ArgumentException("Entity launch gravity requires a launch and a valid gravity value.", nameof(launchGravity));
        if ((launchReaction is not null || airLaunchReaction is not null) && launchGravity is null)
            throw new ArgumentException("Entity launch reaction requires launch gravity.", nameof(launchReaction));
        ValidateSpanLaunchReaction(launchReaction, hit, nameof(launchReaction));
        ValidateSpanLaunchReaction(airLaunchReaction, hit, nameof(airLaunchReaction));
        if (hit.HitstopByOutcome is { } stop && (stop.Hit.AttackerFrames != 0 || stop.Block.AttackerFrames != 0))
            throw new ArgumentException("Entity contact can only freeze the defender.", nameof(hit));
        if (hit.DynamicDamage is not null || hit.CounterDamage is not null || hit.ContactGroup != 0 ||
            dynamicDamage is { UseContactDivisor: true } || (dynamicDamage is not null && hit.Damage != 0))
            throw new ArgumentException("Entity damage must use either fixed damage or a separate ungrouped dynamic rule.", nameof(hit));

        FirstFrame = firstFrame;
        LastFrame = lastFrame;
        LocalHitbox = localHitbox;
        Hit = hit;
        GuardDamage = guardDamage;
        DynamicDamage = dynamicDamage;
        ContactOnEdge = contactOnEdge;
        LaunchGravity = launchGravity;
        LaunchReaction = launchReaction;
        ClashHitbox = clashHitbox;
        RequiresTargetAheadOfOwner = requiresTargetAheadOfOwner;
        AirLaunchReaction = airLaunchReaction;
    }

    public int FirstFrame { get; }
    public int LastFrame { get; }
    public FixedRect LocalHitbox { get; }
    public AttackDefinition Hit { get; }
    public int GuardDamage { get; }
    public DynamicAttackDamage? DynamicDamage { get; }
    public bool ContactOnEdge { get; }
    public FixedPoint? LaunchGravity { get; }
    public LaunchReactionProfile? LaunchReaction { get; }
    public FixedRect? ClashHitbox { get; }
    public bool RequiresTargetAheadOfOwner { get; }
    public LaunchReactionProfile? AirLaunchReaction { get; }

    private static void ValidateSpanLaunchReaction(LaunchReactionProfile? reaction, AttackDefinition hit,
        string paramName)
    {
        if (reaction is null)
            return;
        if (reaction.AirCombo)
            throw new ArgumentException("AirCombo is supported only by melee settlement.", paramName);
        if (reaction.DiveSlam is not null && !hit.LaunchOnAirborneOnly)
            throw new ArgumentException(
                "Dive slam reaction applies only to airborne targets; launchOnAirborneOnly is required.",
                paramName);
        if (reaction.GroundSlam is null)
            return;
        if (!hit.ForceKnockdown)
            throw new ArgumentException("Ground slam reaction requires a hit with forceKnockdown.", paramName);
        if (hit.LaunchOnAirborneOnly)
            throw new ArgumentException(
                "Ground slam reaction applies to airborne and grounded targets; launchOnAirborneOnly is unsupported.",
                paramName);
    }
}

/// <summary>Authoritative entity animation timing, with spawn-frame movement and one lifetime contact.</summary>
public sealed class ProjectileTimeline
{
    public ProjectileTimeline(int movementFrames, IReadOnlyList<ProjectileHitSpan> hitSpans,
        bool requestPauseOnHit = false, int? guardThreatFrames = null, bool respectsAirFollowupRestriction = false,
        bool contactOnSpawnFrame = false, bool removeAfterFirstContact = false, bool projectileClash = false,
        bool latchesDynamicDamageAtSpawn = false)
    {
        ArgumentNullException.ThrowIfNull(hitSpans);
        if (movementFrames < 1)
            throw new ArgumentOutOfRangeException(nameof(movementFrames));
        if (guardThreatFrames is < 1)
            throw new ArgumentOutOfRangeException(nameof(guardThreatFrames));
        var spans = hitSpans.ToArray();
        if (spans.Length == 0)
            throw new ArgumentException("Entity timeline requires at least one hit span.", nameof(hitSpans));
        int previousEnd = 0;
        foreach (ProjectileHitSpan span in spans)
        {
            ArgumentNullException.ThrowIfNull(span);
            if (span.FirstFrame <= previousEnd)
                throw new ArgumentException("Entity hit spans must be ordered and cannot overlap.", nameof(hitSpans));
            previousEnd = span.LastFrame;
        }
        if (latchesDynamicDamageAtSpawn && !spans.Any(span => span.DynamicDamage is not null))
            throw new ArgumentException("Spawn-time damage latch requires a dynamic damage span.", nameof(hitSpans));
        MovementFrames = movementFrames;
        HitSpans = Array.AsReadOnly(spans);
        RequestPauseOnHit = requestPauseOnHit;
        GuardThreatFrames = guardThreatFrames;
        RespectsAirFollowupRestriction = respectsAirFollowupRestriction;
        ContactOnSpawnFrame = contactOnSpawnFrame;
        RemoveAfterFirstContact = removeAfterFirstContact;
        ProjectileClash = projectileClash;
        LatchesDynamicDamageAtSpawn = latchesDynamicDamageAtSpawn;
    }

    public int MovementFrames { get; }
    public IReadOnlyList<ProjectileHitSpan> HitSpans { get; }
    public bool RequestPauseOnHit { get; }
    public int? GuardThreatFrames { get; }
    public bool RespectsAirFollowupRestriction { get; }

    /// <summary>
    /// Native projectiles created and hit-checked in the same tick (State 1070). Opt-in so the
    /// frozen State-1020 helpers keep their next-tick contact contract.
    /// </summary>
    public bool ContactOnSpawnFrame { get; }

    /// <summary>Remove the entity on the tick after its first contact (native projremovetime=1).</summary>
    public bool RemoveAfterFirstContact { get; }

    /// <summary>Native Projectile controllers participate in projectile-vs-projectile priority.
    /// State 1020 is a Helper and leaves this off.</summary>
    public bool ProjectileClash { get; }

    /// <summary>Native standard Projectile evaluates its damage expression once at spawn (State
    /// 1070). Helper HitDefs (State 1020) keep the hit-tick evaluation and leave this off.</summary>
    public bool LatchesDynamicDamageAtSpawn { get; }

    internal ProjectileHitSpan? HitAt(int age)
    {
        foreach (ProjectileHitSpan span in HitSpans)
        {
            if (age < span.FirstFrame)
                break;
            if (age <= span.LastFrame)
                return span;
        }
        return null;
    }
}
