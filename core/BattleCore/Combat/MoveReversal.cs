using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public enum ProjectileReflectionDirection { ReverseHorizontal, ResponderFacing }

/// <summary>An inclusive move-tick window for a facing-relative Clsn1 reversal.</summary>
public sealed class MoveReversal
{
    public MoveReversal(int firstFrame, int lastFrame, IReadOnlyList<FixedRect> boxes, int sourceHitstop, int targetHitstop,
        ProjectileResponse projectileResponse = ProjectileResponse.LegacyReversal, decimal? reflectionDamageMultiplier = null,
        int? reflectionFixedDamage = null, ProjectileReflectionDirection? reflectionDirection = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(firstFrame);
        if (lastFrame < firstFrame)
            throw new ArgumentOutOfRangeException(nameof(lastFrame), "A reversal must end at or after its first tick.");
        ArgumentNullException.ThrowIfNull(boxes);
        if (boxes.Count == 0)
            throw new ArgumentException("A reversal requires at least one collision box.", nameof(boxes));
        if (sourceHitstop is < 0 or > AttackDefinition.MaxHitstopFrames)
            throw new ArgumentOutOfRangeException(nameof(sourceHitstop));
        if (targetHitstop is < 0 or > AttackDefinition.MaxHitstopFrames)
            throw new ArgumentOutOfRangeException(nameof(targetHitstop));
        if (!Enum.IsDefined(projectileResponse))
            throw new ArgumentOutOfRangeException(nameof(projectileResponse));
        if (projectileResponse != ProjectileResponse.Reflect &&
            (reflectionDamageMultiplier.HasValue || reflectionFixedDamage.HasValue || reflectionDirection.HasValue))
            throw new ArgumentException("Only Reflect can set the return's damage or direction.");
        if (reflectionFixedDamage < 0 || reflectionFixedDamage.HasValue && reflectionDamageMultiplier.HasValue)
            throw new ArgumentException("Use either a non-negative fixed damage or a multiplier.", nameof(reflectionFixedDamage));
        if (reflectionDamageMultiplier is { } factor && factor != 1m)
            ReflectionDamageUnits = FighterDefinition.MultiplierUnits(factor, nameof(reflectionDamageMultiplier));
        if (reflectionDirection.HasValue && !Enum.IsDefined(reflectionDirection.Value))
            throw new ArgumentOutOfRangeException(nameof(reflectionDirection));
        ReflectionFixedDamage = reflectionFixedDamage;
        ReflectionDirection = reflectionDirection ?? ProjectileReflectionDirection.ReverseHorizontal;

        FirstFrame = firstFrame;
        LastFrame = lastFrame;
        Boxes = GroundHurtboxes.CopyLocalBoxes(boxes, nameof(boxes));
        SourceHitstop = sourceHitstop;
        TargetHitstop = targetHitstop;
        ProjectileResponse = projectileResponse;
    }

    public int FirstFrame { get; }
    public int LastFrame { get; }
    public IReadOnlyList<FixedRect> Boxes { get; }
    public int SourceHitstop { get; }
    public int TargetHitstop { get; }
    public ProjectileResponse ProjectileResponse { get; }
    internal int? ReflectionDamageUnits { get; }
    public decimal ReflectionDamageMultiplier => ReflectionDamageUnits / (decimal)FighterDefinition.MultiplierScale ?? 1m;
    public int? ReflectionFixedDamage { get; }
    public ProjectileReflectionDirection ReflectionDirection { get; }

    public bool IsActive(FighterState actor) =>
        actor.IsInMove && actor.MoveElapsedFrames >= FirstFrame && actor.MoveElapsedFrames <= LastFrame;

    public FixedRect WorldBox(FighterState actor, int index) =>
        Boxes[index].ToWorld(actor.PositionX, actor.PositionY, actor.Facing);
}

/// <summary>A proposed reversal of one opposing strike in the common pre-settlement view.</summary>
public readonly record struct MoveReversalContact(int SourceId, int TargetId, int TargetAttackIndex,
    int SourceHitstop, int TargetHitstop);

/// <summary>An opposing Helper entity's live attack box in the common pre-settlement view.</summary>
public readonly record struct ProjectileReversalCandidate(int ProjectileId, FixedRect Box);

/// <summary>Identifies the reversed Helper and the two independent freeze clocks.</summary>
public readonly record struct ProjectileReversalContact(int SourceId, int ProjectileId, int SourceHitstop, int TargetHitstop,
    ProjectileResponse Response = ProjectileResponse.LegacyReversal);

public static class MoveReversalResolver
{
    /// <summary>Matches reversal boxes against the opponent's eligible live melee strike boxes in world space.</summary>
    public static MoveReversalContact? Detect(FighterState first, FighterState second,
        IReadOnlyList<MoveReversal> firstReversals, IReadOnlyList<MoveReversal> secondReversals,
        IReadOnlyList<ActiveHitbox> firstStrikes, IReadOnlyList<ActiveHitbox> secondStrikes)
    {
        MoveReversalContact? firstContact = FindMeleeContact(first, second, firstReversals, secondStrikes);
        MoveReversalContact? secondContact = FindMeleeContact(second, first, secondReversals, firstStrikes);
        return first.Id < second.Id ? firstContact ?? secondContact : secondContact ?? firstContact;
    }

    /// <summary>Matches against eligible Helper HitDefs captured after entity movement.</summary>
    public static ProjectileReversalContact? DetectProjectile(FighterState source,
        IReadOnlyList<MoveReversal> reversals, IReadOnlyList<ProjectileReversalCandidate> projectiles) =>
        FindContact(source, reversals, projectiles, static projectile => projectile.Box) is { } match
            ? new ProjectileReversalContact(source.Id, match.Target.ProjectileId, match.Reversal.SourceHitstop,
                match.Reversal.TargetHitstop, match.Reversal.ProjectileResponse) : null;

    private static MoveReversalContact? FindMeleeContact(FighterState source, FighterState target,
        IReadOnlyList<MoveReversal> reversals, IReadOnlyList<ActiveHitbox> targetStrikes) =>
        FindContact(source, reversals.Where(r => r.ProjectileResponse == ProjectileResponse.LegacyReversal).ToArray(),
            targetStrikes, static strike => strike.Box) is { } match
            ? new MoveReversalContact(source.Id, target.Id, match.Target.AttackIndex, match.Reversal.SourceHitstop,
                match.Reversal.TargetHitstop) : null;

    private static (MoveReversal Reversal, T Target)? FindContact<T>(FighterState source,
        IReadOnlyList<MoveReversal> reversals, IReadOnlyList<T> targets, Func<T, FixedRect> boxOf)
    {
        if (!source.IsInMove || targets.Count == 0)
            return null;

        foreach (MoveReversal reversal in reversals)
        {
            if (!reversal.IsActive(source)) continue;
            for (int i = 0; i < reversal.Boxes.Count; i++)
            {
                var world = reversal.WorldBox(source, i);
                foreach (T target in targets)
                    if (world.IntersectsOrTouches(boxOf(target)))
                        return (reversal, target);
            }
        }

        return null;
    }
}
