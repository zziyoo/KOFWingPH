namespace NewKOF.BattleCore.Combat;

/// <summary>One non-looping AIR action in logical ticks, including its last element.</summary>
public sealed record ProjectileAnimation(int Action, int Frames);

/// <summary>Already resolved source defaults. Null means explicit absence, never a runtime fallback.</summary>
public sealed record ProjectileRemovalAnimations
{
    public ProjectileAnimation Flight { get; }
    public ProjectileAnimation? Hit { get; }
    public ProjectileAnimation? Remove { get; }
    public ProjectileAnimation? Cancel { get; }

    public ProjectileRemovalAnimations(ProjectileAnimation flight, ProjectileAnimation? hit,
        ProjectileAnimation? remove, ProjectileAnimation? cancel)
    {
        ArgumentNullException.ThrowIfNull(flight);
        if (flight.Action is < 1 or > 999999999 || flight.Frames is < 2 or > 3600)
            throw new ArgumentException("Expected a finite flight action.", nameof(flight));
        if (hit is null && remove is null && cancel is null)
            throw new ArgumentException("Missing positive projectile ending action.");
        var lengths = new Dictionary<int, int>();
        foreach (var clip in new[] { hit, remove, cancel })
        {
            if (clip is null) continue;
            if (clip.Action is < 1 or > 999999999 || clip.Action == flight.Action ||
                clip.Frames is < 1 or > 600 || lengths.TryGetValue(clip.Action, out int frames) && frames != clip.Frames)
                throw new ArgumentException("Expected a distinct ending action with one duration in 1..600.");
            lengths[clip.Action] = clip.Frames;
        }
        (Flight, Hit, Remove, Cancel) = (flight, hit, remove, cancel);
    }
}
