using System.IO;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// MVP-E E4：MAX 超必杀（原版 State 3050 MAX Power Geyser）。
///
/// <para>原版：3000 气（MAX 期间 1000 并清除 MAX）、28/28 SuperPause、免疫到 AnimElem 7、
/// AnimElem 7/15/25 在 16/80/144 生成 State 3060 定点 Helper（anim 3020）。</para>
/// </summary>
public sealed class MaxSuperTests
{
    private static string Profile() => Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "..",
        "data", "characters", "terry98-mvp-d-default", "default.fighter.json"));

    private static FighterDefinition Load()
    {
        string path = Profile();
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    private static BattleState CreateState(int power, int maxMode = 0) => new(0, new[]
    {
        FighterState.Create(0, 1000, -30, Facing.Right) with
        {
            Power = power, MaxModeRemainingFrames = maxMode,
        },
        FighterState.Create(1, 1000, 30, Facing.Left),
    }, BattleState.CurrentStateVersion);

    private static BattleState StepSequence(BattleSimulation sim, BattleState state, IEnumerable<InputBits> inputs)
    {
        foreach (InputBits input in inputs)
            state = sim.Step(state, new FrameInput(state.Frame, input, InputBits.None)).State;
        return state;
    }

    private static BattleState Idle(BattleSimulation sim, BattleState state, int frames)
    {
        for (int i = 0; i < frames; i++)
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
        return state;
    }

    private static readonly InputBits[] MaxPowerGeyserInput =
    {
        InputBits.Down,
        InputBits.Left,
        InputBits.Right | InputBits.LightPunch | InputBits.HeavyPunch,
    };

    private static readonly InputBits[] WeakGeyserInput =
    {
        InputBits.Down,
        InputBits.Down | InputBits.Right,
        InputBits.Right,
        InputBits.Down,
        InputBits.Down | InputBits.Right,
        InputBits.Right | InputBits.LightPunch,
    };

    [Fact]
    public void GeneratedProfile_ContainsMaxPowerGeyser()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        MoveDefinition move = fighter.FindMoveById("TerryMaxPowerGeyser3050")!;
        Assert.Equal("MaxPowerGeyser", move.CommandId);
        Assert.Equal(43, move.StartupFrames);
        Assert.Equal(101, move.ActiveFrames);
        Assert.Equal(1, move.RecoveryFrames);
        Assert.Equal(145, move.TotalFrames);
        Assert.Equal(3000, move.PowerCost);
        Assert.Equal(0, move.PowerCostFrame);
        Assert.Equal(1000, move.PowerCostInMaxMode);
        Assert.True(move.ClearsMaxMode);
        Assert.False(move.RequiresMaxMode);
        Assert.Equal(28, move.SuperPause!.TimeFrames);
        Assert.Equal(28, move.SuperPause.MoveTimeFrames);
        MoveInvulnerabilityWindow window = Assert.Single(move.InvulnerabilityWindows);
        Assert.Equal((0, 42), (window.FirstFrame, window.LastFrame));

        Assert.Equal(3, move.Projectiles.Count);
        (string id, int spawn, int offset, double launchX, double launchY, double gravity)[] expected =
        {
            ("TerryMaxGeyser3000A", 0, 16, 4.5, 6.5, 0.45),
            ("TerryMaxGeyser3000B", 21, 80, 4.5, 6.5, 0.45),
            ("TerryMaxGeyser3001", 46, 144, 6.0, 9.0, 0.5),
        };
        for (int i = 0; i < expected.Length; i++)
        {
            ProjectileDefinition projectile = move.Projectiles[i];
            Assert.Equal(expected[i].id, projectile.ProjectileTypeId);
            Assert.Equal(expected[i].spawn, projectile.SpawnAtActiveFrame);
            Assert.Equal(FixedPoint.FromInt(expected[i].offset), projectile.Hit.OffsetForward);
            Assert.Equal(FixedPoint.Zero, projectile.SpeedX);
            Assert.Equal(FixedPoint.Zero, projectile.SpeedY);
            Assert.Equal(24, projectile.LifetimeFrames);
            ProjectileTimeline timeline = projectile.Timeline!;
            Assert.Equal(3, timeline.HitSpans.Count);
            Assert.Equal(32, timeline.HitSpans[0].DynamicDamage!.NormalBase);
            Assert.Equal(FixedPoint.FromFraction((int)(expected[i].launchX * 2), 2),
                timeline.HitSpans[0].Hit.LaunchVelocityX);
            Assert.Equal(FixedPoint.FromFraction((int)(expected[i].launchY * 2), 2),
                timeline.HitSpans[0].Hit.LaunchVelocityY);
            Assert.Equal(FixedPoint.FromFraction((int)(expected[i].gravity * 20), 20),
                timeline.HitSpans[0].LaunchGravity);
            Assert.Equal(FixedPoint.FromInt(136), timeline.HitSpans[2].LocalHitbox.MaxY);
        }

        foreach ((string moveId, string commandId) in new[]
                 {
                     ("TerryMaxPowerGeyser3050Weak", "PowerGeyserWeak"),
                     ("TerryMaxPowerGeyser3050Strong", "PowerGeyserStrong"),
                 })
        {
            MoveDefinition variant = fighter.FindMoveById(moveId)!;
            Assert.Equal(commandId, variant.CommandId);
            Assert.True(variant.RequiresMaxMode);
            Assert.Equal(1000, variant.PowerCost);
            Assert.Equal(1000, variant.PowerCostInMaxMode);
            Assert.True(variant.ClearsMaxMode);
            Assert.Equal(3, variant.Projectiles.Count);
        }
    }

    [Fact]
    public void MaxPowerGeyser_Requires3000OutsideMaxMode()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        // 同一输入在能量不足时退化为普通技，但不得发动 SDM、不得扣气、不得停顿。
        BattleState state = StepSequence(sim, CreateState(2999), MaxPowerGeyserInput);
        state = Idle(sim, state, 4);
        Assert.NotEqual("TerryMaxPowerGeyser3050", state.Fighter(0).MoveId);
        Assert.Equal(2999, state.Fighter(0).Power);
        Assert.False(state.SuperPause.IsActive);
    }

    [Fact]
    public void MaxPowerGeyser_Consumes3000AndStartsSuperPause()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = StepSequence(sim, CreateState(3000), MaxPowerGeyserInput);
        Assert.Equal("TerryMaxPowerGeyser3050", state.Fighter(0).MoveId);
        Assert.Equal(0, state.Fighter(0).Power);
        Assert.True(state.SuperPause.IsActive);
        Assert.Equal(0, state.SuperPause.Initiator);
    }

    [Fact]
    public void MaxPowerGeyser_SpawnsThreeGeysersAndDamages()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = StepSequence(sim, CreateState(3000), MaxPowerGeyserInput);
        int initialProjectileId = state.NextProjectileId;

        var seen = new HashSet<string>();
        for (int i = 0; i < 130; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            foreach (ProjectileState projectile in state.Projectiles)
                seen.Add(projectile.TypeId);
        }

        Assert.Contains("TerryMaxGeyser3000A", seen);
        Assert.Contains("TerryMaxGeyser3000B", seen);
        Assert.Contains("TerryMaxGeyser3001", seen);
        Assert.True(state.NextProjectileId >= initialProjectileId + 3,
            $"expected three spawns, next={state.NextProjectileId}");
        Assert.True(state.Fighter(1).Health < 1000,
            $"expected geyser damage, health={state.Fighter(1).Health}");
    }

    [Fact]
    public void MaxModeShortcut_Spends1000AndClearsMaxMode()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = StepSequence(sim, CreateState(1000, maxMode: 1200), WeakGeyserInput);
        Assert.Equal("TerryMaxPowerGeyser3050Weak", state.Fighter(0).MoveId);
        Assert.Equal(0, state.Fighter(0).Power);
        Assert.Equal(0, state.Fighter(0).MaxModeRemainingFrames);
        Assert.True(state.SuperPause.IsActive);
    }

    [Fact]
    public void MaxModeShortcut_IsIgnoredOutsideMaxMode()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = StepSequence(sim, CreateState(1000), WeakGeyserInput);
        Assert.Equal("TerryPowerGeyserWeak3000", state.Fighter(0).MoveId);
        Assert.Equal(0, state.Fighter(0).Power);
    }
}
