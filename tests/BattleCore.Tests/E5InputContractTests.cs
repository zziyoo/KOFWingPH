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

/// <summary>E5 正式玩家输入合同：拳脚映射、简化超必杀别名、Neutral 容错与低空身位。</summary>
public sealed class E5InputContractTests
{
    private static string Root => Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..");

    public static TheoryData<string> Profiles => new()
    {
        Path.Combine("data", "characters", "terry98-mvp-d-default", "default.fighter.json"),
        Path.Combine("data", "characters", "terry98-mvp-d-mode2", "mode2.fighter.json"),
    };

    private static FighterDefinition Load(string relative)
    {
        string path = Path.GetFullPath(Path.Combine(Root, relative));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void AirButtons_UseOriginalStateNumbers(string relative)
    {
        FighterDefinition fighter = Load(relative);

        // KOF B = 轻脚 → 原版 Terry.cmd command "a" → State/AIR 630（14 tick Clsn1）。
        MoveDefinition lightKick = Assert.Single(fighter.FindMoves("AirB"));
        Assert.Equal("TerryAirLightKick630", lightKick.MoveId);
        Assert.Equal(14, lightKick.ActiveFrames);
        Assert.Equal(13, lightKick.Attacks[0].LastActiveFrame);
        Assert.Equal(7, lightKick.Attacks[0].DynamicDamage!.NormalBase);
        Assert.Equal(FixedPoint.FromInt(77), lightKick.Attacks[0].OffsetUp);

        // KOF C = 重拳 → 原版 command "y" → State/AIR 610。
        MoveDefinition heavyPunch = Assert.Single(fighter.FindMoves("AirC"));
        Assert.Equal("TerryAirHeavyPunch610", heavyPunch.MoveId);
        Assert.Equal(9, heavyPunch.ActiveFrames);
        Assert.Equal(8, heavyPunch.Attacks[0].LastActiveFrame);
        Assert.Equal(12, heavyPunch.Attacks[0].DynamicDamage!.NormalBase);
        Assert.Equal(FixedPoint.FromInt(53), heavyPunch.Attacks[0].OffsetUp);

        Assert.Equal("TerryAirLightPunch600", Assert.Single(fighter.FindMoves("AirA")).MoveId);
        Assert.Equal("TerryAirHeavyKick640", Assert.Single(fighter.FindMoves("AirD")).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void SimplifiedSuperAliases_ReuseTheSameMoves(string relative)
    {
        FighterDefinition fighter = Load(relative);
        // R9：单键 = 普通版；MAX 期间同一指令自动选 MAX 变体（不复制招式数据）。
        Assert.Equal(new[] { "TerryPowerGeyserWeak3000", "TerryMaxPowerGeyser3050Weak" },
            fighter.FindMoves("PowerGeyserWeak").Select(move => move.MoveId));
        Assert.Equal(new[] { "TerryPowerGeyserStrong3010", "TerryMaxPowerGeyser3050Strong" },
            fighter.FindMoves("PowerGeyserStrong").Select(move => move.MoveId));
        Assert.Equal("TerryPowerHighAngleGeyser3100",
            Assert.Single(fighter.FindMoves("HighAngleGeyserB")).MoveId);
        Assert.Equal("TerryPowerHighAngleGeyser3110",
            Assert.Single(fighter.FindMoves("HighAngleGeyserD")).MoveId);
        Assert.Same(fighter.FindMoves("MaxHighAngleGeyser")[0],
            fighter.FindMaxModeMoves("HighAngleGeyserB").Single());
        Assert.Same(fighter.FindMoves("MaxHighAngleGeyser")[0],
            fighter.FindMaxModeMoves("HighAngleGeyserD").Single());
        Assert.Equal("TerryPowerBusterWolf3200",
            Assert.Single(fighter.FindMoves("BusterWolfA")).MoveId);
        Assert.Same(fighter.FindMoves("BusterWolfA")[0], fighter.FindMoves("BusterWolfC")[0]);
        Assert.Same(fighter.FindMoves("MaxBusterWolf")[0],
            fighter.FindMaxModeMoves("BusterWolfA").Single());
        Assert.Same(fighter.FindMoves("MaxBusterWolf")[0],
            fighter.FindMaxModeMoves("BusterWolfC").Single());
        // AC/BD 仍是 MAX 版本的原始入口。
        Assert.Equal("TerryMaxPowerGeyser3050", Assert.Single(fighter.FindMoves("MaxPowerGeyser")).MoveId);
        Assert.Equal("TerryMaxBusterWolf3250", Assert.Single(fighter.FindMoves("MaxBusterWolf")).MoveId);
        Assert.Empty(fighter.FindMoves("MaxPowerGeyserA"));
        Assert.Empty(fighter.FindMoves("MaxHighAngleGeyserB"));
    }

    [Fact]
    public void NeutralGapTolerance_IsPerCommandAndBounded()
    {
        CommandDefinition tolerant = new("super", new[]
        {
            CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward,
            CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward,
        }, InputBits.LightPunch, maxSequenceFrames: 36, buttonToleranceFrames: 4,
            bufferLifetimeFrames: 2, neutralGapFrames: 12, neutralGapEntries: 2);
        CommandDefinition strict = new("strict", tolerant.DirectionSequence, InputBits.LightPunch,
            maxSequenceFrames: 36, buttonToleranceFrames: 4, bufferLifetimeFrames: 2);

        // 两个方向段之间各插入 2 帧 Neutral。
        (InputBits, int)[] script =
        {
            (InputBits.Down, 1), (InputBits.Down | InputBits.Right, 1), (InputBits.Right, 1),
            (InputBits.None, 2),
            (InputBits.Down, 1), (InputBits.Down | InputBits.Right, 1), (InputBits.Right, 1),
            (InputBits.LightPunch, 1),
        };

        Assert.True(Run(script, tolerant));
        Assert.False(Run(script, strict));

        // 超过 12 帧预算（每段 7 帧 Neutral）必须拒绝，不能无限跳过历史。
        (InputBits, int)[] over =
        {
            (InputBits.Down, 1), (InputBits.Down | InputBits.Right, 1), (InputBits.Right, 1),
            (InputBits.None, 7),
            (InputBits.Down, 1), (InputBits.Down | InputBits.Right, 1), (InputBits.Right, 1),
            (InputBits.None, 7),
            (InputBits.Down, 1), (InputBits.None, 7), (InputBits.Down | InputBits.Right, 1),
            (InputBits.Right, 1), (InputBits.LightPunch, 1),
        };
        Assert.False(Run(over, tolerant));
    }

    private static bool Run(IReadOnlyList<(InputBits Bits, int Frames)> script, CommandDefinition command)
    {
        var recognizer = new CommandRecognizer(new[] { command });
        int frame = 0;
        foreach ((InputBits bits, int frames) in script)
        {
            for (int i = 0; i < frames; i++)
                recognizer.Observe(new FrameInput(frame++, bits, InputBits.None), Facing.Right, Facing.Left);
        }
        return recognizer.BufferedMatches(0).Any(match => match.CommandId == command.CommandId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void LowAirHop_CannotCrossGroundedOpponent(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));

        BattleState low = AirborneState(y: 20, x: -35, vx: 50);
        BattleState lowNext = sim.Step(low, new FrameInput(0, InputBits.None, InputBits.None)).State;
        Assert.True(lowNext.Fighter(0).PositionX < lowNext.Fighter(1).PositionX,
            $"low hop crossed: {lowNext.Fighter(0).PositionX} vs {lowNext.Fighter(1).PositionX}");

        // 高于 64 后普通跳/大影跳仍可合法越身。
        BattleState high = AirborneState(y: 80, x: -35, vx: 50);
        BattleState highNext = sim.Step(high, new FrameInput(0, InputBits.None, InputBits.None)).State;
        Assert.True(highNext.Fighter(0).PositionX > highNext.Fighter(1).PositionX,
            $"high jump should cross: {highNext.Fighter(0).PositionX} vs {highNext.Fighter(1).PositionX}");
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void Player2_AirKickAndPunchUseTheSameContract(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState Jump(InputBits attack)
        {
            BattleState state = new(0, new[]
            {
                FighterState.Create(0, 1000, -120, Facing.Right),
                FighterState.Create(1, 1000, 120, Facing.Left),
            }, BattleState.CurrentStateVersion);
            for (int frame = 0; frame < 6; frame++)
            {
                InputBits bits = frame == 0 ? InputBits.Up | InputBits.Left : InputBits.Left;
                state = sim.Step(state, new FrameInput(frame, InputBits.None, bits)).State;
            }
            return sim.Step(state, new FrameInput(state.Frame, InputBits.None, attack)).State;
        }
        Assert.Equal("TerryAirLightKick630", Jump(InputBits.LightKick).Fighter(1).MoveId);
        Assert.Equal("TerryAirHeavyPunch610", Jump(InputBits.HeavyPunch).Fighter(1).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void BusterWolf_ExplosionAfterRushContactOrWhiff(string relative)
    {
        FighterDefinition fighter = Load(relative);
        MoveDefinition rush = fighter.FindMoveById("TerryMaxBusterWolf3250")!;
        Assert.Single(rush.Attacks);
        Assert.Equal("TerryMaxBusterWolf3255", rush.ContactTransition!.TargetMoveId);
        Assert.True(fighter.FindMoveById("TerryMaxBusterWolf3255")!.IsFollowUp);
        Assert.Single(fighter.FindMoves("MaxBusterWolf"));

        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState hit = RunBusterWolf(sim, -30, 30, out bool hitExplosion);
        Assert.True(hitExplosion, $"contact should enter 3255; final={hit.Fighter(0).MoveId}");

        BattleState whiff = RunBusterWolf(sim, -300, 300, out bool whiffExplosion);
        Assert.True(whiffExplosion, "a missed rush still performs the finisher");
        Assert.Equal(1000, whiff.Fighter(1).Health);
        Assert.NotEqual("TerryMaxBusterWolf3255", whiff.Fighter(0).MoveId);
    }

    private static BattleState RunBusterWolf(BattleSimulation sim, int p1X, int p2X, out bool sawExplosion)
    {
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, p1X, Facing.Right) with
            {
                Power = 3000, MaxModeRemainingFrames = 1200,
            },
            FighterState.Create(1, 1000, p2X, Facing.Left),
        }, BattleState.CurrentStateVersion);
        InputBits[] input =
        {
            InputBits.Down,
            InputBits.Down | InputBits.Right,
            InputBits.Right,
            InputBits.Down,
            InputBits.Down | InputBits.Right,
            InputBits.Right | InputBits.LightPunch | InputBits.HeavyPunch,
        };
        foreach (InputBits bits in input)
            state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;
        sawExplosion = false;
        for (int i = 0; i < 140; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            if (state.Fighter(0).MoveId == "TerryMaxBusterWolf3255")
                sawExplosion = true;
        }
        return state;
    }

    private static BattleState AirborneState(int y, int x, int vx) => new(0, new[]
    {
        FighterState.Create(0, 1000, x, Facing.Right) with
        {
            LogicState = FighterLogicState.Airborne,
            PositionY = FixedPoint.FromInt(y),
            VelocityX = FixedPoint.FromInt(vx),
            VelocityY = FixedPoint.Zero,
            JumpKind = JumpKind.HyperHop,
            AirAttackUsed = false,
        },
        FighterState.Create(1, 1000, 10, Facing.Left),
    }, BattleState.CurrentStateVersion);
}
