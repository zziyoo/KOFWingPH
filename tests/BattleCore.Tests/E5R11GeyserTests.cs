using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class E5R11GeyserTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    public void Mode2MaxGeyser_AllThreeHelpersRetainHeldGroundGuard(int seat, bool heavy)
    {
        var fighter = Load("mode2");
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var fighters = new[] { FighterState.Create(0, 1000, -30, Facing.Right), FighterState.Create(1, 1000, 30, Facing.Left) };
        fighters[seat] = fighters[seat] with { Power = 1000, MaxModeRemainingFrames = 300 };
        var state = new BattleState(0, fighters, BattleState.CurrentStateVersion);
        InputBits forward = seat == 0 ? InputBits.Right : InputBits.Left;
        InputBits back = seat == 0 ? InputBits.Left : InputBits.Right;
        int blocked = 0;
        foreach (InputBits action in new[] { InputBits.Down, back, forward | (heavy ? InputBits.HeavyPunch : InputBits.LightPunch) }
                     .Concat(Enumerable.Repeat(InputBits.None, 240)))
        {
            var result = sim.Step(state, new FrameInput(state.Frame, seat == 0 ? action : forward|InputBits.Down,
                seat == 0 ? forward|InputBits.Down : action));
            state = result.State;
            Assert.NotEqual(FighterLogicState.AirHitstun, state.Fighter(1-seat).LogicState);
            blocked += result.Events.Count(e => e.Type == BattleEventType.ProjectileBlocked);
        }
        Assert.Equal(3, blocked);
        Assert.Equal(973, state.Fighter(1-seat).Health);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Mode2Wave_InitialCompensationDoesNotHitABRecoveryBehindOwner(int seat)
    {
        var fighter = Load("mode2");
        int sign = seat == 0 ? 1 : -1;
        var fighters = new[] { FighterState.Create(0, 1000, 0, Facing.Right),
            FighterState.Create(1, 1000, 0, Facing.Left) };
        fighters[seat] = fighters[seat] with { MoveId = "TerryPowerWave1050", MoveStartedFrame = 88,
            MoveElapsedFrames = 12, LogicState = FighterLogicState.Startup, PhaseRemainingFrames = 2 };
        fighters[1-seat] = fighters[1-seat] with { PositionX = FixedPoint.FromInt(-sign*5),
            MoveId = "TerryDodgeForward700", MoveStartedFrame = 73, MoveElapsedFrames = 27,
            LogicState = FighterLogicState.Recovery, PhaseRemainingFrames = 6 };
        var state = new BattleState(100, fighters, BattleState.CurrentStateVersion);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        bool spawned = false;
        for (int tick = 0; tick < 4; tick++)
        {
            var result = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));
            state = result.State;
            spawned |= state.Projectiles.Count > 0;
            Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.ProjectileHit);
        }
        Assert.True(spawned);
        Assert.Equal(1000, state.Fighter(1-seat).Health);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mode2Wave_InitialCompensationDoesNotEnlargeProjectileClash(bool left)
    {
        var fighter = Load("mode2");
        var move = fighter.Moves.Single(m => m.MoveId == "TerryPowerWave1050");
        var wave = Assert.Single(move.Projectiles);
        int sign = left ? -1 : 1;
        var facing = left ? Facing.Left : Facing.Right;
        var entities = new[] { 0, 1 }.Select(owner => new ProjectileState(owner+1, owner,
            wave.ProjectileTypeId, move.MoveId, FixedPoint.FromInt(owner*sign*60), FixedPoint.Zero,
            wave.SpeedX*FixedPoint.FromInt(sign), FixedPoint.Zero, wave.LifetimeFrames, facing)).ToArray();
        var state = new BattleState(0, new[] { FighterState.Create(0, 1000, -150, Facing.Right),
            FighterState.Create(1, 1000, 150, Facing.Left) }, BattleState.CurrentStateVersion,
            projectiles: entities, nextProjectileId: 3);
        var result = new BattleSimulation(new FightRoster(fighter, fighter)).Step(state,
            new FrameInput(0, InputBits.None, InputBits.None));
        Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.ProjectileClash);
        Assert.Equal(2, result.State.Projectiles.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Mode2Wave_AfterInitialFrameDoesNotHitTargetAlreadyBehindIt(int seat)
    {
        var fighter = Load("mode2");
        var move = fighter.Moves.Single(m => m.MoveId == "TerryPowerWave1050");
        var wave = Assert.Single(move.Projectiles);
        int sign = seat == 0 ? 1 : -1;
        var fighters = new[] { FighterState.Create(0, 1000, -150, Facing.Right),
            FighterState.Create(1, 1000, 150, Facing.Left) };
        fighters[1-seat] = fighters[1-seat] with { PositionX = FixedPoint.FromInt(sign*50) };
        var entity = new ProjectileState(1, seat, wave.ProjectileTypeId, move.MoveId,
            FixedPoint.FromInt(sign*100), FixedPoint.Zero, wave.SpeedX*FixedPoint.FromInt(sign),
            FixedPoint.Zero, wave.LifetimeFrames-5, seat == 0 ? Facing.Right : Facing.Left);
        var state = new BattleState(0, fighters, BattleState.CurrentStateVersion,
            projectiles: new[] { entity }, nextProjectileId: 2);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var result = sim.Step(state, new FrameInput(0, InputBits.None, InputBits.None));
        Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal(1000, result.State.Fighter(1-seat).Health);
        Assert.NotEmpty(result.State.Projectiles);
    }

    public static IEnumerable<object[]> Cases()
    {
        foreach (string mode in new[] { "default", "mode2" })
        {
            var fighter = Load(mode);
            foreach (var move in fighter.Moves.Where(m => m.MoveId.StartsWith("TerryPowerGeyser") ||
                         m.MoveId.StartsWith("TerryMaxPowerGeyser") || m.MoveId.StartsWith("TerryPowerHighAngleGeyser") ||
                         m.MoveId.StartsWith("TerryMaxHighAngleGeyser")))
            foreach (var projectile in move.Projectiles)
            foreach (var span in projectile.Timeline!.HitSpans)
            foreach (int seat in new[] { 0, 1 })
            foreach (string pose in new[] { "stand", "crouch", "air", "guard" })
                yield return new object[] { mode, move.MoveId, projectile.ProjectileTypeId, span.FirstFrame, seat, pose };
        }
    }

    private static FighterDefinition Load(string mode)
    {
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data/characters",
            "terry98-mvp-d-" + mode, mode + ".fighter.json"));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    [Fact]
    public void NormalGeyser_TracksNativeUpLaunchRatherThanWaveLiftTiming()
    {
        var fighter = Load("mode2");
        var move = fighter.Moves.Single(m => m.MoveId == "TerryPowerGeyserWeak3000");
        var definition = move.Projectiles.Single();
        var entity = new ProjectileState(1, 0, definition.ProjectileTypeId, move.MoveId,
            FixedPoint.Zero, FixedPoint.Zero, FixedPoint.Zero, FixedPoint.Zero, definition.LifetimeFrames-2, Facing.Right);
        var state = new BattleState(0, new[] { FighterState.Create(0, 1000, -150, Facing.Right),
            FighterState.Create(1, 1000, 65, Facing.Left) }, BattleState.CurrentStateVersion,
            projectiles: new[] { entity }, nextProjectileId: 2);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
        var heights = new List<double>();
        bool lifted = false;
        for (int tick = 0; tick < 150; tick++)
        {
            var before = state.Fighter(1);
            state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
            var after = state.Fighter(1);
            if (after.PositionY != before.PositionY && after.LaunchReaction?.IsInInitialFlight == true)
            { heights.Add(after.PositionY.ToDouble()); lifted = true; }
            if (lifted && after.LogicState == FighterLogicState.Knockdown) break;
        }
        // NativeADV mode2 CNS3020 after-command probe, distinct moving ticks65/66/84:
        // y=-12.5/-24.45/-124.39997, apex=-142.99994. Y is positive-up in Core.
        Assert.InRange(heights[0], 12.499, 12.501);
        Assert.InRange(heights[1], 24.449, 24.451);
        Assert.InRange(heights[13], 124.399, 124.402);
        Assert.InRange(heights.Max(), 142.999, 143.01);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void EveryGeyserSpan_AppliesAuthoredHitOrGuardReaction(
        string mode, string moveId, string typeId, int age, int seat, string pose)
    {
        var fighter = Load(mode);
        var move = fighter.Moves.Single(m => m.MoveId == moveId);
        var definition = move.Projectiles.Single(p => p.ProjectileTypeId == typeId);
        var span = definition.Timeline!.HitSpans.Single(s => s.FirstFrame == age);
        int sign = seat == 0 ? 1 : -1;
        var facing = seat == 0 ? Facing.Right : Facing.Left;
        var fighters = new[] { FighterState.Create(0, 1000, -150, Facing.Right),
            FighterState.Create(1, 1000, 150, Facing.Left) };
        fighters[1-seat] = fighters[1-seat] with { PositionX = FixedPoint.FromInt(sign * 65),
            LogicState = pose == "air" ? FighterLogicState.Airborne : pose == "crouch" ? FighterLogicState.Crouching : FighterLogicState.Standing,
            PositionY = FixedPoint.FromInt(pose == "air" ? 10 : 0),
            JumpKind = pose == "air" ? JumpKind.HighJump : JumpKind.None };
        var projectile = new ProjectileState(1, seat, typeId, moveId, FixedPoint.Zero, FixedPoint.Zero,
            FixedPoint.Zero, FixedPoint.Zero, definition.LifetimeFrames - age, facing);
        var state = new BattleState(0, fighters, BattleState.CurrentStateVersion,
            projectiles: new[] { projectile }, nextProjectileId: 2);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        InputBits guard = pose == "guard" ? (seat == 0 ? InputBits.Right : InputBits.Left) : InputBits.None;
        var result = sim.Step(state, new FrameInput(0, seat == 1 ? guard : InputBits.None, seat == 0 ? guard : InputBits.None));
        state = result.State;
        var target = state.Fighter(1-seat);
        if (pose == "guard")
        {
            Assert.Contains(result.Events, e => e.Type == BattleEventType.ProjectileBlocked);
            Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.ProjectileHit);
            Assert.Equal(FighterLogicState.Blockstun, target.LogicState);
            Assert.Equal(991, target.Health);
            Assert.Equal(FixedPoint.Zero, target.VelocityY);
            Assert.Equal(10.5*sign, target.VelocityX.ToDouble());
            return;
        }
        Assert.True(target.Health < 1000, $"{moveId}/{typeId}/age={age} must actually hit");
        Assert.Equal(FighterLogicState.AirHitstun, target.LogicState);
        Assert.Equal(span.Hit.LaunchVelocityY, target.VelocityY);
        Assert.Equal(span.Hit.LaunchVelocityX * FixedPoint.FromInt(sign), target.VelocityX);
        Assert.NotNull(target.LaunchReaction);
        bool rose = false, bounced = false, knockedDown = false, woke = false;
        for (int i = 0; i < 220; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            target = state.Fighter(1-seat);
            rose |= target.PositionY > FixedPoint.Zero;
            bounced |= target.LaunchReaction?.Phase == LaunchReactionPhase.Bounce;
            knockedDown |= target.LogicState == FighterLogicState.Knockdown;
            woke |= target.LogicState == FighterLogicState.Wakeup;
        }
        Assert.True(rose);
        Assert.True(bounced);
        Assert.True(knockedDown);
        Assert.True(woke);
        Assert.Equal(FighterLogicState.Standing, target.LogicState);
    }

    [Theory]
    [InlineData("TerryMaxPowerGeyser3050")]
    [InlineData("TerryMaxPowerGeyser3050Weak")]
    [InlineData("TerryMaxPowerGeyser3050Strong")]
    public void Mode2MaxGeyser_UsesActual3055HelperFormation(string moveId)
    {
        var move = Load("mode2").Moves.Single(m => m.MoveId == moveId);
        Assert.Equal(39, move.StartupFrames);
        Assert.Equal(new[] { 0, 12, 55 }, move.Projectiles.Select(p => p.SpawnAtActiveFrame));
        Assert.Equal(new[] { 16d, 16d, 80d }, move.Projectiles.Select(p => p.Hit.OffsetForward.ToDouble()));
        Assert.Equal(new[] { 6.5, 10, 9 }, move.Projectiles.Select(p => p.Hit.LaunchVelocityY.ToDouble()));
        Assert.Equal(new[] { 4.5, 2, 6 }, move.Projectiles.Select(p => p.Hit.LaunchVelocityX.ToDouble()));
    }

    [Theory]
    [InlineData(false, 369)]
    [InlineData(true, 284)]
    public void AirCounter_StopsAtAirNormalRecovery(bool recovery, int damage)
    {
        var fighter = Load("mode2");
        var move = fighter.Moves.Single(m => m.MoveId == "TerryPowerGeyserWeak3000");
        var air = fighter.Moves.Single(m => m.MoveId == "TerryAirHeavyPunch610");
        var definition = move.Projectiles.Single();
        int elapsed = recovery ? air.StartupFrames+air.ActiveFrames : air.StartupFrames;
        var fighters = new[] { FighterState.Create(0, 1000, -150, Facing.Right),
            FighterState.Create(1, 1000, 65, Facing.Left) with { PositionY = FixedPoint.FromInt(10),
                LogicState = FighterLogicState.AirAttack, JumpKind = JumpKind.HighJump,
                MoveId = air.MoveId, MoveStartedFrame = 100-elapsed,
                MoveElapsedFrames = elapsed, PhaseRemainingFrames = air.TotalFrames-elapsed } };
        var entity = new ProjectileState(1, 0, definition.ProjectileTypeId, move.MoveId,
            FixedPoint.Zero, FixedPoint.Zero, FixedPoint.Zero, FixedPoint.Zero, definition.LifetimeFrames-2, Facing.Right);
        var before = new BattleState(100, fighters, BattleState.CurrentStateVersion, projectiles: new[] { entity }, nextProjectileId: 2);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var after = sim.Step(before, FrameInput.Empty(before.Frame)).State;
        Assert.Equal(damage, 1000-after.Fighter(1).Health);
        // Replaying the same immutable checkpoint must select the same reaction and damage.
        var restored = sim.Step(before, FrameInput.Empty(before.Frame)).State;
        Assert.Equal(after.Fighter(1), restored.Fighter(1));
        Assert.Null(before.Fighter(1).LaunchReaction);
    }
}
