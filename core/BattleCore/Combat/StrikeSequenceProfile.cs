using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Immutable, source-linked ground sequence. Only the hidden loader can link this profile.</summary>
public sealed class StrikeSequenceProfile
{
    // Read after all five digests have matched. Only the 1005 SelfState landing
    // uses the original 260 recovery profile. Do not enable the 260 launch.
    internal static readonly LaunchReactionProfile Landing = new(4, 0,
        FixedPoint.FromFraction(9, 2), FixedPoint.FromFraction(2, 5), 30, 27, 15, 3, 2,
        groundSlam: new(20, 12, FixedPoint.FromFraction(3, 4), FixedPoint.FromFraction(17, 20)));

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
