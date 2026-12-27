using System.Security.Cryptography;
using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;

namespace AdaptiveLab;

internal sealed partial class Program
{
    private static readonly string[] FollowArms = ["spacing-fit", "timing-fit", "follow", "follow-old", "follow-new"];

    // Hash the complete ordered training material in memory. A split size plus
    // the digest fixes the fold assignment and minibatch input before shuffling.
    private static string CorpusDigest(Round[] rounds)
    {
        using var digest = SHA256.Create();
        using var sink = new CryptoStream(Stream.Null, digest, CryptoStreamMode.Write);
        using var writer = new BinaryWriter(sink);
        foreach (var r in rounds)
        {
            writer.Write(r.Decisions.Count);
            for (int i = 0; i < r.Decisions.Count; i++)
            {
                var d = r.Decisions[i];
                writer.Write(r.DecisionFrames[i]);
                writer.Write(d.Action);
                writer.Write(d.Hold);
                foreach (float v in d.View) writer.Write(v);
                writer.Write(r.Returns[i]);
                writer.Write(r.ContactReturns[i]);
            }
        }
        writer.Flush();
        sink.FlushFinalBlock();
        return Convert.ToHexString(digest.Hash!);
    }

    // Audit the demonstrations after the round. No event label is an input, training
    // target or selection criterion. Count missing decisions and ambiguous images too.
    private static object[] ProbeExamples(Round[] rounds, Dictionary<string, PolicyDecision[]>? subsets = null)
    {
        var profile = AiDifficultyProfile.For(AiDifficulty.Normal);
        int lag = profile.ObservationDelayFrames + profile.ReactionDelayFrames;
        return Enum.GetValues<CombatMetrics.ProbeResult>().Select(result =>
        {
            var selected = new List<PolicyDecision>();
            int resolved = 0, sampled = 0, hit = 0, block = 0, quiet = 0, attack = 0, rush = 0, cover = 0, walk = 0;
            foreach (var r in rounds)
            {
                var probes = r.Metrics.Probes;
                for (int i = 0; i < probes.Count; i++)
                {
                    var p = probes[i];
                    if (p.Result != result) continue;
                    resolved++;
                    // The resolution at input t first appears in the snapshot t+1.
                    // A miss is retired locally. There is no enemy whiff signal.
                    int first = p.Frame + 1 + (result == CombatMetrics.ProbeResult.Whiff ? 0 : lag);
                    int end = p.Frame + CombatMetrics.FollowWindow;
                    if (i + 1 < probes.Count) end = Math.Min(end, probes[i + 1].Frame);
                    int j = r.DecisionFrames.BinarySearch(first);
                    if (j < 0) j = ~j;
                    if (j >= r.Decisions.Count || r.DecisionFrames[j] > end) continue;
                    sampled++;
                    var d = r.Decisions[j];
                    selected.Add(d);
                    var x = d.View;
                    if (x[136] > 0) hit++;
                    if (x[137] > 0) block++;
                    if (x[138] > 0) quiet++;
                    if (d.Action == 146) rush++;
                    if (SequencePolicy.Attack(d.Action)) attack++;
                    else
                    {
                        var keys = SequencePolicy.Execute(d.Action, x[6] > 0, 6, d.Hold)[0];
                        if ((keys & (x[6] > 0 ? InputBits.Left : InputBits.Right)) != 0) cover++;
                        if ((keys & (x[6] > 0 ? InputBits.Right : InputBits.Left)) != 0) walk++;
                    }
                }
            }
            subsets?.Add(result.ToString(), selected.ToArray());
            return (object)new { result = result.ToString(), resolved, sampled, hit, block, quiet, attack, rush, cover, walk };
        }).ToArray();
    }

    private object TrainFollow()
    {
        int count = Number("games", 240, 10, 500), epochs = Number("epochs", 18, 2, 100);
        int init = Number("init", 901, 1, 999999), shuffle = Number("shuffle", 465, 1, 999999);
        var teacher = Bot.Exercise(FollowTeacher.Teacher);
        Bot[] partners = [Bot.Exercise(1), Bot.Exercise(2), Bot.Exercise(3), Bot.Exercise(4),
            Bot.Exercise(5), Bot.Rule, Bot.Guard, Bot.Teacher, Bot.Exercise(7), teacher];
        var trials = Enumerable.Range(0, count).Select(i => new Trial(teacher, partners[i % partners.Length],
            (i / partners.Length + i) % 2, _offset + 1000u + (uint)i, ArenaStage.Galaxy,
            Learn: true, TraceDecisions: true)).ToArray();
        var rounds = _arena.Play(trials);
        new Random(9821).Shuffle(rounds);
        int hold = count / 5, n = count - 2 * hold;
        var learning = rounds[..n];
        var validation = rounds[n..(n + hold)];
        var testing = rounds[(n + hold)..];
        static PolicyDecision[] Flatten(Round[] games) => games.SelectMany(r => r.Decisions).ToArray();
        var train = Flatten(learning);
        var valid = Flatten(validation);
        var test = Flatten(testing);
        if (train.Length == 0 || valid.Length == 0 || test.Length == 0 ||
            rounds.Any(r => r.Decisions.Count != r.ContactReturns.Count || r.Decisions.Count != r.DecisionFrames.Count))
            throw new InvalidDataException("Missing decisions or unpaired rewards.");

        var old = Advantages(learning);
        var contact = Advantages(learning, contact: true);
        var subsets = new Dictionary<string, PolicyDecision[]>();
        var testExamples = ProbeExamples(testing, subsets);
        var rows = new object[FollowArms.Length];
        Parallel.For(0, rows.Length, new ParallelOptions { MaxDegreeOfParallelism = _workers }, i =>
        {
            string name = FollowArms[i];
            var initial = name switch
            {
                "spacing-fit" => TemporalTrainer.SpacingInitial(_fighter, _mode, _rules, init),
                "timing-fit" => TemporalTrainer.TimingInitial(_fighter, _mode, _rules, init),
                _ => TemporalTrainer.FollowInitial(_fighter, _mode, _rules, init)
            };
            var advantages = name switch { "follow-old" => old, "follow-new" => contact, _ => null };
            var trainer = new TemporalTrainer(initial);
            trainer.Fit(train, valid, epochs, 1, advantages, shuffleSeed: shuffle);
            var model = trainer.AverageClone(advantages == null ? TrainingKind.Clone : TrainingKind.Reinforce);
            Save(model, name + ".nkai");
            var score = new TemporalTrainer(model);
            rows[i] = new { name, model.Checksum, model.Version, trainer.Updates, trainer.AveragedEpochs,
                validation = score.Score(valid), test = score.Score(test),
                probes = subsets.Where(kv => kv.Value.Length > 0).ToDictionary(kv => kv.Key, kv => score.Score(kv.Value)) };
        });
        return new { games = new[] { n, hold, hold }, corpus = CorpusDigest(rounds),
            epochs, init, shuffle, visits = (long)train.Length * epochs,
            train = train.Length, valid = valid.Length, test = test.Length,
            samples = new { train = ProbeExamples(learning), valid = ProbeExamples(validation), test = testExamples },
            teacher = Matches.Summary(learning), oldMean = learning.Average(r => r.Returns.Sum()),
            contactMean = learning.Average(r => r.ContactReturns.Sum()), _rules.BattleHash, _rules.FighterHash, rows };
    }

    private object PressureTrial()
    {
        int pairs = Number("pairs", 12, 1, 100);
        (Bot Rival, string Arena)[] opponents =
        [
            (new("hard-guard", Difficulty: AiDifficulty.Hard, Tactic: AiTactic.Defensive), "kfm"),
            (Bot.Exercise(SpacingTeacher.LowCounter) with { Name = "low-counter" }, "wing-avant-village"),
            (Bot.Exercise(8) with { Difficulty = AiDifficulty.Hard, Name = "hard-jump" }, "wing-ice-tomb"),
            (Bot.Exercise(HoldoutTeacher.LowReversal) with { Name = "low-reversal" }, "wing-final-chamber"),
            (Bot.Exercise(HoldoutTeacher.StaggerJump) with { Name = "stagger-jump" }, "wing-tunnel")
        ];
        var subjects = FollowArms.Select(a => AsModel(a + ".nkai") with { Name = a }).ToList();
        if (_options.TryGetValue("frozen4", out var f4) && _options.TryGetValue("frozen5", out var f5))
        {
            var m4 = Load(f4);
            var tim5 = Load(f5);
            if (!m4.IsSpacing || !tim5.IsTiming || m4.Kind != TrainingKind.Clone || tim5.Kind != TrainingKind.Clone)
                throw new InvalidDataException("Expected frozen SPC4 and TIM5 clones.");
            subjects.Add(new("frozen-m4", m4));
            subjects.Add(new("frozen-tim5", tim5));
        }
        else if (_options.ContainsKey("frozen4") || _options.ContainsKey("frozen5"))
            throw new ArgumentException("Supply both frozen controls.");
        var results = new List<object>();
        foreach (var bot in subjects)
        {
            for (int i = 0; i < opponents.Length; i++)
            {
                var (rival, arena) = opponents[i];
                uint seed = _offset + 90000 + (uint)i * 1000;
                var rounds = _arena.Play(Pairs(bot, rival, Stage(arena), seed, pairs));
                results.Add(new { name = bot.Name, bot.Network!.Checksum, rival = rival.Name, arena, seed,
                    games = rounds.Select((r, j) =>
                    {
                        var m = r.Metrics;
                        return new
                        {
                            seat = j % 2, seed = seed + j / 2, r.Outcome, r.Timeout, r.Frames, r.Damage, r.Taken,
                            m.Attacks, m.EffectiveAttacks, m.Whiffs, m.GroundAttacks, m.GroundWhiffs,
                            m.AntiAirs, m.AntiAirOpportunities, m.CommandStarts, m.CommandAttempts,
                            m.Blocks, m.ThrowHits, m.PressEdges, m.UnusedPressEdges, m.PendingPressEdges,
                            m.AfterHit, m.AfterBlock, m.AfterWhiff, m.AirEarly, m.AirOnTime, m.AirLate, m.AirNoPress,
                            m.AttemptsByCommand, m.StartsByCommand
                        };
                    }) });
            }
        }
        return results;
    }
}
