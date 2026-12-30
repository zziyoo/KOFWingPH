using System.Security.Cryptography;
using Godot;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using NewKOF.Netplay;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF;

public partial class BattleScene
{
    // Only used by the opt-in test scene. The wire manifest and roster stay unchanged.
    internal void ConfigurePeers(string p1, string p2, StageRuntime stage, int actor, bool guard)
    {
        if (guard)
        {
            FighterCatalogEntry Entry(int side, string id) => new(id, id, "fixture",
                ProjectileContactProbe.LoadFighter(true, side == actor ? 2 : 1, id));
            _duelP1Override = Entry(0, p1);
            _duelP2Override = Entry(1, p2);
        }
        StartManagedDuel(p1, p2, stage, false, MatchRules.CreateDefault());
        _managedStartX = guard ? 30 : 100;
        RestartManagedMatch();
    }

    internal bool MotionAttached(bool visibleOnly = false) =>
        FindChildren("CharacterMotionBlur", "ColorRect", true, false).Cast<ColorRect>()
            .Any(n => n.IsVisibleInTree() || !visibleOnly && n.Material is ShaderMaterial shader &&
                (shader.GetShaderParameter("atlas").AsGodotObject() != null ||
                 shader.GetShaderParameter("painted").AsGodotObject() != null));
}

// Real managed scenes and commit callbacks. Delay only one remote sample, so the
// corrected suffix is published in one batch. Transport has a separate process gate.
public partial class NetworkRenderProbe : Node
{
    private readonly List<string> _errors = new();

    private BattleScene MakeScene(RosterDatabase db)
    {
        BattleScene.InjectedCatalog = db.Catalog;
        var scene = GD.Load<PackedScene>("res://scenes/Battle.tscn").Instantiate<BattleScene>();
        AddChild(scene);
        scene.SetProcess(false);
        scene.SetProcessInput(false);
        return scene;
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    public override void _Ready()
    {
        try
        {
            int expected = OS.GetCmdlineUserArgs().Contains("--expect-blur") ? 100 : 0;
            Require(GameSettings.Current.RunBlurPercent == expected &&
                GameSettings.Current.HyperJumpBlurPercent == expected, "local settings mismatch");
            var db = RosterDatabase.Load();
            var stage = StageRuntime.Load(RoomManifest.StagePath(0));
            string p1 = RoomManifest.Select(db, 0).FighterId, p2 = RoomManifest.Select(db, 1).FighterId;
            var training = MakeScene(db);
            training.StartManagedTraining(p1, p2, stage);
            training.StartFixture("birth", 0, 30);
            for (int attempt = 0; attempt < 5; attempt++)
            {
                training.ResetTrainingState();
                Require(training.FixtureSparks == 0 && training.FixtureCues == 0, "training stale FX");
                training.LessonInput = input => new FrameInput(input.Frame, HeavyPunch, HeavyPunch);
                for (int i = 0; i < 2; i++) training._Process(FixedStepScheduler.FixedStepSeconds);
                training.FramePaused = true;
                for (int i = 0; i < 3; i++) training._Process(FixedStepScheduler.FixedStepSeconds);
                if (training.CurrentBattleState!.Frame != 2 || training.FixtureCues != 1 || training.FixtureSparks != 1)
                    _errors.Add($"attempt {attempt} expected one clash and spark");
            }
            training.StopManagedBattle();
            training.QueueFree();

            foreach (bool guard in new[] { false, true })
                for (int actor = 0; actor < 2; actor++)
                    CheckPair(db, p1, p2, stage, actor, guard);
            Require(_errors.Count == 0, string.Join(", ", _errors));
            GD.Print("NETWORK_RENDER_PASS training=5 pairs=4");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError("NETWORK_RENDER_FAIL " + ex);
            GetTree().Quit(1);
        }
    }

    private void CheckPair(RosterDatabase db, string p1, string p2, StageRuntime stage, int actor, bool guard)
    {
        var peers = new[] { MakeScene(db), MakeScene(db) };
        var rounds = new RollbackSession[2];
        var published = new[] { new List<RollbackConfirmation>(), new List<RollbackConfirmation>() };
        var shown = new[] { new List<PresentationFrame>(), new List<PresentationFrame>() };
        for (int side = 0; side < 2; side++)
        {
            int seat = side;
            var scene = peers[seat];
            scene.ConfigurePeers(p1, p2, stage, actor, guard);
            scene.HudFrame += shown[seat].Add;
            bool witness = seat == 1;
            rounds[seat] = scene.StartNetworkRound(seat, 2, 8, witness);
            rounds[seat].Confirmed += c =>
            {
                scene.CommitNetworkFrame(c, witness);
                published[seat].Add(c);
                Require(shown[seat].Count == c.Frame + 1 && shown[seat][^1].Events.SequenceEqual(c.Step.Events) &&
                    ReferenceEquals(scene.CurrentBattleState, shown[seat][^1].StateAfter), "HUD commit");
            };
        }

        var forward = actor == 0 ? Right : Left;
        InputBits Input(int seat, int f)
        {
            if (seat != actor)
                return f == 12 ? forward : guard && f == 2 ? HeavyPunch : None;
            if (!guard) return f is 3 or 4 or >= 7 and < 24 ? forward : None;
            return f switch { 2 => HeavyPunch, 6 or 7 => Down, 8 => forward, 9 => forward | LightPunch, _ => None };
        }

        var battle = peers[actor];
        var local = rounds[actor];
        bool enabled = GameSettings.Current.RunBlurPercent > 0;
        for (int f = 0; f < 32; f++)
        {
            for (int seat = 0; seat < 2; seat++)
            {
                var session = rounds[seat];
                if (f >= 2 && !(seat == actor && f == 12))
                    Require(session.ReceiveInput(f, Input(1 - seat, f)), "input");
                Require(session.TryAdvance(Input(seat, f + 2)), "advance");
                peers[seat].DrawNetworkMovement(session, FixedStepScheduler.FixedStepSeconds);
            }
            if (!guard && f is 11 or 20)
                Require(battle.MotionAttached(visibleOnly: true) == enabled, $"run P{actor + 1} F{f}");
            if (f is < 12 or > 19) continue;
            battle.DrawNetworkMovement(local, 0);
            Require(local.ConfirmedFrame == 11 && shown[actor].Count == 12 && published[actor].Count == 12 &&
                battle.CurrentBattleState!.Fighter(1 - actor).Health == 35, "predicted HUD");
            if (battle.MotionAttached())
                _errors.Add($"P{actor + 1} F{f} confirmed blur on speculative pose");
            if (guard)
            {
                var wrong = local.SpeculativeStep(12);
                Require(wrong.Events.Any(e => e.Type == BattleEventType.Hit) &&
                    wrong.Events.Any(e => e.Type == BattleEventType.ProjectileHit) &&
                    wrong.State.Fighter(1 - actor).Health == 0 && wrong.State.RoundOutro.IsActive &&
                    battle.FixtureCues == 1 && battle.FixtureSparks == 1, "predicted hit escaped");
            }
            if (f != 19) continue;
            Require(local.IsWaiting && local.ReceiveInput(12, forward) && local.ReplayedFrames == 8 &&
                local.RollbackCount == 1 && local.ConfirmedFrame == 19, "W8 correction");
            Require(local.ReceiveInput(12, forward), "duplicate delivery");
            battle.DrawNetworkMovement(local, 0);
            if (guard)
            {
                var step = published[actor][12].Step;
                Require(step.Events.Any(e => e.Type == BattleEventType.Blocked) &&
                    step.Events.Any(e => e.Type == BattleEventType.ProjectileBlocked) &&
                    step.State.Fighter(1 - actor).Health == 30 && !step.State.RoundOutro.IsActive &&
                    battle.FixtureCues == 3 && battle.FixtureSparks == 2, "confirmed blocks");
            }
            else Require(battle.MotionAttached(visibleOnly: true) == enabled, "confirmed run did not resume");
        }
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (int f = 0; f < 32; f++)
        {
            var a = published[0][f];
            var b = published[1][f];
            Require(a.Hash == b.Hash && a.Input == b.Input && a.Step.Events.SequenceEqual(b.Step.Events) &&
                rounds[0].ReceiveHash(f, b.Hash) && rounds[1].ReceiveHash(f, a.Hash), $"pair F{f}");
            hash.AppendData(BattleCheckpoint.Write(a.Step.State));
        }
        foreach (var peer in peers)
        {
            Require(peer.FixtureCues == (guard ? 4 : 0) && !peer.MotionAttached(), "final effects");
            if (guard) Require(peer.CurrentBattleState!.Fighter(1 - actor).Health == 13, "group lock");
            peer.StopManagedBattle();
            peer.QueueFree();
        }
        Require(rounds.All(r => r.VerifiedFrame == 31 && r.Error == null), "hash verification");
        GD.Print($"[NetworkPair] actor={actor} guard={guard} replay={local.ReplayedFrames} " +
            $"frames={shown[actor].Count} checkpoints={Convert.ToHexString(hash.GetHashAndReset())}");
    }
}
