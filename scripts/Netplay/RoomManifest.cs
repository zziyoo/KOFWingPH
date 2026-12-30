using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.State;
using NewKOF.Game;

namespace NewKOF.Netplay;

internal static class RoomManifest
{
    private static readonly string[] FighterIds =
        ["TerryStrongRisingTackle", "TerryStrongRisingTackleMode2", "TerryStrongRisingTackleMode1"];
    private static readonly string[] Maps = ["00-wing-galaxy", "01-wing-gears"];

    public static RosterEntry Select(RosterDatabase db, int index)
    {
        var entry = db.Get(FighterIds[index]);
        if (entry.Hidden) throw new InvalidDataException("Unavailable Terry form.");
        return entry;
    }

    public static string StagePath(int arena) => $"res://data/stages/{Maps[arena]}.json";

    public static byte[] Create(BattleScene scene, RosterEntry p1, RosterEntry p2, int arena, int delay, int window,
        DuelTransport transport, int matches)
    {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes, Encoding.UTF8, true);
        writer.Write(DuelPacket.GameBuild);
        writer.Write(DuelPacket.WireVersion);
        writer.Write(RollbackCheckpoint.ProtocolVersion);
        writer.Write(BattleState.CurrentStateVersion);
        writer.Write(BattleCoreInfo.CoreVersion);
        writer.Write(BattleCoreInfo.LogicFrameRate);
        writer.Write(delay);
        writer.Write(window);
        writer.Write((byte)transport);
        writer.Write(matches);
        var rules = scene.CurrentMatchState.Rules;
        writer.Write(rules.RoundsToWin);
        writer.Write(rules.MaxRounds);
        writer.Write(rules.EnableTimeout);
        writer.Write(rules.RoundTimerFrames);
        writer.Write(DamageScriptState.DefaultSeed);
        writer.Write(true); // playRoundEndOutro
        var roster = scene.CurrentDuelRoster!;
        writer.Write(roster.UsePlayerRecoveryRules);
        writer.Write(roster.ActionBufferFramesOverride ?? -1);
        for (int seat = 0; seat < 2; seat++)
        {
            var selected = seat == 0 ? p1 : p2;
            writer.Write(selected.FighterId);
            writer.Write(selected.Mode);
            writer.Write(roster.ActionBufferFramesFor(seat) ?? -1);
            writer.Write(roster.AirTechAnimationFramesFor(seat));
            string json = Read(selected.FighterPath);
            using var doc = JsonDocument.Parse(json);
            writer.Write(doc.RootElement.GetProperty("damageRules").GetRawText());
            writer.Write(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        }
        var stage = scene.StageRuntime!;
        var bounds = stage.Definition;
        writer.Write(stage.StageId);
        writer.Write(stage.StartHalfDistance);
        writer.Write(bounds.MinX.RawValue);
        writer.Write(bounds.MaxX.RawValue);
        writer.Write(bounds.GroundY.RawValue);
        writer.Write(bounds.MinimumFighterSeparation.RawValue);
        writer.Write(bounds.MaximumFighterSeparation?.RawValue ?? -1);
        writer.Write(SHA256.HashData(Encoding.UTF8.GetBytes(Read(StagePath(arena)))));
        writer.Flush();
        return SHA256.HashData(bytes.ToArray());
    }

    private static string Read(string path)
    {
        using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read)
            ?? throw new IOException("Missing room data.");
        return file.GetAsText().ReplaceLineEndings("\n");
    }

    public static byte[] Barrier(byte[] manifest, MatchState m, BattleState state)
    {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        writer.Write(manifest);
        writer.Write(m.RoundNumber);
        writer.Write(m.RoundsPlayed);
        writer.Write(m.P1Wins);
        writer.Write(m.P2Wins);
        writer.Write((int)m.Phase);
        writer.Write((int)m.CurrentRoundOutcome);
        writer.Write((int)m.CurrentRoundReason);
        writer.Write((int)m.Outcome);
        writer.Write(m.RemainingTimeFrames);
        writer.Write(RollbackCheckpoint.ComputeHash(state));
        writer.Flush();
        return SHA256.HashData(bytes.ToArray());
    }
}
