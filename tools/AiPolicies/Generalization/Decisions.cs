using NewKOF.AiExchange;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;

namespace NewKOF.AiPolicies;

internal static class Availability
{
    public static bool Ready(Observation o) => o.Self.Hitstop == 0 &&
        (FighterLogicState)o.Self.LogicState is FighterLogicState.Standing or FighterLogicState.Crouching;

    // Conservative policy filters. BattleCore still resolves commands and protection.
    public static bool CanThrow(Observation o)
    {
        long ahead = (o.Opponent.X - o.Self.X) * o.Self.Facing;
        return ahead >= 0 && ahead <= (70L << 16) && o.Opponent.Y == 0;
    }

    public static int Mask(Observation o)
    {
        if (!Ready(o)) return 0;
        int mask = 0b1001111; // neutral, walk, guard and 236A
        if (o.Self.Projectiles == 0) mask |= 1 << 4;
        if (CanThrow(o)) mask |= 1 << 5;
        return mask;
    }
}

internal sealed class SequenceFit
{
    private readonly Votes[] _buckets = [new(), new(), new(), new()];

    public int[] Frames { get; } = new int[5];
    public int[] Attacks { get; } = new int[5];

    public void Observe(IEnumerable<ImitationExample> samples)
    {
        int age = 0;
        foreach (var row in samples)
        {
            age = Temporal.Advance(row.Observation, age);
            Frames[age]++;
            if ((row.Action & DirectionResolver.AttackButtons) != 0) Attacks[age]++;
            _buckets[Temporal.Bucket(age)].Add(row);
        }
    }

    public InputBits[][] Fit() => _buckets.Select(b => b.Fit().Imitation).ToArray();
}

internal static class Temporal
{
    public static int Advance(Observation o, int age) =>
        !Availability.Ready(o) ? 0 : o.Frame == 0 ? 1 : age % 4 + 1;

    // Four-frame cadence since the last non-actionable state. Both odd phases
    // share a no-attack row, even phases have separate learned votes.
    public static int Bucket(int age) => age switch { 0 => 0, 1 or 3 => 1, 2 => 2, 4 => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(age)) };

    // Only prior predictions affect the refractory period. No teacher forcing.
    public static (InputBits Bits, int Age, int Unlock) Predict(InputBits[][] masks, Observation o, int age, int unlock)
    {
        if (o.Frame == 0) unlock = 0;
        age = Advance(o, age);
        var proposal = Features.Orient(masks[Bucket(age)][Features.Key(o)], o.Self.Facing);
        var attack = proposal & DirectionResolver.AttackButtons;
        bool canPress = age is 2 or 4 && o.Frame >= unlock && attack switch
        {
            InputBits.LightKick => o.Self.Projectiles == 0,
            InputBits.HeavyKick => Availability.CanThrow(o),
            InputBits.LightPunch => o.Self.Fighter == "Kai",
            _ => false
        };
        // Emit standalone normals only. The core can still recognize buffered gestures.
        return canPress ? (attack, age, o.Frame + 12) : (proposal & ~DirectionResolver.AttackButtons, age, unlock);
    }
}

internal sealed class TimedPolicy(MatchSession match, Weights weights, bool imitation, int epsilon) : IAiPolicy
{
    public AiDecision Decide(AiObservation live, AiPolicyState committed)
    {
        var obs = Views.From(live.State, match.State).For(live.Player, match.State.RoundNumber, live.Frame);
        var next = committed with { NextFrame = live.Frame + 1 };
        if (imitation)
        {
            var (bits, age, unlock) = Temporal.Predict(weights.Masks, obs, committed.ComboDepth, committed.NextDecisionFrame);
            return new(bits, next with { ComboDepth = age, NextDecisionFrame = unlock });
        }

        int phase = live.Frame - (committed.NextDecisionFrame - Actions.Span);
        if (phase >= Actions.Span)
        {
            if (!Availability.Ready(obs)) return new(InputBits.None, next);
            var (choice, rng) = weights.Choose(obs, committed.RandomState, epsilon);
            next = next with { PlanIndex = choice, NextDecisionFrame = live.Frame + Actions.Span, RandomState = rng };
            phase = 0;
        }
        return new(Actions.At(next.PlanIndex, phase, obs.Self.Facing), next);
    }
}
