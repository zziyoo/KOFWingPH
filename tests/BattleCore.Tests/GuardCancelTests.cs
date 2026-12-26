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
        int minimumBlockstunTicks = 1, bool? forbidHeldDown = null)
    {
        JsonNode json = JsonNode.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json")))!;
        JsonNode command = JsonNode.Parse("""
            {"commandId":"GcCmd","directions":["Back"],"buttons":["LightPunch","LightKick"],
             "maxSequenceFrames":1,"buttonToleranceFrames":0,"priority":100,"bufferLifetimeFrames":2,
             "chargeHoldFrames":0,"chargeReleaseToleranceFrames":0}
            """)!;
        if (forbidHeldDown.HasValue)
        {
            command["directions"] = new JsonArray();
            // Place the fixture punch within reach of a crouching defender.
            json["moves"]![0]!["attacks"]![0]!["offsetUp"]!["numerator"] = 35;
        }
        json["commands"]!.AsArray().Add(command);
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
            if (forbidHeldDown is { } forbid)
                move["guardCancel"]!["forbidHeldDown"] = forbid;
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
        Assert.Contains(result.State.Fighter(0).RecognitionState.Buffer,
            entry => entry.Match.CommandId == "GcCmd" && !entry.Consumed);
    }

    private const InputBits Chord = InputBits.LightPunch | InputBits.LightKick;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void OrdinaryGuardCancel_HeldDownRejectsWithoutConsumingUntilReleased(int seat)
    {
        var (sim, state) = ReachOrdinaryBlockstun(seat, 1000, forbidHeldDown: true);
        int chordFrame = state.Frame;
        BattleStepResult denied = sim.Step(state, SeatInput(chordFrame, seat, InputBits.Down | Chord));
        FighterState defender = denied.State.Fighter(seat);

        Assert.Equal(1000, defender.Power);
        Assert.Equal(FighterLogicState.Blockstun, defender.LogicState);
        Assert.DoesNotContain(denied.Events, e => e.MoveId == "GuardDodge");
        Assert.Contains(defender.RecognitionState.Buffer,
            entry => entry.Match.CommandId == "GcCmd" && entry.Match.ButtonFrame == chordFrame && !entry.Consumed);

        // Ordinary blockstun still permits a live buffered chord. The buttons stay held
        // on release, so the prior recognition must be consumed and the cost paid once.
        BattleStepResult accepted = sim.Step(denied.State, SeatInput(denied.State.Frame, seat, Chord));
        AssertGuardDodgeStarted(accepted, seat, chordFrame);
        for (int i = 0; i < 3; i++)
        {
            accepted = sim.Step(accepted.State, SeatInput(accepted.State.Frame, seat, Chord));
            Assert.Equal(0, accepted.State.Fighter(seat).Power);
            Assert.DoesNotContain(accepted.Events, e => e.Type == BattleEventType.MoveStarted && e.MoveId == "GuardDodge");
        }
    }

    [Theory]
    [InlineData(0, 999)]
    [InlineData(1, 999)]
    [InlineData(0, 1000)]
    [InlineData(1, 1000)]
    public void OrdinaryGuardCancel_ReleaseDownWithFreshChord_StillRequiresMeter(int seat, int power)
    {
        var (sim, state) = ReachOrdinaryBlockstun(seat, power, forbidHeldDown: true);
        BattleStepResult result = sim.Step(state, SeatInput(state.Frame, seat, Chord));
        if (power >= 1000)
        {
            AssertGuardDodgeStarted(result, seat, state.Frame);
            return;
        }

        FighterState defender = result.State.Fighter(seat);
        Assert.Equal(power, defender.Power);
        Assert.Equal(FighterLogicState.Blockstun, defender.LogicState);
        Assert.DoesNotContain(result.Events, e => e.MoveId == "GuardDodge");
        Assert.Contains(defender.RecognitionState.Buffer,
            entry => entry.Match.CommandId == "GcCmd" && entry.Match.ButtonFrame == state.Frame && !entry.Consumed);
    }

    [Fact]
    public void OrdinaryGuardCancel_WithoutDownRestrictionStillAcceptsHeldDown()
    {
        var (sim, state) = ReachOrdinaryBlockstun(0, 1000, forbidHeldDown: false);
        AssertGuardDodgeStarted(sim.Step(state, SeatInput(state.Frame, 0, InputBits.Down | Chord)), 0, state.Frame);
    }

    private static (BattleSimulation Sim, BattleState State) ReachOrdinaryBlockstun(int seat, int power, bool forbidHeldDown)
    {
        FighterDefinition fighter = GuardCancelFighter(minimumBlockstunTicks: 0, forbidHeldDown: forbidHeldDown);
        GuardCancelDefinition guardCancel = fighter.FindMoveById("GuardDodge")!.GuardCancel!;
        Assert.False(guardCancel.AllowDuringBlockShake);
        Assert.Equal(forbidHeldDown, guardCancel.ForbidHeldDown);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0,
            [FighterState.Create(0, 1000, -30, Facing.Right) with { Power = seat == 0 ? power : 0 },
             FighterState.Create(1, 1000, 30, Facing.Left) with { Power = seat == 1 ? power : 0 }],
            BattleState.CurrentStateVersion);
        InputBits guard = InputBits.Down | (seat == 0 ? InputBits.Left : InputBits.Right);
        bool blocked = false;
        for (int frame = 0; frame < 18; frame++)
        {
            BattleStepResult step = sim.Step(state, SeatInput(frame, seat, guard,
                frame == 0 ? InputBits.LightPunch : InputBits.None));
            blocked |= step.Events.Any(e => e.Type == BattleEventType.Blocked && e.TargetFighterId == seat);
            state = step.State;
            FighterState defender = state.Fighter(seat);
            if (defender.LogicState == FighterLogicState.Blockstun && defender.HitstopRemainingFrames == 0)
            {
                Assert.True(blocked);
                Assert.True(defender.Movement.DownHeld);
                Assert.Equal(power, defender.Power);
                return (sim, state);
            }
        }

        throw new InvalidOperationException("The real attack did not reach ordinary blockstun.");
    }

    private static FrameInput SeatInput(int frame, int seat, InputBits input, InputBits opponent = InputBits.None) =>
        seat == 0 ? new(frame, input, opponent) : new(frame, opponent, input);

    private static void AssertGuardDodgeStarted(BattleStepResult result, int seat, int chordFrame)
    {
        FighterState defender = result.State.Fighter(seat);
        Assert.Equal("GuardDodge", defender.MoveId);
        Assert.Equal(0, defender.Power);
        Assert.Contains(result.Events,
            e => e.Type == BattleEventType.MoveStarted && e.MoveId == "GuardDodge" && e.SourceFighterId == seat);
        Assert.Contains(defender.RecognitionState.Buffer,
            entry => entry.Match.CommandId == "GcCmd" && entry.Match.ButtonFrame == chordFrame && entry.Consumed);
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
