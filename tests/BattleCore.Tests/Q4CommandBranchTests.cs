using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class R19CommandBranchTests
{
    [Theory]
    [InlineData(0, "nearGuardWall")]
    [InlineData(1, "near")]
    [InlineData(0, "pause")]
    [InlineData(1, "super")]
    [InlineData(0, "miss")]
    [InlineData(1, "control")]
    public void Q4BranchChecksConfirmationsAndBothWireFormats(int seat, string name)
    {
        var plan = Plan(seat, name);
        var sim = BattleSimulation.ForRootReversal(plan);
        var state = Start(seat, name);
        int jab = Near(name) ? 11 : 14;
        int exit = Near(name) ? 22 : 38;
        for (int i = 0; i <= Opening + End(name); i++)
        {
            state = sim.Step(state, Input(seat, name, i)).State;
            int t = i - Opening;
            if (t == jab || t == exit || t == End(name))
            {
                var owner = state.Fighter(seat);
                Assert.Equal(t == jab ? i : -1, owner.HitConfirmFrame);
                Assert.Equal(-1, owner.BlockConfirmFrame);
                foreach (var bytes in new[] { BattleCheckpoint.Write(state), BattleCheckpoint.WriteHistorical(state) })
                foreach (string field in new[] { "HitConfirmFrame", "BlockConfirmFrame" })
                {
                    var bad = JsonNode.Parse(bytes)!;
                    bad["Fighters"]![seat]!["State"]![field] = Opening + jab - 1;
                    var altered = JsonSerializer.SerializeToUtf8Bytes(bad);
                    if (t == jab)
                        Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(altered));
                    else // Outside a move FighterState itself rejects either confirmation.
                        Assert.Throws<InvalidOperationException>(() => BattleCheckpoint.Read(altered));
                }
            }
            if (t == jab || t == End(name) - 1 || t == 55 && name is "pause" or "super")
            {
                var cmd = state.Fighter(seat).RootReversal!.SourceCommands!;
                foreach (var options in new[] { NewKOF.O2.ReplayV29.Trace, NewKOF.O2.ReplayV29.Fields })
                    Assert.Throws<NotSupportedException>(() => JsonSerializer.SerializeToUtf8Bytes(state, options));
                string tag = (cmd.LaunchHold != null ? "+Hold" : "") + (cmd.Launch != null ? "+Launch" : "");
                QCheckpointTests.Check(state, "Q4/D/Branch" + tag,
                    s => BattleSimulation.ForRootReversal(plan).Step(s, Input(seat, name, s.Frame)),
                    historicalFormat: tag == "" ? 71135395840001L : 81872814080001L);
            }
        }
    }
}
