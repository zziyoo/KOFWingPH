using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

public enum LaunchReactionPhase
{
    Shake,
    Lift,
    Rise,
    Fall,
    Impact,
    Bounce,
    LyingImpact,
    Lying,
    Wakeup,
    Tech,
    AirTech,
}

/// <summary>The authored reaction phase and its local clock. Shake duration is owned by the hitstop snapshot.</summary>
public readonly record struct LaunchReactionState(LaunchReactionProfile Profile, LaunchReactionPhase Phase,
    int Ticks, bool GroundCrossed = false, FixedPoint ImpactHorizontalVelocity = default, int TechInputTicks = 0,
    int LaunchOwner = -1, int AirElapsedTicks = 0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int AttackDirection { get; init; }

    public bool IsLying => Phase is LaunchReactionPhase.Impact or LaunchReactionPhase.Bounce or
        LaunchReactionPhase.LyingImpact or LaunchReactionPhase.Lying or LaunchReactionPhase.Wakeup;

    public bool IsInInitialFlight => Phase is LaunchReactionPhase.Shake or LaunchReactionPhase.Lift or
        LaunchReactionPhase.Rise or LaunchReactionPhase.Fall;

    /// <summary>Checks the launch owner's eligibility for an opted-in follow-up during initial flight.</summary>
    public bool RestrictsAirFollowupFrom(int owner) => Profile.SuppressOwnerProjectilesDuringFall &&
        LaunchOwner == owner && IsInInitialFlight;

    internal static LaunchReactionState Begin(LaunchReactionProfile profile, int owner, bool counterHit, int attackDirection = 0)
    {
        if (profile.GroundSlam is not null)
            throw new InvalidOperationException("Borrowed landing enters at impact and cannot start a free launch.");
        return new(profile, LaunchReactionPhase.Shake, 0,
            LaunchOwner: profile.SuppressOwnerProjectilesDuringFall && !(counterHit && profile.AllowOwnerProjectilesOnCounter)
                ? owner : -1) { AttackDirection = attackDirection };
    }

    internal bool HasValidOwner(int defender) => Profile.SuppressOwnerProjectilesDuringFall
        ? LaunchOwner == 1 - defender || Profile.AllowOwnerProjectilesOnCounter && LaunchOwner == -1
        : LaunchOwner == -1;

    public FighterLogicState LogicState => Phase switch
    {
        LaunchReactionPhase.Impact or LaunchReactionPhase.LyingImpact or LaunchReactionPhase.Lying => FighterLogicState.Knockdown,
        LaunchReactionPhase.Wakeup or LaunchReactionPhase.Tech => FighterLogicState.Wakeup,
        _ => FighterLogicState.AirHitstun,
    };
}
