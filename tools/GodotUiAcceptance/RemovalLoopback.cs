using Godot;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.Game;

// Built only in a disposable project by removal_loopback.py. Two managed
// scenes exercise the ordinary confirmation path and the offline witness.
// No room, roster entry, connection, protocol configuration or recording.
public partial class RemovalLoopback : Node
{
    private const int Delay = 2, Window = 8, Frames = 44;
    private static void Check(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }

    public override void _Ready()
    {
        try
        {
            FighterCatalogEntry Load(int i)
            {
                string path = $"res://actor{i}.json";
                var data = FighterDataLoader.LoadDocument(Godot.FileAccess.GetFileAsString(path), path);
                Check(data.FighterId == $"WaveProbe{i}", "Unexpected test actor");
                return new(data.FighterId, data.DisplayName, path, data.Definition);
            }
            BattleScene.InjectedCatalog = new FighterCatalog([Load(0), Load(1)]);
            var stage = new StageRuntime
            {
                StageId = "removal-probe", Author = "Test", DisplayName = "Test", Category = "Test",
                SourcePath = "", WorldScale = 1, ZOffset = 155, StartHalfDistance = 40,
                Camera = new StageCamera { BoundLeft = 0, BoundRight = 0 }, Layers = [], Unsupported = [],
                Definition = new StageDefinition(-160, 160, 0, 20), ThumbnailPath = "", BgmPath = ""
            };
            var clients = new BattleScene[2];
            for (int i = 0; i < clients.Length; i++)
            {
                var scene = clients[i] = GD.Load<PackedScene>("res://scenes/Battle.tscn").Instantiate<BattleScene>();
                AddChild(scene);
                scene.SetProcess(false);
                scene.SetProcessInput(false);
                scene.StartManagedDuel("WaveProbe0", "WaveProbe1", stage, false, MatchRules.CreateDefault());
            }
            Play(clients, 0);
            foreach (var client in clients) client.RestartManagedMatch();
            var prefix = new List<RollbackConfirmation>();
            Play(clients, 1, prefix);
            RejectMissingCues(clients[1], prefix);
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError("REMOVAL_LOOP_FAIL " + error);
            GetTree().Quit(1);
        }
        finally { BattleScene.InjectedCatalog = null; }
    }

    private static void RejectMissingCues(BattleScene witness, List<RollbackConfirmation> prefix)
    {
        // Replay a fresh copy up to the trade, then omit only its two cues.
        // The offline check must stop before presentation despite equal state
        // hashes and events. Discard this failed witness immediately.
        witness.RestartManagedMatch();
        Check(prefix.Count == 8, "Incomplete witness prefix");
        for (int i = 0; i < 7; i++) witness.CommitNetworkFrame(prefix[i], true);
        var trade = prefix[7];
        var step = trade.Step;
        Check(step.ProjectileRemovals?.Count == 2, "Missing reference cues");
        var stripped = new BattleStepResult(step.FrameBefore, step.FrameAfter, step.Input, step.State,
            step.Contacts, step.Events, step.EventAnchors, step.ContactBoxes, step.ObjectContacts,
            step.TargetAcquisitions);
        try { witness.CommitNetworkFrame(trade with { Step = stripped }, true); }
        catch (InvalidDataException e) when (e.Message.StartsWith("Offline divergence at 7 "))
        {
            Check(witness.LastPresentationLogicFrame == 6 &&
                RollbackCheckpoint.ComputeHash(witness.CurrentBattleState!) == trade.Hash,
                "Unexpected mismatch or published invalid frame");
            GD.Print("LOOP_REJECT equal-hash missing-cues");
            return;
        }
        throw new InvalidOperationException("Witness accepted a trade without its cues");
    }

    private static void Play(BattleScene[] clients, int caster, List<RollbackConfirmation>? prefix = null)
    {
        var sessions = clients.Select((scene, seat) => scene.StartNetworkRound(seat, Delay, Window, seat == 1)).ToArray();
        var queue = new Queue<(int To, byte[] Payload)>();
        var held = new byte[2][];
        int[] commits = [0, 0];
        for (int i = 0; i < clients.Length; i++)
        {
            int seat = i;
            sessions[i].Confirmed += c =>
            {
                Check(commits[seat]++ == c.Frame, "Duplicate or missing confirmation");
                if (seat == 1 && c.Frame <= 7) prefix?.Add(c);
                var step = c.Step;
                Check(step.Events.Count(e => e.Type == BattleEventType.ProjectileClash) == (c.Frame == 7 ? 1 : 0)
                    && step.Events.Count(e => e.Type == BattleEventType.ProjectileBlocked) == (c.Frame == 32 ? 1 : 0)
                    && !step.Events.Any(e => e.Type == BattleEventType.ProjectileHit), "Unexpected payment");
                Check((step.ProjectileRemovals?.Count ?? 0) == (c.Frame switch { 7 => 2, 33 => 1, _ => 0 }),
                    $"Unexpected removal count at {c.Frame}");
                GD.Print($"LOOP_COMMIT {caster} {seat} {c.Frame}");
                clients[seat].CommitNetworkFrame(c, seat == 1);
                GD.Print("LOOP_END");
                queue.Enqueue((1 - seat, new DuelPacket(DuelOp.Hash, 1, c.Frame, c.Hash).Encode()));
            };
        }

        void Flush()
        {
            while (queue.TryDequeue(out var item))
            {
                var sample = DuelPacket.Decode(item.Payload);
                var s = sessions[item.To];
                bool ok = sample.Op switch
                {
                    DuelOp.Input => s.ReceiveInput(sample.Frame, (InputBits)sample.Value),
                    DuelOp.Hash => s.ReceiveHash(sample.Frame, sample.Value),
                    _ => false
                };
                Check(ok, s.Error ?? "Bad channel sample");
            }
        }

        // Withhold F2 for both peers. Both clients see a speculative solo shot.
        // Withhold the defender's F32 input to revoke the predicted unguarded
        // hit, including its already expired three-tick ending, on one peer.
        for (int tick = 0; tick < Frames; tick++)
        {
            if (tick is 10 or 40)
            {
                for (int seat = 0; seat < 2; seat++)
                {
                    if (held[seat] is not { } message) continue;
                    var s = sessions[seat];
                    Check(!s.CanAdvance && s.ConfirmedFrame == tick - Window - 1 &&
                        clients[seat].CurrentBattleState!.Frame == tick - Window, "Confirmation leak");
                    if (tick == 10)
                        Check(s.CurrentState.Projectiles.Single().OwnerFighterId == seat, "Missing speculative flight");
                    else
                        Check(s.SpeculativeStep(32).Events.Any(e => e.Type == BattleEventType.ProjectileHit) &&
                            s.SpeculativeStep(33).ProjectileRemovals?.Single().ProjectileId == 3 &&
                            s.CurrentState.Fighter(1 - caster).Health == 960 &&
                            clients[seat].CurrentBattleState!.Fighter(1 - caster).Health == 1000, "Missing predicted hit");
                    queue.Enqueue((seat, message));
                    queue.Enqueue((seat, message)); // repeated delivery must publish once
                }
                Flush();
                Array.Clear(held);
            }

            for (int seat = 0; seat < 2; seat++)
            {
                int frame = tick + Delay;
                InputBits bits = frame switch
                {
                    2 => LightKick,
                    23 when seat == caster => LightKick,
                    32 when seat != caster => Down | (seat == 0 ? Left : Right),
                    _ => None
                };
                var session = sessions[seat];
                Check(session.NextFrame == tick && session.TryAdvance(bits), session.Error ?? $"Stall {tick}");
                var packet = new DuelPacket(DuelOp.Input, 1, frame, (ushort)bits).Encode();
                if (frame == 2 || frame == 32 && seat != caster) held[1 - seat] = packet;
                else queue.Enqueue((1 - seat, packet));
            }
            Flush();
            for (int seat = 0; seat < 2; seat++)
            {
                clients[seat].DrawNetworkMovement(sessions[seat], 1.0 / 60);
                clients[seat].DrawNetworkMovement(sessions[seat], 0);
            }
        }
        foreach (var s in sessions)
        {
            var state = s.ConfirmedState;
            int expected = s.LocalSeat == caster ? 2 : 1;
            Check(s.VerifiedFrame == Frames - 1 && commits[s.LocalSeat] == Frames &&
                s.RollbackCount == expected && s.ReplayedFrames == Window * expected, "Missing verified suffix");
            Check(state.NextProjectileId == 4 && state.Projectiles.Count == 0 &&
                state.Fighter(1 - caster).Health == 997 && state.Fighter(caster).Health == 1000 &&
                state.Fighter(caster).Power == 50 && state.Fighter(1 - caster).Power == 28, "Wrong terminal amounts");
        }
        Check(BattleCheckpoint.Write(sessions[0].ConfirmedState).SequenceEqual(
            BattleCheckpoint.Write(sessions[1].ConfirmedState)), "Divergent checkpoints");
        GD.Print($"LOOP_PASS caster={caster} commits={commits.Sum()} batches={sessions.Sum(s => s.RollbackCount)} " +
            $"replayed={sessions.Sum(s => s.ReplayedFrames)} hash={RollbackCheckpoint.ComputeHash(sessions[0].ConfirmedState):X16}");
    }
}
