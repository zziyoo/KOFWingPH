using NewKOF.BattleCore.Adaptive;

namespace AdaptiveLab;

internal sealed partial class Program
{
    private Bot AsModel(string name) => new(name, Load(name));
    private ArenaStage Stage(string file) => ArenaStage.Load(_root, file + ".json");
    private static double Points(Round[] rounds) => rounds.Average(x => (x.Outcome + 1) * .5);
    private static Trial[] Pairs(Bot subject, Bot rival, ArenaStage stage, uint seed, int pairs) =>
        Enumerable.Range(0, pairs * 2).Select(i => new Trial(subject, rival, i % 2, seed + (uint)(i / 2), stage)).ToArray();

    private object Reinforce()
    {
        var parent = Load(Option("from", "clone.nkai"));
        if (!parent.IsLegacy) throw new ArgumentException("Use curriculum for temporal policies.");
        var pool = Option("opponent", "mixed");
        var historical = pool is "mixed" or "history" ? AsModel(Option("history", "initial.nkai")) : null;
        int batches = Number("batches", 6, 1, 500);
        int batchSize = Number("batch-size", 12, 6, 100);
        var warmup = new Trainer(parent);
        var training = new List<object>();
        var tune = Stage("01-wing-gears");
        Round[] Batch(ModelPackage frozen, int batch)
        {
            var policy = new Bot("learner", frozen);
            var rivals = pool switch
            {
                "mixed" => new[] { Bot.Rule, historical!, policy },
                "rule" => [Bot.Rule], "history" => [historical!], "self" => [policy],
                _ => throw new ArgumentException("Unknown opponent pool.")
            };
            return _arena.Play(Enumerable.Range(0, batchSize).Select(i =>
                new Trial(policy, rivals[i % rivals.Length], i % 2, _offset + (uint)(10000 + batch * 100 + i),
                    ArenaStage.Galaxy, Learn: true)).ToArray());
        }
        // Compare two unbiased credit assignments from precisely the same first rollout.
        // Selection uses a separate validation pool. Neither the gate nor final test set is consulted.
        var first = Batch(parent, 0);
        var future = new Trainer(parent);
        warmup.Reinforce(first, false);
        future.Reinforce(first, true);
        Round[] Tune(Trainer trainer) => _arena.Play(Pairs(new Bot("pilot", trainer.Snapshot(TrainingKind.Reinforce)),
            Bot.Rule, tune, _offset + 70000, 4));
        var whole = Tune(warmup);
        var suffix = Tune(future);
        bool useFuture = Points(suffix) >= Points(whole);
        var chosen = useFuture ? future : warmup;
        void Track(Round[] games) => training.Add(new
        {
            games = games.Length, steps = games.Sum(r => r.Steps.Count), frames = games.Sum(r => r.Frames),
            meanReturn = games.Average(r => r.Reward), wins = games.Count(r => r.Outcome > 0)
        });
        Track(first);
        for (int batch = 1; batch < batches; batch++)
        {
            var games = Batch(chosen.Snapshot(TrainingKind.Reinforce), batch);
            chosen.Reinforce(games, useFuture);
            Track(games);
        }
        var candidate = chosen.Snapshot(TrainingKind.Reinforce);
        Save(candidate, "candidate.nkai");
        return new
        {
            pool, pilot = new { wholePoints = Points(whole), futurePoints = Points(suffix), gamesPerArm = whole.Length },
            useFuture, training, chosen.Updates, candidate.Checksum
        };
    }

    private object Evaluate()
    {
        int pairs = Number("pairs", 6, 1, 100);
        var subjects = new[] { AsModel("initial.nkai"), Bot.Rule, AsModel("clone.nkai"), AsModel("candidate.nkai") };
        var scenarios = new[] { (Bot.Offense, Stage("stage1")), (Bot.Guard, Stage("wing-castle-gate")) };
        var results = new List<object>();
        foreach (var subject in subjects)
        {
            var combined = new List<Round>();
            for (int i = 0; i < scenarios.Length; i++)
            {
                var (opponent, stage) = scenarios[i];
                uint seed = _offset + (uint)(90000 + i * 1000);
                var rounds = _arena.Play(Pairs(subject, opponent, stage, seed, pairs));
                results.Add(new { subject = subject.Name, opponent = opponent.Name, stage = stage.Id,
                    seed, stats = Matches.Summary(rounds) });
                combined.AddRange(rounds);
            }
            results.Add(new { subject = subject.Name, opponent = "aggregate", stats = Matches.Summary(combined.ToArray()) });
        }
        return results;
    }

    private object League()
    {
        Bot Read(string key, string fallback) => Option(key, fallback) == "rule" ? Bot.Rule : AsModel(Option(key, fallback));
        var a = Read("a", "clone.nkai");
        var b = Read("b", "candidate.nkai");
        var trials = Pairs(a, b, ArenaStage.Galaxy, _offset + 120000, Number("pairs", 8, 1, 1000));
        string? file = _options.GetValueOrDefault("replay");
        if (file != null) trials[0] = trials[0] with { RecordReplay = true };
        var games = _arena.Play(trials);
        if (file != null) games[0].Replay!.Save(PathOf(file));
        return new { a = a.Network?.Checksum ?? "rule", b = b.Network?.Checksum ?? "rule",
            statsA = Matches.Summary(games), winsB = games.Count(r => r.Outcome < 0),
            rateB = games.Average(r => r.Outcome < 0 ? 1d : 0d) };
    }

    private string Archive => PathOf("versions");
    private object Gate()
    {
        var candidate = Load(Option("candidate", "candidate.nkai"));
        bool fixedGate = candidate.IsSequence || candidate.IsSpacing || candidate.IsTiming;
        bool checkOnly = Number("check-only", fixedGate ? 1 : 0, 0, 1) == 1;
        if ((candidate.IsSpacing || candidate.IsTiming) && !checkOnly)
            throw new ArgumentException("SPC4/TIM5 are evaluation-only candidates. Activation is disabled.");
        if (fixedGate && (_offset != 200000 || _seconds != 30 || !File.Exists(PathOf("active.nkai"))))
            throw new ArgumentException("SEQ3/SPC4/TIM5 gate requires --series 1 --seconds 30 and an existing active.nkai.");
        var current = Load(File.Exists(PathOf("active.nkai")) ? "active.nkai" :
            File.Exists(PathOf("previous.nkai")) ? "previous.nkai" : "initial.nkai");
        var stage = Stage("wing-twin-dragon-tower");
        Round[] Test(ModelPackage policy, bool retimed = false) => _arena.Play(Pairs(
            new Bot("subject", policy, RetimedLegacy: retimed), Bot.Gate, stage, _offset + 80000, 10));
        var before = Test(current, !candidate.IsLegacy);
        var after = Test(candidate);
        // Twenty games. A win is two half-points and a draw is one. Require one additional win equivalent.
        bool Beats(Round[] baseline) => after.Sum(x => x.Outcome) >= baseline.Sum(x => x.Outcome) + 2 &&
            after.Sum(x => x.Damage - x.Taken) >= baseline.Sum(x => x.Damage - x.Taken);
        // In a migration, the old champion must be beaten under both its original and the new clock.
        var original = current.IsLegacy && !candidate.IsLegacy ? Test(current) : null;
        bool passed = Beats(before) && (original == null || Beats(original));
        // Archive only validated packages. Never point the game at an untested export.
        Directory.CreateDirectory(Archive);
        foreach (var model in new[] { current, candidate })
            model.Save(Path.Combine(Archive, model.Checksum + ".nkai"));
        bool activated = passed && !checkOnly;
        if (activated) Activate(candidate, current);
        return new { passed, activated, before = Matches.Summary(before), after = Matches.Summary(after),
            original = original == null ? null : Matches.Summary(original),
            previous = current.Checksum, candidate = candidate.Checksum };
    }

    private void Activate(ModelPackage model, ModelPackage previous)
    {
        if (model.IsSpacing || model.IsTiming)
            throw new ArgumentException("SPC4/TIM5 cannot become active, including through rollback.");
        previous.Save(PathOf("previous.nkai"));
        model.Save(PathOf("active.nkai"));
    }

    private object Rollback()
    {
        var previous = Load("previous.nkai");
        var active = Load("active.nkai");
        Activate(previous, active);
        return new { active = previous.Checksum, previous = active.Checksum };
    }
}
