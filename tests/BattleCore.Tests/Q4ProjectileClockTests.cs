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
        // Each bit describes one observed interval from end to initial.
        // These are test inputs. The independent Q3 release ticks stay frozen.
        const string continuous = "1111111111111111111111111111";
        var (prior, current) = key switch
        {
            "parent2" => ("1110100011000000001111111111111111111111", continuous),
            "control1" => (continuous, "0000011110101110001111111000000001010111111110000111"),
            "control2" => (continuous, "000000111100010001100111111000000100110011111111000110010001"),
            "nearGuard2" => ("101011111000010110001111010110010101000000110000001101001011", continuous),
            _ => (continuous, continuous)
        };
        if (Environment.GetEnvironmentVariable("NEWKOF_D12_NATIVE") is {} original)
            Assert.Equal(prior, CompareNative(original, name, seat, start, retired, flight, tail));
        if (Environment.GetEnvironmentVariable("NEWKOF_Q3_NATIVE") is {} fresh)
            Assert.Equal(current, CompareNative(fresh, name, seat, start, retired, flight, tail));

        if (prior == current) return;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,
            "../../../../../docs/integration-q3/d-native.json")));
        var delta = doc.RootElement.GetProperty("releaseDelta").GetProperty(key);
        Assert.Equal(start, retired);
        foreach (var (capture, schedule) in new[] { ("prior", prior), ("current", current) })
        {
            var expected = delta.GetProperty(capture);
            Assert.Equal(retired, expected.GetProperty("retire").GetInt32());
            int free = expected.GetProperty("free").GetInt32();
            var slot = tail;
            var shot = flight;
            int t = retired;
            foreach (char bit in schedule)
            {
                if (bit == '1') slot = slot.Draw();
                Assert.False(slot.Released);
                Assert.False(slot.CanCollide);
                slot = slot.Advance(shot, out shot);
                Assert.Equal(++t == free, slot.Released);
                Assert.Equal(flight.Projectile.X, shot.Projectile.X);
            }
            Assert.Equal((free, 28, true, int.MinValue), (t, slot.Cursor, slot.Released, shot.Projectile.Id));
            Assert.Equal(flight.Age + free - retired - 1, shot.Age);
            Assert.Throws<InvalidOperationException>(() => slot.Advance(shot, out _));
        }
    }
}
