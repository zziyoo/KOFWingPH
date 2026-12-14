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

    private static readonly InputBits[] WeakPowerGeyserInput =
    {
        InputBits.Down,
        InputBits.Left,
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
            Assert.Equal(21, timeline.HitSpans[0].DynamicDamage!.NormalBase);
            Assert.Equal(32, timeline.HitSpans[0].DynamicDamage!.CounterBase);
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
        // R9：AC 是 MAX 版专用入口；3000 气不足时不发动，也不得歧义回落成单键普通版。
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

    private static readonly InputBits[] MaxHighAngleInput =
    {
        InputBits.Down,
        InputBits.Down | InputBits.Right,
        InputBits.Right,
        InputBits.Down,
        InputBits.Down | InputBits.Right,
        InputBits.Right | InputBits.LightKick | InputBits.HeavyKick,
    };

    [Fact]
    public void GeneratedProfile_ContainsMaxHighAngleGeyser()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        MoveDefinition move = fighter.FindMoveById("TerryMaxHighAngleGeyser3150")!;
        Assert.Equal("MaxHighAngleGeyser", move.CommandId);
        Assert.Equal(35, move.StartupFrames);
        Assert.Equal(112, move.ActiveFrames);
        Assert.Equal(1, move.RecoveryFrames);
        Assert.Equal(148, move.TotalFrames);
        Assert.Equal(3000, move.PowerCost);
        Assert.Equal(1000, move.PowerCostInMaxMode);
        Assert.True(move.ClearsMaxMode);
        Assert.Equal(28, move.SuperPause!.TimeFrames);
        Assert.Equal(28, move.SuperPause.MoveTimeFrames);
        MoveInvulnerabilityWindow window = Assert.Single(move.InvulnerabilityWindows);
        Assert.Equal((0, 34), (window.FirstFrame, window.LastFrame));
        Assert.Equal(17, move.PositionSteps.Count);
        Assert.Equal(31, move.PositionSteps[0].Frame);

        MoveAirMotion flight = move.AirMotion!;
        Assert.Equal((51, 81), (flight.TakeoffFrame, flight.LandingFrame));
        Assert.Equal(FixedPoint.FromInt(3), flight.ForwardVelocity);
        Assert.Equal(FixedPoint.FromInt(6), flight.UpwardVelocity);

        Assert.Equal(5, move.Attacks.Count);
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, move.Attacks.Select(attack => attack.ContactGroup));
        Assert.Equal(new[] { 0, 13, 16, 20, 24 },
            move.Attacks.Select(attack => attack.FirstActiveFrame));

        Assert.Equal(5, move.Projectiles.Count);
        for (int i = 0; i < 5; i++)
        {
            ProjectileDefinition projectile = move.Projectiles[i];
            Assert.Equal($"TerryMaxHighAngleGeyser3160{i + 1}", projectile.ProjectileTypeId);
            Assert.Equal(46 + i * 5, projectile.SpawnAtActiveFrame);
            Assert.Equal(FixedPoint.FromInt(16 + i * 16), projectile.Hit.OffsetForward);
            Assert.Equal(8, projectile.Timeline!.HitSpans[0].DynamicDamage!.NormalBase);
            Assert.Equal(16, projectile.Timeline.HitSpans[0].DynamicDamage!.CounterBase);
            Assert.Equal(FixedPoint.FromInt(136), projectile.Timeline.HitSpans[2].LocalHitbox.MaxY);
        }
    }

    [Fact]
    public void MaxHighAngle_RisesAndSpawnsFiveGeysers()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = StepSequence(sim, CreateState(3000), MaxHighAngleInput);
        Assert.Equal("TerryMaxHighAngleGeyser3150", state.Fighter(0).MoveId);
        Assert.Equal(0, state.Fighter(0).Power);

        var seen = new HashSet<string>();
        bool airborne = false;
        for (int i = 0; i < 240; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            airborne |= state.Fighter(0).PositionY > FixedPoint.Zero;
            foreach (ProjectileState projectile in state.Projectiles)
                seen.Add(projectile.TypeId);
        }

        Assert.True(airborne, "expected the rising segment to leave the ground");
        for (int i = 1; i <= 5; i++)
            Assert.Contains($"TerryMaxHighAngleGeyser3160{i}", seen);
        Assert.True(state.Fighter(1).Health < 1000,
            $"expected high-angle damage, health={state.Fighter(1).Health}");
        Assert.Equal(FixedPoint.Zero, state.Fighter(0).PositionY);
    }

    [Fact]
    public void MaxHighAngle_Requires3000OutsideMaxMode()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        // 对手远离：BD 是 MAX 版专用入口，能量不足时不得发动或回落。
        var far = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -300, Facing.Right) with { Power = 2990 },
            FighterState.Create(1, 1000, 300, Facing.Left),
        }, BattleState.CurrentStateVersion);
        BattleState state = StepSequence(sim, far, MaxHighAngleInput);
        state = Idle(sim, state, 4);
        Assert.NotEqual("TerryMaxHighAngleGeyser3150", state.Fighter(0).MoveId);
        Assert.Equal(2990, state.Fighter(0).Power);
        Assert.False(state.SuperPause.IsActive);
    }

    private static readonly InputBits[] MaxBusterWolfInput =
    {
        InputBits.Down,
        InputBits.Down | InputBits.Right,
        InputBits.Right,
        InputBits.Down,
        InputBits.Down | InputBits.Right,
        InputBits.Right | InputBits.LightPunch | InputBits.HeavyPunch,
    };

    [Fact]
    public void GeneratedProfile_ContainsMaxBusterWolf()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        MoveDefinition move = fighter.FindMoveById("TerryMaxBusterWolf3250")!;
        Assert.Equal("MaxBusterWolf", move.CommandId);
        Assert.Equal(35, move.StartupFrames);
        Assert.Equal(12, move.ActiveFrames);
        Assert.Equal(31, move.RecoveryFrames);
        Assert.Equal(78, move.TotalFrames);
        Assert.Equal(3000, move.PowerCost);
        Assert.Equal(1000, move.PowerCostInMaxMode);
        Assert.True(move.ClearsMaxMode);
        Assert.Equal(28, move.SuperPause!.TimeFrames);
        MoveInvulnerabilityWindow window = Assert.Single(move.InvulnerabilityWindows);
        Assert.Equal((0, 36), (window.FirstFrame, window.LastFrame));
        Assert.Equal(12, move.PositionSteps.Count);
        Assert.Equal((35, FixedPoint.FromInt(15)), (move.PositionSteps[0].Frame, move.PositionSteps[0].X));
        Assert.Equal(46, move.PositionSteps[^1].Frame);
        Assert.True(move.PositionSteps.Zip(move.PositionSteps.Skip(1)).All(pair => pair.First.X > pair.Second.X));
        AttackDefinition rushHit = Assert.Single(move.Attacks);
        Assert.Equal(1, rushHit.ContactGroup);
        Assert.Equal((0, 11), (rushHit.FirstActiveFrame, rushHit.LastActiveFrame));
        Assert.Equal(34, rushHit.DynamicDamage!.NormalBase);
        Assert.Equal(42, rushHit.DynamicDamage!.CounterBase);
        // E5：3255 爆炸只在冲撞 movecontact 后进入，不再固定 tick 播放。
        Assert.Equal("TerryMaxBusterWolf3255", move.ContactTransition!.TargetMoveId);
        MoveDefinition explosion = fighter.FindMoveById("TerryMaxBusterWolf3255")!;
        Assert.True(explosion.IsFollowUp);
        Assert.Equal(34, Assert.Single(explosion.Attacks).DynamicDamage!.NormalBase);
        Assert.Empty(move.Projectiles);
    }

    [Fact]
    public void MaxBusterWolf_StartsAndDealsTwoHits()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = StepSequence(sim, CreateState(3000), MaxBusterWolfInput);
        Assert.Equal("TerryMaxBusterWolf3250", state.Fighter(0).MoveId);
        Assert.Equal(0, state.Fighter(0).Power);
        Assert.True(state.SuperPause.IsActive);

        var health = new List<int>();
        for (int i = 0; i < 220; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            health.Add(state.Fighter(1).Health);
        }

        Assert.True(health.Min() < 900, $"expected buster wolf damage, min={health.Min()}");
        int drops = 0;
        for (int i = 1; i < health.Count; i++)
            if (health[i] < health[i - 1])
                drops++;
        Assert.True(drops >= 2, $"expected two separate hits, drops={drops}");
        Assert.Equal(0, state.Fighter(0).MaxModeRemainingFrames);
    }

    [Fact]
    public void MaxBusterWolf_Requires3000OutsideMaxMode()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var far = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -300, Facing.Right) with { Power = 2990 },
            FighterState.Create(1, 1000, 300, Facing.Left),
        }, BattleState.CurrentStateVersion);
        BattleState state = StepSequence(sim, far, MaxBusterWolfInput);
        state = Idle(sim, state, 4);
        // 2990 不足以发动 3000 气 SDM；AC 是 MAX 专用入口，不回落普通单键版。
        // 同帧的 236 前缀仍可能被普通必杀消费（如 Rising Tackle），但不得启动 3250。
        Assert.NotEqual("TerryMaxBusterWolf3250", state.Fighter(0).MoveId);
        Assert.Equal(2990, state.Fighter(0).Power);
        Assert.False(state.SuperPause.IsActive);
    }

    [Fact]
    public void MaxModeShortcut_Spends1000AndClearsMaxMode()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = StepSequence(sim, CreateState(1000, maxMode: 1200), WeakPowerGeyserInput);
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
        BattleState state = StepSequence(sim, CreateState(1000), WeakPowerGeyserInput);
        Assert.Equal("TerryPowerGeyserWeak3000", state.Fighter(0).MoveId);
        Assert.Equal(0, state.Fighter(0).Power);
    }
}
