using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// Offline replay of retained LAN traces. Use the exact exported Core and the
// default playable Terry duel settings of RollbackMatrixTests. No network code.
if (args is ["--probe-frame-writes", var sourceFolder, var outputFolder])
{
    FrameWriteProbe.Run(sourceFolder, outputFolder);
    return;
}
// Project the exact L2 script through the new Core offline. Never replace a
// golden or accept frames from the L7 run under test as the source of truth.
// Mirror a public checkout where ReadAutomaticAirTechFrames returns null.
// This lane must never project or re-label a private archived replay.
bool noManifest = args is ["--no-manifest", ..];
if (noManifest) args = args[1..];
string? timingPath = null;
List<(int Pass, int Round, int Frame, long StepTicks, long HashTicks)>? timings = null;
if (args is ["--time-steps", ..])
{
    if (args.Length != 4 || !int.TryParse(args[1], out int count) || count is < 1 or > 101)
        throw new ArgumentException("Expected --time-steps 1..101 NEW_CSV PAIR_FOLDER");
    timingPath = args[2];
    if (File.Exists(timingPath)) throw new IOException("Use a fresh timing path.");
    timings = [];
    args = Enumerable.Repeat(args[3], count).ToArray();
}
bool project = timings == null && args is ["--project-l2", _];
if (noManifest && project) throw new ArgumentException("Projection requires the original AIR manifest.");
if (project) args = [args[1]];
int traceRound = 0, from = 0, to = 0;
if (timings == null && args is ["--inspect", var roundArg, var firstArg, var lastArg, var pair])
{
    (traceRound, from, to) = (int.Parse(roundArg), int.Parse(firstArg), int.Parse(lastArg));
    if (traceRound <= 0 || from < 0 || to < from) throw new ArgumentException("Invalid inspection range.");
    args = [pair];
}
if (args.Length == 0)
    throw new ArgumentException("From project root pass one or more completed pair folders.");
string Digest(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
Console.WriteLine("core=" + Digest(typeof(BattleSimulation).Assembly.Location));
const string path = "data/characters/terry98-mvp-d-default/default.fighter.json";
var def = FighterDataLoader.Load(File.ReadAllText(path), path);
if (def.FighterId != "TerryStrongRisingTackle") throw new InvalidDataException("Terry data mismatch.");
// The managed Terry room freezes the selected AIR roll duration into the
// roster. The no-art fallback changes descent during automatic recovery.
int ReadAirTechDuration()
{
    string folder = Path.GetDirectoryName(path)!;
    var binding = SpriteBinding.Parse(File.ReadAllText(Path.Combine(folder, "binding.json")),
        Path.GetFileName(folder));
    var clip = binding.Clips[AirTechPose.AuthoredSpriteClip];
    using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "manifest.json")));
    var action = manifest.RootElement.GetProperty("actions").EnumerateArray()
        .Single(a => a.GetProperty("action").GetInt32() == clip.Action);
    var frames = action.GetProperty("frames");
    var marker = action.GetProperty("loop_start");
    int loop = marker.ValueKind == JsonValueKind.Null ? 0 : marker.GetInt32();
    if (loop >= frames.GetArrayLength()) loop = 0;
    var timeline = new SpriteTimeline(frames.EnumerateArray().Select(f => f.GetProperty("time").GetInt32()),
        loop, clip.Loop, clip.FirstFrame, clip.LastFrame);
    return clip.FirstPassFrames(timeline);
}
if (noManifest && File.Exists(Path.Combine(Path.GetDirectoryName(path)!, "manifest.json")))
    throw new InvalidOperationException("The room has a manifest. Use the original AIR reader.");
int? airTech = noManifest ? null : ReadAirTechDuration();
var roster = new FightRoster(def, def, usePlayerRecoveryRules: true,
    p1AirTechAnimationFrames: airTech, p2AirTechAnimationFrames: airTech);
Console.WriteLine($"airTech={roster.AirTechAnimationFramesFor(0)} buffer={roster.ActionBufferFramesFor(0)}");
MatchState NewMatch() => MatchState.NotStarted(MatchRules.CreateDefault(), def.FighterId, def.FighterId);

int pass = 0;
foreach (var folder in args)
{
    pass++;
    string csv = Path.Combine(folder, "p1/frames.csv");
    var digest = Digest(csv);
    const string l2 = "C8406B04CDF7E3EF6D2EFD5FF81B4726DC34728164CA7BE5A01844B6F9BBD5F3";
    if (project && digest != l2) throw new InvalidDataException("Expected the original L2 duel.");
    using var projection = new MemoryStream();
    using var writer = new StreamWriter(projection) { NewLine = "\r\n" };
    if (project) writer.WriteLine(File.ReadLines(csv).First());
    if (digest != Digest(Path.Combine(folder, "p2/frames.csv"))) throw new InvalidDataException("Seats differ.");
    using var report = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "p1/report.json")));
    int expectedFrames = report.RootElement.GetProperty("confirmed").GetInt32();
    if (timings != null)
    {
        // Time a whole series, including the actual match boundaries. Reserve
        // once before Step, even when using the ten-match trace for 101 passes.
        if (expectedFrames < 1 || expectedFrames > 2_500_000 / args.Length)
            throw new InvalidDataException("Timing sample limit exceeded. Reduce the pass count.");
        if (pass == 1) timings.EnsureCapacity(expectedFrames * args.Length);
    }
    var rounds = report.RootElement.GetProperty("rounds");
    var match = NewMatch();
    int round = 0, frames = 0, events = 0, roundEvents = 0, matches = 0;
    BattleState? state = null;
    BattleSimulation? sim = null;
    var ids = new HashSet<int>();
    foreach (string line in File.ReadLines(csv).Skip(1))
    {
        var r = line.Split(',');
        if (r.Length != 6) throw new InvalidDataException("Invalid frame row.");
        int rd = int.Parse(r[0]), f = int.Parse(r[1]);
        if (rd == round + 1 && f == 0)
        {
            if (match.Phase == MatchPhase.MatchFinished) { match = NewMatch(); state = null; }
            match = match.StartRound();
            round = rd;
            roundEvents = 0;
            ids.Clear();
            FighterState Start(int seat) => FighterState.Create(seat, 1000, seat == 0 ? -70 : 70,
                seat == 0 ? Facing.Right : Facing.Left) with
            {
                Power = state?.Fighter(seat).Power ?? 0,
                DamageScript = DamageScriptState.FromSeed(DamageScriptState.DefaultSeed, seat)
            };
            state = new(0, [Start(0), Start(1)], BattleState.CurrentStateVersion,
                roundTimerRemainingFrames: match.RemainingTimeFrames);
            sim = new BattleSimulation(roster,
                StageDefinition.CreatePlayerArena(-380, 380, 60, scroll: true), playRoundEndOutro: true);
        }
        if (state == null || sim == null || rd != round || f != state.Frame || state.Round.IsFinished)
            throw new InvalidDataException($"Unexpected R{rd} F{f}.");
        var input = new FrameInput(f, (InputBits)ushort.Parse(r[2]), (InputBits)ushort.Parse(r[3]));
        if (timings != null && frames >= expectedFrames)
            throw new InvalidDataException("Timing sample count exceeds the declared number of frames.");
        long start = timings == null ? 0 : Stopwatch.GetTimestamp();
        var step = sim.Step(state, input);
        state = step.State;
        long stepped = timings == null ? 0 : Stopwatch.GetTimestamp();
        ulong value = RollbackCheckpoint.ComputeHash(state);
        timings?.Add((pass, rd, f, stepped - start, Stopwatch.GetTimestamp() - stepped));
        string hash = value.ToString("X16");
        string emitted = string.Join('|', step.Events.Select(e => $"{e.EventId}-{e.Type}"));
        if (project) writer.WriteLine($"{rd},{f},{r[2]},{r[3]},{hash},{emitted}");
        if (rd == traceRound && from <= f && f <= to)
        {
            foreach (var seat in new[] { 0, 1 })
            {
                var player = state.Fighter(seat);
                Console.WriteLine($"R{rd} F{f} P{seat+1} {player.LogicState} y={player.PositionYUnits} " +
                    $"move={player.MoveId ?? "-"} start={player.MoveStartedFrame} tick={player.MoveElapsedFrames} " +
                    $"airTech={player.RecoveryAfterHit.AutomaticAirTechTicks} vy={player.VelocityY.RawValue} " +
                    $"hitstop={player.HitstopRemainingFrames} events={emitted}");
            }
        }
        if ((!project && r[4] != hash) || r[5] != emitted || step.Events.Any(e => !ids.Add(e.EventId)))
            throw new InvalidDataException($"R{rd} F{f} hash/events differ or repeated event. Expected {r[4]} [{r[5]}], computed {hash} [{emitted}].");
        frames++;
        events += step.Events.Count;
        roundEvents += step.Events.Count;
        if (!state.Round.IsFinished) continue;
        match = match.RecordRoundResult(state.Round.Outcome, state.Round.Reason);
        var record = rounds[round - 1];
        if (record.GetProperty("round").GetInt32() != rd || record.GetProperty("verified").GetInt32() != f+1 ||
            (!project && record.GetProperty("hash").GetString() != hash) || record.GetProperty("events").GetInt32() != roundEvents ||
            record.GetProperty("P1Wins").GetInt32() != match.P1Wins || record.GetProperty("P2Wins").GetInt32() != match.P2Wins ||
            record.GetProperty("reason").GetString() != state.Round.Reason.ToString())
            throw new InvalidDataException($"R{rd} seal mismatch.");
        if (match.Phase == MatchPhase.MatchFinished) matches++;
    }
    if (match.Phase != MatchPhase.MatchFinished || rounds.GetArrayLength() != round ||
        expectedFrames != frames ||
        report.RootElement.GetProperty("matches").GetInt32() != matches ||
        report.RootElement.GetProperty("events").GetInt32() != events)
        throw new InvalidDataException("Incomplete trace.");
    if (project)
    {
        writer.Flush();
        Console.WriteLine("projected=" + Convert.ToHexString(SHA256.HashData(projection.ToArray())));
    }
    Console.WriteLine($"{Path.GetFileName(folder)} matches={matches} rounds={round} frames={frames} events={events} sha256={digest}");
}

// Keep CSV formatting, I/O and comparison outside both measured intervals.
// Write nothing until every pass has verified all matches.
if (timings != null)
{
    using var stream = new FileStream(timingPath!, FileMode.CreateNew, FileAccess.Write);
    using var log = new StreamWriter(stream);
    log.WriteLine("pass,round,frame,hz,stepTicks,hashTicks");
    foreach (var t in timings)
        log.WriteLine(FormattableString.Invariant(
            $"{t.Pass},{t.Round},{t.Frame},{Stopwatch.Frequency},{t.StepTicks},{t.HashTicks}"));
}
