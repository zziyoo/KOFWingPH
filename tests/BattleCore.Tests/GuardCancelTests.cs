using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class GuardCancelTests
{
    private static FighterDefinition Load(string path) =>
        FighterDataLoader.Load(File.ReadAllText(path), path);

    private static FighterDefinition GuardCancelFighter(bool addGuardCancel = true, bool addNormal = true,
        int minimumBlockstunTicks = 1)
    {
        JsonNode json = JsonNode.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json")))!;
        json["commands"]!.AsArray().Add(JsonNode.Parse("""
            {"commandId":"GcCmd","directions":["Back"],"buttons":["LightPunch","LightKick"],
             "maxSequenceFrames":1,"buttonToleranceFrames":0,"priority":100,"bufferLifetimeFrames":2,
             "chargeHoldFrames":0,"chargeReleaseToleranceFrames":0}
            """));
        if (addNormal && !addGuardCancel)
            json["moves"]!.AsArray().Add(JsonNode.Parse("""
                {"moveId":"NormalDodge","commandId":"GcCmd","startupFrames":1,"activeFrames":1,
                 "recoveryFrames":1,"allowedFrom":"Standing","attacks":[],"cancels":[],"projectiles":[],"throws":[]}
                """));
        if (addGuardCancel)
        {
            JsonNode move = JsonNode.Parse("""
                {"moveId":"GuardDodge","commandId":"GcCmd","startupFrames":1,"activeFrames":1,
                 "recoveryFrames":1,"allowedFrom":"Standing","attacks":[],"cancels":[],"projectiles":[],"throws":[]}
                """)!;
            move["guardCancel"] = JsonNode.Parse("""
                {"commandId":"GcCmd","powerCost":1000,"minimumBlockstunTicks":1}
                """);
            move["guardCancel"]!["minimumBlockstunTicks"] = minimumBlockstunTicks;
            json["moves"]!.AsArray().Add(move);
        }
        return FighterDataLoader.Load(json.ToJsonString());
    }

    private static BattleState BlockstunState(FighterDefinition fighter, int power, int ticks = 2)
    {
        FighterDefinition p2 = FighterDataLoader.Load(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json")));
        var state = new BattleState(0,
            new[]
            {
                FighterState.Create(0, 1000, -20, Facing.Right) with
                {
                    LogicState = FighterLogicState.Blockstun,
                    StunRemainingFrames = 20,
                    LogicStateTicks = ticks,
                    Power = power,
                },
                FighterState.Create(1, 1000, 20, Facing.Left),
            },
            BattleState.CurrentStateVersion);
        return state;
    }

    private static FrameInput GcInput(int frame = 0) =>
        new(frame, InputBits.Left | InputBits.LightPunch | InputBits.LightKick, InputBits.None);

    [Fact]
    public void GuardCancel_FromBlockstun_SpendsMeterAtomically()
    {
        FighterDefinition fighter = GuardCancelFighter();
        BattleState state = BlockstunState(fighter, 1000);
        var sim = new BattleSimulation(new FightRoster(fighter, Load(
            Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json"))));

        BattleStepResult started = sim.Step(state, GcInput());
        Assert.Equal(FighterLogicState.Startup, started.State.Fighter(0).LogicState);
        Assert.Equal("GuardDodge", started.State.Fighter(0).MoveId);
        Assert.Equal(0, started.State.Fighter(0).Power);
        Assert.Contains(started.Events, e => e.Type == BattleEventType.MoveStarted && e.MoveId == "GuardDodge");

        BattleStepResult active = sim.Step(started.State, FrameInput.Empty(1));
        Assert.Equal(FighterLogicState.Active, active.State.Fighter(0).LogicState);
        Assert.Equal(0, active.State.Fighter(0).Power);
    }

    [Fact]
    public void GuardCancel_InsufficientMeter_IsRejectedWithoutConsumption()
    {
        FighterDefinition fighter = GuardCancelFighter();
        BattleState state = BlockstunState(fighter, 999);
        var sim = new BattleSimulation(new FightRoster(fighter, Load(
            Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json"))));

        BattleStepResult result = sim.Step(state, GcInput());

        Assert.Equal(FighterLogicState.Blockstun, result.State.Fighter(0).LogicState);
        Assert.Equal(19, result.State.Fighter(0).StunRemainingFrames);
        Assert.Equal(999, result.State.Fighter(0).Power);
        Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.MoveStarted);
    }

    [Fact]
    public void GuardCancel_MinimumBlockstunTickIsEnforced()
    {
        FighterDefinition fighter = GuardCancelFighter();
        BattleState state = BlockstunState(fighter, 1000, ticks: 0);
        var sim = new BattleSimulation(new FightRoster(fighter, Load(
            Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json"))));

        BattleStepResult result = sim.Step(state, GcInput());

        Assert.Equal(FighterLogicState.Blockstun, result.State.Fighter(0).LogicState);
        Assert.Equal(1000, result.State.Fighter(0).Power);
    }

    [Fact]
    public void LegacyGuardCancelWithZeroMinimumStillWaitsOutBlockHitstop()
    {
        FighterDefinition fighter = GuardCancelFighter(minimumBlockstunTicks: 0);
        BattleState initial = BlockstunState(fighter, 1000, ticks: 0);
        var state = new BattleState(0, [initial.Fighter(0) with { HitstopRemainingFrames = 2 },
            initial.Fighter(1)], BattleState.CurrentStateVersion);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));

        BattleStepResult result = sim.Step(state, GcInput());

        Assert.Equal(FighterLogicState.Blockstun, result.State.Fighter(0).LogicState);
        Assert.Equal(1, result.State.Fighter(0).HitstopRemainingFrames);
        Assert.Equal(1000, result.State.Fighter(0).Power);
        Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.MoveStarted);
    }

    [Fact]
    public void NormalDodgeWithoutGuardCancel_DoesNotOpenFromBlockstun()
    {
        FighterDefinition fighter = GuardCancelFighter(addGuardCancel: false, addNormal: true);
        BattleState state = BlockstunState(fighter, 1000);
        var sim = new BattleSimulation(new FightRoster(fighter, Load(
            Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json"))));

        BattleStepResult result = sim.Step(state, GcInput());

        Assert.Equal(FighterLogicState.Blockstun, result.State.Fighter(0).LogicState);
        Assert.Equal(1000, result.State.Fighter(0).Power);
    }

    [Fact]
    public void RuntimeProfile_LoadsDedicatedGuardCancelMoves()
    {
        string root = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string path = Path.Combine(root, "data", "characters", "terry98-mvp-d-default",
            "default.fighter.json");
        FighterDefinition fighter = FighterDataLoader.Load(File.ReadAllText(path), path);

        foreach ((string moveId, string command, string normal) in new[]
                 {
                     ("TerryGuardCancelForward700", "DodgeForward", "TerryDodgeForward700"),
                     ("TerryGuardCancelBack710", "DodgeBack", "TerryDodgeBack710"),
                     ("TerryGuardCancelBlowback255", "GroundBlowback", "TerryGroundBlowback250"),
                 })
        {
            MoveDefinition gc = fighter.FindMoveById(moveId)!;
            Assert.Equal(command, gc.CommandId);
            Assert.Equal(1000, gc.GuardCancel!.PowerCost);
            Assert.True(gc.GuardCancel.MinimumBlockstunTicks >= 1);
            Assert.Contains(fighter.FindMoves(command), m => m.MoveId == normal);
        }
    }

    [Fact]
    public void GuardCancelMove_DoesNotStartFromStanding()
    {
        FighterDefinition fighter = GuardCancelFighter(addGuardCancel: true, addNormal: false);
        FighterDefinition p2 = Load(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json"));
        var state = new BattleState(0,
            new[]
            {
                FighterState.Create(0, 1000, -20, Facing.Right) with { Power = 1000 },
                FighterState.Create(1, 1000, 20, Facing.Left),
            },
            BattleState.CurrentStateVersion);
        var sim = new BattleSimulation(new FightRoster(fighter, p2));

        BattleStepResult result = sim.Step(state, GcInput());

        Assert.Equal(FighterLogicState.Standing, result.State.Fighter(0).LogicState);
        Assert.Equal(1000, result.State.Fighter(0).Power);
        Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.MoveStarted);
    }
}
