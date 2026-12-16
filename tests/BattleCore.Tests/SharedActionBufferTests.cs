using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class SharedActionBufferTests
{
    [Theory]
    [InlineData(2, 0, true)]
    [InlineData(2, 11, true)]
    [InlineData(2, 12, false)]
    [InlineData(1, 1, true)]
    [InlineData(1, 2, false)]
    public void V2KeepsOrdinaryRecognitionForElevenSubsequentTicksButV1KeepsItsAuthoredWindow(
        int schema, int wait, bool expect)
    {
        FighterDefinition f = Define(schema);
        var outcomes = RunLocked(new FightRoster(f, f), wait);
        Assert.Equal(expect, outcomes.Count > 0);
        if (expect) Assert.Equal(100 + wait, Assert.Single(outcomes));
    }

    [Theory]
    [InlineData(2, 3, 3, true)]
    [InlineData(2, 3, 4, false)]
    [InlineData(2, 12, 12, true)]
    [InlineData(2, 12, 13, false)]
    [InlineData(2, 0, 0, true)]
    [InlineData(2, 0, 1, false)]
    [InlineData(1, 0, 1, true)]
    public void UserOverridesAreInclusiveAndZeroOnlyAppliesToStandardFighters(
        int schema, int userFrames, int wait, bool expect)
    {
        var f = Define(schema);
        var result = RunLocked(new FightRoster(f, f, userFrames), wait);
        Assert.Equal(expect, result.Count > 0);
        if (expect) Assert.Equal(100 + wait, Assert.Single(result));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(11, true)]
    public void ZeroOptsOutOfCutInRetentionButPositiveWindowsStillRetainOneRealAction(int userFrames, bool expect)
    {
        var doc = BurstBlueprint();
        var f = FighterDataLoader.Load(doc.ToJsonString());
        var sim = new BattleSimulation(new FightRoster(f, f, userFrames));
        BattleState state = Fresh();
        var starts = new List<BattleEvent>();
        for (int t = 0; t < 33; t++)
        {
            var step = sim.Step(state, new FrameInput(state.Frame, t == 0 ? Abc : InputBits.None,
                t == 1 ? InputBits.LightPunch : InputBits.None));
            state = step.State;
            starts.AddRange(step.Events.Where(e => e.Type == BattleEventType.MoveStarted));
        }
        Assert.Equal(100, Assert.Single(starts, e => e.MoveId == "PracticeBurst").Frame);
        var responses = starts.Where(e => e.SourceFighterId == 1).ToArray();
        if (expect) Assert.Equal(109, Assert.Single(responses).Frame);
        else Assert.Empty(responses);
    }

    [Fact]
    public void ZeroKeepsTheMotionDirectionsAcrossCutInThenTheFreshThawButtonStartsIt()
    {
        var doc = BurstBlueprint();
        doc["commands"]![0]!["directions"] = JsonNode.Parse("""["Down","DownForward","Forward"]""");
        FighterDefinition f = FighterDataLoader.Load(doc.ToJsonString());
        var sim = new BattleSimulation(new FightRoster(f, f, 0));
        BattleState state = Fresh();
        var starts = new List<int>();
        for (int t = 0; t < 16; t++)
        {
            InputBits other = t switch
            {
                2 => InputBits.Down, 3 or 4 or 5 or 6 or 7 or 8 => InputBits.Down | InputBits.Left,
                9 => InputBits.Left | InputBits.LightPunch, _ => InputBits.None,
            };
            var step = sim.Step(state, new FrameInput(state.Frame, t == 0 ? Abc : InputBits.None, other));
            state = step.State;
            starts.AddRange(step.Events.Where(e => e.Type == BattleEventType.MoveStarted &&
                e.SourceFighterId == 1).Select(e => e.Frame));
        }
        Assert.Equal(109, Assert.Single(starts));
    }

    [Fact]
    public void AShortOrDisabledQueueDoesNotTurnTheSameRollingChordIntoNewRecognitions()
    {
        var chord = new CommandDefinition("Roll", Array.Empty<CommandDirection>(), Abc,
            bufferLifetimeFrames: 0, rollingChordFrames: 4);
        RecognitionState state = RecognitionState.Empty;
        for (int t = 0; t < 6; t++)
        {
            state = state.Advance(t == 0 ? Abc : InputBits.None, Facing.Right, t,
                0, new[] { chord }, useCommandPriority: true, actionBufferFrames: 0);
            Assert.Equal(0, state.Last!.RecognizedFrame);
            if (t == 0)
                Assert.Contains(state.Buffer, r => !r.Consumed);
            else
                Assert.DoesNotContain(state.Buffer, r => !r.Consumed);
        }
    }

    [Fact]
    public void NewQueueDoesNotOverrideTheExistingMaxResourceGate()
    {
        JsonObject doc = Blueprint(2);
        doc["moves"]![0]!["requiresMaxMode"] = true;
        FighterDefinition f = FighterDataLoader.Load(doc.ToJsonString());
        Assert.Empty(RunLocked(new FightRoster(f, f), 6));
    }

    private const InputBits Abc = InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch;

    private static BattleState Fresh() => new(100, new[] {
        FighterState.Create(0, 1000, -80, Facing.Right) with { Power = 2000 },
        FighterState.Create(1, 1000, 80, Facing.Left) with { Power = 2000 },
    }, BattleState.CurrentStateVersion);

    private static JsonObject BurstBlueprint()
    {
        JsonObject doc = Blueprint(2);
        doc["commands"]!.AsArray().Add(JsonNode.Parse("""
            {"commandId":"BurstChord","directions":[],"buttons":["LightPunch","LightKick","HeavyPunch"],
             "exactButtons":true,"maxSequenceFrames":1,"buttonToleranceFrames":0,"priority":20,
             "bufferLifetimeFrames":2,"chargeHoldFrames":0,"chargeReleaseToleranceFrames":0}
            """));
        doc["moves"]!.AsArray().Add(JsonNode.Parse("""
            {"moveId":"PracticeBurst","commandId":"BurstChord","startupFrames":6,"activeFrames":14,"recoveryFrames":7,
             "allowedFrom":"GroundIdle","attacks":[],"cancels":[],"throws":[],"projectiles":[],
             "maxMode":{"powerCost":1000,"powerCostFrame":6,"durationFrames":1200}}
            """));
        return doc;
    }

    private static IReadOnlyList<int> RunLocked(FightRoster roster, int wait)
    {
        var sim = new BattleSimulation(roster);
        FighterState p1 = FighterState.Create(0, 1000, -80, Facing.Right);
        if (wait > 0)
            p1 = p1 with { LogicState = FighterLogicState.Hitstun, StunRemainingFrames = wait + 1 };
        BattleState state = new(100, new[] { p1, FighterState.Create(1, 1000, 80, Facing.Left) },
            BattleState.CurrentStateVersion);
        List<int> starts = new();
        for (int t = 0; t < wait + 4; t++)
        {
            var step = sim.Step(state, new FrameInput(state.Frame, t == 0 ? InputBits.LightPunch : InputBits.None, InputBits.None));
            state = step.State;
            starts.AddRange(step.Events.Where(e => e.Type == BattleEventType.MoveStarted).Select(e => e.Frame));
        }
        return starts;
    }

    private static JsonObject Blueprint(int schema)
    {
        string template = Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json");
        var source = JsonNode.Parse(File.ReadAllText(template))!.AsObject();
        source["schemaVersion"] = schema;
        source["fighterId"] = "ActionBufferSampler";
        source["displayName"] = "ActionBufferSampler";
        source["useCommandPriority"] = true;
        source["commands"] = JsonNode.Parse("""
            [{"commandId":"Tap","directions":[],"buttons":["LightPunch"],"maxSequenceFrames":8,
              "buttonToleranceFrames":0,"priority":3,"bufferLifetimeFrames":1,
              "chargeHoldFrames":0,"chargeReleaseToleranceFrames":0}]
            """);
        source["moves"] = JsonNode.Parse("""
            [{"moveId":"PracticeTap","commandId":"Tap","startupFrames":2,"activeFrames":2,"recoveryFrames":4,
              "allowedFrom":"Standing","attacks":[],"cancels":[],"throws":[],"projectiles":[]}]
            """);
        // This fixture explicitly opts into the maximum, letting the player ceiling exercise 0..12.
        if (schema == 2) source["moves"]![0]!["actionBufferFrames"] = 12;
        return source;
    }

    private static FighterDefinition Define(int schema) => FighterDataLoader.Load(Blueprint(schema).ToJsonString());
}
