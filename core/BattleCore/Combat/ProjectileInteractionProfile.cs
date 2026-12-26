namespace NewKOF.BattleCore.Combat;

/// <summary>Stationary, single-use projectile sensor. Durations count unfrozen controller ticks.</summary>
public sealed record ReflectionHelperProfile
{
    public ReflectionHelperProfile(FixedRect sensor, int listeningFrames, int returnFrames)
    {
        if (sensor.MinX >= sensor.MaxX || sensor.MinY >= sensor.MaxY)
            throw new ArgumentException("The sensor must have positive area.", nameof(sensor));
        if (listeningFrames is < 1 or > ProjectileDefinition.MaxLifetimeFrames)
            throw new ArgumentOutOfRangeException(nameof(listeningFrames));
        if (returnFrames is < 1 or > ProjectileDefinition.MaxLifetimeFrames)
            throw new ArgumentOutOfRangeException(nameof(returnFrames));
        Sensor = sensor;
        ListeningFrames = listeningFrames;
        ReturnFrames = returnFrames;
    }

    public FixedRect Sensor { get; }
    public int ListeningFrames { get; }
    public int ReturnFrames { get; }
}

/// <summary>Opt-in projectile interaction rules. Null retains the legacy clash contract.</summary>
public sealed record ProjectileInteractionProfile
{
    public ProjectileInteractionProfile(bool reflectable = false, bool destructibleByStrikes = false,
        bool clashesWithProjectiles = true, int clashHits = 1, int priority = 0,
        bool freezeDuringSuperPause = false)
    {
        if (clashHits is < 1 or > 64)
            throw new ArgumentOutOfRangeException(nameof(clashHits));
        if (priority is < 0 or > 64)
            throw new ArgumentOutOfRangeException(nameof(priority));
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
}

public enum ProjectileResponse { LegacyReversal, Destroy, Reflect }
