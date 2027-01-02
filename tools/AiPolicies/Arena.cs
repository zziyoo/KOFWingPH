using NewKOF.AiExchange;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;

namespace NewKOF.AiPolicies;

// Decision state is immutable until AiInputSource.Commit. Exploration never mutates
// the policy tables, and only a completed, replayed trajectory can update them.
internal sealed class Learner(MatchSession match, Tables tables, bool imitation, int epsilon, bool majority = false) : IAiPolicy
{
    public AiDecision Decide(AiObservation live, AiPolicyState committed)
    {
        var obs = Views.From(live.State, match.State).For(live.Player, match.State.RoundNumber, live.Frame);
        var next = committed with { NextFrame = live.Frame + 1 };
        if (imitation) return new(tables.Predict(obs, majority), next);

        int phase = live.Frame % Actions.Span;
        if (phase == 0)
        {
            int choice = tables.Greedy(obs);
            if (epsilon > 0)
            {
                uint draw = AiRandom.Next(committed.RandomState);
                uint sample = AiRandom.Next(draw);
                if (draw % 100 < epsilon) choice = (int)(sample % Actions.Count);
                next = next with { RandomState = sample };
            }
            next = next with { PlanIndex = choice };
        }
        return new(Actions.At(next.PlanIndex, phase, obs.Self.Facing), next);
    }
}

internal static class Arena
{
    public const int Seconds = 5;
    private static AiController Teacher() => new(AiDifficultyProfile.For(AiDifficulty.Hard), AiTactic.Offensive);
    private static AiController Opponent() => new(AiDifficultyProfile.For(AiDifficulty.Expert), AiTactic.Defensive);

    public static VerifiedMatch Duel(Tables tables, string mode, string fighter, int seat, uint seed,
        int epsilon = 0, int seconds = Seconds)
    {
        if (seat is not (0 or 1) || seed == 0 || epsilon is < 0 or > 100) throw new ArgumentException();
        var game = Exchange.Play(new(fighter, fighter, seconds), (match, roster) =>
        {
            int round = match.State.RoundNumber;
            // Keep P1's teacher and P2's opponent random streams bound to roles even
            // when the learner plays P2. AiInputSource applies the seat-2 XOR itself.
            uint roleSeed = AiRandom.DeriveSeed(seed, 0, round, 0);
            IAiPolicy player = mode switch
            {
                "rules" => Teacher(),
                "majority" => new Learner(match, tables, true, 0, majority: true),
                "imitation" => new Learner(match, tables, true, 0),
                "reinforcement" or "head-to-head" => new Learner(match, tables, false, epsilon),
                "untrained" => new Learner(match, new Tables(), false, 0),
                "random" => new Learner(match, tables, false, 100),
                _ => throw new ArgumentException()
            };
            IAiPolicy enemy = mode == "head-to-head" ? new Learner(match, tables, true, 0) : Opponent();
            return new AiInputSource(() => match.CurrentBattleState!, roster, match.RoundInputBuffer,
                seat == 0 ? player : enemy, seat == 0 ? enemy : player,
                seat == 0 ? roleSeed : roleSeed ^ 0xA511E9B3u, phase: "1v1", scope: round);
        });
        return Verify(game);
    }

    public static VerifiedMatch Verify(VerifiedMatch game)
    {
        byte[] encoded = game.Encode();
        var replay = Exchange.Import(encoded);
        if (game.Result != replay.Result || !encoded.AsSpan().SequenceEqual(replay.Encode()))
            throw new InvalidDataException("Duel failed byte-for-byte replay.");
        return replay;
    }
}
