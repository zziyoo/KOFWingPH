#if !L2_CONFIRM
extern alias o2;
#endif
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if (args.Length != 5) throw new ArgumentException("core-root n2-root trace-path lane checkpoint-file");
static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException(detail);
}
using var trace = File.Create(args[2]);
using var checkpoints = args[3] == "n2-off" ? new StreamWriter(args[4]) : null;
bool enabled = args[3] is "n2-on" or "l2-confirmed";
using var visual = enabled ? new StreamWriter(args[2] + ".poses") { NewLine = "\n" } : null;
#if L2_CONFIRM
using var peer = File.OpenText(args[4]);
int batches = 0, replayed = 0;
#endif
void Record<T>(T item)
{
#if L2_CONFIRM
    trace.Write(JsonSerializer.SerializeToUtf8Bytes(item));
#else
    trace.Write(JsonSerializer.SerializeToUtf8Bytes(item, NewKOF.O2.ReplayV29.Trace));
#endif
    trace.WriteByte(10);
}

// Both H2 arenas stop the crossover at the right wall. Keep physical inputs
// directed toward the defender from F460, independent of any predicted pose.
static InputBits Buttons(int frame, int seat)
{
    var raw = TerryDemo.Input(frame, seat);
    if (seat != 0 || frame < 460) return raw;
    return (raw & (InputBits.Left | InputBits.Right)) == 0 ? raw : raw ^ InputBits.Left ^ InputBits.Right;
}

FighterDefinition Fighter(string form)
{
    string path = Path.Combine(args[0], $"data/characters/terry98-mvp-d-{form}/{form}.fighter.json");
    return FighterDataLoader.Load(File.ReadAllText(path), path);
}

// Preview only. Exercise the renderer-independent clock, including KO lag.
CombatVisualClock? clock = null;
if (enabled)
{
    var preview = JsonNode.Parse(File.ReadAllText(Path.Combine(args[1], "tests/CombatVisuals/body.json")))!;
    preview["direction"] = new JsonObject { ["koSlow"] = true };
    clock = new CombatVisualClock(CombatVisualPlan.Parse(preview.ToJsonString()));
}

if (enabled)
{
    var terry = Fighter("default");
    foreach (string form in new[] { "default", "mode1", "mode2" })
        foreach (bool tech in new[] { false, true })
            for (int seat = 0; seat < 2; seat++)
                Edges.Recovery(terry, Fighter(form), tech, seat);
#if L2_CONFIRM
    Edges.CancelPredictedKo(terry);
#endif
}

int frames = 0, events = 0, samples = 0, pauses = 0, ko = 0;
foreach (var (stage, first, second) in new[]
{
    ("stage3d-alley", "default", "default"),
    ("stage3d-forest", "default", "default"),
    ("stage3d-forest", "mode1", "mode2")
})
{
    clock?.Reset();
    // StageCatalog uses camera limits plus half the viewport, not playBounds.
    using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(args[1], $"data/stages/{stage}.json")));
    var map = json.RootElement;
    var camera = map.GetProperty("camera");
    var player = map.GetProperty("player");
    Check(map.GetProperty("stageId").GetString() == stage && map.GetProperty("worldScale").GetSingle() == 1 &&
        map.GetProperty("localCoord")[0].GetInt32() == 320 && camera.GetProperty("boundLeft").GetInt32() == -75 &&
        camera.GetProperty("boundRight").GetInt32() == 75 && player.GetProperty("p1StartX").GetInt32() == -70 &&
        player.GetProperty("p2StartX").GetInt32() == 70, $"Review geometry for {stage}");
    var arena = StageDefinition.CreatePlayerArena(-235, 235, 60, scroll: true);
    var roster = new FightRoster(Fighter(first), Fighter(second), usePlayerRecoveryRules: true);
    BattleState? previous = null;
    FighterState Start(int seat) => FighterState.Create(seat, 1000, seat == 0 ? -70 : 70,
        seat == 0 ? Facing.Right : Facing.Left) with
    {
        Power = previous?.Fighter(seat).Power ?? 0,
        DamageScript = DamageScriptState.FromSeed(DamageScriptState.DefaultSeed, seat)
    };

    PresentationFrame? last = null;
    int maxLag = 0, frameCount = 0;
    void Present(PresentationFrame frame)
    {
        Check(frame.LogicFrame == frameCount++, "Presentation gap");
        if (clock is not null)
        {
            Check(clock.Confirm(frame) && !clock.Confirm(frame), "Duplicate confirmation");
            if (last.HasValue) Check(!clock.Confirm(last.Value), "Stale frame or scope accepted");
            while (clock.Next(out var pose))
            {
                clock.Project(pose, roster.Player1.FighterId, roster.Player2.FighterId,
                    BattleSimulation.IsMaxActivationScreenFrozen(roster, pose.StateAfter));
                Check(clock.Sample(0) == null, "Wrong seat");
                var target = clock.Sample(1);
                if (target.HasValue)
                {
                    Check(target.Value.Rule.Move == "TerryPowerWave1020" && pose.LogicFrame is >= 867 and <= 896,
                        "Unexpected preview timing or attack");
                    samples++;
                    clock.Preview(0, target);
                    Check(clock.Sample(0) == target, "Preview failed");
                    clock.Preview(0, null);
                    Check(clock.Sample(0) == null && clock.Sample(1) == target, "Preview leaked");
                }
                visual!.WriteLine($"{stage} {first} {pose.Scope} {frame.LogicFrame} {pose.LogicFrame} " +
                    $"{clock.FocusSeat} {clock.FocusTicks} {target?.Rule.Move ?? "-"} {target?.Age ?? -1}");
            }
            maxLag = Math.Max(maxLag, clock.Pending);
        }
        last = frame;
    }

    var match = new MatchSession(MatchRules.CreateDefault(), (_, _) => roster,
        rules => new BattleState(0, [Start(0), Start(1)], BattleState.CurrentStateVersion,
            roundTimerRemainingFrames: rules.RoundTimerFrames),
        framePresented: Present, stageFactory: _ => arena, roundEndOutro: true);
    match.StartMatch();
    for (int round = 1; round <= 2; round++)
    {
        if (round == 2) match.StartNextRound();
        var battle = match.CurrentRound!;
        frameCount = maxLag = 0;
        Record(new { stage, first, second, round, match.State, initial = battle.CurrentState });
        var log = new List<BattleEvent>();
        int beforeSamples = samples, hitPause = 0, superPause = 0;
        bool paused = false;
        void Commit(FrameInput input, ulong? reported = null)
        {
            var step = battle.LastCommittedStep!;
            Check(match.IsFrameSyncIntact && last?.LogicFrame == input.Frame && last?.Scope == round &&
                input.Frame + 1 == frameCount && ReferenceEquals(last?.StateAfter, step.State) &&
                step.Events.SequenceEqual(last.Value.Events) && step.EventAnchors.SequenceEqual(last.Value.EventAnchors),
                $"Frame mismatch at {round}/{input.Frame}");
#if L2_CONFIRM
            var hash = BattleCheckpoint.ComputeHash(step.State).ToString("X16");
#else
            var stored = JsonSerializer.SerializeToUtf8Bytes(step.State, NewKOF.O2.ReplayV29.Fields);
            var hash = o2::NewKOF.O2.ProtocolOne.ComputeHash(stored).ToString("X16");
#endif
            if (reported.HasValue) Check(hash == reported.Value.ToString("X16"), "L2 hash changed after presentation");
            checkpoints?.WriteLine(hash);
            Record(new { round, input, step, match = match.State, hash });
            log.AddRange(step.Events);
            frames++;
            if (step.State.SuperPause.IsActive) superPause++;
            if (step.State.Fighters.Any(f => f.HitstopRemainingFrames > 0)) hitPause++;
        }

        void Pause()
        {
            if (paused || battle.CurrentState.Frame < 870) return;
            paused = true;
            var before = battle.CurrentState;
            var tint = clock?.Sample(1);
            int count = frameCount;
            if (enabled && first == "default") Check(tint.HasValue, "Pause missed active tint");
            battle.Scheduler.Pause();
            for (int i = 0; i < 30; i++)
                Check(match.Advance(1d / 60) == 0 && before == battle.CurrentState && frameCount == count &&
                    clock?.Sample(1) == tint, "Pause advanced the timeline");
            battle.Scheduler.Resume();
            pauses++;
        }

#if L2_CONFIRM
        int seat = round - 1;
        var session = battle.StartRollback(seat, 0, 8);
        var acknowledgements = new List<(int Frame, ulong Hash)>();
        session.Confirmed += c =>
        {
            Commit(c.Input, c.Hash);
            acknowledgements.Add((c.Frame, Convert.ToUInt64(peer.ReadLine()!, 16)));
        };
        while (match.State.IsRoundLive)
        {
            Pause();
            int head = frameCount;
            var incoming = new List<RemoteSample>();
            while (session.CanAdvance)
            {
                int i = session.NextFrame;
                Check(i < 1500 && session.TryAdvance(Buttons(i, seat)), "L2 did not advance");
                incoming.Add(new RemoteSample(i, Buttons(i, 1 - seat)));
            }
            Check(frameCount == head && incoming.Count > 0, "Prediction was presented or stalled");
            incoming.Reverse();
            Check(session.ReceiveInputs(incoming.ToArray()), session.Error ?? "Receive failed");
            int confirmed = frameCount;
            Check(confirmed > head && session.ReceiveInputs(incoming.ToArray()) && frameCount == confirmed,
                "Duplicate inputs reached presentation");
            foreach (var (i, hash) in acknowledgements)
                Check(session.ReceiveHash(i, hash), session.Error ?? "Offline hash mismatch");
            acknowledgements.Clear();
            Check(session.VerifiedFrame == frameCount - 1, "Unverified suffix");
        }
        batches += session.RollbackCount;
        replayed += session.ReplayedFrames;
#else
        while (match.State.IsRoundLive)
        {
            Pause();
            int i = battle.CurrentState.Frame;
            Check(i < 1500, "Unexpectedly long match");
            var input = new FrameInput(i, Buttons(i, 0), Buttons(i, 1));
            match.StepExact(1, _ => input);
            Commit(input);
        }
#endif
        events += log.Count;
        ko += log.Count(e => e.Type == BattleEventType.Knockout);
        previous = battle.CurrentState;
        Console.WriteLine($"{stage} {first}/{second} R{round}: frames={frameCount} events={log.Count} " +
            $"hitPause={hitPause} super={superPause} samples={samples - beforeSamples} lag={maxLag} " +
            $"P1={previous.Fighter(0).Health} P2={previous.Fighter(1).Health}");
        Check(previous.Round.IsFinished && previous.Round.Reason == RoundEndReason.Knockout &&
            match.State.P1Wins == round && hitPause > 0 && paused, "KO or pause missing");
        if (enabled)
            Check(clock!.Pending == 0 && clock.Sample(1) == null && maxLag == 6 &&
                (first == "default" ? samples > beforeSamples && superPause > 0 : samples == beforeSamples),
                "Missing preview, wrong fighter or unflushed KO queue");
    }
    Check(match.State.Phase == MatchPhase.MatchFinished, "Incomplete match");
}
Check(ko == 6 && pauses == 6 && frames == 7202 && events == 356 && samples == (enabled ? 120 : 0),
    "Unexpected replay coverage");
Console.WriteLine($"TOTAL frames={frames} events={events} samples={samples} pauses={pauses} KO={ko}");
#if L2_CONFIRM
Check(peer.EndOfStream && batches > 0 && replayed > 0, "No rollback or missed peer hashes");
Console.WriteLine($"Rollback batches={batches} replayed={replayed}");
#endif

namespace NewKOF
{
    static class BlendEffect
    {
        internal static int Parse(string _) => throw new NotSupportedException("Use the Godot blend test.");
    }
}
