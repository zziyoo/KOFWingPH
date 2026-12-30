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

/// <summary>Opt-in projectile interaction rules. Null retains the legacy clash contract.</summary>
public sealed record ProjectileInteractionProfile
{
    public ProjectileInteractionProfile(bool reflectable = false, bool destructibleByStrikes = false,
        bool clashesWithProjectiles = true, int clashHits = 1, int priority = 0,
        bool freezeDuringSuperPause = false, FixedRect? clashHitbox = null, int? maxReflections = null)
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

    /// <summary>Optional lifetime ownership-transfer limit. Reaching it leaves the shot in flight.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxReflections { get; }
}

public enum ProjectileResponse { LegacyReversal, Destroy, Reflect }
