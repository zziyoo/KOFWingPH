using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;

namespace AdaptiveLab;

internal sealed partial class Program
{
    private static readonly string[] TimingArms =
        ["m1-fit", "m2", "m3", "m3-rl", "m3-mean", "m4", "timing", "timing-old", "timing-rl"];

    private ModelPackage LegacyReference()
    {
        var champion = Load("active.nkai");
        return champion.IsLegacy ? champion : throw new ArgumentException("Expected a frozen M1 reference.");
    }

    // One shuffled set of whole fights. Every optimizer sees the same decision
    // boundaries, including the M1 projection, in the same minibatch order.
    private object TrainTiming(ModelPackage champion, Round[] rounds, int n, int hold, PolicyDecision[] train,
        PolicyDecision[] valid, PolicyDecision[] test, int epochs)
    {
        var learning = rounds[..n];
        var old = Advantages(learning);
        var contact = Advantages(learning, contact: true);
        foreach (var r in rounds)
        {
            if (r.Decisions.Count != r.Steps.Count || r.ContactReturns.Count != r.Steps.Count)
                throw new InvalidDataException("Unpaired legacy or reward rows.");
            for (int i = 0; i < r.Steps.Count; i++)
            {
                var d = r.Decisions[i];
                if (SequencePolicy.Execute(d.Action, d.View[6] > 0, 6, d.Hold)[0] != r.Steps[i].Keys)
                    throw new InvalidDataException("First chord mismatch.");
            }
        }
        var rows = new object[TimingArms.Length];
        Parallel.For(0, rows.Length, new ParallelOptions { MaxDegreeOfParallelism = _workers }, i =>
        {
            string name = TimingArms[i];
            if (name == "m3-mean") return; // same trajectory as m3
            if (name == "m1-fit")
            {
                var fitting = new Trainer(Trainer.Initial(_fighter, _mode));
                var v = rounds[n..(n + hold)].SelectMany(r => r.Steps).ToArray();
                var t = rounds[(n + hold)..].SelectMany(r => r.Steps).ToArray();
                var fitted = fitting.Clone(learning.SelectMany(r => r.Steps).ToArray(), v, epochs, 3);
                Save(fitted, name + ".nkai");
                rows[i] = new { name, fitted.Checksum, fitting.Updates, validation = Trainer.Score(fitted, v),
                    test = Trainer.Score(fitted, t), frozen = new { champion.Checksum,
                        validation = Trainer.Score(champion, v), test = Trainer.Score(champion, t) } };
                return;
            }
            var initial = name switch
            {
                "m4" => TemporalTrainer.SpacingInitial(_fighter, _mode, _rules),
                "timing" or "timing-old" or "timing-rl" => TemporalTrainer.TimingInitial(_fighter, _mode, _rules),
                _ => TemporalTrainer.Initial(_fighter, _mode, _rules, 0, 0, name != "m2")
            };
            var advantage = name switch { "m3-rl" or "timing-old" => old, "timing-rl" => contact, _ => null };
            var kind = advantage == null ? TrainingKind.Clone : TrainingKind.Reinforce;
            var trainer = new TemporalTrainer(initial);
            trainer.Fit(train, valid, epochs, name == "m2" ? 3 : 1, advantage);
            void Report(int index, bool average)
            {
                var model = average ? trainer.AverageClone(kind) : trainer.Snapshot(kind);
                string arm = TimingArms[index];
                Save(model, arm + ".nkai");
                var score = new TemporalTrainer(model);
                rows[index] = new { name = arm, model.Checksum, model.Version, trainer.Updates,
                    selected = average ? 0 : trainer.SelectedEpoch, averaged = average ? trainer.AveragedEpochs : 0,
                    validation = score.Score(valid), test = score.Score(test) };
            }
            Report(i, initial.IsSpacing || initial.IsTiming);
            if (name == "m3") Report(Array.IndexOf(TimingArms, "m3-mean"), true);
        });
        return new { games = new[] { n, hold, hold }, epochs, visits = (long)train.Length * epochs,
            train = train.Length, valid = valid.Length, test = test.Length, teacher = Matches.Summary(learning),
            oldMean = learning.Average(r => r.Returns.Sum()), contactMean = learning.Average(r => r.ContactReturns.Sum()),
            _rules.BattleHash, _rules.FighterHash, rows };
    }

    private object TimingTrial()
    {
        int pairs = Number("pairs", 12, 1, 100);
        (Bot Rival, string Arena)[] opponents =
        [
            (new("hard-guard", Difficulty: AiDifficulty.Hard, Tactic: AiTactic.Defensive), "kfm"),
            (new("expert-guard", Difficulty: AiDifficulty.Expert, Tactic: AiTactic.Defensive), "wing-cathedral"),
            (Bot.Exercise(8) with { Difficulty = AiDifficulty.Hard, Name = "hard-jump" }, "wing-ice-tomb"),
            (Bot.Exercise(SpacingTeacher.LowCounter) with { Name = "low-counter" }, "wing-avant-village"),
            (Bot.Exercise(HoldoutTeacher.GuardBreakout) with { Name = "breakout" }, "wing-east-lab"),
            (Bot.Exercise(HoldoutTeacher.FeintJump) with { Name = "feint" }, "wing-hell-cave"),
            (AsModel("m4.nkai") with { Name = "duel-m4" }, "00-wing-galaxy")
        ];
        var results = new List<object>();
        bool detail = Number("detail", 0, 0, 1) != 0;
        // Run a separately labelled historical reference on the same opponents.
        // Its original training data and budget differ. Never pool with refits.
        var subjects = _options.TryGetValue("reference", out string? file)
            ? new[] { AsModel(file) with { Name = "frozen-m4" } }
            : TimingArms.Prepend("active").Select(a => AsModel(a + ".nkai") with { Name = a }).ToArray();
        if (file != null && !subjects[0].Network!.IsSpacing)
            throw new ArgumentException("Expected an archived SPC4 reference.");
        foreach (var bot in subjects)
        {
            string name = bot.Name;
            if (detail && name is not ("timing" or "timing-rl" or "m4" or "frozen-m4")) continue;
            for (int i = 0; i < opponents.Length; i++)
            {
                var (rival, arena) = opponents[i];
                if (detail && rival.Name is not ("hard-guard" or "low-counter" or "hard-jump")) continue;
                uint seed = _offset + 90000 + (uint)i * 1000;
                var rounds = _arena.Play(Pairs(bot, rival, Stage(arena), seed, pairs));
                Dictionary<string, int> ByCommand(Func<CombatMetrics, IReadOnlyDictionary<string, int>> read) =>
                    rounds.SelectMany(r => read(r.Metrics)).GroupBy(k => k.Key).OrderBy(g => g.Key, StringComparer.Ordinal)
                        .ToDictionary(g => g.Key, g => g.Sum(p => p.Value));
                results.Add(new { name, bot.Network!.Checksum, rival = rival.Name, arena, seed,
                    misses = detail ? ByCommand(m => m.WhiffsByCommand) : null,
                    attempts = detail ? ByCommand(m => m.AttemptsByCommand) : null,
                    started = detail ? ByCommand(m => m.StartsByCommand) : null,
                    games = rounds.Select((r, j) => new
                    {
                        seat = j % 2, seed = seed + j / 2, r.Outcome, r.Timeout, r.Frames, r.Damage, r.Taken,
                        r.Metrics.Attacks, r.Metrics.EffectiveAttacks, r.Metrics.Whiffs,
                        r.Metrics.GroundAttacks, r.Metrics.GroundWhiffs, r.Metrics.AntiAirs, r.Metrics.AntiAirOpportunities,
                        r.Metrics.CommandStarts, r.Metrics.CommandAttempts, r.Metrics.Blocks, r.Metrics.ThrowHits,
                        r.Metrics.UnusedPressEdges, r.Metrics.PressEdges, r.Metrics.PendingPressEdges
                    }) });
            }
        }
        return results;
    }
}
