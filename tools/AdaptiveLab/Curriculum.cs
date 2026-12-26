using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;

namespace AdaptiveLab;

internal sealed partial class Program
{
    private object Curriculum()
    {
        var parent = Load(Option("from", "clone.nkai"));
        // Preserve the M2 curriculum experiment, including its retimed v1 sparring partner.
        var historical = AsModel(Option("history", "clone.nkai")) with { RetimedLegacy = true };
        string algorithm = Option("algorithm", "clip");
        if (algorithm is not ("clip" or "reinforce")) throw new ArgumentException("Use clip or reinforce.");
        int batches = Number("batches", 18, 6, 100);
        int size = Number("batch-size", 20, 10, 100);
        var trainer = new TemporalTrainer(parent);
        var training = new List<object>();
        var skills = new int[5];
        var beginner = new Bot("beginner", Difficulty: AiDifficulty.Easy);
        var drills = Enumerable.Range(1, 5).Select(Bot.Exercise).ToArray();
        int warmup = batches / 3;
        for (int batch = 0; batch < batches; batch++)
        {
            var subject = new Bot("current", trainer.Snapshot(TrainingKind.Reinforce));
            int stage = batch < warmup || skills.Any(n => n == 0) ? 0 : batch < 2 * warmup ? 1 : 2;
            Bot[] rivals = stage switch
            {
                0 => drills,
                1 => [beginner, historical, subject],
                _ => [Bot.Rule, historical, subject, Bot.Teacher, beginner, drills[batch % 5]]
            };
            var trials = Enumerable.Range(0, size).Select(i => new Trial(subject, rivals[(i / 2 + batch) % rivals.Length],
                i % 2, _offset + (uint)(10000 + batch * 100 + i / 2), ArenaStage.Galaxy, Learn: true)).ToArray();
            var rounds = _arena.Play(trials);
            if (stage == 0)
            {
                for (int i = 0; i < size; i++)
                {
                    var r = rounds[i];
                    int drill = trials[i].Opponent.Drill;
                    skills[drill - 1] += drill switch
                    {
                        1 => r.Metrics.Blocks,
                        2 => r.Metrics.AntiAirs,
                        3 => r.CloseFrames > 0 && r.Damage > 0 ? 1 : 0,
                        4 => r.Metrics.NormalCombos,
                        _ => r.Metrics.CommandStarts
                    };
                }
            }
            trainer.Improve(rounds, algorithm == "clip");
            training.Add(new { stage, games = size, steps = rounds.Sum(r => r.Decisions.Count), frames = rounds.Sum(r => r.Frames),
                meanReturn = rounds.Average(r => r.Reward), wins = rounds.Count(r => r.Outcome > 0),
                timeouts = rounds.Count(r => r.Timeout), net = rounds.Average(r => r.Damage - r.Taken) });
        }
        var candidate = trainer.Snapshot(TrainingKind.Reinforce);
        var validation = _arena.Play(Pairs(new Bot("validate", candidate), Bot.Rule, Stage("01-wing-gears"), _offset + 70000, 16));
        string output = $"{algorithm}-{batches}x{size}.nkai";
        Save(candidate, output);
        return new { algorithm, output, skills, training, trainer.Updates, candidate.Checksum,
            points = Points(validation), validation = Matches.Summary(validation) };
    }

    private object Benchmark()
    {
        int pairs = Number("pairs", 16, 1, 100);
        var previous = AsModel(Option("previous", "previous.nkai")) with { RetimedLegacy = true };
        bool reproduce = Number("historical", 1, 0, 1) == 1;
        var subjects = new List<Bot> { previous, Bot.Rule, AsModel("clone.nkai"), AsModel(Option("candidate", "candidate.nkai")) };
        if (previous.Network!.IsLegacy && reproduce)
            subjects.Insert(0, previous with { Name = "M1-original-clock", RetimedLegacy = false });
        var results = new List<object>();
        foreach (var subject in subjects)
        {
            var hard = _arena.Play(Pairs(subject, Bot.Offense, Stage("stage1"), _offset + 90000, pairs));
            var easy = _arena.Play(Pairs(subject, Bot.Guard, Stage("wing-castle-gate"), _offset + 91000, pairs));
            results.Add(new { subject = subject.Name, checksum = subject.Network?.Checksum,
                hard = Matches.Summary(hard), easy = Matches.Summary(easy),
                aggregate = Matches.Summary([..hard, ..easy]) });
        }
        return results;
    }
}
