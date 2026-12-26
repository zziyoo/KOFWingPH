using NewKOF.BattleCore.Adaptive;

namespace AdaptiveLab;

internal sealed partial class Program
{
    private object Imitate()
    {
        int epochs = Number("epochs", 12, 1, 100);
        bool compare = Number("compare", 0, 0, 1) == 1;
        int cadence = 0, reaction = 0;
        object? teacher = null;
        PolicyDecision[][] games;
        if (_options.ContainsKey("records"))
        {
            if (_options.ContainsKey("games")) throw new ArgumentException("Choose recordings or synthetic matches.");
            (games, cadence, reaction) = PlayerTiming.Extract(Records, _fighter, _mode);
        }
        else
        {
            int count = Number("games", 96, 10, 500);
            Bot[] partners = [Bot.Exercise(1), Bot.Exercise(2), Bot.Exercise(3), Bot.Exercise(4),
                Bot.Exercise(5), Bot.Rule, Bot.Teacher, new Bot("beginner", Difficulty: NewKOF.BattleCore.AI.AiDifficulty.Easy)];
            var trials = Enumerable.Range(0, count).Select(i =>
                new Trial(Bot.Teacher, partners[i % partners.Length], (i / partners.Length + i) % 2,
                    _offset + 1000u + (uint)i, ArenaStage.Galaxy, Learn: true)).ToArray();
            var rounds = _arena.Play(trials);
            teacher = Matches.Summary(rounds);
            games = rounds.Select(r => r.Decisions.ToArray()).ToArray();
            new Random(9821).Shuffle(games);
        }

        int hold = Math.Max(1, games.Length / 5), n = games.Length - 2 * hold;
        var train = games[..n].SelectMany(x => x).ToArray();
        var valid = games[n..(n + hold)].SelectMany(x => x).ToArray();
        var test = games[(n + hold)..].SelectMany(x => x).ToArray();
        if (train.Length * (long)valid.Length == 0 || test.Length == 0)
            throw new InvalidDataException("Need decisions in every whole-match split.");
        var initial = TemporalTrainer.Initial(_fighter, _mode, _rules, cadence, reaction);
        var arms = new List<(bool Factorized, bool History, int Edge)>();
        if (compare) arms.AddRange([(true, false, 1), (false, false, 1), (false, true, 1)]);
        arms.Add((false, true, 3));
        var results = new object[arms.Count];
        var models = new ModelPackage?[arms.Count];
        Parallel.For(0, arms.Count, new ParallelOptions { MaxDegreeOfParallelism = _workers }, i =>
        {
            var (factorized, history, edge) = arms[i];
            var trainer = new TemporalTrainer(initial, factorized, history);
            trainer.Fit(train, valid, epochs, edge);
            results[i] = new { factorized, history, edge, trainer.Updates, validation = trainer.Score(valid), test = trainer.Score(test) };
            if (!factorized) models[i] = trainer.Snapshot(TrainingKind.Clone);
        });
        // The experiment pre-registers the history + edge arm. No test score selects a checkpoint.
        var clone = models[^1]!;
        Save(initial, "initial.nkai");
        Save(clone, "clone.nkai");
        return new { teacher, games = new[] { n, hold, hold }, cadence, reaction,
            train = train.Length, valid = valid.Length, test = test.Length, epochs, results, clone.Checksum };
    }
}
