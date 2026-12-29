using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class R19CommandProjectileTailTests
{
    // The twelve D13 checks start from their branch checkpoints. Ordinary
    // distance has only a receipt, so independently reconstruct its first
    // 8111 update from the t59 checkpoint and compare the live t60 result.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Q4OrdinaryRetirementKeepsItsD12WireAndStopsTheDuel(int seat)
    {
        var sim = BattleSimulation.ForRootReversal(R19CommandImpactTests.Plan(seat));
        var state = R19CommandImpactTests.Start(seat);
        for (int i = 0; i <= CommandImpactState.Opening + 59; i++)
            state = sim.Step(state, R19CommandBirthTests.Input(i, i - CommandImpactState.Opening, seat, true)).State;
        var pending = BattleCheckpoint.Read(BattleCheckpoint.WriteHistorical(state));
        var cmd = pending.Fighter(seat).RootReversal!.SourceCommands!;
        Assert.True(cmd.Impact!.Receipt is { Action: 8110, Time: 0, Velocity: 4 });
        var spent = CommandProjectileTail.Flying.Contact();
        Assert.False(spent.CanCollide);
        Assert.Equal(spent, spent.Draw());
        var retired = spent.Advance(cmd.Launch!, out var flight);
        var step = sim.Step(pending, FrameInput.Empty(pending.Frame));
        var paid = BattleCheckpoint.Read(BattleCheckpoint.Write(step.State));
        var actual = paid.Fighter(seat).RootReversal!.SourceCommands!;
        Assert.Null(actual.Impact!.Branch);
        Assert.Equal(107, Assert.Single(step.Events).Amount);
        Assert.Equal(flight, actual.Launch);
        Assert.Equal((1, 8111, 0, false), (retired.Status, retired.Action, retired.Cursor, retired.Released));
        Assert.True(actual.Impact.Receipt is { Action: 8111, Time: 1, Velocity: 0 });
        Assert.Throws<NotSupportedException>(() => sim.Step(paid, FrameInput.Empty(paid.Frame)));
        CheckClocks("parent", seat, 60, 60, flight, retired);
    }

    private static void CheckClocks(string name, int seat, int start, int retired,
        CommandLaunchState flight, CommandProjectileTail tail)
    {
        string key = name + (seat + 1);
        // Only the Draw intervals come from Q4's trace extraction. Keep the
        // independent retirement and release assertions on the frozen Q3 file.
        string docs = Path.Combine(AppContext.BaseDirectory, "../../../../../docs");
        using var clocks = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(docs, "integration-q4/clocks.json")));
        using var q3 = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(docs, "integration-q3/d-native.json")));
        var witness = clocks.RootElement.GetProperty("slots").GetProperty(key);
        Assert.Equal(start, witness.GetProperty("start").GetInt32());
        foreach (string capture in new[] { "prior", "current" })
        {
            string schedule = witness.GetProperty(capture).GetProperty("intervals").GetString()!;
            string variable = capture == "prior" ? "NEWKOF_D12_NATIVE" : "NEWKOF_Q3_NATIVE";
            if (Environment.GetEnvironmentVariable(variable) is {} folder)
                Assert.Equal(schedule, CompareNative(folder, name, seat, start, retired, flight, tail));

            var expected = q3.RootElement.GetProperty("releaseDelta").TryGetProperty(key, out var delta)
                ? delta.GetProperty(capture) : q3.RootElement.GetProperty("release").GetProperty(key);
            Assert.Equal(retired, expected.GetProperty("retire").GetInt32());
            int free = expected.GetProperty("free").GetInt32();
            var slot = tail;
            var shot = flight;
            for (int tick = start; tick < retired; tick++)
                slot = slot.Advance(shot, out shot);
            Assert.Equal((8111, 0, false), (slot.Action, slot.Cursor, slot.CanCollide));
            var stationary = shot.Projectile;
            int t = retired;
            foreach (char bit in schedule)
            {
                Assert.True(bit is '0' or '1');
                if (bit == '1') slot = slot.Draw();
                Assert.False(slot.Released);
                Assert.False(slot.CanCollide);
                slot = slot.Advance(shot, out shot);
                t++;
                Assert.Equal(t == free, slot.Released);
                Assert.Equal(stationary.X, shot.Projectile.X);
            }
            Assert.Equal((free, 28, true, int.MinValue), (t, slot.Cursor, slot.Released, shot.Projectile.Id));
            Assert.Equal(flight.Age + free - start - 1, shot.Age);
            Assert.Throws<InvalidOperationException>(() => slot.Advance(shot, out _));
        }
    }
}
