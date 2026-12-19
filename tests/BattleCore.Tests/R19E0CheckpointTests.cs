using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19E0CheckpointTests
{
    static string Document(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
        "../../../../../tests/fixtures/combat-import/generated", name, "fighter.json"));

    static BattleState Start(int distance) => new(0, [
        FighterState.Create(0, 1000, -distance, Facing.Right),
        FighterState.Create(1, 1000, distance, Facing.Left)], BattleState.CurrentStateVersion);

    [Theory]
    [InlineData("hitstop")]
    [InlineData("between-hits")]
    [InlineData("after-reset")]
    [InlineData("loop")]
    public void SerializedCheckpointContinuesExactlyInANewSimulation(string scenario)
    {
        bool loop = scenario == "loop";
        BattleSimulation NewSimulation() {
            var def = FighterDataLoader.LoadDocument(Document(loop ? "owned-d" : "owned-c"), scenario).Definition;
            return new BattleSimulation(new FightRoster(def, def));
        }
        var a = NewSimulation();
        var live = Start(loop ? 300 : 30);
        FrameInput Input(int tick) => new(tick,
            (tick == 0 ? InputBits.LightPunch : 0) | (loop && tick >= 1 && tick < 35 ? InputBits.Right : 0),
            InputBits.None);
        bool Ready(BattleState s) => scenario switch {
            "loop" => s.Frame >= 20 && s.Fighter(0).IsInMove && s.Fighter(0).SourceVelocitySet,
            "hitstop" => s.Fighter(1).Health == 989 && s.Fighter(0).HitstopRemainingFrames > 0,
            "after-reset" => s.Fighter(1).LastHitContactEpoch > 0 && s.Fighter(0).IsInMove,
            _ => s.Fighter(1).Health == 989 && s.Fighter(0).HitstopRemainingFrames == 0 };
        while (live.Frame < 55 && !Ready(live)) live = a.Step(live, Input(live.Frame)).State;
        Assert.True(Ready(live), $"checkpoint not reached: {scenario}");
        var b = NewSimulation();
        var fork = BattleCheckpoint.Read(BattleCheckpoint.Write(live));
        Assert.NotSame(live.Fighter(0).SourceAction, fork.Fighter(0).SourceAction);
        Assert.NotSame(live.Fighter(0).Recognition, fork.Fighter(0).Recognition);
        var checkpoint = live.Fighter(0).PositionX;
        do {
            Assert.Equal(live.Fighters.ToArray(), fork.Fighters.ToArray());
            Assert.Equal(BattleCheckpoint.Write(live), BattleCheckpoint.Write(fork));
            var input = Input(live.Frame);
            var left = a.Step(live, input);
            var right = b.Step(fork, input);
            Assert.Equal(left.Contacts.ToArray(), right.Contacts.ToArray());
            Assert.Equal(left.Events.ToArray(), right.Events.ToArray());
            Assert.Equal(left.EventAnchors.ToArray(), right.EventAnchors.ToArray());
            Assert.Equal(left.ContactBoxes.ToArray(), right.ContactBoxes.ToArray());
            live = left.State;
            fork = right.State;
        } while (live.Frame < 80);
        Assert.Equal(live.Fighters.ToArray(), fork.Fighters.ToArray());
        Assert.Null(fork.Fighter(0).MoveId);
        if (loop) Assert.True(fork.Fighter(0).PositionX > checkpoint);
        else Assert.Equal(976, fork.Fighter(1).Health);
    }

    [Theory]
    [InlineData("ContactEpoch")] [InlineData("TerminalRequested")] [InlineData("MotionFiredTicks")]
    [InlineData("SourceVelocitySet")] [InlineData("LastHitContactEpoch")]
    public void MissingSourceInstanceFieldIsRejectedEvenIfTheDefaultWouldLookPlausible(string field)
    {
        var definition = FighterDataLoader.LoadDocument(Document("owned-c"), "owned-c").Definition;
        var sim = new BattleSimulation(new FightRoster(definition, definition));
        var state = Start(30);
        do {
            state = sim.Step(state, new FrameInput(state.Frame,
                state.Frame == 0 ? InputBits.LightPunch : 0, 0)).State;
        } while(state.Fighter(0).SourceAction == null && state.Frame < 10);
        var tree = JsonNode.Parse(BattleCheckpoint.Write(state))!;
        var fighter = tree["Fighters"]![0]!["State"]!.AsObject();
        Assert.True(fighter.Remove(field) || fighter["SourceAction"]!.AsObject().Remove(field));
        Assert.Throws<JsonException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)));
    }

    [Theory]
    [InlineData("Format", 0)] [InlineData("Format", 2)]
    [InlineData("StateVersion", 29)] [InlineData("StateVersion", 31)]
    public void UnknownVersionsAreNotSilentlyTreatedAsCurrent(string key, int value) {
        var doc = JsonNode.Parse(BattleCheckpoint.Write(Start(100)))!;
        doc[key] = value;
        Assert.Throws<NotSupportedException>(() => BattleCheckpoint.Read(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(doc)));
    }
}
