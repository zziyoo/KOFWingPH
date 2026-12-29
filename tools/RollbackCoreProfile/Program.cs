using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Globalization;
using System.Runtime;
using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// One fresh process per cold run. No Godot, socket, frame pacing or MatchSession.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length is < 1 or > 2)
    throw new ArgumentException("Usage from project root: RollbackCoreProfile outputDirectory [warmPasses]");
int passes = args.Length == 1 ? 10 : int.Parse(args[1]);
if (passes is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(passes));
string output = Directory.CreateDirectory(args[0]).FullName;
string path = "data/characters/terry98-mvp-d-default/default.fighter.json";
var definition = FighterDataLoader.Load(File.ReadAllText(path), path);
if (definition.FighterId != "TerryStrongRisingTackle")
    throw new InvalidDataException("Requires the playable default Terry profile.");
var simulation = new BattleSimulation(new FightRoster(definition, definition, usePlayerRecoveryRules: true),
    StageDefinition.CreatePlayerArena(-380, 380, 60, scroll: true), playRoundEndOutro: true);
FighterState Start(int seat) => FighterState.Create(seat, 1000, seat == 0 ? -70 : 70,
    seat == 0 ? Facing.Right : Facing.Left) with { DamageScript = DamageScriptState.FromSeed(1337, seat) };
var initial = new BattleState(0, [Start(0), Start(1)], BattleState.CurrentStateVersion,
    roundTimerRemainingFrames: 99 * 60);
const int length = 1150;
var inputs = Enumerable.Range(0, length)
    .Select(f => new FrameInput(f, TerryDemo.Input(f, 0), TerryDemo.Input(f, 1))).ToArray();
var snapshots = new RollbackCheckpoint[length];
var hashes = new ulong[length];
var rows = new List<Row>(3 * (passes + 1) * length + 64);

// P2's opening corrections in the original duplicate-input trace. First predict
// neutral, then restore and hold the latest P1 input to the observed horizon.
// Each corrected head becomes the checkpoint for the next correction.
int EndExclusive(int frame) => frame switch { 10 => 14, >= 11 and <= 16 => 18, _ => frame + 1 };
void Predict(int pass, BattleState state, int end, InputBits predicted)
{
    while (state.Frame < end)
    {
        int f = state.Frame;
        var pair = inputs[f] with { Player1 = predicted };
        var p = Probe.Begin();
        state = simulation.Step(state, pair).State;
        rows.Add(p.End(pass, f, "predicted"));
    }
}

// The first hash includes generation of the local field visitor, as in Open.
var boot = Probe.Begin();
_ = RollbackCheckpoint.ComputeHash(initial);
rows.Add(boot.End(0, -1, "open"));
for (int pass = 0; pass <= passes; pass++)
{
    var state = initial;
    for (int f = 0; f < length; f++)
    {
        if (pass == 0) snapshots[f] = new(state);
        var probe = Probe.Begin();
        var before = snapshots[f].State;
        rows.Add(probe.End(pass, f, "restore"));
        if (f == 10) Predict(pass, before, 14, InputBits.None);

        probe = Probe.Begin();
        state = simulation.Step(before, inputs[f]).State;
        rows.Add(probe.End(pass, f, "step"));
        Predict(pass, state, EndExclusive(f), inputs[f].Player1);

        probe = Probe.Begin();
        ulong hash = RollbackCheckpoint.ComputeHash(state);
        rows.Add(probe.End(pass, f, "hash"));
        if (pass == 0) hashes[f] = hash;
        if (hash != hashes[f]) throw new InvalidDataException($"Pass {pass} diverged at {f}.");
    }
    if (!state.Round.IsFinished || hashes[^1] != 0xA1B2097E203A1385)
        throw new InvalidDataException($"Unexpected terminal state {hashes[^1]:X16}.");
}

// Collect allocation ticks in a separate, untimed pass. This is sampled type
// attribution only. Exact per-call allocations are recorded in samples.csv.
using (var listener = new AllocationTicks())
{
    for (int pass = 0; pass < 4; pass++)
        for (int f = 0; f < length; f++)
            _ = simulation.Step(snapshots[f].State, inputs[f]);
    Thread.Sleep(100); // Let the asynchronous runtime listener drain.
    listener.Save(Path.Combine(output, "allocations.csv"));
}
using (var writer = File.CreateText(Path.Combine(output, "samples.csv")))
{
    writer.WriteLine("pass,frame,operation,ms,allocBytes,jitMs,jitMethods,gcPauseMs,gen0,gen1,gen2");
    foreach (var r in rows)
        writer.WriteLine($"{r.Pass},{r.Frame},{r.Operation},{r.Ms:F6},{r.Bytes},{r.JitMs:F6},{r.Methods},{r.GcMs:F6},{r.Gen0},{r.Gen1},{r.Gen2}");
}
string log = Path.Combine(output, "hashes.csv");
File.WriteAllLines(log, hashes.Select((hash, f) => $"{f},{hash:X16}"));
Console.WriteLine($"Runtime={Environment.Version} serverGC={GCSettings.IsServerGC} timerHz={Stopwatch.Frequency}");
Console.WriteLine($"hashes.csv SHA256={Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(log)))}");
foreach (var group in rows.GroupBy(r => (Cold: r.Pass == 0, r.Operation)))
{
    var sorted = group.OrderBy(r => r.Ms).ToArray();
    var max = sorted[^1];
    Console.WriteLine($"{(group.Key.Cold ? "first" : "warm")} {group.Key.Operation} n={sorted.Length} " +
        $"mean={sorted.Average(r => r.Ms):F6} p95={sorted[(int)(.95 * (sorted.Length - 1))].Ms:F6} " +
        $"max={max.Ms:F6} at={max.Pass}/{max.Frame} >16.67ms={sorted.Count(r => r.Ms > 1000d / 60)} " +
        $"B/op={sorted.Average(r => r.Bytes):F1} totalJit={sorted.Sum(r => r.JitMs):F3} " +
        $"gc={sorted.Sum(r => r.Gen0)}/{sorted.Sum(r => r.Gen1)}/{sorted.Sum(r => r.Gen2)} gcMs={sorted.Sum(r => r.GcMs):F3}");
}

readonly record struct Row(int Pass, int Frame, string Operation, double Ms, long Bytes, double JitMs,
    long Methods, double GcMs, int Gen0, int Gen1, int Gen2);

readonly record struct Probe(long Bytes, TimeSpan Jit, long Methods, TimeSpan Pause,
    int G0, int G1, int G2, long Start)
{
    public static Probe Begin() => new(GC.GetAllocatedBytesForCurrentThread(),
        JitInfo.GetCompilationTime(currentThread: true), JitInfo.GetCompiledMethodCount(currentThread: true),
        GC.GetTotalPauseDuration(), GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2),
        Stopwatch.GetTimestamp());

    public Row End(int pass, int frame, string operation) => new(pass, frame, operation,
        (Stopwatch.GetTimestamp() - Start) * 1000d / Stopwatch.Frequency,
        GC.GetAllocatedBytesForCurrentThread() - Bytes, (JitInfo.GetCompilationTime(true) - Jit).TotalMilliseconds,
        JitInfo.GetCompiledMethodCount(true) - Methods, (GC.GetTotalPauseDuration() - Pause).TotalMilliseconds,
        GC.CollectionCount(0) - G0, GC.CollectionCount(1) - G1, GC.CollectionCount(2) - G2);
}

sealed class AllocationTicks : EventListener
{
    private readonly Dictionary<string, int> _ticks = new();

    protected override void OnEventSourceCreated(EventSource source)
    {
        if (source.Name == "Microsoft-Windows-DotNETRuntime")
            EnableEvents(source, EventLevel.Verbose, (EventKeywords)1);
    }

    protected override void OnEventWritten(EventWrittenEventArgs e)
    {
        if (e.EventId != 10 || e.PayloadNames?.IndexOf("TypeName") is not >= 0) return;
        string type = (string)e.Payload![e.PayloadNames.IndexOf("TypeName")]!;
        lock (_ticks) _ticks[type] = _ticks.GetValueOrDefault(type) + 1;
    }

    public void Save(string path)
    {
        lock (_ticks)
            File.WriteAllLines(path, _ticks.OrderByDescending(x => x.Value)
                .Select(x => $"{x.Value},\"{x.Key}\"").Prepend("ticks,type"));
    }
}
