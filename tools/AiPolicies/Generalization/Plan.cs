using NewKOF.BattleCore.AI;

namespace NewKOF.AiPolicies;

internal readonly record struct Fixture(uint Seed, string Player, string Rival, int Seat,
    AiDifficulty Difficulty, AiTactic Tactic, int Seconds);

// Fixed before observing any new outcome. The four profiles share both seats,
// fighters and round length. Each profile sees both mirror and cross-character duels.
internal static class Plan
{
    internal static ReadOnlySpan<uint> Development => [31001, 31002];
    internal static ReadOnlySpan<uint> Final => [41001, 41002];
    internal static readonly string[] Modes = ["imitation", "temporal", "reinforcement", "adaptive"];

    public static IEnumerable<Fixture> Fixtures(bool development)
    {
        var seeds = development ? Development.ToArray() : Final.ToArray();
        for (int i = 0; i < seeds.Length; i++)
            foreach (var difficulty in new[] { AiDifficulty.Normal, AiDifficulty.Expert })
                foreach (var tactic in new[] { AiTactic.Offensive, AiTactic.Defensive })
                {
                    if (development && (difficulty == AiDifficulty.Expert) != (tactic == AiTactic.Defensive)) continue;
                    bool mirror = (i == 0) ^ (difficulty == AiDifficulty.Expert) ^ (tactic == AiTactic.Defensive);
                    foreach (var player in new[] { "Kai", "Rei" })
                        for (int seat = 0; seat < 2; seat++)
                            yield return new(seeds[i], player, mirror ? player : player == "Kai" ? "Rei" : "Kai",
                                seat, difficulty, tactic, development ? 5 : 15);
                }
    }
}
