// Build once against an original branch and once against the candidate.
// Every checkpoint and its successor come from actual input-driven simulation.
using System.Reflection;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
#if D
using NewKOF.BattleCore.Tests;
#endif

string root = Path.GetFullPath(args.Single());
int count = 0;
#if D && VERIFY
string? companion = Environment.GetEnvironmentVariable("Q_PAIR_F7");
int pairs = 0;
#endif
void Check(string name, BattleState prior, FrameInput pad, BattleState expected,
    Func<BattleState, FrameInput, BattleState> step, Func<byte[], BattleState>? read = null)
{
    read ??= bytes => BattleCheckpoint.Read(bytes);
    string file = Path.Combine(root, $"{name}-{pad.Frame}");
    void Equal(byte[] a, byte[] b, string stage)
    {
        if (!a.SequenceEqual(b))
            throw new InvalidDataException($"{file} {stage} differs");
    }
    byte[] keys = JsonSerializer.SerializeToUtf8Bytes(pad);
#if VERIFY
    byte[] saved = File.ReadAllBytes(file + ".before.json");
    byte[] next = File.ReadAllBytes(file + ".after.json");
    byte[] input = File.ReadAllBytes(file + ".input.json");
    Equal(input, keys, "input");
    pad = JsonSerializer.Deserialize<FrameInput>(input);
#else
    byte[] saved = BattleCheckpoint.Write(prior);
    byte[] next = BattleCheckpoint.Write(expected);
    File.WriteAllBytes(file + ".before.json", saved);
    File.WriteAllBytes(file + ".after.json", next);
    File.WriteAllBytes(file + ".input.json", keys);
#endif
    var restored = read(saved);
    var replay = step(restored, pad);
    byte[] canonical = BattleCheckpoint.Write(restored);
    Equal(BattleCheckpoint.Write(prior), canonical, "loaded state");
    Equal(BattleCheckpoint.Write(expected), BattleCheckpoint.Write(replay), "replayed state");
#if VERIFY
    Equal(saved, BattleCheckpoint.WriteHistorical(restored), "legacy recapture");
    Equal(next, BattleCheckpoint.WriteHistorical(replay), "legacy step");
    using var doc = JsonDocument.Parse(canonical);
    Console.Write(doc.RootElement.GetProperty("RootSchema").GetString() + " ");
#endif
    var current = read(canonical);
    Equal(canonical, BattleCheckpoint.Write(current), "current recapture");
    Equal(BattleCheckpoint.Write(replay), BattleCheckpoint.Write(step(current, pad)), "current step");
#if D && VERIFY
    // Cross every dispatch variant with all F7 owners at their first common tick.
    // Inputs and both successors were written by the two independent old binaries.
    if (pad.Frame == 1 && companion != null)
    {
        var bank = RootThrowPackage.Read(File.ReadAllBytes(Path.Combine(companion,
            "tools/R19RootThrowImport/fixtures/linked.json")));
        var program = RealThrowProgram.Link(File.ReadAllBytes(Environment.GetEnvironmentVariable("R19_REAL_PROGRAM")!));
        foreach (var label in new[] { "LiveThrow", "RootContract", "ImportedThrow0", "ImportedThrow1",
                                      "LinkedThrow0", "LinkedThrow1" })
        {
            var image = label.StartsWith("Linked") ? program : null;
            byte[] Archived(string kind) => File.ReadAllBytes(Path.Combine(companion, "wires", $"{label}-1.{kind}.json"));
            var priorF = Archived("before");
            var nextF = Archived("after");
            var keysF = JsonSerializer.Deserialize<FrameInput>(Archived("input"));
            BattleState Load(byte[] data) => image == null ? BattleCheckpoint.Read(data) : image.Restore(data);
            var joined = BattleCheckpoint.WritePair(restored, Load(priorF));
            var successor = BattleCheckpoint.WritePair(read(next), Load(nextF));
            // Cover all four old/new combinations, including a mixed migration.
            for (int mask = 0; mask < 4; ++mask)
            {
                var node = System.Text.Json.Nodes.JsonNode.Parse(joined)!;
                if ((mask & 1) != 0) node["Dispatch"] = System.Text.Json.Nodes.JsonNode.Parse(saved);
                if ((mask & 2) != 0) node["Throws"] = System.Text.Json.Nodes.JsonNode.Parse(priorF);
                var pair = BattleCheckpoint.ReadPair(JsonSerializer.SerializeToUtf8Bytes(node), image);
                Equal(joined, BattleCheckpoint.WritePair(pair.Dispatch, pair.Throws), "pair recapture");
                var session = label switch
                {
                    "LiveThrow" => SourceRootThrowPair.OpenLive(true, restore: pair.Throws),
                    "RootContract" => SourceRootThrowPair.OpenContract(true, new("Aster", "Birch"), pair.Throws),
                    "ImportedThrow0" or "ImportedThrow1" => bank.Open(true, pair.Throws),
                    _ => program.Open(true, new("First", "Second"), pair.Throws)
                };
                session.StepExact(1, _ => keysF);
                var advanced = step(pair.Dispatch, pad);
                Equal(next, BattleCheckpoint.WriteHistorical(advanced), "paired dispatch successor");
                Equal(nextF, BattleCheckpoint.WriteHistorical(session.CurrentState), "paired throw successor");
                Equal(successor, BattleCheckpoint.WritePair(advanced, session.CurrentState), "pair step");
                pairs++;
            }
        }
    }
#endif
    Console.WriteLine($"{name} {pad.Frame} {pad.Player1} {pad.Player2} {saved.Length}/{next.Length}");
    count++;
}

#if D
// Use the exact test fixture factories without changing their visibility or assertions.
T Call<T>(object target, string method, params object?[] args)
{
    var type = target as Type ?? target.GetType();
    const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    return (T)type.GetMethod(method, flags)!.Invoke(target is Type ? null : target, args)!;
}

void Walk(string name, BattleSimulation sim, BattleState state, int[] frames,
    Func<int, FrameInput>? keys = null)
{
    for (int f = 0; f <= frames.Max(); f++)
    {
        FrameInput pad = keys?.Invoke(f) ?? FrameInput.Empty(f);
        var prior = state;
        state = sim.Step(prior, pad).State;
        if (frames.Contains(f))
            Check(name, prior, pad, state, (s, p) => sim.Step(s, p).State);
    }
}

BattleState Start() => Call<BattleState>(typeof(R19CommandBirthTests), "Start");
foreach (int seat in new[] { 0, 1 })
{
    var plan = Call<RootReversalPlan>(typeof(R19CommandBirthTests), "Plan", seat, 30, 356, null);
    Walk("SourceCommands" + seat, BattleSimulation.ForRootReversal(plan), Start(), [1, 29, 30, 403, 404],
        f => Call<FrameInput>(typeof(R19CommandBirthTests), "Input", f, Math.Max(-1, f - 385), seat, true));
    plan = Call<RootReversalPlan>(typeof(R19RootCommandHelperTests), "Plan", seat, true);
    Walk("RootCommandHelper" + seat, BattleSimulation.ForRootReversal(plan), Start(), [1, 29, 30]);
    plan = Call<RootReversalPlan>(typeof(R19RootReversalTests), "Original", seat, 12, 10, 11, 0, null, null, null);
    Walk("RootReversal" + seat, BattleSimulation.ForRootReversal(plan), Start(), [1, 2]);
    var ctx = new R19HitContextTests();
    await ctx.InitializeAsync();
    var probe = Call<HitContextProbe>(ctx, "Probe", seat, 12);
    Walk("HitContext" + seat, new BattleSimulation(probe, observeReceiver: true),
        Call<BattleState>(ctx, "Birth", 30), [1, 32, 33],
        f => Call<FrameInput>(ctx, "Keys", seat, f, InputBits.None));
}
var live = new R19LiteralLiveTests();
await live.InitializeAsync();
foreach (int seat in new[] { 0, 1 })
    Walk("LiteralRoot" + seat, Call<BattleSimulation>(live, "Live", "override", seat),
        Call<BattleState>(live, "Birth"), [1, 8, 9], f => Call<FrameInput>(live, "Input", f, seat));
if (count != 32) throw new InvalidDataException("D10 coverage incomplete");
#else
void Play(string name, Func<BattleState?, BattleSession> start, int[] frames,
    Func<int, FrameInput>? keys = null, RealThrowProgram? program = null)
{
    var match = start(null);
    BattleState Replay(BattleState state, FrameInput pad)
    {
        var copy = start(state);
        copy.StepExact(1, _ => pad);
        return copy.CurrentState;
    }
    for (int f = 0; f <= frames.Max(); f++)
    {
        FrameInput pad = keys?.Invoke(f) ?? FrameInput.Empty(f);
        var prior = match.CurrentState;
        match.StepExact(1, _ => pad);
        if (frames.Contains(f))
            Check(name, prior, pad, match.CurrentState, Replay,
                program == null ? null : bytes => program.Restore(bytes));
    }
}

Play("LiveThrow", s => SourceRootThrowPair.OpenLive(true, restore: s), [1, 2]);
Play("RootContract", s => SourceRootThrowPair.OpenContract(true, new("Aster", "Birch"), s), [1, 2]);
var pair = RootThrowPackage.Read(File.ReadAllBytes(Path.GetFullPath(
    "../../../../../tools/R19RootThrowImport/fixtures/linked.json", AppContext.BaseDirectory)));
foreach (int seat in new[] { 0, 1 })
{
    Play("ImportedThrow" + seat, s => pair.Open(true, s), [1, 4, 8], f =>
        new(f, f == 0 && seat == 0 ? InputBits.HeavyKick : 0, f == 0 && seat == 1 ? InputBits.HeavyKick : 0));
}

var program = RealThrowProgram.Link(File.ReadAllBytes(Environment.GetEnvironmentVariable("R19_REAL_PROGRAM")!));
foreach (int seat in new[] { 0, 1 })
{
    FrameInput Pad(int f)
    {
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        var back = seat == 0 ? InputBits.Left : InputBits.Right;
        var key = f switch
        {
            51 => InputBits.Down, 52 => InputBits.Down | back, 53 => back, 54 => InputBits.LightPunch,
            >= 4 and < 16 => forward, _ => InputBits.None
        };
        return new(f, seat == 0 ? key : 0, seat == 1 ? key : 0);
    }
    Play("LinkedThrow" + seat, s => program.Open(true, new("First", "Second"), s),
        [1, 54, 60, 100, 200], Pad, program);
}
if (count != 20) throw new InvalidDataException("F7 coverage incomplete");
#endif
Console.WriteLine($"matched {count}");
#if D && VERIFY
if (companion != null)
{
    if (pairs != 240) throw new InvalidDataException("Pair matrix incomplete");
    Console.WriteLine($"matched {pairs} paired restores and steps");
}
#endif
