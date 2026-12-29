using System.Security.Cryptography;
using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.State;

namespace NewKOF;

// Test scene only. Observe the HUD stream, including every commit of a
// fast-forward batch. Never import a checkpoint into the running game.
public partial class ContactMatchProbe : Node
{
    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        if (!args.Contains("--local-match-audit") || !args.Contains("--ui-flow-audit") ||
            !args.Any(s => s.StartsWith("--ui-roster=", StringComparison.Ordinal)) ||
            !args.Any(s => s.StartsWith("--ui-key=", StringComparison.Ordinal)))
            throw new InvalidOperationException("Expected a scripted contact match fixture.");
        GetParent().ChildEnteredTree += Attach;
    }

    private static void Attach(Node node)
    {
        if (node is BattleScene battle) battle.HudFrame += Observe;
    }

    private static void Observe(PresentationFrame frame)
    {
        var state = frame.StateAfter;
        var p1 = state.Fighter(0);
        var p2 = state.Fighter(1);
        var wire = BattleCheckpoint.Write(state);
        using var json = JsonDocument.Parse(wire);
        long format = json.RootElement.GetProperty("Format").GetInt64();
        if (frame.Events.Count != 0 || p1.HitstopRemainingFrames > 0 || p2.HitstopRemainingFrames > 0)
        {
            // Only read our own in-memory checkpoint, never state from disk.
            var restored = BattleCheckpoint.Read(wire);
            if (!BattleCheckpoint.Write(restored).AsSpan().SequenceEqual(wire))
                throw new InvalidDataException("Contact checkpoint changed during restore.");
        }
        string Mask(FighterState f) => f.SettledContactSegments?.ToString() ?? "-";
        GD.Print($"[ContactCheckpoint] round={frame.Scope} frame={frame.LogicFrame} format={format} " +
            $"segments={Mask(p1)},{Mask(p2)} groups={p1.LastHitContactGroups},{p2.LastHitContactGroups} " +
            $"health={p1.Health},{p2.Health} sha256={Convert.ToHexString(SHA256.HashData(wire))}");
    }
}
