using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class SuperPauseInputTests
{
    private static readonly InputBits AB = InputBits.LightPunch | InputBits.LightKick;
    private static readonly InputBits ABC = AB | InputBits.HeavyPunch;

    private static FighterDefinition Profile(bool mode2, string queued = "TerryDodgeForward700N")
    {
        var mode = mode2 ? "mode2" : "default";
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "data", "characters", $"terry98-mvp-d-{mode}", $"{mode}.fighter.json"));
        return QueuedMoveFixture.Load(path, queued);
    }

    public static IEnumerable<object[]> Cases()
    {
        foreach (var (seat, mode2) in new[] { (0, false), (1, true) })
        {
            yield return new object[] { seat, mode2, "tap", "TerryStandLightPunch200", 0 };
            yield return new object[] { seat, mode2, "roll", "TerryDodgeForward700N", 0 };
            yield return new object[] { seat, mode2, "max", "TerryMaxActivate750", 0 };
            yield return new object[] { seat, mode2, "geyser", "TerryPowerGeyserStrong3010", 0 };
            yield return new object[] { seat, mode2, "buster", "TerryPowerBusterWolf3200", 0 };
            yield return new object[] { seat, mode2, "buster", "TerryMaxBusterWolf3250", 900 };
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void FreshInputsDuringFlashStartOnlyWhenThawed(int seat, bool mode2, string type,
        string expected, int max)
    {
        FighterDefinition fighter = Profile(mode2, expected);
        var simulation = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Frozen(seat, power: 3000, max: max);
        InputBits f = seat == 0 ? InputBits.Right : InputBits.Left;
        InputBits b = seat == 0 ? InputBits.Left : InputBits.Right;
        var d = InputBits.Down;
        var c = InputBits.HeavyPunch;
        InputBits[] taps = type switch
        {
            "roll" => [AB],
            "max" => [ABC],
            "geyser" => [d, b, f | c],
            "buster" => [d, d | f, f, d, d | f, f | c],
            _ => [InputBits.LightPunch],
        };

        for (int i = 0; i < 28; i++)
        {
            state = Step(simulation, state, seat, i < taps.Length ? taps[i] : InputBits.None);
            Assert.Null(state.Fighter(seat).MoveId);
            Assert.Equal(3000, state.Fighter(seat).Power);
            Assert.Equal(seat == 0 ? -200 : 200, state.Fighter(seat).PositionX.ToDouble());
        }

        Assert.False(state.SuperPause.IsActive);
        BattleState after = Step(simulation, state, seat, InputBits.None);
        Assert.Equal(expected, after.Fighter(seat).MoveId);
        Assert.Equal(0, after.Fighter(seat).MoveElapsedFrames);
        Assert.Equal(state.Frame, after.Fighter(seat).MoveStartedFrame);
        Assert.Equal(type is "geyser" or "buster" ? 2000 : 3000, after.Fighter(seat).Power);
        Assert.Equal(after.Fighter(seat), Step(simulation, state, seat, InputBits.None).Fighter(seat));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BufferDoesNotRenewHeldOldEdgesOrOutlastTheNormalPostThawWindow(bool holdBeforeFlash)
    {
        FighterDefinition fighter = Profile(false);
        var simulation = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Frozen(0, stun: holdBeforeFlash ? 0 : ActionBufferOptions.DefaultFrames + 2);
        if (holdBeforeFlash)
        {
            var p1 = state.Fighter(0);
            var original = p1.RecognitionState;
            for (int i = 0; i <= 4; i++)
                original = original.Advance(AB, Facing.Right, i, 0, fighter.Commands,
                    useCommandPriority: true);
            Assert.Contains(original.Buffer, r => r.Match.CommandId == "DodgeNeutral" && !r.Consumed);
            // A result recognized before the flash must age normally, even if the raw button stays held.
            state = new BattleState(5, new[] { p1 with { Recognition = original }, state.Fighter(1) },
                BattleState.CurrentStateVersion, superPause: state.SuperPause);
        }
        for (int i = 0; i < 28; i++)
            state = Step(simulation, state, 0, i == 0 || holdBeforeFlash ? AB : InputBits.None);

        for (int i = 0; i < 14; i++)
        {
            state = Step(simulation, state, 0, holdBeforeFlash ? AB : InputBits.None);
            Assert.Null(state.Fighter(0).MoveId);
        }

        state = Step(simulation, state, 0, InputBits.None);
        state = Step(simulation, state, 0, AB);
        for (int i = 0; i < 4; i++)
            state = Step(simulation, state, 0, InputBits.None);
        Assert.Equal("TerryDodgeForward700N", state.Fighter(0).MoveId);
    }

    [Fact]
    public void InitiatorCanAlsoBufferIfItsMovetimeHasRunOut()
    {
        const string roll = "TerryDodgeForward700N";
        FighterDefinition fighter = Profile(false);
        var simulation = new BattleSimulation(new FightRoster(fighter, fighter));
        // Same core freeze branch for the initiator once its own MoveTime is exhausted.
        var state = Frozen(0, initiatorIsFrozen: true);
        for (int i = 0; i < 28; i++)
        {
            var input = i == 0 ? AB : InputBits.None;
            state = simulation.Step(state, new FrameInput(state.Frame, input, input)).State;
            Assert.All(state.Fighters, f => Assert.Null(f.MoveId));
        }
        state = Step(simulation, state, 0, InputBits.None);
        Assert.All(state.Fighters, f => Assert.Equal(roll, f.MoveId));
    }

    [Fact]
    public void FlashInputWaitsForRemainingHitstopWithoutSkippingIt()
    {
        FighterDefinition fighter = Profile(false);
        var simulation = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = Frozen(0, hitstop: 6);
        for (int i = 0; i < 28; i++)
            state = Step(simulation, state, 0, i == 0 ? AB : InputBits.None);

        Assert.False(state.SuperPause.IsActive);
        Assert.Equal(6, state.Fighter(0).HitstopRemainingFrames);
        for (int i = 0; i < 6; i++)
        {
            state = Step(simulation, state, 0, InputBits.None);
            Assert.Null(state.Fighter(0).MoveId);
        }

        state = Step(simulation, state, 0, InputBits.None);
        Assert.Equal("TerryDodgeForward700N", state.Fighter(0).MoveId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LastFrozenTickCanQueueAZeroLifetimeButtonWithoutRetimingItsPress(bool priority)
    {
        var command = new CommandDefinition("A", Array.Empty<CommandDirection>(), InputBits.LightPunch,
            bufferLifetimeFrames: 0);
        var fighter = new FighterDefinition("ZeroBuffer", new[] { command },
            new[] { new MoveDefinition("A", "A", 2, 1, 1, MoveAllowedStates.GroundIdle) },
            useCommandPriority: priority);
        var simulation = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = Frozen(0);
        for (int i = 0; i < 28; i++)
            state = Step(simulation, state, 0, i == 27 ? InputBits.LightPunch : InputBits.None);

        Assert.Equal(27, state.Fighter(0).RecognitionState.Last?.ButtonFrame);
        Assert.Null(state.Fighter(0).MoveId);
        state = Step(simulation, state, 0, InputBits.None);
        Assert.Equal("A", state.Fighter(0).MoveId);
        Assert.Equal(27, state.Fighter(0).RecognitionState.Last?.ButtonFrame);
    }

    private static BattleState Frozen(int seat, int power = 0, int max = 0, int stun = 0,
        bool initiatorIsFrozen = false, int hitstop = 0)
    {
        var players = new[]
        {
            FighterState.Create(0, 1000, -200, Facing.Right),
            FighterState.Create(1, 1000, 200, Facing.Left),
        };
        players[seat] = players[seat] with
        {
            Power = power,
            MaxModeRemainingFrames = max,
            LogicState = stun == 0 ? FighterLogicState.Standing : FighterLogicState.Hitstun,
            StunRemainingFrames = stun,
            HitstopRemainingFrames = hitstop,
        };
        return new BattleState(0, players, BattleState.CurrentStateVersion,
            superPause: initiatorIsFrozen ? new SuperPauseState(seat, 28, 0) : new SuperPauseState(1 - seat, 28, 28));
    }

    private static BattleState Step(BattleSimulation simulation, BattleState state, int seat, InputBits bits) =>
        simulation.Step(state, new FrameInput(state.Frame, seat == 0 ? bits : InputBits.None,
            seat == 1 ? bits : InputBits.None)).State;
}

