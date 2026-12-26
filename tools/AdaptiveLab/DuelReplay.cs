using System.Text.Json;
using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;

namespace AdaptiveLab;

/// <summary>Opt-in replay of the first Galaxy league round. Contains no model or user-controlled file references.</summary>
internal sealed record DuelReplay(string Version, string Fighter, uint Seed, int Seconds, byte[] Buttons,
    int Winner, int P1Health, int P2Health)
{
    public static DuelReplay Capture(TrainingArena arena, int seconds)
    {
        byte[] buttons = new byte[arena.Inputs.Count * 2];
        foreach (var frame in arena.Inputs)
        {
            buttons[2 * frame.Frame] = (byte)frame.Player1;
            buttons[2 * frame.Frame + 1] = (byte)frame.Player2;
        }
        return new(LocalRecorder.Version, arena.Roster.Player1.FighterId, arena.Seed, seconds, buttons,
            arena.Winner, arena.State.Fighter(0).Health, arena.State.Fighter(1).Health);
    }

    public void Save(string path)
    {
        using var output = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        JsonSerializer.Serialize(output, this);
    }

    public static object Verify(string path, FightRoster roster)
    {
        using var input = File.OpenRead(path);
        if (input.Length > 65536) throw new InvalidDataException("Replay too large.");
        var r = JsonSerializer.Deserialize<DuelReplay>(input, new JsonSerializerOptions { MaxDepth = 2 });
        if (r == null || r.Version != LocalRecorder.Version || r.Fighter != roster.Player1.FighterId ||
            r.Buttons == null || r.Seconds is < 1 or > 99 || r.Buttons.Length % 2 != 0 ||
            r.Buttons.Length > 32768) throw new InvalidDataException("Incompatible league replay.");
        var arena = new TrainingArena(roster, r.Seconds);
        arena.Reset(r.Seed);
        for (int i = 0; i < r.Buttons.Length; i += 2)
            arena.Step((InputBits)r.Buttons[i], (InputBits)r.Buttons[i + 1]);
        if (!arena.Done || r.Winner != arena.Winner || r.P1Health != arena.State.Fighter(0).Health ||
            r.P2Health != arena.State.Fighter(1).Health) throw new InvalidDataException("Replay result differs.");
        return new { verified = true, r.Seed, r.Seconds, arena.State.Frame, r.Winner, r.P1Health, r.P2Health };
    }
}
