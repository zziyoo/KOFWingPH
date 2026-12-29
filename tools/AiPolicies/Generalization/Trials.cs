using NewKOF.AiExchange;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;

namespace NewKOF.AiPolicies;

// Audit data is write-only for the duration of a duel. It never enters a policy observation.
internal sealed class Diagnostics
{
    public SortedDictionary<string, int> Starts { get; } = new(StringComparer.Ordinal);
    public int Hits { get; private set; }
    public int Blocked { get; private set; }
    public int Throws { get; private set; }
    public int[] Choices { get; } = new int[Actions.Count];
    public int BusyDecisions { get; private set; }
    public int ExtendedFrames { get; private set; }
    public int LateDamage { get; private set; }

    public void Observe(MatchEvent entry, int seat)
    {
        var e = entry.RoundEvent;
        if (e.SourceFighterId != seat) return;
        switch (e.Type)
        {
            case BattleEventType.MoveStarted:
                var id = e.MoveId ?? "unknown";
                Starts[id] = Starts.GetValueOrDefault(id) + 1;
                break;
            case BattleEventType.Hit or BattleEventType.ProjectileHit: Hits++; break;
            case BattleEventType.Blocked or BattleEventType.ProjectileBlocked: Blocked++; break;
            case BattleEventType.ThrowHit: Throws++; break;
        }
    }

    public void Count(IReadOnlyList<Weights.Block> blocks)
    {
        foreach (var b in blocks)
        {
            Choices[b.Action]++;
            ExtendedFrames += Math.Max(0, b.Length - Actions.Span);
            LateDamage += b.LateDamage;
        }
    }

    public void FixedBlocks(IEnumerable<Transition> tape)
    {
        foreach (var t in tape)
        {
            var o = t.Observation;
            if (o.Frame % Actions.Span != 0) continue;
            if (!Availability.Ready(o)) BusyDecisions++;
            int choice = 0;
            while (choice < Actions.Count && Actions.At(choice, 0, o.Self.Facing) != t.Action) choice++;
            if (choice == Actions.Count) throw new InvalidDataException();
            Choices[choice]++;
        }
    }
}

internal static class Trials
{
    public static VerifiedMatch Play(Fixture f, string mode, Tables? baseline, Weights w,
        Diagnostics diagnostics, int epsilon = 0)
    {
        var duel = f.Seat == 0 ? new Duel(f.Player, f.Rival, f.Seconds) : new Duel(f.Rival, f.Player, f.Seconds);
        var game = Exchange.Play(duel, (match, roster) =>
        {
            int round = match.State.RoundNumber;
            uint stream = AiRandom.DeriveSeed(f.Seed, 0, round, 0);
            IAiPolicy policy = mode switch
            {
                "temporal" => new TimedPolicy(match, w, true, 0),
                "adaptive" => new TimedPolicy(match, w, false, epsilon),
                "imitation" or "reinforcement" when baseline != null =>
                    new Learner(match, baseline, mode == "imitation", 0),
                _ => throw new ArgumentException()
            };
            var enemy = new AiController(AiDifficultyProfile.For(f.Difficulty), f.Tactic);
            return new AiInputSource(() => match.CurrentBattleState!, roster, match.RoundInputBuffer,
                f.Seat == 0 ? policy : enemy, f.Seat == 0 ? enemy : policy,
                f.Seat == 0 ? stream : stream ^ 0xA511E9B3u, phase: "1v1", scope: round);
        }, e => diagnostics.Observe(e, f.Seat));
        return Arena.Verify(game);
    }

    public static (Weights Weights, object Report) Train()
    {
        var fit = new SequenceFit();
        var teachers = new Scores();
        foreach (uint seed in Experiment.ImitationSeeds)
            foreach (var fighter in new[] { "Kai", "Rei" })
            {
                var game = Arena.Verify(Exchange.Generate(new(fighter, fighter, Arena.Seconds), seed));
                teachers.Add(game, 0);
                for (int seat = 0; seat < 2; seat++) fit.Observe(game.Imitation(seat));
            }
        var w = new Weights { Masks = fit.Fit() };
        var curve = new List<object>();
        int epsilon = 60;
        foreach (uint seed in Experiment.TrainingSeeds)
        {
            var diagnostics = new Diagnostics();
            var scores = new Scores();
            int reward = 0;
            foreach (var fighter in new[] { "Kai", "Rei" })
            {
                var pair = new VerifiedMatch[2];
                for (int seat = 0; seat < 2; seat++)
                    pair[seat] = Play(new(seed, fighter, fighter, seat, AiDifficulty.Expert,
                        AiTactic.Defensive, Arena.Seconds), "adaptive", null, w, diagnostics, epsilon);
                for (int seat = 0; seat < 2; seat++)
                {
                    scores.Add(pair[seat], seat);
                    var blocks = Weights.Read(pair[seat].Reinforcement(seat));
                    diagnostics.Count(blocks);
                    reward += blocks.Sum(b => b.Reward);
                    w.Update(blocks);
                }
            }
            curve.Add(new { seed, epsilon, scores, reward, diagnostics,
                visited = w.Visits.Sum(row => row.Count(n => n > 0)) });
            epsilon -= 10;
        }
        return (w, new { sha256 = Wire.Hash(PolicyFile.Encode(w)), teachers, phaseFrames = fit.Frames, phaseAttacks = fit.Attacks, curve });
    }

    public static object Study(Tables baseline, Weights w, bool development)
    {
        byte[] before = PolicyFile.Encode(w), old = Model.Encode(baseline);
        var original = new ActionMetrics();
        var temporal = new ActionMetrics();
        var seeds = development ? Plan.Development : Plan.Final;
        foreach (uint seed in seeds)
            foreach (string p1 in new[] { "Kai", "Rei" })
                foreach (string p2 in new[] { "Kai", "Rei" })
                {
                    var game = Arena.Verify(Exchange.Generate(new(p1, p2, development ? 5 : 15), seed));
                    for (int seat = 0; seat < 2; seat++)
                    {
                        int age = 0, unlock = 0;
                        foreach (var row in game.Imitation(seat))
                        {
                            var prediction = Temporal.Predict(w.Masks, row.Observation, age, unlock);
                            age = prediction.Age;
                            unlock = prediction.Unlock;
                            original.Add(row.Action, baseline.Predict(row.Observation));
                            temporal.Add(row.Action, prediction.Bits);
                        }
                    }
                }

        var fixtures = Plan.Fixtures(development).ToArray();
        var reports = new List<object>();
        foreach (string mode in Plan.Modes)
        {
            var diagnostics = new Diagnostics();
            var scores = new Scores();
            var results = new List<object>();
            foreach (var f in fixtures)
            {
                var game = Play(f, mode, baseline, w, diagnostics);
                if (mode == "adaptive") diagnostics.Count(Weights.Read(game.Reinforcement(f.Seat)));
                if (mode == "reinforcement") diagnostics.FixedBlocks(game.Reinforcement(f.Seat));
                var local = new Scores();
                local.Add(game, f.Seat);
                scores.Add(game, f.Seat);
                results.Add(new { outcome = local.Wins - local.Losses, local.Dealt, local.Taken,
                    local.Rounds, local.Frames, sha256 = Wire.Hash(game.Encode()) });
            }
            reports.Add(new { mode, scores, diagnostics, results });
        }
        if (!before.AsSpan().SequenceEqual(PolicyFile.Encode(w)) || !old.AsSpan().SequenceEqual(Model.Encode(baseline)))
            throw new InvalidOperationException("Evaluation wrote to a model.");
        return new { development, baseline = Wire.Hash(old), sha256 = Wire.Hash(before),
            agreement = new { original = original.Report(), temporal = temporal.Report() },
            fixtures = fixtures.Select(f => new { f.Seed, f.Player, f.Rival, seat = f.Seat + 1,
                difficulty = f.Difficulty.ToString(), tactic = f.Tactic.ToString(), f.Seconds }).ToArray(), reports };
    }
}
