using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19CommandImpactRandomTests
{
    private const int Opening = 385;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void CompareEverySharedCursorIncludingPeerFirstAndHitVoice(int seat)
    {
        var sim = BattleSimulation.ForRootReversal(R19CommandImpactTests.Plan(seat));
        var state = R19CommandImpactTests.Start(seat);
        var rows = new List<int[]>();
        for (int i = 0; i <= Opening + 60; i++)
        {
            int t = i - Opening;
            state = sim.Step(state, R19CommandBirthTests.Input(i, t, seat, true)).State;
            var cmd = state.Fighter(seat).RootReversal!.SourceCommands!;
            var r = cmd.Impact!.Random;
            Assert.False(cmd.Objects.RootVariables![seat].ContainsKey("var(59)"));
            rows.Add([i, r.Seed, r.Draws, r.V50, r.V35, r.PeerState, r.PeerTime, r.AiAge, r.Parent30]);
            if (i == 29) Assert.Equal((1, 0), (r.AiAge, r.Parent30));
            if (t == 7) Assert.Equal((364, 387), (r.AiAge, r.Parent30));
            if (t == 8) Assert.Equal((-2, seat == 0 ? 99 : 100), (r.AiAge, r.V50));
            if (t == 14) Assert.Equal(97, r.V50);
            if (t == 39) Assert.Equal(seat == 0 ? 104 : 98, r.V50);
            if (t == 52) Assert.Equal((96, 1665), (r.V50, r.Draws));
            if (t == 59) Assert.Equal((95, 1693), (r.V50, r.Draws));
            if (t == 60) Assert.Equal((101, 1698, 861281999), (r.V50, r.Draws, r.Seed));
        }

        // Witnesses are loaded only after all live Steps have finished.
        if (Environment.GetEnvironmentVariable("NEWKOF_D12_RANDOM") is {} folder)
        {
            var native = JsonSerializer.Deserialize<int[][]>(
                File.ReadAllBytes(Path.Combine(folder, $"parent{seat+1}.json")))!;
            Assert.Equal(rows.Count, native.Length);
            for (int i = 0; i < native.Length; i++) Assert.Equal(native[i], rows[i]);
        }
        var path = Path.Combine(AppContext.BaseDirectory, "../../../../../docs/r19-root-command-impact/random.json");
        var entry = JsonNode.Parse(File.ReadAllBytes(path))![seat]!;
        Assert.Equal(seat + 1, entry["seat"]!.GetValue<int>());
        Assert.Equal(entry["coreSha256"]!.GetValue<string>(),
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(rows))).ToLowerInvariant());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RetirementNeedsTheSharedHumanKeyAndCannotBeForgedOnRestore(int seat)
    {
        var sim = BattleSimulation.ForRootReversal(R19CommandImpactTests.Plan(seat));
        var state = R19CommandImpactTests.Start(seat);
        for (int i = 0; i < Opening + 8; i++)
            state = sim.Step(state, R19CommandBirthTests.Input(i, i - Opening, seat, true)).State;
        var before = state.Fighter(seat).RootReversal!;
        var prior = before.SourceCommands!.Impact!.Random;

        // Pure gate counterexample on the actual pre-input state. Without
        // x neither command matches. The outer live plan rejects this route.
        var empty = FrameInput.Empty(state.Frame);
        var idle = CommandImpactRandom.Begin(state, empty, seat, 2, prior, false).AfterBody(before);
        Assert.Equal(365, idle.AiAge);
        Assert.Throws<NotSupportedException>(() => sim.Step(state, empty));
        var next = sim.Step(state, R19CommandBirthTests.Input(state.Frame, 8, seat, true)).State;
        var random = next.Fighter(seat).RootReversal!.SourceCommands!.Impact!.Random;
        Assert.Equal(-2, random.AiAge);
        Assert.Equal(idle.Draws + 1, random.Draws); // Jab #1, never the AI child.
        var bytes = BattleCheckpoint.Write(next);
        foreach (var change in new Action<JsonNode>[] {
            n => n["Seed"] = prior.Seed,
            n => n["Draws"] = prior.Draws,
            n => n["V50"] = 105,
            n => n["V35"] = 10,
            n => n["AiAge"] = idle.AiAge,
            n => n["Parent30"] = 0,
            n => n["PeerState"] = 5000,
            n => n["PeerTime"] = prior.PeerTime,
            // Even a valid cursor from the same origin is invalid at the wrong consumer.
            n => { n["Seed"] = idle.Seed; n["Draws"] = idle.Draws; }
        })
        {
            var wire = JsonNode.Parse(bytes)!;
            change(wire["Fighters"]![seat]!["State"]!["RootReversal"]!["SourceCommands"]!["Impact"]!["Random"]!);
            Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire)));
        }
    }
}
