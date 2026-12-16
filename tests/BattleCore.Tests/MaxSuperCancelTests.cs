using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class MaxSuperCancelTests
{
    private const string Knuckle = "TerryBackKnuckle300";
    private const string Upper = "TerryRisingUpper310";
    private const string Buster = "TerryMaxBusterWolf3250";
    private const string HighAngle = "TerryMaxHighAngleGeyser3150";

    private static FighterDefinition Profile(bool mode2)
    {
        var name = mode2 ? "mode2" : "default";
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "data", "characters", $"terry98-mvp-d-{name}", $"{name}.fighter.json"));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    public static IEnumerable<object[]> CancelCases()
    {
        foreach (bool mode2 in new[] { false, true })
        foreach (string starter in new[] { Knuckle, Upper })
        foreach (bool guard in new[] { false, true })
        foreach (var (button, target) in new[]
        {
            (InputBits.LightPunch, Buster), (InputBits.HeavyPunch, Buster),
            (InputBits.LightKick, HighAngle), (InputBits.HeavyKick, HighAngle),
        })
            yield return new object[] { mode2, starter, guard, button, target };
    }

    [Theory]
    [MemberData(nameof(CancelCases))]
    public void SpecialCancelsIntoMaxOnFirstAvailableTick(bool mode2, string starter, bool guard,
        InputBits button, string target)
    {
        FighterDefinition fighter = Profile(mode2);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -25, Facing.Right) with { Power = 3000, MaxModeRemainingFrames = 1200 },
            FighterState.Create(1, 1000, 25, Facing.Left),
        }, BattleState.CurrentStateVersion);
        void Step(InputBits input) => state = sim.Step(state, new FrameInput(state.Frame, input,
            guard ? InputBits.Right | InputBits.Down : InputBits.None)).State;

        var direction = starter == Knuckle ? InputBits.Right : InputBits.Down | InputBits.Right;
        Step(direction);
        Step(direction | (starter == Knuckle ? InputBits.LightPunch : InputBits.HeavyPunch));
        Step(direction);
        Step(direction);
        for (int i = 0; i < 32 && state.Fighter(0).HitstopRemainingFrames == 0; ++i)
            Step(InputBits.None);
        var contact = state.Fighter(0);
        Assert.Equal(starter, contact.MoveId);
        Assert.True((guard ? contact.BlockConfirmFrame : contact.HitConfirmFrame) >= 0);
        // Recognize the super during real hitstop, before the starter can finish naturally.
        Assert.True(contact.HitstopRemainingFrames >= 6);
        foreach (var bits in new[] { InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right,
                     InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right | button })
            Step(bits);
        while (state.Fighter(0).HitstopRemainingFrames > 0)
            Step(InputBits.None);
        var before = state.Fighter(0);
        Assert.Equal(starter, before.MoveId);
        Assert.True(before.MoveElapsedFrames < fighter.FindMoveById(starter)!.TotalFrames - 1);
        Step(InputBits.None);
        var after = state.Fighter(0);
        Assert.Equal(target, after.MoveId);
        Assert.Equal(0, after.MoveElapsedFrames);
        Assert.Equal(before.Power - 1000, after.Power);
        Assert.Equal(0, after.MaxModeRemainingFrames);
        Assert.True(state.SuperPause.IsActive);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MaxAliasStillRequiresContactMeterModeAndWindow(bool priority)
    {
        // The primary command is a distinct entry: the alias is not valid outside MAX,
        // even if the full price of the primary command is available.
        var fighter = new FighterDefinition("test", new[]
        {
            new CommandDefinition("source", Array.Empty<CommandDirection>(), InputBits.HeavyPunch),
            new CommandDefinition("single", Array.Empty<CommandDirection>(), InputBits.LightPunch),
            new CommandDefinition("double", Array.Empty<CommandDirection>(), InputBits.LightPunch | InputBits.HeavyPunch),
        }, new[]
        {
            new MoveDefinition("starter", "source", 1, 5, 3, cancels: new[]
            {
                new CancelDefinition("max", 1, 3, requiresHitConfirm: true),
            }),
            new MoveDefinition("normal", "single", 1, 1, 1, requiresNoMaxMode: true),
            new MoveDefinition("max", "double", 1, 1, 1, powerCost: 3000, powerCostInMaxMode: 1000,
                maxModeCommandIds: new[] { "single" }),
        }, useCommandPriority: priority);
        var input = RecognitionState.Empty.Advance(InputBits.LightPunch, Facing.Right, 3, 0,
            fighter.Commands, useCommandPriority: priority);
        FighterActionTick Tick(int power = 1000, int max = 1, int hit = 1, int elapsed = 3) =>
            FighterStateMachine.Tick(FighterLogicState.Active, "starter", 3,
                DirectionResolver.Resolve(InputBits.LightPunch, Facing.Right), input, fighter, frame: 3,
                moveStartedFrame: 0, hitConfirmFrame: hit, moveElapsedFrames: elapsed,
                power: power, maxModeRemainingFrames: max);

        Assert.Equal("starter", Tick(power: 999).MoveId);
        Assert.Equal("starter", Tick(power: 3000, max: 0).MoveId);
        Assert.Equal("starter", Tick(hit: -1).MoveId);
        Assert.Equal("starter", Tick(hit: 3).MoveId);
        Assert.Equal("starter", Tick(elapsed: 4).MoveId);
        Assert.Equal("max", Tick().MoveId);
    }
}
