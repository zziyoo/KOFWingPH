using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using System.IO;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>阶段 33 模式 2 Power Wave：1050 根动作、1070 标准 Projectile、占用、相杀与取消。</summary>
public sealed class Stage33Mode2WaveTests
{
    private const string MoveId = "TerryPowerWave1050";
    private const string EntityId = "TerryPowerWave1070";

    private static FighterDefinition Load(string mode = "mode2")
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "data", "imported-characters", "terry98-stage33-wave-r1", $"{mode}.fighter.json");
        Assert.True(File.Exists(path), $"missing generated profile {path}");
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    private static BattleSimulation Simulation(FighterDefinition definition) => new(
        new FightRoster(definition, definition),
        new StageDefinition(FixedPoint.FromInt(-160), FixedPoint.FromInt(160), FixedPoint.Zero, FixedPoint.FromInt(30)));

    private static BattleState Duel(FighterDefinition definition, int p1X, int p2X,
        IReadOnlyList<ProjectileState>? projectiles = null) =>
        new(0, [FighterState.Create(0, 1000, p1X, Facing.Right), FighterState.Create(1, 1000, p2X, Facing.Left)],
            BattleState.CurrentStateVersion, projectiles: projectiles,
            nextProjectileId: projectiles is null || projectiles.Count == 0 ? 1 : projectiles.Max(p => p.ProjectileId) + 1);

    private static BattleState IntoWave(FighterDefinition definition, out BattleSimulation simulation, int p2X = 50)
    {
        simulation = Simulation(definition);
        return new BattleState(0, [ForcedMove(definition, 0, -50, Facing.Right),
            FighterState.Create(1, 1000, p2X, Facing.Left)], BattleState.CurrentStateVersion);
    }

    private static FighterState ForcedMove(FighterDefinition definition, int seat, int x, Facing facing) =>
        FighterState.Create(seat, 1000, x, facing) with
        {
            LogicState = FighterLogicState.Startup,
            MoveId = MoveId,
            MoveStartedFrame = 0,
            MoveElapsedFrames = 0,
            PhaseRemainingFrames = definition.FindMoveById(MoveId)!.StartupFrames,
        };

    private static BattleState Step(BattleSimulation simulation, BattleState state, InputBits p1 = InputBits.None,
        InputBits p2 = InputBits.None) =>
        simulation.Step(state, new FrameInput(state.Frame, p1, p2)).State;

    private static BattleState Run(BattleSimulation simulation, BattleState state, params InputBits[] inputs)
    {
        foreach (InputBits bits in inputs)
            state = Step(simulation, state, bits);
        return state;
    }

    [Fact]
    public void GeneratedMode2ProfilePublishesTheAuditedWaveContract()
    {
        FighterDefinition definition = Load();
        MoveDefinition move = definition.FindMoveById(MoveId)!;
        Assert.Equal(("TerryPowerWave1050", 14, 2, 36, 52),
            (move.CommandId, move.StartupFrames, move.ActiveFrames, move.RecoveryFrames, move.TotalFrames));
        Assert.True(move.RequiresNoActiveProjectiles);
        Assert.Equal(17, move.GuardThreatFrames);
        Assert.Empty(move.Attacks);
        Assert.Equal(10, move.HurtboxTimeline!.Count);

        ProjectileDefinition projectile = Assert.Single(move.Projectiles);
        Assert.Equal(("TerryPowerWave1070", 4, 0, 64, 0, 301, 1),
            (projectile.ProjectileTypeId, projectile.SpeedX, projectile.SpeedY,
                projectile.Hit.OffsetForward, projectile.Hit.OffsetUp,
                projectile.LifetimeFrames, projectile.MaxAlive));
        Assert.Equal(40, projectile.EdgeBound);
        ProjectileTimeline timeline = projectile.Timeline!;
        Assert.True(timeline.ContactOnSpawnFrame);
        Assert.True(timeline.RemoveAfterFirstContact);
        Assert.True(timeline.RequestPauseOnHit);
        Assert.True(timeline.ProjectileClash);
        Assert.Equal(300, timeline.GuardThreatFrames);
        ProjectileHitSpan span = Assert.Single(timeline.HitSpans);
        Assert.Equal((1, 300, 9), (span.FirstFrame, span.LastFrame, span.GuardDamage));
        Assert.Equal((11, 13), (span.DynamicDamage!.NormalBase, span.DynamicDamage.CounterBase));
        Assert.Equal(AttackHeight.Mid, span.Hit.Height);
        Assert.True(span.Hit.LaunchOnAirborneOnly);
        Assert.Equal((FixedPoint.FromInt(-12), FixedPoint.FromInt(11), FixedPoint.FromInt(1), FixedPoint.FromInt(56)),
            (span.LocalHitbox.MinX, span.LocalHitbox.MaxX, span.LocalHitbox.MinY, span.LocalHitbox.MaxY));
    }

    [Fact]
    public void DefaultProfileDoesNotReceiveTheMode2Wave()
    {
        FighterDefinition definition = Load("default");
        Assert.Null(definition.FindMoveById(MoveId));
        Assert.DoesNotContain(definition.Commands, command => command.CommandId == "TerryPowerWave1050");
        Assert.Null(definition.FindMoveById("TerryPowerWave1070"));
    }

    [Fact]
    public void WaveSpawnsTheNativeProjectileAtTickFourteen()
    {
        FighterDefinition definition = Load();
        BattleState state = IntoWave(definition, out BattleSimulation simulation);
        for (int tick = 0; tick < 13; tick++)
        {
            state = Step(simulation, state);
            Assert.Empty(state.Projectiles);
        }

        state = Step(simulation, state);
        Assert.Equal(14, state.Frame);
        ProjectileState entity = Assert.Single(state.Projectiles);
        Assert.Equal((0, "TerryPowerWave1070", MoveId), (entity.OwnerFighterId, entity.TypeId, entity.SourceMoveId));
        Assert.Equal(FixedPoint.FromInt(18), entity.PositionX); // -50 + 64 + 4
        Assert.Equal(FixedPoint.FromInt(4), entity.VelocityX);
        Assert.Equal(301, entity.RemainingLifetime);
        Assert.Equal(FighterLogicState.Active, state.Fighter(0).LogicState);
    }

    [Fact]
    public void SpawnTickContactDealsNativeWeakDamageAndRemovesNextTick()
    {
        FighterDefinition definition = Load();
        BattleState state = IntoWave(definition, out BattleSimulation simulation);
        for (int tick = 0; tick < 14; tick++)
            state = Step(simulation, state);

        BattleStepResult hitStep = simulation.Step(state, FrameInput.Empty(state.Frame));
        state = hitStep.State;
        BattleEvent hit = Assert.Single(hitStep.Events, item => item.Type == BattleEventType.ProjectileHit);
        Assert.Equal(84, hit.Amount);
        Assert.Equal(916, state.Fighter(1).Health);
        Assert.Equal(FighterLogicState.Hitstun, state.Fighter(1).LogicState);
        Assert.Equal(FixedPoint.FromFraction(21, 2), state.Fighter(1).VelocityX);
        Assert.Equal(13, state.Fighter(1).HitstopRemainingFrames);
        Assert.Single(state.Projectiles);
        Assert.True(state.Projectiles[0].HasContact);

        state = Step(simulation, state);
        Assert.Empty(state.Projectiles);
    }

    [Fact]
    public void StandingBackGuardsTheNativeProjectileForNineChip()
    {
        FighterDefinition definition = Load();
        BattleState state = IntoWave(definition, out BattleSimulation simulation);
        for (int tick = 0; tick < 14; tick++)
            state = Step(simulation, state);

        BattleStepResult guardStep = simulation.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.Right));
        state = guardStep.State;
        BattleEvent guarded = Assert.Single(guardStep.Events, item => item.Type == BattleEventType.ProjectileBlocked);
        Assert.Equal(18, guarded.Amount);
        Assert.Equal(991, state.Fighter(1).Health);
        Assert.Equal(11, state.Fighter(1).HitstopRemainingFrames);
        Assert.Equal(FighterLogicState.Blockstun, state.Fighter(1).LogicState);
        Assert.Equal(FixedPoint.FromFraction(21, 2), state.Fighter(1).VelocityX);
    }

    [Fact]
    public void WaveTravelsToTheNativeEdgeBoundAndDisappears()
    {
        FighterDefinition definition = Load();
        BattleSimulation simulation = Simulation(definition);
        BattleState state = new(0, [ForcedMove(definition, 0, -150, Facing.Right),
            FighterState.Create(1, 1000, 150, Facing.Left) with
            {
                LogicState = FighterLogicState.Knockdown,
                StunRemainingFrames = 100,
            }], BattleState.CurrentStateVersion);
        for (int tick = 0; tick < 14; tick++)
            state = Step(simulation, state);

        int spawnFrame = state.Frame;
        FixedPoint lastX = FixedPoint.Zero;
        while (state.Projectiles.Count > 0)
        {
            lastX = state.Projectiles[0].PositionX;
            state = Step(simulation, state);
            Assert.True(state.Frame - spawnFrame < 90, "projectile must leave the native edge bound");
        }
        Assert.True(lastX <= FixedPoint.FromInt(204) && lastX > FixedPoint.FromInt(196),
            $"last projectile X was {lastX}");
    }

    [Fact]
    public void MirrorWaveSpawnsBehindTheFacedDirection()
    {
        FighterDefinition definition = Load();
        BattleSimulation simulation = Simulation(definition);
        BattleState state = new(0, [ForcedMove(definition, 0, 50, Facing.Left),
            FighterState.Create(1, 1000, -50, Facing.Right)], BattleState.CurrentStateVersion);
        for (int tick = 0; tick < 14; tick++)
            state = Step(simulation, state);
        ProjectileState entity = Assert.Single(state.Projectiles);
        Assert.Equal(FixedPoint.FromInt(-18), entity.PositionX);
        Assert.Equal(FixedPoint.FromInt(-4), entity.VelocityX);
        Assert.Equal(Facing.Left, entity.SpawnFacing);
    }

    [Fact]
    public void TwoMode2ProjectilesCancelEachOther()
    {
        FighterDefinition definition = Load();
        BattleSimulation simulation = Simulation(definition);
        BattleState state = new(0, [ForcedMove(definition, 0, -100, Facing.Right),
            ForcedMove(definition, 1, 100, Facing.Left)], BattleState.CurrentStateVersion);
        for (int tick = 0; tick < 14; tick++)
            state = Step(simulation, state);
        Assert.Equal(2, state.Projectiles.Count);
        int frames = 0;
        while (state.Projectiles.Count == 2 && frames < 40)
        {
            state = Step(simulation, state);
            frames++;
        }
        Assert.Empty(state.Projectiles);
        Assert.Equal(1000, state.Fighter(0).Health);
        Assert.Equal(1000, state.Fighter(1).Health);
        Assert.True(frames > 0 && frames < 30, $"unexpected clash timing {frames}");
    }

    [Fact]
    public void LiveProjectileBlocksTheNextWaveUntilItIsGone()
    {
        FighterDefinition definition = Load();
        var entity = new ProjectileState(1, 0, EntityId, MoveId,
            FixedPoint.FromInt(-100), FixedPoint.Zero, FixedPoint.FromInt(4), FixedPoint.Zero,
            RemainingLifetime: 8, SpawnFacing: Facing.Right);
        BattleState state = Duel(definition, -100, 100, [entity]);
        BattleSimulation simulation = Simulation(definition);

        InputBits[] motion = [InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right, InputBits.Right,
            InputBits.Right, InputBits.Right, InputBits.Right, InputBits.Right];
        foreach (InputBits bits in motion)
        {
            Assert.Single(state.Projectiles);
            BattleStepResult step = simulation.Step(state, new FrameInput(state.Frame, bits, InputBits.None));
            state = step.State;
            Assert.DoesNotContain(step.Events,
                item => item.Type == BattleEventType.MoveStarted && item.MoveId == MoveId);
        }
        Assert.Empty(state.Projectiles);
        BattleStepResult final = simulation.Step(state,
            new FrameInput(state.Frame, InputBits.Right | InputBits.LightPunch, InputBits.None));
        state = final.State;
        Assert.Contains(final.Events, item => item.Type == BattleEventType.MoveStarted && item.MoveId == MoveId);
        Assert.Equal(MoveId, state.Fighter(0).MoveId);
    }

    [Fact]
    public void LightPunchWaveCancelUsesTheAudited205Window()
    {
        FighterDefinition definition = Load();
        BattleSimulation simulation = Simulation(definition);
        BattleState state = Duel(definition, -18, 18);
        Assert.Equal("TerryStandLightPunch205", Run(simulation, state, InputBits.LightPunch).Fighter(0).MoveId);
        state = Run(simulation, state, InputBits.None, InputBits.Down, InputBits.Down | InputBits.Right,
            InputBits.Right);
        BattleStepResult step = simulation.Step(state, new FrameInput(state.Frame,
            InputBits.Right | InputBits.LightPunch, InputBits.None));
        state = step.State;
        Assert.Contains(step.Events, item => item.Type == BattleEventType.MoveStarted && item.MoveId == MoveId);
        Assert.Equal(MoveId, state.Fighter(0).MoveId);
        Assert.InRange(state.Fighter(0).MoveStartedFrame, 4, 6);
    }

    [Fact]
    public void HeavyPunchWaveCancelUsesTheAudited215Window()
    {
        FighterDefinition definition = Load();
        BattleSimulation simulation = Simulation(definition);
        BattleState state = Duel(definition, -18, 18);
        Assert.Equal("TerryStandHeavyPunch215", Run(simulation, state, InputBits.HeavyPunch).Fighter(0).MoveId);
        state = Run(simulation, state, InputBits.None, InputBits.None, InputBits.Down,
            InputBits.Down | InputBits.Right, InputBits.Right, InputBits.Right, InputBits.Right);
        BattleState before = state;
        BattleStepResult step = simulation.Step(state, new FrameInput(state.Frame,
            InputBits.Right | InputBits.LightPunch, InputBits.None));
        state = step.State;
        Assert.Equal(MoveId, state.Fighter(0).MoveId);
        Assert.True(state.Frame > before.Frame);
    }

    [Fact]
    public void WaveCancelIsRejectedAfterThe205Window()
    {
        FighterDefinition definition = Load();
        BattleSimulation simulation = Simulation(definition);
        BattleState state = Duel(definition, -18, 18);
        state = Run(simulation, state, InputBits.LightPunch, InputBits.None, InputBits.None,
            InputBits.None, InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right, InputBits.Right);
        BattleState before = state;
        BattleStepResult step = simulation.Step(state, new FrameInput(state.Frame,
            InputBits.Right | InputBits.LightPunch, InputBits.None));
        state = step.State;
        Assert.DoesNotContain(step.Events, item => item.Type == BattleEventType.MoveStarted && item.MoveId == MoveId);
        Assert.NotEqual(MoveId, state.Fighter(0).MoveId);
        Assert.True(state.Frame > before.Frame);
    }
}
