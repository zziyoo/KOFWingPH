using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>R9 超必杀补全：普通 High Angle / Buster Wolf 与普通·MAX 独立入口。</summary>
public sealed class E5R9SuperTests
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

    private static BattleState CreateState(int power, int maxMode = 0) => new(0, new[]
    {
        FighterState.Create(0, 1000, -60, Facing.Right) with
        {
            Power = power, MaxModeRemainingFrames = maxMode,
        },
        FighterState.Create(1, 1000, 60, Facing.Left),
    }, BattleState.CurrentStateVersion);

    private static BattleState Step(BattleSimulation sim, BattleState state, params InputBits[] sequence)
    {
        foreach (InputBits input in sequence)
            state = sim.Step(state, new FrameInput(state.Frame, input, InputBits.None)).State;
        return state;
    }

    private static readonly InputBits[] QcfForward = { InputBits.Down, InputBits.Left, InputBits.Right };
    private static readonly InputBits[] DoubleQcf =
    {
        InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right,
        InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right,
    };

    [Theory]
    [MemberData(nameof(Profiles))]
    public void SingleButton_StartsNormalHighAngleAndBusterWolf(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));

        BattleState highB = Step(sim, CreateState(1000),
            DoubleQcf.Append(InputBits.Right | InputBits.LightKick).ToArray());
        Assert.Equal("TerryPowerHighAngleGeyser3100", highB.Fighter(0).MoveId);
        Assert.Equal(0, highB.Fighter(0).Power);
        Assert.True(highB.SuperPause.IsActive);

        BattleState highD = Step(sim, CreateState(1000),
            DoubleQcf.Append(InputBits.Right | InputBits.HeavyKick).ToArray());
        Assert.Equal("TerryPowerHighAngleGeyser3110", highD.Fighter(0).MoveId);

        BattleState busterA = Step(sim, CreateState(1000),
            DoubleQcf.Append(InputBits.Right | InputBits.LightPunch).ToArray());
        Assert.Equal("TerryPowerBusterWolf3200", busterA.Fighter(0).MoveId);
        Assert.Equal(0, busterA.Fighter(0).Power);

        BattleState busterC = Step(sim, CreateState(1000),
            DoubleQcf.Append(InputBits.Right | InputBits.HeavyPunch).ToArray());
        Assert.Equal("TerryPowerBusterWolf3200", busterC.Fighter(0).MoveId);
    }

    /// <summary>
    /// 玩家反馈：246 收尾时仍按住 ←（←+→ 被 SOCD 解析为中立）也应识别 →，
    /// 不能强制玩家先松开后退方向。
    /// </summary>
    [Theory]
    [MemberData(nameof(Profiles))]
    public void PowerGeyser_ToleratesHeldBackWhilePressingForward(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));

        BattleState state = Step(sim, CreateState(1000),
            InputBits.Down,
            InputBits.Down | InputBits.Left,
            InputBits.Left,
            InputBits.Left | InputBits.Right | InputBits.LightPunch);

        Assert.Equal("TerryPowerGeyserWeak3000", state.Fighter(0).MoveId);
        Assert.Equal(0, state.Fighter(0).Power);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(6)]
    public void PowerGeyser_OverlapHistorySurvivesReleaseAndDelayedButton(int delay)
    {
        var fighter = Load("data/characters/terry98-mvp-d-default/default.fighter.json");
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = Step(sim, CreateState(1000), InputBits.Down, InputBits.Left,
            InputBits.Left | InputBits.Right);
        state = Step(sim, state, Enumerable.Repeat(InputBits.Left | InputBits.Right, delay).ToArray());
        state = Step(sim, state, InputBits.None, InputBits.HeavyPunch);
        Assert.Equal("TerryPowerGeyserStrong3010", state.Fighter(0).MoveId);
    }

    [Fact]
    public void OverlapSnapshot_RestoresInAnotherSimulationWithoutChangingTheResult()
    {
        var fighter = Load("data/characters/terry98-mvp-d-mode2/mode2.fighter.json");
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var snapshot = Step(sim, CreateState(1000), InputBits.Down, InputBits.Left,
            InputBits.Left | InputBits.Right);
        var restored = new BattleSimulation(new FightRoster(fighter, fighter));
        var a = Step(sim, snapshot, InputBits.None, InputBits.HeavyPunch);
        var b = Step(restored, snapshot, InputBits.None, InputBits.HeavyPunch);
        Assert.Equal("TerryPowerGeyserStrong3010", a.Fighter(0).MoveId);
        Assert.Equal(a.Fighter(0), b.Fighter(0));
        Assert.Equal(a.Fighter(1), b.Fighter(1));
        Assert.Equal(a.Projectiles, b.Projectiles);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OverlapWithoutDown_NeverStartsPowerGeyser(bool mirror)
    {
        var fighter = Load("data/characters/terry98-mvp-d-mode2/mode2.fighter.json");
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        InputBits back = mirror ? InputBits.Right : InputBits.Left;
        var state = CreateState(3000);
        if (mirror)
            state = new BattleState(0, new[] { state.Fighter(0) with { Facing = Facing.Left, PositionX = 60 },
                state.Fighter(1) with { Facing = Facing.Right, PositionX = -60 } }, BattleState.CurrentStateVersion);
        state = Step(sim, state, back, InputBits.Left | InputBits.Right,
            InputBits.None, InputBits.HeavyPunch);
        Assert.DoesNotContain("Geyser", state.Fighter(0).MoveId ?? "");
        Assert.Equal(3000, state.Fighter(0).Power);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void OverlapHistory_PlayerSeatsMirrorAndReservationsKeepSocd(int seat)
    {
        var fighter = Load("data/characters/terry98-mvp-d-mode2/mode2.fighter.json");
        foreach (var command in fighter.Commands.Where(c => c.MaxSequenceFrames == 1))
            Assert.False(command.KeyboardOverlapDirections);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var initial = CreateState(1000);
        var state = new BattleState(0, new[] { initial.Fighter(0), initial.Fighter(1) with { Power = 1000 } },
            BattleState.CurrentStateVersion);
        foreach (var bits in new[] { InputBits.Down, seat == 0 ? InputBits.Left : InputBits.Right,
                     InputBits.Left | InputBits.Right, InputBits.None, InputBits.HeavyPunch })
            state = sim.Step(state, new FrameInput(state.Frame,
                seat == 0 ? bits : InputBits.None, seat == 1 ? bits : InputBits.None)).State;
        Assert.Equal("TerryPowerGeyserStrong3010", state.Fighter(seat).MoveId);
        Assert.Equal(0, state.Fighter(seat).Power);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void SingleButton_InMaxMode_StartsMaxVariants(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));

        BattleState high = Step(sim, CreateState(1000, maxMode: 1200),
            DoubleQcf.Append(InputBits.Right | InputBits.LightKick).ToArray());
        Assert.Equal("TerryMaxHighAngleGeyser3150", high.Fighter(0).MoveId);
        Assert.Equal(0, high.Fighter(0).Power);
        Assert.Equal(0, high.Fighter(0).MaxModeRemainingFrames);

        BattleState buster = Step(sim, CreateState(1000, maxMode: 1200),
            DoubleQcf.Append(InputBits.Right | InputBits.LightPunch).ToArray());
        Assert.Equal("TerryMaxBusterWolf3250", buster.Fighter(0).MoveId);
        Assert.Equal(0, buster.Fighter(0).Power);
        Assert.Equal(0, buster.Fighter(0).MaxModeRemainingFrames);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void ChordEntry_AtFullMeter_ChoosesMaxVariant(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));

        BattleState high = Step(sim, CreateState(3000),
            DoubleQcf.Append(InputBits.Right | InputBits.LightKick | InputBits.HeavyKick).ToArray());
        Assert.Equal("TerryMaxHighAngleGeyser3150", high.Fighter(0).MoveId);
        Assert.Equal(0, high.Fighter(0).Power);

        BattleState buster = Step(sim, CreateState(3000),
            DoubleQcf.Append(InputBits.Right | InputBits.LightPunch | InputBits.HeavyPunch).ToArray());
        Assert.Equal("TerryMaxBusterWolf3250", buster.Fighter(0).MoveId);
        Assert.Equal(0, buster.Fighter(0).Power);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void SingleButton_AtFullMeter_StillChoosesNormalVariant(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));

        BattleState high = Step(sim, CreateState(3000),
            DoubleQcf.Append(InputBits.Right | InputBits.LightKick).ToArray());
        Assert.Equal("TerryPowerHighAngleGeyser3100", high.Fighter(0).MoveId);
        Assert.Equal(2000, high.Fighter(0).Power);

        BattleState buster = Step(sim, CreateState(3000),
            DoubleQcf.Append(InputBits.Right | InputBits.LightPunch).ToArray());
        Assert.Equal("TerryPowerBusterWolf3200", buster.Fighter(0).MoveId);
        Assert.Equal(2000, buster.Fighter(0).Power);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void NormalPowerGeyser_StrongVersion_IsReachableWith246C(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Step(sim, CreateState(3000),
            QcfForward.Append(InputBits.Right | InputBits.HeavyPunch).ToArray());
        Assert.Equal("TerryPowerGeyserStrong3010", state.Fighter(0).MoveId);
        Assert.Equal(2000, state.Fighter(0).Power);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void NewNormalSupers_AreSuperCancelTargets(string relative)
    {
        FighterDefinition fighter = Load(relative);
        MoveDefinition jab = fighter.FindMoveById("TerryStandLightPunch205")!;
        foreach (string target in new[]
                 {
                     "TerryPowerHighAngleGeyser3100", "TerryPowerHighAngleGeyser3110",
                     "TerryPowerBusterWolf3200",
                 })
        {
            Assert.Contains(jab.Cancels, cancel => cancel.TargetMoveId == target &&
                cancel.RequiresHitConfirm && cancel.RequiresBlockConfirm && !cancel.AllowWhiff);
        }
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void NormalAndMaxHighAngle_DifferInGeyserCount(string relative)
    {
        FighterDefinition fighter = Load(relative);
        Assert.Single(fighter.FindMoveById("TerryPowerHighAngleGeyser3100")!.Projectiles);
        Assert.Single(fighter.FindMoveById("TerryPowerHighAngleGeyser3110")!.Projectiles);
        Assert.Equal(5, fighter.FindMoveById("TerryMaxHighAngleGeyser3150")!.Projectiles.Count);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void NormalHighAngle_RisesAndSpawnsOneGeyser(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Step(sim, CreateState(1000),
            DoubleQcf.Append(InputBits.Right | InputBits.LightKick).ToArray());
        Assert.Equal("TerryPowerHighAngleGeyser3100", state.Fighter(0).MoveId);

        var seen = new HashSet<string>();
        bool airborne = false;
        for (int i = 0; i < 220; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            airborne |= state.Fighter(0).PositionY > FixedPoint.Zero;
            foreach (ProjectileState projectile in state.Projectiles)
                seen.Add(projectile.TypeId);
        }

        Assert.True(airborne, "expected the rising segment to leave the ground");
        Assert.Contains("TerryPowerHighAngleGeyser3120", seen);
        Assert.DoesNotContain("TerryMaxHighAngleGeyser31601", seen);
        Assert.True(state.Fighter(1).Health < 1000,
            $"expected high-angle damage, health={state.Fighter(1).Health}");
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void NormalBusterWolf_ExplosionAfterRushContactOrWhiff(string relative)
    {
        FighterDefinition fighter = Load(relative);
        MoveDefinition rush = fighter.FindMoveById("TerryPowerBusterWolf3200")!;
        Assert.Single(rush.Attacks);
        Assert.Equal("TerryPowerBusterWolf3205", rush.ContactTransition!.TargetMoveId);
        Assert.True(fighter.FindMoveById("TerryPowerBusterWolf3205")!.IsFollowUp);

        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState hit = RunNormalBuster(sim, -30, 30, out bool hitExplosion);
        Assert.True(hitExplosion, $"contact should enter 3205; final={hit.Fighter(0).MoveId}");
        Assert.True(hit.Fighter(1).Health < 1000, "expected buster wolf damage");

        BattleState whiff = RunNormalBuster(sim, -300, 300, out bool whiffExplosion);
        Assert.True(whiffExplosion, "a missed rush still performs the finisher");
        Assert.Equal(1000, whiff.Fighter(1).Health);
        Assert.NotEqual("TerryPowerBusterWolf3205", whiff.Fighter(0).MoveId);
    }

    private static BattleState RunNormalBuster(BattleSimulation sim, int p1X, int p2X, out bool sawExplosion)
    {
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, p1X, Facing.Right) with { Power = 1000 },
            FighterState.Create(1, 1000, p2X, Facing.Left),
        }, BattleState.CurrentStateVersion);
        foreach (InputBits bits in DoubleQcf.Append(InputBits.Right | InputBits.LightPunch))
            state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;
        sawExplosion = false;
        for (int i = 0; i < 140; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            if (state.Fighter(0).MoveId == "TerryPowerBusterWolf3205")
                sawExplosion = true;
        }
        return state;
    }
}
