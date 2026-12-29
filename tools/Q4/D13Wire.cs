using System.IO.Compression;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

// Compiled with the original D13 partial class in two independent executables.
// The writer has no reference to the candidate or its historical encoder.
public sealed partial class R19CommandBranchTests
{
    private static string Outputs(BattleStepResult step) => JsonSerializer.Serialize(new
    {
        step.FrameBefore, step.FrameAfter, step.Input, step.Contacts, step.Events,
        step.EventAnchors, step.ContactBoxes, step.ObjectContacts, step.TargetAcquisitions,
        step.RootTraces, step.ReceiverObservation
    });

    private static void Check(string name, int seat)
    {
        var plan = Plan(seat, name);
        var sim = BattleSimulation.ForRootReversal(plan);
        var state = Start(seat, name);
        var path = $"{name}{seat + 1}.gz";
        int count = Opening + End(name) + 1;
#if D13
        using var file = new BinaryWriter(new GZipStream(File.Create(path), CompressionLevel.Fastest));
        void Save(BattleState s)
        {
            var bytes = BattleCheckpoint.Write(s);
            file.Write(bytes.Length);
            file.Write(bytes);
        }
        Save(state);
        for (int i = 0; i < count; i++)
        {
            var next = sim.Step(state, Input(seat, name, i));
            file.Write(Outputs(next));
            state = next.State;
            Save(state);
        }
        Assert.Throws<NotSupportedException>(() => sim.Step(state, FrameInput.Empty(count)));
#else
        using var file = new BinaryReader(new GZipStream(File.OpenRead(path), CompressionMode.Decompress));
        byte[] Saved() => file.ReadBytes(file.ReadInt32());
        var prior = Saved();
        for (int i = 0; i <= count; i++)
        {
            string where = $"{name}{seat + 1} F{i}";
            var tagged = BattleCheckpoint.Write(state);
            Assert.Equal(i == 0, prior.AsSpan().SequenceEqual(tagged));
            var input = i == count ? FrameInput.Empty(i) : Input(seat, name, i);
            var expected = i == count ? null : file.ReadString();
            var after = i == count ? null : Saved();
            var next = i == count ? null : sim.Step(state, input);
            void Match(BattleStepResult result)
            {
                if (expected != Outputs(result) || !after.AsSpan().SequenceEqual(BattleCheckpoint.WriteHistorical(result.State)))
                    throw new InvalidDataException($"{where} outputs or historical checkpoint differ");
            }
            if (next != null) Match(next);
            foreach (var wire in new[] { prior, tagged })
            {
                var restored = BattleCheckpoint.Read(wire);
                if (!prior.AsSpan().SequenceEqual(BattleCheckpoint.WriteHistorical(restored)) ||
                    !tagged.AsSpan().SequenceEqual(BattleCheckpoint.Write(restored)))
                    throw new InvalidDataException($"{where} restored checkpoint differs");
                var replay = BattleSimulation.ForRootReversal(plan);
                if (next == null)
                {
                    Assert.Throws<NotSupportedException>(() => replay.Step(restored, input));
                    Assert.Equal(tagged, BattleCheckpoint.Write(restored));
                    continue;
                }
                var resumed = replay.Step(restored, input);
                Match(resumed);
                Assert.Equal(BattleCheckpoint.Write(next.State), BattleCheckpoint.Write(resumed.State));
            }
            if (next == null) break;
            prior = after!;
            state = next.State;
        }
        Assert.Equal(-1, file.BaseStream.ReadByte());
#endif
    }

    private static void Main()
    {
        var routes = new Dictionary<string, int>();
        foreach (var name in new[] { "near", "nearGuard", "control", "pause", "super", "miss", "nearWall", "nearGuardWall" })
        for (int seat = 0; seat <= 1; seat++)
        {
            Check(name, seat);
            routes.Add($"{name}{seat + 1}", Opening + End(name) + 1);
        }
        Console.WriteLine(JsonSerializer.Serialize(routes));
    }
}
