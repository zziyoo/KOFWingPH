using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class StandardMaxActivationProfileTests
{
    private const InputBits Abc = InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch;

    [Theory]
    [InlineData(1, null, 0)]
    [InlineData(1, 4, 4)]
    [InlineData(2, null, 9)]
    [InlineData(2, 0, 0)]
    [InlineData(2, 4, 4)]
    [InlineData(2, 12, 12)]
    public void MaxWindowDefaultsBySchemaAndHonorsExplicitOverrides(int schema, int? configured, int expected)
    {
        FighterDefinition fighter = Load("ClockworkDuelist", "TwilightDrive", schema, configured);
        var activation = fighter.FindMoveById("TwilightDrive")!.MaxMode!;
        Assert.Equal(expected, activation.ActivationEffectFrames);
        Assert.Equal(expected == 0 ? 6 : Math.Min(expected, 6), activation.EffectivePowerCostFrame);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void IndependentlyNamedActorsShareNineTicksOfFreezeAndAllImmunity(int seat)
    {
        var roster = new FightRoster(
            Load("ClockworkDuelist", "TwilightDrive", 2),
            Load("MirageBoxer", "AzureCharge", 2));
        var sim = new BattleSimulation(roster);
        BattleState state = new(100, new[] {
            FighterState.Create(0, 1000, -45, Facing.Right) with { Power = 2000 },
            FighterState.Create(1, 1000, 45, Facing.Left) with { Power = 2000 },
        }, BattleState.CurrentStateVersion, roundTimerRemainingFrames: 20);
        for (int tick = 0; tick <= 9; tick++)
        {
            InputBits chord = tick == 0 ? Abc : InputBits.None;
            InputBits forward = (seat == 0 ? InputBits.Left : InputBits.Right);
            state = sim.Step(state, new FrameInput(state.Frame, seat == 0 ? chord : forward,
                seat == 1 ? chord : forward)).State;
            FighterState actor = state.Fighter(seat);
            Assert.Equal(seat == 0 ? "TwilightDrive" : "AzureCharge", actor.MoveId);
            Assert.Equal(tick, actor.MoveElapsedFrames);
            Assert.Equal(tick < 9 ? 20 : 19, state.RoundTimerRemainingFrames);
            Assert.Equal(tick < 9, BattleSimulation.IsMaxActivationScreenFrozen(roster, state));
            foreach (HitImmunity kind in new[] { HitImmunity.Strike, HitImmunity.Projectile, HitImmunity.Throw })
                Assert.Equal(tick < 9, BattleSimulation.IsMoveInvulnerable(roster.Fighter(seat), actor, kind));
            Assert.Equal(tick < 6 ? 2000 : 1000, actor.Power);
        }
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(2, 0)]
    public void LegacyOrExplicitZeroDoesNotFreezeEvenWhenActivatedOrUseAnyDefaultImmunity(int schema, int? configured)
    {
        var f = Load("WorkshopLegacy", "FlashlessCharge", schema, configured);
        var roster = new FightRoster(f, f);
        var sim = new BattleSimulation(roster);
        BattleState init = new(100, new[] {
            FighterState.Create(0, 1000, -45, Facing.Right) with { Power = 1000 },
            FighterState.Create(1, 1000, 45, Facing.Left),
        }, BattleState.CurrentStateVersion, roundTimerRemainingFrames: 20);
        var state = sim.Step(init, new FrameInput(init.Frame, Abc, InputBits.Left)).State;
        Assert.Equal("FlashlessCharge", state.Fighter(0).MoveId);
        Assert.False(BattleSimulation.IsMaxActivationScreenFrozen(roster,state));
        Assert.False(BattleSimulation.IsMoveInvulnerable(f,state.Fighter(0),HitImmunity.All));
        Assert.Equal(19,state.RoundTimerRemainingFrames);
        Assert.True(state.Fighter(1).PositionX < init.Fighter(1).PositionX);
    }

    [Fact]
    public void ProgrammaticallyAuthoredNewActivationUsesTheSameDefault()
    {
        var activation = new MaxModeDefinition(1000, 6, 1200);
        Assert.Equal(9, activation.ActivationEffectFrames);
    }

    [Theory]
    [InlineData(null, SuperTier.None)]
    [InlineData("None", SuperTier.None)]
    [InlineData("Normal", SuperTier.Normal)]
    [InlineData("Max", SuperTier.Max)]
    [InlineData("Potential", SuperTier.Potential)]
    public void AnUnfamiliarMoveHasOnlyItsAuthoredVisualTier(string? authored, SuperTier expected)
    {
        JsonObject document = Document("FoundryGuest", "UnfamiliarMove", 2);
        var move = document["moves"]![0]!.AsObject();
        move.Remove("maxMode");
        if (authored is not null)
            move["superTier"] = authored;
        var definition = FighterDataLoader.Load(document.ToJsonString());
        Assert.Equal(expected, definition.FindMoveById("UnfamiliarMove")!.SuperTier);
    }

    [Theory]
    [InlineData("potential")]
    [InlineData("1")]
    [InlineData("Future")]
    public void UnknownOrNumericSuperTierIsAnExplicitDataError(string authored)
    {
        JsonObject document = Document("FoundryGuest", "UnfamiliarMove", 2);
        var move = document["moves"]![0]!.AsObject();
        move.Remove("maxMode");
        move["superTier"] = authored;
        Assert.Contains("moves[0].superTier", Assert.Throws<FighterDataException>(
            () => FighterDataLoader.Load(document.ToJsonString())).Message);
    }

    internal static FighterDefinition Load(string fighter, string activation, int schema, int? frames = null) =>
        FighterDataLoader.Load(Document(fighter, activation, schema, frames).ToJsonString(), fighter);

    private static JsonObject Document(string fighter, string activation, int schema, int? frames = null)
    {
        string template = Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json");
        var source = JsonNode.Parse(File.ReadAllText(template))!.AsObject();
        source["schemaVersion"] = schema;
        source["fighterId"] = fighter;
        source["displayName"] = fighter;
        source["commands"] = JsonNode.Parse("""
            [{"commandId":"ChargeChord","directions":[],"buttons":["LightPunch","LightKick","HeavyPunch"],
              "maxSequenceFrames":1,"buttonToleranceFrames":0,"priority":20,"bufferLifetimeFrames":4,
              "chargeHoldFrames":0,"chargeReleaseToleranceFrames":0}]
            """);
        source["moves"] = JsonNode.Parse("""
            [{"moveId":"placeholder","commandId":"ChargeChord","startupFrames":6,"activeFrames":14,
              "recoveryFrames":7,"allowedFrom":"GroundIdle","attacks":[],"cancels":[],"throws":[],"projectiles":[],
              "maxMode":{"powerCost":1000,"powerCostFrame":6,"durationFrames":1200}}]
            """);
        JsonNode move = source["moves"]![0]!;
        move["moveId"] = activation;
        if (frames.HasValue)
            move["maxMode"]!["activationEffectFrames"] = frames.Value;
        return source;
    }
}
