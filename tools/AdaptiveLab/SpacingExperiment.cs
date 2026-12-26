using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;

namespace AdaptiveLab;

internal sealed partial class Program
{
    // Only aggregated labels in nearby visible situations. No opponent keys, engine
    // flags or outcomes enter these buckets or the classifier.
    private static object SpacingContexts(PolicyDecision[] train)
    {
        static string Label(PolicyDecision d)
        {
            var x = d.View;
            InputBits forward = x[6] > 0 ? InputBits.Right : InputBits.Left;
            if (d.Action == TemporalPolicy.Encode(forward)) return "walk";
            if (d.Action == TemporalPolicy.Encode(forward | InputBits.HeavyPunch)) return "grabChord";
            if (d.Action == TemporalPolicy.Encode(InputBits.LightKick)) return "probe";
            if (d.Action == 149 && x[29] > 0) return "intercept";
            if (d.Action == 0) return "release";
            return "other";
        }

        return train.Where(d => d.View[12] + d.View[13] + d.View[14] + d.View[15] + d.View[16] == 0)
            .GroupBy(d => (range: (int)(d.View[1] * 320 / 20) * 20,
                pose: d.View[29] > 0 ? "air" : d.View[30] > 0 ? "move" :
                      d.View[31] + d.View[32] + d.View[33] > 0 ? "stun/down" :
                      d.View[27] > 0 ? "crouch" : "standing"))
            .OrderBy(g => g.Key.range).ThenBy(g => g.Key.pose, StringComparer.Ordinal)
            .Select(g => new { g.Key.range, g.Key.pose, labels = g.GroupBy(Label).ToDictionary(a => a.Key, a => a.Count()) });
    }

    private object Audit(bool diagnose = false)
    {
        int pairs = Number("pairs", 32, 1, 100);
        var subjects = new[] { "control", "clone", "candidate", "average", "spacing" }
            .Select(name => AsModel(name + ".nkai") with { Name = name }).ToArray();
        (Bot Rival, string Arena)[] opponents =
        [
            (new("hard-guard", Difficulty: AiDifficulty.Hard, Tactic: AiTactic.Defensive), "kfm"),
            (new("expert-guard", Difficulty: AiDifficulty.Expert, Tactic: AiTactic.Defensive), "wing-cathedral"),
            (Bot.Exercise(8) with { Difficulty = AiDifficulty.Hard, Name = "hard-jump" }, "wing-ice-tomb"),
            (Bot.Exercise(SpacingTeacher.LowCounter) with { Name = "low-counter" }, "wing-avant-village"),
            (Bot.Exercise(SpacingTeacher.BaitRush) with { Name = "bait-rush" }, "wing-minerva-ship"),
            (subjects[2], "00-wing-galaxy")
        ];
        var reports = new List<object>();
        void Fight(Bot subject, Bot opponent, string arena, uint seed)
        {
            var trials = Pairs(subject, opponent, Stage(arena), seed, pairs);
            if (diagnose)
            {
                // Only read both seats after committing the actions. Report where misses
                // occurred and how long each side actually held down-back, never a key log.
                var replay = _arena.Play(trials.Select(t => t with { Diagnose = true }).ToArray());
                foreach (var group in replay.GroupBy(r => r.Timeout).OrderBy(g => g.Key))
                {
                    reports.Add(new { subject = subject.Name, subject.Network!.Checksum,
                        opponent = opponent.Name, seed, timeout = group.Key, games = group.Count(),
                        wins = group.Count(r => r.Outcome > 0), draws = group.Count(r => r.Outcome == 0),
                        netTotal = group.Sum(r => r.Damage - r.Taken), frames = group.Sum(r => r.Frames),
                        selfLow = group.Sum(r => r.Metrics.LowGuardFrames),
                        rivalLow = group.Sum(r => r.OpponentMetrics!.LowGuardFrames),
                        rivalRuns = group.Sum(r => r.OpponentMetrics!.LowGuardRuns),
                        rivalLong = group.Sum(r => r.OpponentMetrics!.LongLowGuards),
                        rivalLowBlocks = group.Sum(r => r.OpponentMetrics!.LowBlocks),
                        attempts = group.Sum(r => r.Metrics.Attacks), hits = group.Sum(r => r.Metrics.EffectiveAttacks),
                        throws = group.Sum(r => r.Metrics.ThrowHits), whiffs = group.Sum(r => r.Metrics.Whiffs),
                        missed = group.SelectMany(r => r.Metrics.WhiffsByCommand).GroupBy(p => p.Key)
                            .OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Sum(p => p.Value)) });
                }
                return;
            }
            var rounds = _arena.Play(trials);
            reports.Add(new { subject = subject.Name, subject.Network!.Checksum, opponent = opponent.Name,
                arena, seed, stats = Matches.Summary(rounds),
                outcomes = rounds.Select(r => new[] { r.Outcome, r.Damage - r.Taken, r.Timeout ? 1 : 0,
                    r.Metrics.Attacks, r.Metrics.EffectiveAttacks, r.Metrics.Whiffs, r.Metrics.Blocks,
                    r.Metrics.CommandAttempts, r.Metrics.CommandStarts }) });
        }
        foreach (var subject in subjects)
        {
            if (diagnose && subject.Name is not ("spacing" or "clone")) continue;
            for (int i = 0; i < opponents.Length; i++)
            {
                var (rival, arena) = opponents[i];
                if (diagnose && rival.Name is ("expert-guard" or "bait-rush")) continue;
                Fight(subject, rival, arena, _offset + 90000 + (uint)i * 1000);
            }
            if (!diagnose && subject.Name is ("clone" or "spacing"))
                Fight(subject, subject, "00-wing-galaxy", _offset + 95000);
        }
        return reports;
    }
}
