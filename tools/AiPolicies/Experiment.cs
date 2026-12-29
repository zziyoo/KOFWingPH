using NewKOF.AiExchange;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;

namespace NewKOF.AiPolicies;

internal sealed class Scores
{
    public int Wins { get; private set; }
    public int Draws { get; private set; }
    public int Losses { get; private set; }
    public int Matches => Wins + Draws + Losses;
    public int Rounds { get; private set; }
    public int Frames { get; private set; }
    public int RestoredFrames { get; private set; }
    public int Restores { get; private set; }

    public int Dealt { get; private set; }
    public int Taken { get; private set; }
    public int AttackFrames { get; private set; }

    public void Add(VerifiedMatch game, int seat)
    {
        var match = game.Result;
        foreach (var step in game.Reinforcement(seat))
        {
            Dealt += step.Dealt;
            Taken += step.Taken;
            if (((int)step.Action & 0xf0) != 0) AttackFrames++;
        }
        if (match.Outcome == MatchOutcome.Draw) Draws++;
        else if (match.Outcome == (seat == 0 ? MatchOutcome.P1Win : MatchOutcome.P2Win)) Wins++;
        else Losses++;
        Rounds += match.Rounds;
        Frames += match.Frames;
        Restores += match.Restores;
        RestoredFrames += match.RestoredFrames;
    }
}

internal sealed class Agreement
{
    public int Samples { get; private set; }
    public int Correct { get; private set; }
    public int NonNeutral { get; private set; }
    public int CorrectNonNeutral { get; private set; }
    public int TeacherAttacks { get; private set; }
    public int CorrectAttacks { get; private set; }
    public int PredictedAttacks { get; private set; }

    public void Add(ImitationExample row, InputBits prediction)
    {
        Samples++;
        if (prediction == row.Action) Correct++;
        if (row.Action != InputBits.None)
        {
            NonNeutral++;
            if (prediction == row.Action) CorrectNonNeutral++;
        }
        if (((int)row.Action & 0xf0) != 0)
        {
            TeacherAttacks++;
            if (prediction == row.Action) CorrectAttacks++;
        }
        if (((int)prediction & 0xf0) != 0) PredictedAttacks++;
    }
}

internal static class Experiment
{
    internal static ReadOnlySpan<uint> ImitationSeeds => [101, 102, 103, 104];
    internal static ReadOnlySpan<uint> TrainingSeeds => [201, 202, 203, 204, 205, 206];
    internal static ReadOnlySpan<uint> Development => [9001, 9002, 9003];
    internal static ReadOnlySpan<uint> HeldOut => [18001, 18002, 18003];
    private static readonly string[] Fighters = ["Kai", "Rei"];

    private static VerifiedMatch Teacher(string fighter, uint seed) =>
        Arena.Verify(Exchange.Generate(new(fighter, fighter, Arena.Seconds), seed));

    public static (Tables Tables, object Summary) Train()
    {
        var votes = new Votes();
        var teachers = new Scores();
        foreach (uint seed in ImitationSeeds)
            foreach (string fighter in Fighters)
            {
                var game = Teacher(fighter, seed);
                teachers.Add(game, 0);
                for (int seat = 0; seat < 2; seat++)
                    foreach (var row in game.Imitation(seat)) votes.Add(row);
            }
        var tables = votes.Fit();
        var curve = new List<object>();
        int epsilon = 60;
        foreach (uint seed in TrainingSeeds)
        {
            var batch = new Scores();
            int reward = 0, updates = 0;
            foreach (string fighter in Fighters)
            {
                // Collect both sides with the same pre-update policy.
                var pair = new[] { 0, 1 }.Select(seat =>
                    Arena.Duel(tables, "reinforcement", fighter, seat, seed, epsilon)).ToArray();
                for (int seat = 0; seat < 2; seat++)
                {
                    var game = pair[seat];
                    batch.Add(game, seat);
                    var learned = tables.Learn(game.Reinforcement(seat));
                    reward += learned.Reward;
                    updates += learned.Updates;
                }
            }
            curve.Add(new { seed, epsilon, batch, reward, updates });
            epsilon -= 10;
        }
        return (tables, new
        {
            modelSha256 = Wire.Hash(Model.Encode(tables)), imitationSeeds = ImitationSeeds.ToArray(),
            teachers, votes.Samples, votes.Attacks, curve,
            nonNeutralBins = tables.Imitation.Count(bits => bits != InputBits.None),
            nonzeroQ = tables.Q.Sum(q => q.Count(v => v != 0))
        });
    }

    // Post-hoc sensitivity check, never included in held-out win counts.
    public static object DurationCheck(Tables frozen)
    {
        const uint seed = 18001;
        byte[] model = Model.Encode(frozen);
        var pairs = new List<object>();
        foreach (string mode in new[] { "rules", "imitation", "reinforcement" })
            foreach (string fighter in Fighters)
                for (int seat = 0; seat < 2; seat++)
                    foreach (int seconds in new[] { Arena.Seconds, 15 })
                    {
                        var game = Arena.Duel(frozen, mode, fighter, seat, seed, seconds: seconds);
                        var scores = new Scores();
                        scores.Add(game, seat);
                        pairs.Add(new { mode, fighter, seat = seat + 1, seconds, scores,
                            sha256 = Wire.Hash(game.Encode()) });
                    }
        if (!model.AsSpan().SequenceEqual(Model.Encode(frozen)))
            throw new InvalidOperationException("Duration check modified model.");
        return new { modelSha256 = Wire.Hash(model), seed, pairs };
    }

    public static object Evaluate(Tables frozen, bool development)
    {
        byte[] initial = Model.Encode(frozen);
        var evaluationSeeds = development ? Development : HeldOut;
        var agreement = new Agreement();
        var majority = new Agreement();
        var teachers = new Scores();
        var teacherInputs = new Dictionary<(string, uint), IReadOnlyList<CommittedInput>>();
        foreach (uint seed in evaluationSeeds)
            foreach (string fighter in Fighters)
            {
                var game = Teacher(fighter, seed);
                teacherInputs.Add((fighter, seed), game.Inputs);
                teachers.Add(game, 0);
                for (int seat = 0; seat < 2; seat++)
                    foreach (var row in game.Imitation(seat))
                    {
                        majority.Add(row, frozen.Predict(row.Observation, majority: true));
                        agreement.Add(row, frozen.Predict(row.Observation));
                    }
            }

        var evaluations = new List<object>();
        foreach (string mode in new[] { "rules", "untrained", "random", "majority", "imitation", "reinforcement", "head-to-head" })
        {
            var total = new Scores();
            var seats = new[] { new Scores(), new Scores() };
            var digests = new List<string>();
            // Neither learned policy draws random numbers in a greedy head-to-head.
            var seeds = mode == "head-to-head" ? evaluationSeeds[..1] : evaluationSeeds;
            foreach (uint seed in seeds)
                foreach (string fighter in Fighters)
                    for (int seat = 0; seat < 2; seat++)
                    {
                        var game = Arena.Duel(frozen, mode, fighter, seat, seed);
                        if (mode == "rules" && seat == 0 && !game.Inputs.SequenceEqual(teacherInputs[(fighter, seed)]))
                            throw new InvalidDataException("Control diverged from v1 teachers.");
                        total.Add(game, seat);
                        seats[seat].Add(game, seat);
                        digests.Add(Wire.Hash(game.Encode()));
                    }
            evaluations.Add(new { mode, total, seats, unique = digests.Distinct().Count(),
                duelsSha256 = Wire.Hash(Wire.Json(digests)) });
        }
        if (!initial.AsSpan().SequenceEqual(Model.Encode(frozen)))
            throw new InvalidOperationException("Evaluation modified model.");
        return new { modelSha256 = Wire.Hash(initial), development, seeds = evaluationSeeds.ToArray(),
            teachers, majority, agreement, evaluations };
    }
}
