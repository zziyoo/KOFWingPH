using System.IO;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>E5 实机反馈回归：246 过渡方向、物理 ABC 组合与快捷键不回退。</summary>
public sealed class E5PlayerFeedbackTests
{
    public static TheoryData<string> Profiles => new()
    {
        Path.Combine("data", "characters", "terry98-mvp-d-default", "default.fighter.json"),
        Path.Combine("data", "characters", "terry98-mvp-d-mode2", "mode2.fighter.json"),
    };

    private static string Root => Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..");

    private static FighterDefinition Load(string relative)
    {
        string path = Path.GetFullPath(Path.Combine(Root, relative));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    private static BattleState P1With(FighterDefinition fighter, int power = 3000, int max = 0) => new(0, new[]
    {
        FighterState.Create(0, 1000, -120, Facing.Right) with
        {
            Power = power, MaxModeRemainingFrames = max,
        },
        FighterState.Create(1, 1000, 120, Facing.Left),
    }, BattleState.CurrentStateVersion);

    [Theory]
    [MemberData(nameof(Profiles))]
    public void Simplified246_ToleratesBackDownTransition(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        foreach ((InputBits button, string moveId) in new[]
                 {
                     (InputBits.LightPunch, "TerryPowerGeyserWeak3000"),
                     (InputBits.HeavyPunch, "TerryPowerGeyserStrong3010"),
                 })
        {
            BattleState state = P1With(fighter);
            InputBits[] input =
            {
                InputBits.Down,
                InputBits.Down | InputBits.Left, // 2 → 4 之间的过渡方向↙
                InputBits.Left,
                InputBits.Right,
                InputBits.Right | button,
                InputBits.None,
            };
            foreach (InputBits bits in input)
                state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;

            Assert.Equal(moveId, state.Fighter(0).MoveId);
            Assert.Equal(2000, state.Fighter(0).Power);
        }
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void PhysicalAbc_CanBePressedAcrossFrames(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = P1With(fighter);
        InputBits[] input =
        {
            // A+B 先按住（AB 组合等待 1 帧），C 在下一帧加入完成物理 ABC。
            InputBits.LightPunch | InputBits.LightKick,
            InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch,
        };
        foreach (InputBits bits in input)
            state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;

        Assert.Equal("TerryMaxActivate750", state.Fighter(0).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void AbcShortcut_DoesNotFallBackToAvoidOrNormals(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        foreach ((int power, int max) in new[] { (3000, 500), (0, 0), (500, 0) })
        {
            BattleState state = P1With(fighter, power, max);
            InputBits chord = InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch;
            state = sim.Step(state, new FrameInput(0, chord, InputBits.None)).State;
            state = sim.Step(state, new FrameInput(1, chord, InputBits.None)).State;
            Assert.True(state.Fighter(0).MoveId is null,
                $"power={power} max={max} fell back to {state.Fighter(0).MoveId}");
        }
    }

    [Theory]
    [InlineData("terry98-mvp-d-default", "default.fighter.json")]
    [InlineData("terry98-mvp-d-mode2", "mode2.fighter.json")]
    public void AirKickAndPunchUseTheirOwnSpriteClips(string folder, string fighterName)
    {
        _ = fighterName;
        string bindingPath = Path.Combine(Root, "data", "characters", folder, "binding.json");
        using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(bindingPath));
        var moves = document.RootElement.GetProperty("moves");
        Assert.Equal("air_light_kick",
            moves.GetProperty("TerryAirLightKick630").GetProperty("Startup").GetString());
        Assert.Equal("air_heavy_punch",
            moves.GetProperty("TerryAirHeavyPunch610").GetProperty("Startup").GetString());
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void LowAirCrossoverPushesTheGroundedOpponent(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, -25, Facing.Right) with
            {
                LogicState = FighterLogicState.Airborne,
                PositionY = FixedPoint.FromInt(20),
                VelocityX = FixedPoint.FromInt(50),
                VelocityY = FixedPoint.Zero,
                JumpKind = JumpKind.HyperHop,
            },
            FighterState.Create(1, 1000, 10, Facing.Left),
        }, BattleState.CurrentStateVersion);

        BattleState next = sim.Step(state, new FrameInput(0, InputBits.None, InputBits.None)).State;
        Assert.True(next.Fighter(0).PositionX < next.Fighter(1).PositionX,
            $"low hop crossed: {next.Fighter(0).PositionX} vs {next.Fighter(1).PositionX}");
        Assert.True(next.Fighter(1).PositionX > FixedPoint.FromInt(10),
            $"grounded opponent was not pushed: {next.Fighter(1).PositionX}");
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void RollingAbc_MatchesWithoutHoldingAllThree(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var recognizer = new CommandRecognizer(fighter.Commands);
        InputBits[] script =
        {
            InputBits.LightPunch,
            InputBits.LightPunch | InputBits.LightKick,
            InputBits.LightKick,
            InputBits.LightKick | InputBits.HeavyPunch,
        };
        for (int frame = 0; frame < script.Length; frame++)
            recognizer.Observe(new FrameInput(frame, script[frame], InputBits.None),
                Facing.Right, Facing.Left);
        Assert.Contains(recognizer.BufferedMatches(0),
            match => match.CommandId == "MaxActivate");
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void PhysicalAbc_CanBePressedOneKeyPerFrame(string relative)
    {
        FighterDefinition fighter = Load(relative);
        Assert.Equal(4, fighter.Commands.Single(command => command.CommandId == "MaxActivate").RollingChordFrames);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = P1With(fighter);
        InputBits[] input =
        {
            InputBits.LightPunch,
            InputBits.LightPunch | InputBits.LightKick,
            InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch,
        };
        foreach (InputBits bits in input)
            state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;

        Assert.Equal("TerryMaxActivate750", state.Fighter(0).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void AbShortcut_StartsAvoidAfterTheChordWindow(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = P1With(fighter, power: 0);
        InputBits avoid = InputBits.LightPunch | InputBits.LightKick;
        for (int frame = 0; frame < 6; frame++)
            state = sim.Step(state, new FrameInput(state.Frame, avoid, InputBits.None)).State;

        Assert.Equal("TerryDodgeForward700N", state.Fighter(0).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void PhysicalAbc_WorksWhenTheFirstKeyIsReleasedBeforeTheThird(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = P1With(fighter);
        // A 先按下，B 加入后松开 A，最后按 C：真实键盘三键冲突时也能靠滚动边沿完成 ABC。
        InputBits[] input =
        {
            InputBits.LightPunch,
            InputBits.LightPunch | InputBits.LightKick,
            InputBits.LightKick,
            InputBits.LightKick | InputBits.HeavyPunch,
        };
        foreach (InputBits bits in input)
            state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;

        Assert.Equal("TerryMaxActivate750", state.Fighter(0).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void NormalAttack_CanCancelIntoMaxSuper(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, -15, Facing.Right) with { Power = 3000 },
            FighterState.Create(1, 1000, 15, Facing.Left),
        }, BattleState.CurrentStateVersion);
        (InputBits Bits, int Frames)[] script =
        {
            (InputBits.LightPunch, 2), // 5A（等待 2 帧后发动）
            (InputBits.None, 2),       // 命中并进入取消窗口
            (InputBits.Down, 1),
            (InputBits.Left, 1),
            (InputBits.Right | InputBits.LightPunch | InputBits.HeavyPunch, 1), // 246+AC
            (InputBits.None, 16),
        };
        foreach ((InputBits bits, int frames) in script)
            for (int i = 0; i < frames; i++)
                state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;

        Assert.Equal("TerryMaxPowerGeyser3050", state.Fighter(0).MoveId);
        Assert.Equal(0, state.Fighter(0).Power);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void SpecialMove_CanCancelIntoMaxSuper(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, -30, Facing.Right) with { Power = 3000 },
            FighterState.Create(1, 1000, 30, Facing.Left),
        }, BattleState.CurrentStateVersion);
        (InputBits Bits, int Frames)[] script =
        {
            (InputBits.Right | InputBits.LightPunch, 1), // 6A（Back Knuckle）
            (InputBits.None, 8),
            (InputBits.Down, 1),
            (InputBits.Left, 1),
            (InputBits.Right | InputBits.LightPunch | InputBits.HeavyPunch, 1),
            (InputBits.None, 16),
        };
        foreach ((InputBits bits, int frames) in script)
            for (int i = 0; i < frames; i++)
                state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;

        Assert.Equal("TerryMaxPowerGeyser3050", state.Fighter(0).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void NormalAttack_WithoutHit_CannotCancelIntoSuper(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, -120, Facing.Right) with { Power = 3000 },
            FighterState.Create(1, 1000, 120, Facing.Left),
        }, BattleState.CurrentStateVersion);
        (InputBits Bits, int Frames)[] script =
        {
            (InputBits.LightPunch, 2),
            (InputBits.None, 1),
            (InputBits.Down, 1),
            (InputBits.Left, 1),
            (InputBits.Right | InputBits.HeavyPunch, 1),
            (InputBits.None, 3),
        };
        foreach ((InputBits bits, int frames) in script)
            for (int i = 0; i < frames; i++)
                state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;

        Assert.NotEqual("TerryMaxPowerGeyser3050", state.Fighter(0).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void NormalAttack_WithoutPower_CannotCancelIntoSuper(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, -15, Facing.Right) with { Power = 0 },
            FighterState.Create(1, 1000, 15, Facing.Left),
        }, BattleState.CurrentStateVersion);
        (InputBits Bits, int Frames)[] script =
        {
            (InputBits.LightPunch, 2),
            (InputBits.None, 2),
            (InputBits.Down, 1),
            (InputBits.Left, 1),
            (InputBits.Right | InputBits.HeavyPunch, 1),
            (InputBits.None, 3),
        };
        foreach ((InputBits bits, int frames) in script)
            for (int i = 0; i < frames; i++)
                state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;

        Assert.NotEqual("TerryMaxPowerGeyser3050", state.Fighter(0).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void SingleAttack_StartsAfterChordWindow(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = P1With(fighter);
        state = sim.Step(state, new FrameInput(0, InputBits.LightPunch, InputBits.None)).State;
        Assert.Null(state.Fighter(0).MoveId);
        state = sim.Step(state, new FrameInput(1, InputBits.LightPunch, InputBits.None)).State;
        Assert.Null(state.Fighter(0).MoveId);
        state = sim.Step(state, new FrameInput(2, InputBits.LightPunch, InputBits.None)).State;
        Assert.Equal("TerryStandLightPunch200", state.Fighter(0).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void Simplified246_RequiresTheDownDirection(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        foreach (InputBits button in new[] { InputBits.LightPunch, InputBits.HeavyPunch })
        {
            BattleState state = P1With(fighter);
            InputBits[] input =
            {
                InputBits.Left,
                InputBits.Right,
                InputBits.Right | button,
                InputBits.None,
                InputBits.None,
            };
            foreach (InputBits bits in input)
                state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;

            Assert.NotEqual("TerryMaxPowerGeyser3050", state.Fighter(0).MoveId);
        }
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void GroundLightKick_StartsTheStandKickMove(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = P1With(fighter, power: 0);
        for (int frame = 0; frame < 3; frame++)
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.LightKick, InputBits.None)).State;

        Assert.StartsWith("TerryStandLightKick", state.Fighter(0).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void GroundHeavyPunch_StartsTheStandHeavyPunchMove(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = P1With(fighter, power: 0);
        for (int frame = 0; frame < 3; frame++)
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.HeavyPunch, InputBits.None)).State;

        Assert.StartsWith("TerryStandHeavyPunch", state.Fighter(0).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void HeldAbc_DoesNotFallBackToAbDodge(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = P1With(fighter, power: 0);
        InputBits chord = InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch;
        for (int frame = 0; frame < 6; frame++)
            state = sim.Step(state, new FrameInput(state.Frame, chord, InputBits.None)).State;

        Assert.Null(state.Fighter(0).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void WallBlockedKnockback_PushesTheAttackerBack(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, 590, Facing.Right) with
            {
                LogicState = FighterLogicState.Recovery,
                MoveId = "TerryStandLightPunch200",
                MoveStartedFrame = 5,
                PhaseRemainingFrames = 3,
            },
            FighterState.Create(1, 1000, 640, Facing.Left) with
            {
                LogicState = FighterLogicState.Hitstun,
                StunRemainingFrames = 10,
                VelocityX = FixedPoint.FromInt(10),
                KnockbackFriction = FixedPoint.FromInt(1),
                LastHitAttackStartFrame = 5,
            },
        }, BattleState.CurrentStateVersion);

        BattleState next = sim.Step(state, new FrameInput(0, InputBits.None, InputBits.None)).State;
        Assert.True(next.Fighter(1).PositionX <= FixedPoint.FromInt(640));
        Assert.True(next.Fighter(0).PositionX < FixedPoint.FromInt(590),
            $"attacker should recoil from the wall: {next.Fighter(0).PositionX}");
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void CrouchingLightKick_StillStartsTheCrouchKick(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = P1With(fighter, power: 0);
        for (int frame = 0; frame < 2; frame++)
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.Down, InputBits.None)).State;
        for (int frame = 0; frame < 3; frame++)
            state = sim.Step(state,
                new FrameInput(state.Frame, InputBits.Down | InputBits.LightKick, InputBits.None)).State;

        Assert.Equal("TerryCrouchLightKick430", state.Fighter(0).MoveId);
    }
}
