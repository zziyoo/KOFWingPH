using NewKOF.BattleCore.AI;

namespace NewKOF.AiPolicies;

internal static class EdgePlan
{
    internal static readonly uint[] Teachers = [51101, 51102, 51103, 51104];
    internal static readonly uint[] Training = [52101, 52102, 52103, 52104, 52105, 52106, 52107, 52108];
    internal static readonly uint[] Development = [53101, 53102];
    internal static readonly uint[] Final = [54101, 54102];
    internal static readonly string[] Modes = ["temporal", "commands", "adaptive", "curriculum"];
    internal static readonly string[] Fighters = ["Kai", "Rei"];

    public static Fixture Lesson(int batch, string player, int seat) => new(
        Training[batch], player, batch % 2 == batch / 4 ? player : Other(player), seat,
        batch % 4 < 2 ? AiDifficulty.Normal : AiDifficulty.Expert,
        batch % 2 == 0 ? AiTactic.Offensive : AiTactic.Defensive, 5);

    private static string Other(string player) => player == "Kai" ? "Rei" : "Kai";

    public static IEnumerable<Fixture> Fixtures(bool development)
    {
        uint[] seeds = development ? Development : Final;
        for (int i = 0; i < seeds.Length; i++)
            foreach (var difficulty in new[] { AiDifficulty.Normal, AiDifficulty.Expert })
                foreach (var tactic in new[] { AiTactic.Offensive, AiTactic.Defensive })
                {
                    if (development && (difficulty == AiDifficulty.Expert) != (tactic == AiTactic.Defensive)) continue;
                    bool mirror = (i == 0) ^ (difficulty == AiDifficulty.Expert) ^ (tactic == AiTactic.Defensive);
                    foreach (var player in Fighters)
                        for (int seat = 0; seat < 2; seat++)
                            yield return new(seeds[i], player, mirror ? player : Other(player),
                                seat, difficulty, tactic, development ? 5 : 15);
                }
    }
}
