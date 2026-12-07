using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class AirAttackTests
{
    private const string AirMove = "AirPunch600";

    private static FighterDefinition Definition()
    {
        var commands = new[]
        {
            new CommandDefinition("AirA", Array.Empty<CommandDirection>(), InputBits.LightPunch,
                bufferLifetimeFrames: 2, priority: 4),
            new CommandDefinition("5A", Array.Empty<CommandDirection>(), InputBits.LightPunch,
                bufferLifetimeFrames: 2, priority: 2),
        };
        var moves = new[]
        {
            new MoveDefinition(AirMove, "AirA", 2, 2, 1, MoveAllowedStates.Airborne,
                attacks: new[]
                {
                    new AttackDefinition(FixedPoint.FromInt(40), FixedPoint.FromInt(65),
                        FixedPoint.FromInt(24), FixedPoint.FromInt(12), 0, 1,
                        damage: 7, hitstunFrames: 9, blockstunFrames: 8,
                        hitstopByOutcome: new(new(2, 4), new(3, 1))),
                }),
            new MoveDefinition("GroundPunch200", "5A", 3, 4, 5, MoveAllowedStates.GroundIdle),
        };
        return new FighterDefinition("AirTester", commands, moves);
    }

    private static BattleState Start()
    {
        FighterDefinition definition = Definition();
        return new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -80, Facing.Right),
            FighterState.Create(1, 1000, 80, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
    }

    private static BattleStepResult Step(BattleSimulation sim, BattleState state, InputBits p1) =>
        sim.Step(state, new FrameInput(state.Frame, p1, InputBits.None));

    [Fact]
    public void AirPunch_StartsInAir_IsActiveOnce_ThenLandsWithFiveFrameRecovery()
    {
        FighterDefinition definition = Definition();
        var sim = new BattleSimulation(new FightRoster(definition, definition));
        BattleState state = Start();
        state = Step(sim, state, InputBits.Up).State;
        for (int frame = 1; frame <= 3; frame++)
            state = Step(sim, state, InputBits.None).State;
        Assert.Equal(FighterLogicState.Airborne, state.Fighter(0).LogicState);

        state = Step(sim, state, InputBits.LightPunch).State;
        Assert.Equal(FighterLogicState.AirAttack, state.Fighter(0).LogicState);
        Assert.Equal(AirMove, state.Fighter(0).MoveId);
        Assert.True(state.Fighter(0).AirAttackUsed);
        Assert.Empty(FighterBoxes.GetActiveHitboxes(state.Fighter(0), definition));

        state = Step(sim, state, InputBits.None).State;
        Assert.Equal(FighterLogicState.AirAttack, state.Fighter(0).LogicState);
        state = Step(sim, state, InputBits.None).State;
        Assert.Equal(FighterLogicState.AirAttack, state.Fighter(0).LogicState);
        Assert.Single(FighterBoxes.GetActiveHitboxes(state.Fighter(0), definition));

        int guard = 0;
        while (state.Fighter(0).LogicState == FighterLogicState.AirAttack && guard++ < 30)
            state = Step(sim, state, InputBits.None).State;
        Assert.Equal(FighterLogicState.Landing, state.Fighter(0).LogicState);
        Assert.Equal(5, state.Fighter(0).StunRemainingFrames);
        Assert.Null(state.Fighter(0).MoveId);

        for (int frame = 0; frame < 4; frame++)
        {
            state = Step(sim, state, InputBits.None).State;
            Assert.Equal(FighterLogicState.Landing, state.Fighter(0).LogicState);
        }
        state = Step(sim, state, InputBits.None).State;
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
        Assert.False(state.Fighter(0).AirAttackUsed);
    }

    [Fact]
    public void SecondAirAttack_IsRejectedUntilLanding()
    {
        FighterDefinition definition = Definition();
        var sim = new BattleSimulation(new FightRoster(definition, definition));
        BattleState state = Start();
        state = Step(sim, state, InputBits.Up).State;
        for (int frame = 1; frame <= 3; frame++)
            state = Step(sim, state, InputBits.None).State;
        state = Step(sim, state, InputBits.LightPunch).State;
        int startInstance = state.Fighter(0).MoveStartedFrame;
        for (int frame = 0; frame < 6; frame++)
            state = Step(sim, state, InputBits.LightPunch).State;
        Assert.Equal(startInstance, state.Fighter(0).MoveStartedFrame);
        Assert.Equal(AirMove, state.Fighter(0).MoveId);
    }

    [Fact]
    public void AirAttackPhase_ResolvesOriginalAirClip_NotJumpOverride()
    {
        const string json = """
        {"schemaVersion":1,"visualId":"AirTester",
         "clips":{"jump":{"action":41,"loop":false},"air_punch":{"action":600,"clock":"move","loop":false}},
         "moves":{"AirPunch600":{"Startup":"air_punch","Active":"air_punch","Recovery":"air_punch"}},
         "states":{"AirAttack":"jump"}}
        """;
        SpriteBinding binding = SpriteBinding.Parse(json, "AirTester");
        Assert.Equal("air_punch", binding.ResolveClip("jump", "AirPunch600", "AirAttack"));
        Assert.Equal("jump", binding.ResolveClip("jump", null, "AirAttack"));
    }

    [Fact]
    public void PlayerPushWindow_ValidatesAndExposesMoveTick()
    {
        var dodge = new MoveDefinition("Dodge", "D", 8, 17, 8, MoveAllowedStates.GroundIdle,
            playerPushOffFromFrame: 1);
        Assert.Equal(1, dodge.PlayerPushOffFromFrame);
        Assert.Equal(-1, new MoveDefinition("Plain", "P", 3, 2, 6).PlayerPushOffFromFrame);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MoveDefinition(
            "Bad", "B", 8, 17, 8, MoveAllowedStates.GroundIdle, playerPushOffFromFrame: 33));
    }
}
