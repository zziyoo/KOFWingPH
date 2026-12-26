using System.Text.Json;
using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;

namespace AdaptiveLab;

/// <summary>Local JSON lines protocol for nk_gym.py. One subprocess per independent environment.</summary>
public static class GymBridge
{
    public static void Run(FightRoster roster, int seat, int seconds = 30)
    {
        if (seat is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(seat));
        var arena = new TrainingArena(roster, seconds);
        var profile = AiDifficultyProfile.For(AiDifficulty.Normal);
        var delay = new TemporalMemory(profile);
        float[]? seen = null;
        var blank = new float[Vision.Size];
        Pilot? rival = null;

        static void Reply(object message) => Console.WriteLine(JsonSerializer.Serialize(message));
        Reply(new { size = Vision.Size, delay = delay.ObservationDelay + delay.ReactionDelay, actions = Vision.Legal });
        while (Console.ReadLine() is { } line)
        {
            try
            {
                using var request = JsonDocument.Parse(line, new JsonDocumentOptions { MaxDepth = 2 });
                var cmd = request.RootElement;
                float reward = 0;
                switch (cmd.GetProperty("op").GetString())
                {
                    case "reset":
                        uint seed = cmd.GetProperty("seed").GetUInt32();
                        arena.Reset(seed);
                        delay = new TemporalMemory(profile);
                        rival = new Pilot(Bot.Rule, 1 - seat, seed ^ 0xA511E9B3u, roster);
                        break;
                    case "step":
                        if (rival == null || arena.Done)
                            throw new InvalidOperationException("Reset before stepping a new round.");
                        int index = cmd.GetProperty("action").GetInt32();
                        if ((uint)index >= Vision.Legal.Count)
                            throw new ArgumentOutOfRangeException("action");
                        var player = seen == null ? InputBits.None : Vision.Mirror(Vision.Legal[index], seat);
                        var cpu = rival.Act(arena, arena.Observe(1 - seat));
                        reward = seat == 0 ? arena.Step(player, cpu) : -arena.Step(cpu, player);
                        break;
                    case "close": return;
                    default: throw new InvalidDataException("Expected reset, step or close.");
                }
                seen = delay.Observe(arena.Observe(seat));
                Reply(new
                {
                    observation = seen?[..Vision.Size] ?? blank, reward, terminated = arena.Done,
                    info = new { frame = arena.State.Frame, ready = seen != null, winner = arena.Winner }
                });
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException or ArgumentException
                or FormatException or KeyNotFoundException or InvalidOperationException)
            {
                rival = null;
                Reply(new { error = ex.Message });
            }
        }
    }
}
