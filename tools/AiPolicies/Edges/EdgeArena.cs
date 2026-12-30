using NewKOF.AiExchange;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Match;

namespace NewKOF.AiPolicies;

internal static class EdgeArena
{
    internal sealed record Match(VerifiedMatch Game, List<MatchEvent> Events);

    public static Match Play(Fixture f, string mode, EdgeModel model, Weights? control = null, int epsilon = 0)
    {
        var log = new List<MatchEvent>();
        var duel = f.Seat == 0 ? new Duel(f.Player, f.Rival, f.Seconds) : new Duel(f.Rival, f.Player, f.Seconds);
        var game = Exchange.Play(duel, (match, roster) =>
        {
            int round = match.State.RoundNumber;
            uint stream = AiRandom.DeriveSeed(f.Seed, 0, round, 0);
            IAiPolicy player = mode switch
            {
                "teacher" => new AiController(AiDifficultyProfile.For(AiDifficulty.Hard), AiTactic.Offensive),
                "temporal" or "adaptive" when control != null => new TimedPolicy(match, control, mode == "temporal", 0),
                "commands" or "curriculum" => new CommandPolicy(match, model, mode == "commands", epsilon),
                _ => throw new ArgumentException()
            };
            var enemy = new AiController(AiDifficultyProfile.For(f.Difficulty), f.Tactic);
            return new AiInputSource(() => match.CurrentBattleState!, roster, match.RoundInputBuffer,
                f.Seat == 0 ? player : enemy, f.Seat == 0 ? enemy : player,
                f.Seat == 0 ? stream : stream ^ 0xA511E9B3u, phase: "1v1", scope: round);
        }, log.Add);
        return new(Arena.Verify(game), log);
    }

    public static IEnumerable<(uint Seed, Match Match)> Teachers(uint[] seeds, int seconds)
    {
        var blank = new EdgeModel();
        foreach (uint seed in seeds)
            foreach (var a in EdgePlan.Fighters)
                foreach (var b in EdgePlan.Fighters)
                    yield return (seed, Play(new(seed, a, b, 0, AiDifficulty.Expert,
                        AiTactic.Defensive, seconds), "teacher", blank));
    }

    public static object Train(string path)
    {
        if (File.Exists(AiExchange.Program.Local(path))) throw new IOException();
        var model = new EdgeModel();
        var training = new CommandLearning();
        var teachers = new Scores();
        foreach (var (_, match) in Teachers(EdgePlan.Teachers, 5))
        {
            teachers.Add(match.Game, 0);
            for (int seat = 0; seat < 2; seat++) training.Observe(model, match.Game, match.Events, seat);
        }
        var batches = new List<object>();
        for (int i = 0; i < EdgePlan.Training.Length; i++)
        {
            var audit = new Curriculum();
            var stats = new Scores();
            var diagnostics = new Diagnostics();
            int epsilon = 45 - i * 5;
            foreach (var player in EdgePlan.Fighters)
            {
                var pair = new List<List<Curriculum.Block>>();
                for (int seat = 0; seat < 2; seat++)
                {
                    var f = EdgePlan.Lesson(i, player, seat);
                    var match = Play(f, "curriculum", model, epsilon: epsilon);
                    stats.Add(match.Game, seat);
                    foreach (var e in match.Events) diagnostics.Observe(e, seat);
                    int prior = audit.TotalReward;
                    var blocks = audit.Read(model, f, epsilon, match.Game, match.Events);
                    if (blocks.Sum(b => b.Reward) != audit.TotalReward - prior)
                        throw new InvalidDataException("Credit transfer changed reward.");
                    pair.Add(blocks);
                }
                foreach (var trace in pair) Curriculum.Update(model, trace);
            }
            var profile = EdgePlan.Lesson(i, "Kai", 0);
            batches.Add(new { profile.Seed, difficulty = profile.Difficulty.ToString(), tactic = profile.Tactic.ToString(),
                mirror = profile.Rival == profile.Player, epsilon, stats, audit,
                diagnostics.Starts, diagnostics.Hits, diagnostics.Throws, diagnostics.Blocked,
                rows = model.Visits.Count(r => r.Any(n => n > 0)),
                coverage = model.Visits.Sum(r => r.Count(n => n > 0)) });
        }
        byte[] bytes = EdgeFile.Encode(model);
        EdgeFile.Decode(bytes);
        AiExchange.Program.Save(path, file => file.Write(bytes));
        if (!bytes.AsSpan().SequenceEqual(EdgeFile.Encode(EdgeFile.Load(path)))) throw new InvalidDataException();
        return new { sha256 = Wire.Hash(bytes), teachers, training, actions = MoveScripts.Names, batches };
    }
}
