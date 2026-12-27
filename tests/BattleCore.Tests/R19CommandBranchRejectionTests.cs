using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class R19CommandBranchTests
{
    [Theory]
    [InlineData(0, "near")]
    [InlineData(1, "near")]
    [InlineData(0, "nearGuard")]
    [InlineData(1, "nearGuard")]
    [InlineData(0, "control")]
    [InlineData(1, "control")]
    [InlineData(0, "pause")]
    [InlineData(1, "pause")]
    [InlineData(0, "super")]
    [InlineData(1, "super")]
    [InlineData(0, "miss")]
    [InlineData(1, "miss")]
    [InlineData(0, "nearWall")]
    [InlineData(1, "nearWall")]
    [InlineData(0, "nearGuardWall")]
    [InlineData(1, "nearGuardWall")]
    public void NoForgedHistoryOrBroaderInput(int seat, string name)
    {
        var sim = BattleSimulation.ForRootReversal(Plan(seat, name));
        var state = Start(seat, name);
        static JsonNode Fighter(JsonNode n, int id) => n["Fighters"]![id]!["State"]!;
        JsonNode Cmd(JsonNode n) => Fighter(n,seat)["RootReversal"]!["SourceCommands"]!;
        JsonNode Live(JsonNode n) => Cmd(n)["Impact"]!;
        JsonNode Lane(JsonNode n) => Live(n)["Branch"]!;
        void Reject(Action<JsonNode> edit)
        {
            var node = JsonNode.Parse(BattleCheckpoint.Write(state))!;
            edit(node);
            var err = Record.Exception(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(node)));
            Assert.True(err is ArgumentException or InvalidOperationException or JsonException, err?.ToString() ?? "Accepted altered history.");
        }
        for (int i = 0; i <= Opening + End(name); ++i)
        {
            int t = i-Opening;
            if (t == 18 || t == 34 || t == 52)
            {
                var snapshot = BattleCheckpoint.Write(state);
                var wrong = t == 18 || Center(name) == "nearGuard" ? FrameInput.Empty(i) : new FrameInput(i,InputBits.Left,InputBits.Left);
                Assert.Throws<NotSupportedException>(() => sim.Step(state, wrong));
                Assert.Equal(snapshot, BattleCheckpoint.Write(state));
            }
            state = sim.Step(state,Input(seat,name,i)).State;
            if (t == 22)
            {
                Reject(n => Live(n)["Random"]!["Draws"] = 0);
                Reject(n => Cmd(n)["Objects"]!["Instances"]![0]!["Execution"]!["Variables"]!["var(2)"] = 0);
                Reject(n => Lane(n)["Kind"] = 99);
                Reject(n => Lane(n)["Wall"] = !name.EndsWith("Wall",StringComparison.Ordinal));
                Reject(n => n["Format"] = 17448304640001L);
            }
            if (t == 34 && Near(name)) Reject(n => Lane(n)["Guard"] = Center(name) != "nearGuard");
            if (t == 40 && name == "miss") Reject(n => Fighter(n,1-seat)["PhaseRemainingFrames"] = 1);
            if (t == 55 && name is "pause" or "super")
            {
                Reject(n => Lane(n)["Super"] = name != "super");
                Reject(n => Cmd(n)["LaunchHold"]!["Spent"] = 1);
            }
            if (t == End(name)-1)
            {
                Reject(n => Live(n)["Payload"]!["Hit"] = 107);
                Reject(n => Lane(n)["Tail"]!["Status"] = name == "miss" ? 1 : 0);
                if (name != "miss") Reject(n => Live(n)["Reaction"]!["Pending"] = false);
            }
        }
        Reject(n => Lane(n)["Tail"]!["Released"] = true);
        Reject(n => Lane(n)["Tail"]!["Cursor"] = 28);
        Reject(n => Cmd(n)["Launch"]!["Projectile"]!["RemainingHits"] = name == "miss" ? 0 : 1);
        Reject(n => Live(n)["Payload"]!["Guard"] = 0);
        if (name != "miss")
        {
            Reject(n => Live(n)["Receipt"]!["Type"] = Center(name) == "nearGuard" ? 0 : 1);
            Reject(n => Live(n)["Receipt"]!["Owner"] = 1-seat);
        }
        var old = BattleSimulation.ForRootReversal(R19CommandImpactTests.Plan(seat));
        if (name is "pause" or "super")
            Assert.Throws<NotSupportedException>(() => old.Step(state,FrameInput.Empty(state.Frame)));
        else
            Assert.Throws<ArgumentException>(() => old.Step(state,FrameInput.Empty(state.Frame)));
    }
}
