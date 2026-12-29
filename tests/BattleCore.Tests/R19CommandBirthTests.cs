using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Commands;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19CommandBirthTests
{
    internal static BattleState Start() => new(0,
        [FighterState.Create(0, 1000, -40, Facing.Right), FighterState.Create(1, 1000, 40, Facing.Left)],
        BattleState.CurrentStateVersion);

    private static byte[] Slice() => File.ReadAllBytes(Environment.GetEnvironmentVariable("NEWKOF_D10_SLICE")
        ?? Path.Combine(AppContext.BaseDirectory, "../../../../../docs/r19-root-command-helper-source-birth/slice.json"));

    internal static RootReversalPlan Plan(int seat, int wait = 30, int intro = 356, int? onGuard = null,
        byte[]? launch = null, NewKOF.BattleCore.Numerics.FixedPoint? knockback = null)
    {
        var birth = new SourceObjectPlan.CommandBirth(Slice(), wait, intro, launch);
        var jab = new MoveDefinition("Jab", "jab", 6, 1, 13, MoveAllowedStates.Standing,
            [new AttackDefinition(60, 40, 32, 30, damage: 10, hitstopFrames: 10,
                hitstunFrames: knockback.HasValue ? 12 : 1, groundKnockback: knockback, groundKnockbackFriction: knockback.HasValue ? 1 : null)]);
        var peer = new MoveDefinition("Peer", "peer", 6, 1, 14, MoveAllowedStates.Standing,
            [new AttackDefinition(60, 40, 32, 30, damage: 10)]);
        var a = new FighterDefinition("North", [
            new CommandDefinition("jab", [], InputBits.LightPunch), birth.Command()], [jab]);
        var b = new FighterDefinition("South", [new CommandDefinition("peer", [], InputBits.HeavyKick)], [peer]);
        var bank = new RootBank(12, [new("Jab", 200, 200)], [new(1100, false, 1100)],
            minus1: [new RootBufferedRoute(19, 1100)], sourceBirth: birth);
        var other = new RootBank(3, [new("Peer", 100, 100, OwnOnGuard: onGuard)], []);
        return seat == 0 ? new(new(a, b), bank, other) : new(new(b, a), other, bank);
    }

    [Theory]
    [InlineData(0, 35)]
    [InlineData(1, 35)]
    [InlineData(0, 30)]
    [InlineData(1, 30)]
    public void SecondBirthFollowsIntroTransition(int seat, int wait)
    {
        var sim = BattleSimulation.ForRootReversal(Plan(seat, wait));
        var state = Start();
        for (int tick = 0; tick <= wait + 2; tick++)
        {
            state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
            var domain = state.Fighter(seat).RootReversal!.SourceCommands!.Objects;
            var children = domain.Instances;
            Assert.Equal(tick >= wait - 1, domain.RootVariables![seat].ContainsKey("var(27)"));
            Assert.Empty(domain.RootVariables[1-seat]);
            Assert.Equal(SourceObjectReadKind.Uninitialized, domain.ReadUnique(seat, 10000, "var(1)").Kind);
            Assert.Equal(tick < wait - 1 ? 1 : 2, children.Count);
            Assert.Equal(10000, children[0].SourceId);
            if (children.Count == 2) Assert.Equal((31250, wait - 1), (children[1].SourceId, children[1].CreatedFrame));
        }
    }

    internal static FrameInput Input(int frame, int t, int seat, bool motion)
    {
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        var bits = t switch
        {
            8 => InputBits.LightPunch,
            15 when motion => InputBits.Down,
            16 when motion => InputBits.Down | forward,
            17 when motion => forward,
            18 when motion => InputBits.LightPunch,
            _ => InputBits.None
        };
        var peer = t == 15 ? InputBits.HeavyKick : InputBits.None;
        return seat == 0 ? new(frame, bits, peer) : new(frame, peer, bits);
    }

    private static int? Cell(IReadOnlyDictionary<string, int> bank, int slot) =>
        bank.TryGetValue($"var({slot})", out int v) ? v : null;

    [Theory]
    [InlineData(0, "parent", 30, 356)]
    [InlineData(1, "parent", 30, 356)]
    [InlineData(0, "late", 30, 356)]
    [InlineData(1, "late", 30, 356)]
    [InlineData(0, "shift", 35, 351)]
    [InlineData(1, "shift", 35, 351)]
    public void FullOpeningAndCommandProjection(int seat, string trial, int wait, int intro)
    {
        var plan = Plan(seat, wait, intro);
        var sim = BattleSimulation.ForRootReversal(plan);
        var state = Start();
        bool motion = trial != "late";
        int opening = wait - 1 + intro;
        var rows = new List<object>();
        for (int step = 0; step <= opening + 51; step++)
        {
            int t = Math.Max(-1, step - opening);
            var input = Input(step, t, seat, motion);
            var bytes = BattleCheckpoint.Write(state);
            var restored = BattleSimulation.ForRootReversal(plan).Step(BattleCheckpoint.Read(bytes), input);
            var next = sim.Step(state, input);
            Assert.Equal(BattleCheckpoint.Write(next.State), BattleCheckpoint.Write(restored.State));
            Assert.Equal(next.Events, restored.Events);
            Assert.Equal(JsonSerializer.Serialize(next.RootTraces), JsonSerializer.Serialize(restored.RootTraces));
            int hpIn = state.Fighter(seat).HitstopRemainingFrames;
            state = next.State;
            var f = state.Fighter(seat);
            var trace = next.RootTraces![seat];
            var cmd = f.RootReversal!.SourceCommands!;
            var bank = cmd.Objects.RootVariables![seat];
            var read = trace.Creation!;
            var route = trace.Gates.Where(g => g.List == -1 && g.Index == 19).ToArray();
            Assert.Equal(hpIn == 0 ? 1 : 0, route.Length);
            Assert.Equal(hpIn == 0, trace.Gates.Any(g => g.List == -2 && g.Index == 21));
            Assert.Equal(new[] {"-3", "-2", "-1"}, trace.Path.Take(3));
            Assert.Equal(cmd.Objects.Instances.Select(i => $"helper:{i.SourceId}"),
                trace.Path.TakeLast(cmd.Objects.Instances.Count));
            if (t == 14) Assert.Contains(next.Events, e => e.Type == BattleEventType.Hit);
            if (motion && t == 39)
            {
                Assert.Equal(new RootGate(-1, 19, "command-expired", 30), Assert.Single(route));
                Assert.Equal(1100, Assert.Single(trace.Headers).Number);
                Assert.Equal(new RootSoundRequest(seat, 1100, 1, 1, 3, -1), trace.Sound);
                Assert.Equal(0, cmd.Parent(seat));
                Assert.Equal(10, cmd.Objects.ReadUnique(seat, 31250, "var(2)").Value);
            }
            else Assert.Null(trace.Sound);
            if (!motion) Assert.NotEqual(1100, f.RootReversal.Number);
            rows.Add(new {
                abs = step, t, roundState = read.Phase, pause = read.Pause, super = 0,
                hpIn, hpOut = f.HitstopRemainingFrames, v27 = Cell(bank, 27), id = read.Id, count = read.Count,
                routeRead = route.SingleOrDefault().Read, selected = trace.Headers.Any(e => e.Number == 1100),
                command = cmd.CommandRemaining, v12 = Cell(bank, 12),
                children = cmd.Objects.Instances.Select(i => new {
                    id = i.SourceId, born = i.CreatedFrame, time = i.StateTicks,
                    v1 = Cell(i.Execution.Variables, 1), v2 = Cell(i.Execution.Variables, 2),
                    pauseRemaining = i.PauseClock!.Value.PauseRemaining, superRemaining = i.PauseClock.Value.SuperRemaining
                }).ToArray(),
                writes = trace.ParentWrites!.Select(w => new[] {w.Helper, w.Value == 0 ? 26 : 20, w.Value}).ToArray(),
                body = trace.Sound == null ? Array.Empty<int>() : new[] { trace.Sound.Controller }
            });
        }
        if (motion)
        {
            var last = BattleCheckpoint.Write(state);
            Assert.Throws<NotSupportedException>(() => sim.Step(state, FrameInput.Empty(state.Frame)));
            Assert.Equal(last, BattleCheckpoint.Write(state));
        }
        // The entire input run is over before opening either native witness.
        var actual = JsonSerializer.SerializeToUtf8Bytes(rows);
        if (Environment.GetEnvironmentVariable("NEWKOF_D10_NATIVE") is string folder)
        {
            var expected = JsonNode.Parse(File.ReadAllBytes(Path.Combine(folder, $"{trial}{seat+1}.json")))!.AsArray();
            var generated = JsonNode.Parse(actual)!.AsArray();
            Assert.Equal(expected.Count(r => r!["t"]!.GetValue<int>() <= 51), generated.Count);
            for (int i = 0; i < generated.Count; i++)
            {
                expected[i]!.AsObject().Remove("intro");
                Assert.True(JsonNode.DeepEquals(expected[i], generated[i]),
                    $"First mismatch {trial}/{seat} at {i}: {expected[i]} vs {generated[i]}");
            }
        }
        var summary = JsonNode.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,
            "../../../../../docs/r19-root-command-helper-source-birth/native.json")))!;
        var receipt = summary["results"]!.AsArray().Single(r =>
            r!["case"]!.GetValue<string>() == trial && r["seat"]!.GetValue<int>() == seat+1)!;
        Assert.Equal(receipt["coreSha256"]!.GetValue<string>(),
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(actual)).ToLowerInvariant());
    }

    [Fact]
    public void RejectsInventedWritersAndMissingSourceContext()
    {
        foreach (var (key, value) in new (string, object)[] {
            ("idValue", 0), ("idBase", 10001), ("helperState", 20000), ("setOrdinal", 154),
            ("ignoreHitPause", false), ("finalLinked", true), ("dependencyClosed", true),
            ("bodyStopTime", 14), ("birthFrame", 29), ("prefixSha256", "changed") })
        {
            var input = JsonNode.Parse(Slice())!;
            input[key] = JsonValue.Create(value);
            Assert.Throws<ArgumentException>(() =>
                new SourceObjectPlan.CommandBirth(JsonSerializer.SerializeToUtf8Bytes(input), 30, 356));
        }
        Assert.Throws<NotSupportedException>(() => Plan(0, onGuard: 1100));
        var sim = BattleSimulation.ForRootReversal(Plan(0));
        Assert.Throws<NotSupportedException>(() => sim.Step(Start(), new(0, InputBits.LightPunch, 0)));
    }

    [Fact]
    public void RejectsCorruptLiveBufferAndUnprovedPauses()
    {
        var sim = BattleSimulation.ForRootReversal(Plan(0));
        var state = Start();
        const int opening = 30 - 1 + 356;
        for (int frame = 0; frame <= opening + 18; frame++)
            state = sim.Step(state, Input(frame, frame - opening, 0, true)).State;
        Assert.Equal(12, state.Fighter(0).RootReversal!.SourceCommands!.CommandRemaining);
        var encoded = BattleCheckpoint.Write(state);
        foreach (var edit in new Action<JsonNode>[] {
            n => n["CommandRemaining"] = 0,
            n => n["CommandRemaining"] = 13,
            n => n["LastRecognitionFrame"] = -1,
            n => n["Objects"]!["Instances"]![0]!["Execution"]!["Variables"]!["var(2)"] = 10
        })
        {
            var tree = JsonNode.Parse(encoded)!;
            edit(tree["Fighters"]![0]!["State"]!["RootReversal"]!["SourceCommands"]!);
            Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)));
        }
        foreach (var paused in new[] {
            new BattleState(state.Frame, state.Fighters, state.StateVersion, scriptedPause: new(7, 0, true)),
            new BattleState(state.Frame, state.Fighters, state.StateVersion, superPause: new(1, 7, 0))
        })
            Assert.Throws<NotSupportedException>(() => sim.Step(paused, FrameInput.Empty(paused.Frame)));
    }

    [Fact]
    public void RejectsMixedClocksMissingInstancesAndForeignPlans()
    {
        var sim = BattleSimulation.ForRootReversal(Plan(0));
        var state = Start();
        for (int tick = 0; tick < 45; tick++) state = sim.Step(state, FrameInput.Empty(tick)).State;
        Assert.Throws<ArgumentException>(() => BattleSimulation.ForRootReversal(Plan(0, 35))
            .Step(state, FrameInput.Empty(state.Frame)));
        Assert.Throws<ArgumentException>(() => new BattleSimulation().Step(state, FrameInput.Empty(state.Frame)));
        var encoded = BattleCheckpoint.WriteHistorical(state);
        Assert.Equal(6710886400001L, JsonNode.Parse(encoded)!["Format"]!.GetValue<long>());
        foreach (var mutate in new Action<JsonNode>[] {
            n => n["Format"] = 4026531840001L,
            n => {
                var root = n["Fighters"]![0]!["State"]!["RootReversal"]!;
                root["Number"] = 1100;
                root["Previous"] = 0;
                root["Time"] = 0;
                root["Pending"] = true;
                root["Ctrl"] = false;
            },
            n => Objects(n)["Instances"]!.AsArray().RemoveAt(1),
            n => Objects(n)["Instances"]![1]!["SourceId"] = 21250,
            n => Objects(n)["Instances"]![0]!["StateTicks"] = 44,
            n => Objects(n)["Instances"]![1]!["OwnerSeat"] = 1,
            n => Objects(n)["RootVariables"]![0]!["var(27)"] = 0,
            n => Objects(n)["Instances"]![0]!["Execution"]!["Variables"]!["var(1)"] = 0,
            n => Objects(n)["Instances"]![0]!["PauseClock"]!["PauseRemaining"] = 1
        })
        {
            var n = JsonNode.Parse(encoded)!;
            mutate(n);
            var error = Record.Exception(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(n)));
            Assert.True(error is JsonException or ArgumentException, error?.ToString() ?? "Accepted a corrupt checkpoint");
        }
        static JsonNode Objects(JsonNode n) => n["Fighters"]![0]!["State"]!["RootReversal"]!["SourceCommands"]!["Objects"]!;
    }
}
