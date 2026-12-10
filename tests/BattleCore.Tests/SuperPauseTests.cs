using System.IO;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// MVP-E E2：SuperPause 与 NotHitBy SCA 状态窗口。
///
/// <para>原版 3000/3010：<c>SuperPause time=28, movetime=28</c>；
/// <c>NotHitBy SCA</c> 覆盖起手到 AnimElem 7 之前；进入时扣 1000 气并清除 MAX。
/// 测试用缩短的时间验证同一合同。</para>
/// </summary>
public sealed class SuperPauseTests
{
    private static FighterDefinition DefineFighter(SuperPauseDefinition? pause = null,
        int powerCost = 0, bool requiresNoMaxMode = false) => new(
        "SuperTester",
        new[]
        {
            new CommandDefinition("Super", Array.Empty<CommandDirection>(), InputBits.HeavyPunch, priority: 4),
            new CommandDefinition("Invuln", Array.Empty<CommandDirection>(), InputBits.HeavyKick, priority: 3),
            new CommandDefinition("Throw", Array.Empty<CommandDirection>(), InputBits.LightKick, priority: 2),
            new CommandDefinition("Attack", Array.Empty<CommandDirection>(), InputBits.LightPunch, priority: 1),
        },
        new[]
        {
            new MoveDefinition("Super", "Super",
                startupFrames: 5, activeFrames: 1, recoveryFrames: 2,
                allowedFrom: MoveAllowedStates.GroundIdle,
                powerCost: powerCost, powerCostFrame: 0,
                requiresNoMaxMode: requiresNoMaxMode,
                superPause: pause),
            new MoveDefinition("Invuln", "Invuln",
                startupFrames: 6, activeFrames: 1, recoveryFrames: 1,
                allowedFrom: MoveAllowedStates.GroundIdle,
                invulnerabilityWindows: new[]
                {
                    new MoveInvulnerabilityWindow(0, 5, HitImmunity.All),
                }),
            new MoveDefinition("Throw", "Throw",
                startupFrames: 1, activeFrames: 2, recoveryFrames: 1,
                allowedFrom: MoveAllowedStates.GroundIdle,
                throws: new[]
                {
                    new ThrowDefinition("T", FixedPoint.FromInt(80), damage: 10,
                        knockdownFrames: 5, wakeupFrames: 2, techable: false),
                }),
            new MoveDefinition("Attack", "Attack",
                startupFrames: 1, activeFrames: 2, recoveryFrames: 1,
                allowedFrom: MoveAllowedStates.GroundIdle,
                attacks: new[]
                {
                    new AttackDefinition(
                        offsetForward: FixedPoint.Zero, offsetUp: FixedPoint.FromInt(60),
                        halfWidth: FixedPoint.FromInt(200), halfHeight: FixedPoint.FromInt(70),
                        height: AttackHeight.Mid, damage: 10, hitstunFrames: 6, blockstunFrames: 6),
                }),
        });

    private static BattleState Initial(int p1Power = 0, int p1MaxMode = 0, bool p2PreJump = false) => new(0, new[]
    {
        FighterState.Create(0, 1000, -20, Facing.Right) with
        {
            Power = p1Power,
            MaxModeRemainingFrames = p1MaxMode,
        },
        p2PreJump
            ? FighterState.Create(1, 1000, 20, Facing.Left) with
            {
                LogicState = FighterLogicState.PreJump,
                PhaseRemainingFrames = 10,
            }
            : FighterState.Create(1, 1000, 20, Facing.Left),
    }, BattleState.CurrentStateVersion);

    private static BattleState Step(BattleSimulation sim, BattleState state, InputBits p1,
        InputBits p2 = InputBits.None) =>
        sim.Step(state, new FrameInput(state.Frame, p1, p2)).State;

    [Fact]
    public void SuperPause_FreezesOpponentAndLetsInitiatorMove()
    {
        FighterDefinition fighter = DefineFighter(new SuperPauseDefinition(3, 3));
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Initial(p2PreJump: true);

        state = Step(sim, state, InputBits.HeavyPunch);
        Assert.Equal("Super", state.Fighter(0).MoveId);
        Assert.True(state.SuperPause.IsActive);
        Assert.Equal((0, 3, 3), (state.SuperPause.Initiator,
            state.SuperPause.RemainingFrames, state.SuperPause.MovetimeRemaining));
        Assert.Equal(9, state.Fighter(1).PhaseRemainingFrames);

        for (int i = 0; i < 3; i++)
        {
            state = Step(sim, state, InputBits.None);
            Assert.Equal(9, state.Fighter(1).PhaseRemainingFrames);
            Assert.Equal(i + 1, state.Fighter(0).MoveElapsedFrames);
        }
        Assert.False(state.SuperPause.IsActive);

        state = Step(sim, state, InputBits.None);
        Assert.Equal(8, state.Fighter(1).PhaseRemainingFrames);
        Assert.Equal(4, state.Fighter(0).MoveElapsedFrames);
    }

    [Fact]
    public void SuperPause_MoveTimeZero_FreezesInitiatorAfterMoveTime()
    {
        FighterDefinition fighter = DefineFighter(new SuperPauseDefinition(3, 1));
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Initial();

        state = Step(sim, state, InputBits.HeavyPunch);
        state = Step(sim, state, InputBits.None);
        Assert.Equal(1, state.Fighter(0).MoveElapsedFrames);
        Assert.Equal(2, state.SuperPause.RemainingFrames);
        Assert.Equal(0, state.SuperPause.MovetimeRemaining);

        state = Step(sim, state, InputBits.None);
        Assert.Equal(1, state.Fighter(0).MoveElapsedFrames);
        state = Step(sim, state, InputBits.None);
        Assert.Equal(1, state.Fighter(0).MoveElapsedFrames);
        Assert.False(state.SuperPause.IsActive);

        state = Step(sim, state, InputBits.None);
        Assert.Equal(2, state.Fighter(0).MoveElapsedFrames);
    }

    [Fact]
    public void SuperPowerCost_IsAtomicAndRequiresNoMaxMode()
    {
        FighterDefinition fighter = DefineFighter(new SuperPauseDefinition(3, 3),
            powerCost: 1000, requiresNoMaxMode: true);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));

        BattleState state = Initial(p1Power: 1000);
        state = Step(sim, state, InputBits.HeavyPunch);
        Assert.Equal("Super", state.Fighter(0).MoveId);
        Assert.Equal(0, state.Fighter(0).Power);
        Assert.True(state.SuperPause.IsActive);

        BattleState poor = Initial(p1Power: 999);
        poor = Step(sim, poor, InputBits.HeavyPunch);
        Assert.Null(poor.Fighter(0).MoveId);
        Assert.False(poor.SuperPause.IsActive);
        Assert.Equal(999, poor.Fighter(0).Power);

        BattleState maxed = Initial(p1Power: 3000, p1MaxMode: 1);
        maxed = Step(sim, maxed, InputBits.HeavyPunch);
        Assert.Null(maxed.Fighter(0).MoveId);
        Assert.False(maxed.SuperPause.IsActive);
        Assert.Equal(3000, maxed.Fighter(0).Power);
    }

    [Fact]
    public void InvulnerabilityWindow_BlocksStrikeThenExpires()
    {
        FighterDefinition fighter = DefineFighter();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Initial();

        state = Step(sim, state, InputBits.LightPunch, InputBits.HeavyKick);
        for (int i = 0; i < 3; i++)
            state = Step(sim, state, InputBits.None);
        Assert.Equal(1000, state.Fighter(1).Health);
        Assert.Equal("Invuln", state.Fighter(1).MoveId);

        for (int i = 0; i < 5; i++)
            state = Step(sim, state, InputBits.None);
        Assert.Null(state.Fighter(1).MoveId);

        state = Step(sim, state, InputBits.LightPunch);
        state = Step(sim, state, InputBits.None);
        Assert.True(state.Fighter(1).Health < 1000);
    }

    [Fact]
    public void InvulnerabilityWindow_BlocksThrowThenExpires()
    {
        FighterDefinition fighter = DefineFighter();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Initial();

        state = Step(sim, state, InputBits.LightKick, InputBits.HeavyKick);
        state = Step(sim, state, InputBits.None);
        Assert.Equal(1000, state.Fighter(1).Health);
        Assert.NotEqual(FighterLogicState.Thrown, state.Fighter(1).LogicState);

        for (int i = 0; i < 7; i++)
            state = Step(sim, state, InputBits.None);
        Assert.Null(state.Fighter(1).MoveId);

        state = Step(sim, state, InputBits.LightKick);
        state = Step(sim, state, InputBits.None);
        Assert.True(state.Fighter(1).Health < 1000);
    }

    [Fact]
    public void GeneratedTerryProfiles_ContainOriginalSuperPauseData()
    {
        foreach (string relative in new[]
        {
            Path.Combine("data", "characters", "terry98-mvp-d-default", "default.fighter.json"),
            Path.Combine("data", "characters", "terry98-mvp-d-mode2", "mode2.fighter.json"),
        })
        {
            string path = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory, "..", "..", "..", "..", "..", relative));
            if (!File.Exists(path))
                continue;
            FighterDefinition fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
            MoveDefinition weak = fighter.FindMoveById("TerryPowerGeyserWeak3000")!;
            MoveDefinition strong = fighter.FindMoveById("TerryPowerGeyserStrong3010")!;
            Assert.Equal(98, weak.TotalFrames);
            Assert.Equal(103, strong.TotalFrames);
            Assert.Equal(39, weak.StartupFrames);
            Assert.Equal(40, strong.StartupFrames);
            Assert.Equal(1000, weak.PowerCost);
            Assert.Equal(0, weak.PowerCostFrame);
            Assert.True(weak.RequiresNoMaxMode);
            Assert.Equal((28, 28), (weak.SuperPause!.TimeFrames, weak.SuperPause.MoveTimeFrames));
            Assert.Equal((28, 28), (strong.SuperPause!.TimeFrames, strong.SuperPause.MoveTimeFrames));
            Assert.Equal(0, weak.InvulnerabilityWindows[0].FirstFrame);
            Assert.Equal(38, weak.InvulnerabilityWindows[0].LastFrame);
            Assert.Equal(HitImmunity.All, weak.InvulnerabilityWindows[0].Immunity);
            Assert.Equal(39, strong.InvulnerabilityWindows[0].LastFrame);
        }
    }

    [Fact]
    public void GeneratedTerryProfile_DoubleQcfStartsPowerGeyser()
    {
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "data", "characters", "terry98-mvp-d-default", "default.fighter.json"));
        if (!File.Exists(path))
            return;
        FighterDefinition fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Initial(p1Power: 1000, p2PreJump: true);

        InputBits[] sequence =
        {
            InputBits.Down,
            InputBits.Down | InputBits.Right,
            InputBits.Right,
            InputBits.Down,
            InputBits.Down | InputBits.Right,
            InputBits.Right | InputBits.LightPunch,
        };
        foreach (InputBits input in sequence)
            state = Step(sim, state, input);

        Assert.Equal("TerryPowerGeyserWeak3000", state.Fighter(0).MoveId);
        Assert.Equal(0, state.Fighter(0).Power);
        Assert.True(state.SuperPause.IsActive);
        Assert.Equal(28, state.SuperPause.RemainingFrames);
        Assert.Equal(28, state.SuperPause.MovetimeRemaining);
        Assert.Equal(0, state.SuperPause.Initiator);

        int frozenPhase = state.Fighter(1).PhaseRemainingFrames;
        for (int i = 0; i < 3; i++)
        {
            state = Step(sim, state, InputBits.None);
            Assert.Equal(frozenPhase, state.Fighter(1).PhaseRemainingFrames);
        }
        Assert.True(state.Fighter(0).MoveElapsedFrames >= 3);
    }

    [Fact]
    public void RestartMatch_ClearsSuperPause()
    {
        FighterDefinition fighter = DefineFighter(new SuperPauseDefinition(3, 3));
        var roster = new FightRoster(fighter, fighter);
        int starts = 0;
        BattleState Factory(MatchRules rules)
        {
            starts++;
            FighterState[] fighters =
            {
                FighterState.Create(0, 1000, -20, Facing.Right),
                FighterState.Create(1, 1000, 20, Facing.Left),
            };
            return new BattleState(0, fighters, BattleState.CurrentStateVersion,
                superPause: starts == 1 ? new SuperPauseState(0, 3, 3) : default);
        }

        var session = new MatchSession(MatchRules.CreateDefault(), (_, _) => roster,
            initialStateFactory: Factory);
        session.StartMatch();
        Assert.True(session.CurrentBattleState!.SuperPause.IsActive);

        session.RestartMatch();
        Assert.False(session.CurrentBattleState!.SuperPause.IsActive);
        Assert.Equal(2, starts);
    }

    [Fact]
    public void SuperPauseSnapshot_RequiresVersion23()
    {
        FighterState p1 = FighterState.Create(0, 1000, 0, Facing.Right);
        FighterState p2 = FighterState.Create(1, 1000, 60, Facing.Left);
        var pause = new SuperPauseState(0, 3, 3);

        Assert.Throws<ArgumentException>(() => new BattleState(0, new[] { p1, p2 }, 22, superPause: pause));
        var state = new BattleState(0, new[] { p1, p2 }, 23, superPause: pause);
        Assert.Equal(3, state.SuperPause.RemainingFrames);
    }
}
