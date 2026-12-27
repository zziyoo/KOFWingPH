namespace NewKOF.BattleCore.Combat;

/// <summary>Immutable, source-linked ground sequence. Only the hidden loader can link this profile.</summary>
public sealed class StrikeSequenceProfile
{
    public sealed record Segment(int Id, int Element, int Offset, bool Increment);
    public sealed record Animation(IReadOnlyList<int> Durations);
    public sealed record Power(IReadOnlyList<int> Get, IReadOnlyList<int> Give);
    public sealed record Scale(int Base, int Minimum, IReadOnlyList<int> Numerators, int Denominator);
    public sealed record Reaction(int TargetId, int Hit, IReadOnlyDictionary<string,int> Guard,
        int HitLaunchTime, IReadOnlyList<decimal> HitVelocity, decimal Gravity,
        IReadOnlyList<int> GuardDurations, decimal GuardVelocity);
    public sealed record Observations(IReadOnlyList<IReadOnlyList<int>> LandingReaction);

    public string MoveId { get; }
    public FixedRect StrikeBox { get; }
    public Animation Action { get; }
    public IReadOnlyList<Segment> Segments { get; }
    public Power Common { get; }
    public Scale Damage { get; }
    public Reaction Redirect { get; }
    public Observations Observed { get; }

    internal StrikeSequenceProfile(string moveId, FixedRect box, Animation action,
        IReadOnlyList<Segment> segments, Power common, Scale damage, Reaction redirect, Observations observed)
    {
        MoveId = moveId;
        StrikeBox = box;
        Action = action;
        Segments = segments;
        Common = common;
        Damage = damage;
        Redirect = redirect;
        Observed = observed;
    }
}
