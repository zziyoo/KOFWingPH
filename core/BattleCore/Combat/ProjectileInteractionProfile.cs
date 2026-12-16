namespace NewKOF.BattleCore.Combat;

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
