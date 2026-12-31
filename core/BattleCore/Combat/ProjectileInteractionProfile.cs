namespace NewKOF.BattleCore.Combat;

/// <summary>Stationary, single-use projectile sensor. Durations count unfrozen controller ticks.</summary>
public sealed record ReflectionHelperProfile
{
    internal ReflectionHelperProfile(FixedRect sensor, int listeningFrames, int returnFrames,
        IReadOnlyList<MoveHurtboxSpan>? sensorTimeline = null)
    {
        if (sensor.MinX >= sensor.MaxX || sensor.MinY >= sensor.MaxY)
            throw new ArgumentException("The sensor must have positive area.", nameof(sensor));
        if (listeningFrames is < 1 or > ProjectileDefinition.MaxLifetimeFrames)
            throw new ArgumentOutOfRangeException(nameof(listeningFrames));
        if (returnFrames is < 1 or > ProjectileDefinition.MaxLifetimeFrames)
            throw new ArgumentOutOfRangeException(nameof(returnFrames));
        if (sensorTimeline is not null)
        {
            if (sensorTimeline.Any(span => span.Boxes.Count != 1) ||
                sensorTimeline.Sum(span => (long)span.Frames) != listeningFrames ||
                sensorTimeline[0].Boxes[0] != sensor)
                throw new ArgumentException("Expected one sensor per listening tick, starting at sensor.", nameof(sensorTimeline));
            _sensors = sensorTimeline.SelectMany(span => Enumerable.Repeat(span.Boxes[0], span.Frames)).ToArray();
        }
        Sensor = sensor;
        ListeningFrames = listeningFrames;
        ReturnFrames = returnFrames;
    }

    private readonly FixedRect[]? _sensors;
    public FixedRect SensorAt(int tick) => tick >= 0 && tick < ListeningFrames
        ? _sensors?[tick] ?? Sensor : throw new ArgumentOutOfRangeException(nameof(tick));
    public FixedRect Sensor { get; }
    public int ListeningFrames { get; }
    public int ReturnFrames { get; }
}

/// <summary>Inclusive entity ages, measured from birth (age zero). Gaps have no boxes.</summary>
public sealed class ProjectileBoxSpan
{
    public ProjectileBoxSpan(int firstFrame, int lastFrame, IReadOnlyList<FixedRect> boxes)
    {
        if (firstFrame < 0 || lastFrame < firstFrame || lastFrame >= ProjectileDefinition.MaxLifetimeFrames)
            throw new ArgumentException("Projectile box ages must be ordered and within the entity lifetime.");
        ArgumentNullException.ThrowIfNull(boxes);
        if (boxes.Count == 0)
            throw new ArgumentException("Use a gap between spans for an inactive window.", nameof(boxes));
        FirstFrame = firstFrame;
        LastFrame = lastFrame;
        Boxes = GroundHurtboxes.CopyLocalBoxes(boxes, nameof(boxes));
    }

    public int FirstFrame { get; }
    public int LastFrame { get; }
    public IReadOnlyList<FixedRect> Boxes { get; }
}

/// <summary>Opt-in projectile interaction rules. Null retains the legacy clash contract.</summary>
public sealed record ProjectileInteractionProfile
{
    public ProjectileInteractionProfile(bool reflectable = false, bool destructibleByStrikes = false,
        bool clashesWithProjectiles = true, int clashHits = 1, int priority = 0,
        bool freezeDuringSuperPause = false, FixedRect? clashHitbox = null, int? maxReflections = null,
        IReadOnlyList<ProjectileBoxSpan>? clashSpans = null,
        IReadOnlyList<ProjectileBoxSpan>? reflectionSpans = null, FixedRect? reflectionHitbox = null)
    {
        if (clashHits is < 1 or > 64)
            throw new ArgumentOutOfRangeException(nameof(clashHits));
        if (priority is < 0 or > 64)
            throw new ArgumentOutOfRangeException(nameof(priority));
        if (maxReflections.HasValue && (!reflectable || maxReflections is < 1 or > ProjectileDefinition.MaxLifetimeFrames))
            throw new ArgumentOutOfRangeException(nameof(maxReflections),
                "Only reflectable shots can specify a limit of 1..1200.");
        if (clashHitbox is { } local)
            ClashHitbox = GroundHurtboxes.CopyLocalBoxes([local], nameof(clashHitbox))[0];
        if (clashSpans != null && (clashHitbox.HasValue || !(clashesWithProjectiles || destructibleByStrikes)))
            throw new ArgumentException("clashSpans requires clash or destruction and replaces clashHitbox.", nameof(clashSpans));
        if (reflectionSpans != null && (!reflectable || reflectionHitbox.HasValue))
            throw new ArgumentException("reflectionSpans requires reflectable and replaces reflectionHitbox.", nameof(reflectionSpans));
        if (reflectionHitbox is { } sensor)
        {
            if (!reflectable)
                throw new ArgumentException("reflectionHitbox requires reflectable.", nameof(reflectionHitbox));
            ReflectionHitbox = GroundHurtboxes.CopyLocalBoxes([sensor], nameof(reflectionHitbox))[0];
        }
        ClashSpans = CopySpans(clashSpans, nameof(clashSpans));
        ReflectionSpans = CopySpans(reflectionSpans, nameof(reflectionSpans));
        MaxReflections = maxReflections;
        Reflectable = reflectable;
        DestructibleByStrikes = destructibleByStrikes;
        ClashesWithProjectiles = clashesWithProjectiles;
        ClashHits = clashHits;
        Priority = priority;
        FreezeDuringSuperPause = freezeDuringSuperPause;
    }

    public bool Reflectable { get; }
    public bool DestructibleByStrikes { get; }
    public bool ClashesWithProjectiles { get; }
    public int ClashHits { get; }
    public int Priority { get; }
    public bool FreezeDuringSuperPause { get; }

    /// <summary>Facing-relative interaction box. An active span can override it. Never used to hit a fighter.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public FixedRect? ClashHitbox { get; }

    /// <summary>Independent Reflect box for the ordinary shot or active timeline hit span.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public FixedRect? ReflectionHitbox { get; }

    /// <summary>Optional lifetime ownership-transfer limit. Reaching it leaves the shot in flight.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxReflections { get; }

    /// <summary>Independent projectile clash and strike-erasure geometry. No hit span is required.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ProjectileBoxSpan>? ClashSpans { get; }

    /// <summary>Only the incoming projectile's Reflect sensor. Never used for clash, strikes or body damage.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ProjectileBoxSpan>? ReflectionSpans { get; }

    internal bool HasLocalBoxes => ClashHitbox.HasValue || ReflectionHitbox.HasValue || ClashSpans != null || ReflectionSpans != null;
    internal bool InteractsAtBirth => ClashSpans?[0].FirstFrame == 0 || ReflectionSpans?[0].FirstFrame == 0;

    private static IReadOnlyList<ProjectileBoxSpan>? CopySpans(IReadOnlyList<ProjectileBoxSpan>? spans, string name)
    {
        if (spans is null) return null;
        if (spans.Count == 0)
            throw new ArgumentException("An interaction track must contain at least one span.", name);
        var copy = spans.ToArray();
        int end = -1;
        foreach (var span in copy)
        {
            if (span is null || span.FirstFrame <= end)
                throw new ArgumentException("Interaction spans must be ordered and non-overlapping.", name);
            end = span.LastFrame;
        }
        return Array.AsReadOnly(copy);
    }
}

public enum ProjectileResponse { LegacyReversal, Destroy, Reflect }
