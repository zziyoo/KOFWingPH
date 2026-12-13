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
            Assert.Equal(1000, target.Health);
            Assert.Equal(FixedPoint.Zero, target.VelocityY);
            return;
        }
        Assert.True(target.Health < 1000, $"{moveId}/{typeId}/age={age} must actually hit");
        Assert.Equal(FighterLogicState.AirHitstun, target.LogicState);
        Assert.Equal(span.Hit.LaunchVelocityY, target.VelocityY);
        Assert.Equal(span.Hit.LaunchVelocityX * FixedPoint.FromInt(sign), target.VelocityX);
        bool rose = false, knockedDown = false, woke = false;
        for (int i = 0; i < 220; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            target = state.Fighter(1-seat);
            rose |= target.PositionY > FixedPoint.Zero;
            knockedDown |= target.LogicState == FighterLogicState.Knockdown;
            woke |= target.LogicState == FighterLogicState.Wakeup;
        }
        Assert.True(rose);
        Assert.True(knockedDown);
        Assert.True(woke);
        Assert.Equal(FighterLogicState.Standing, target.LogicState);
    }
}
