using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;

namespace AdaptiveLab;

internal sealed partial class Program
{
    // A train-only, cross-fitted Monte Carlo baseline. Each fold uses returns from the
    // other whole games, never outcomes from a test, a validation or the same fight.
    private static Dictionary<PolicyDecision, float> Advantages(Round[] rounds, bool contact = false)
    {
        static int State(float[] x)
        {
            int range = (int)(x[1] * 320 / 60);
            int lead = Math.Sign(x[7] - x[24]);
            int pose = x[14] + x[15] + x[16] > 0 ? 1 : x[13] > 0 ? 2 : x[12] > 0 ? 3 : 0;
            return (((range * 3 + lead + 1) * 4 + pose) * 2 + (int)x[29]) * 2 + (int)x[30];
        }

        var samples = new List<(PolicyDecision Decision, int Key, float Return, int Fold)>();
        for (int i = 0; i < rounds.Length; i++)
        {
            var r = rounds[i];
            float future = 0;
            for (int t = r.Decisions.Count - 1; t >= 0; t--)
            {
                future += contact ? r.ContactReturns[t] : r.Returns[t];
                var d = r.Decisions[t];
                samples.Add((d, State(d.View), future, i % 2));
            }
        }
        var weights = new Dictionary<PolicyDecision, float>();
        for (int fold = 0; fold < 2; fold++)
        {
            var others = samples.Where(s => s.Fold != fold).ToArray();
            float prior = others.Average(s => s.Return);
            var values = others.GroupBy(s => s.Key).ToDictionary(g => g.Key,
                g => (g.Sum(s => s.Return) + 20 * prior) / (g.Count() + 20));
            foreach (var s in samples.Where(s => s.Fold == fold))
            {
                float advantage = s.Return - values.GetValueOrDefault(s.Key, prior);
                weights.Add(s.Decision, Math.Clamp(MathF.Exp(advantage / .8f), .25f, 4f));
            }
        }
        return weights;
    }

    private object Sequence(bool spacing = false, ModelPackage? champion = null)
    {
        int epochs = Number("epochs", 18, 2, 100);
        int cadence = 0, reaction = 0;
        object? teacher = null;
        PolicyDecision[][] games;
        Round[]? rounds = null;
        if (_options.ContainsKey("records"))
        {
            if (_options.ContainsKey("games")) throw new ArgumentException("Choose recordings or synthetic matches.");
            (games, cadence, reaction) = PlayerTiming.Extract(Records, _fighter, _mode, sequence: true);
        }
        else
        {
            int count = Number("games", 240, 10, 500);
            var teacherBot = Bot.Exercise(champion != null ? TimingTeacher.Teacher : spacing ? SpacingTeacher.Teacher : 6);
            Bot[] partners = [Bot.Exercise(1), Bot.Exercise(2), Bot.Exercise(3), Bot.Exercise(4),
                Bot.Exercise(5), Bot.Rule, Bot.Guard, Bot.Teacher, Bot.Exercise(7), teacherBot];
            var trials = Enumerable.Range(0, count).Select(i => new Trial(teacherBot, partners[i % partners.Length],
                (i / partners.Length + i) % 2, _offset + 1000u + (uint)i, ArenaStage.Galaxy, Learn: true)).ToArray();
            rounds = _arena.Play(trials);
            teacher = Matches.Summary(rounds);
            new Random(9821).Shuffle(rounds);
            games = rounds.Select(r => r.Decisions.ToArray()).ToArray();
        }

        int hold = Math.Max(1, games.Length / 5), n = games.Length - 2 * hold;
        var train = games[..n].SelectMany(x => x).ToArray();
        var valid = games[n..(n + hold)].SelectMany(x => x).ToArray();
        var test = games[(n + hold)..].SelectMany(x => x).ToArray();
        if (train.Length * (long)valid.Length == 0 || test.Length == 0)
            throw new InvalidDataException("Need decisions in every whole-match split.");
        if (champion != null) return TrainTiming(champion, rounds!, n, hold, train, valid, test, epochs);

        // The player log has no authoritative terminal reward. Never fabricate one.
        var weights = rounds == null ? null : Advantages(rounds[..n]);
        // A few short opt-in matches may have only hundreds of decisions. Preserve enough
        // minibatches to learn the edge head. All synthetic arms keep the original batch size.
        int batchSize = rounds == null ? Math.Clamp(train.Length / 16, 8, 128) : 128;
        string[] outputs = weights == null ? ["clone.nkai"] : ["control.nkai", "clone.nkai", "candidate.nkai"];
        if (spacing) outputs = [.. outputs, "spacing.nkai"];
        var results = new object[outputs.Length + (rounds == null ? 0 : 1)];
        Parallel.For(0, outputs.Length, new ParallelOptions { MaxDegreeOfParallelism = _workers }, i =>
        {
            string output = outputs[i];
            bool control = output == "control.nkai", rl = output == "candidate.nkai";
            bool enhanced = output == "spacing.nkai";
            var trainer = new TemporalTrainer(enhanced ? TemporalTrainer.SpacingInitial(_fighter, _mode, _rules)
                : TemporalTrainer.Initial(_fighter, _mode, _rules, cadence, reaction, !control));
            trainer.Fit(train, valid, epochs, control ? 3 : 1, rl ? weights : null, batchSize);
            if (enhanced)
            {
                var spacingClone = trainer.AverageClone();
                Save(spacingClone, output);
                var evaluator = new TemporalTrainer(spacingClone);
                results[i] = new { output, spacingClone.Checksum, spacingClone.Version,
                    trainer.Updates, trainer.AveragedEpochs, validation = evaluator.Score(valid), test = evaluator.Score(test) };
                return;
            }
            var model = trainer.Snapshot(rl ? TrainingKind.Reinforce : TrainingKind.Clone);
            Save(model, output);
            results[i] = new { output, model.Checksum, model.Version, trainer.Updates, trainer.SelectedEpoch,
                validation = trainer.Score(valid), test = trainer.Score(test) };
            if (rounds != null && output == "clone.nkai")
            {
                var average = trainer.AverageClone();
                Save(average, "average.nkai");
                var scorer = new TemporalTrainer(average);
                results[^1] = new { output = "average.nkai", average.Checksum, average.Version, trainer.Updates,
                    trainer.AveragedEpochs, validation = scorer.Score(valid), test = scorer.Score(test) };
            }
        });
        return new { teacher, trainStats = rounds == null ? null : Matches.Summary(rounds[..n]),
            contexts = spacing ? SpacingContexts(train) : null,
            games = new[] { n, hold, hold }, cadence, reaction, batchSize,
            train = train.Length, valid = valid.Length, test = test.Length, epochs,
            visits = (long)epochs * train.Length, results };
    }

    private object Challenge()
    {
        int pairs = Number("pairs", 24, 1, 100);
        int suite = Number("suite", 1, 1, 2);
        List<Bot> subjects = [AsModel("control.nkai"), AsModel("clone.nkai"), AsModel("candidate.nkai")];
        if (suite == 2) subjects.Add(AsModel("average.nkai"));
        if (_options.TryGetValue("previous", out string? old))
            subjects.Insert(0, AsModel(old) with { Name = "previous" });
        // These three opponent profiles are absent from the demonstration pool.
        (Bot Rival, string Arena)[] unseen = suite == 1 ?
        [
            (new("hard-guard", Difficulty: AiDifficulty.Hard, Tactic: AiTactic.Defensive), "kfm"),
            (new("expert", Difficulty: AiDifficulty.Expert), "wing-silent-garden"),
            (Bot.Exercise(8) with { Difficulty = AiDifficulty.Hard, Name = "hard-jump" }, "wing-ice-tomb")
        ] :
        [
            (new("expert-guard", Difficulty: AiDifficulty.Expert, Tactic: AiTactic.Defensive), "wing-cathedral"),
            (new("normal-offense", Tactic: AiTactic.Offensive), "wing-secret-lab"),
            (Bot.Exercise(9) with { Name = "counter-jump" }, "wing-evil-bridge")
        ];
        var results = new List<object>();
        foreach (var subject in subjects)
        {
            var all = new List<Round>();
            var reports = new List<object>();
            for (int i = 0; i < unseen.Length; i++)
            {
                var (rival, arena) = unseen[i];
                uint seed = _offset + 90000 + (uint)i * 1000;
                var rounds = _arena.Play(Pairs(subject, rival, Stage(arena), seed, pairs));
                all.AddRange(rounds);
                reports.Add(new { opponent = rival.Name, arena, seed, stats = Matches.Summary(rounds),
                    // One pair forms a single resampling unit. Keep seat-level outcome and HP margin.
                    outcomes = rounds.Select(x => new[] { x.Outcome, x.Damage - x.Taken }) });
            }
            results.Add(new { subject = subject.Name, subject.Network!.Checksum, reports,
                aggregate = Matches.Summary(all.ToArray()) });
        }
        return results;
    }
}
