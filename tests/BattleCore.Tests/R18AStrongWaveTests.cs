using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R18AStrongWaveTests
{
    private static string Profile(string mode, string name) => Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "../../../../../data/characters", "terry98-mvp-d-" + mode, name));

    private static FighterDefinition Load(string mode)
    {
        string path = Profile(mode, mode + ".fighter.json");
        Assert.True(File.Exists(path), "R18-A requires the generated player profile: " + path);
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    private static string Id(string mode, bool strong) => "TerryPowerWave" +
        (mode == "default" ? strong ? "1010" : "1000" : strong ? "1060" : "1050");

    private static BattleState Step(BattleSimulation sim, BattleState s, int seat = 0, InputBits key = InputBits.None,
        InputBits defender = InputBits.None) => sim.Step(s,
            new FrameInput(s.Frame, seat == 0 ? key : defender, seat == 1 ? key : defender)).State;

    [Theory]
    [InlineData("default", 19, 58, 5)]
    [InlineData("mode2", 17, 57, 7)]
    public void StrongHasIndependentTimelineAndEditorFrameData(string mode, int spawn, int total, int speed)
    {
        var f = Load(mode);
        var move = f.FindMoveById(Id(mode, true))!;
        Assert.NotNull(move);
        Assert.Equal(total, move.TotalFrames);
        Assert.Equal(spawn, move.StartupFrames);
        Assert.Equal(78, move.PowerGainOnStart);
        Assert.Equal(11, move.ActionBufferFrames);
        Assert.Equal(FixedPoint.FromInt(speed), Assert.Single(move.Projectiles).SpeedX);
        Assert.Equal(mode == "default" ? 4 : 0, move.PositionSteps.Count);
        Assert.Null(f.FindMoveById(Id(mode == "default" ? "mode2" : "default", true)));
        var row = Assert.Single(MoveListBuilder.BuildRows(new FightRoster(f, f), 0), r => r.Move == move);
        Assert.Equal((spawn, 1, total - spawn - 1), (row.StartupFrames, row.ActiveFrames, row.RecoveryFrames));
        Assert.Equal(11, row.ActionBufferFrames);
        Assert.NotEmpty(row.FrameData.StunWindows);
        Assert.Equal(mode == "mode2", move.RequiresNoActiveProjectiles);
        Assert.Empty(move.Cancels);
        Assert.All(move.Projectiles.Single().Timeline!.HitSpans, span => {
            Assert.Equal(mode == "default" ? 14 : 13, span.DynamicDamage!.NormalBase);
            Assert.Equal(mode == "default" ? 16 : 15, span.DynamicDamage.CounterBase);
        });
        var editor = FighterAuthoring.Load(File.ReadAllText(Profile(mode, mode + ".fighter.json")));
        Assert.True(editor.Ok);
        Assert.Equal(78, editor.View!.Moves.Single(m => m.MoveId == move.MoveId).Resource.PowerGainOnStart);
        var binding = SpriteBinding.Parse(File.ReadAllText(Profile(mode, "binding.json")), "terry98-mvp-d-" + mode);
        Assert.Equal(mode == "default" ? 1010 : 1060, binding.Clips[binding.ResolveClip("", move.MoveId, "Startup")].Action);
        Assert.Equal(new[] {0, spawn - (mode == "default" ? 1 : 0)}, binding.SoundsFor(move.MoveId).Select(s => s.Tick));
        Assert.All(move.Projectiles, p => {
            Assert.Null(p.Interaction);
            Assert.All(p.Timeline!.HitSpans, h => { Assert.False(h.Hit.UniversalFollowUp); Assert.False(h.Hit.ForceKnockdown); });
        });
    }

    public static IEnumerable<object[]> Matrix() =>
        from mode in new[] {"default", "mode2"}
        from seat in new[] {0, 1}
        from strong in new[] {false, true}
        from guard in new[] {false, true}
        select new object[] { mode, seat, strong, guard };

    [Theory]
    [MemberData(nameof(Matrix))]
    public void RealWeakAndStrongInputsHitOrGuardOnBothSeats(string mode, int seat, bool strong, bool guard)
    {
        var f = Load(mode);
        var sim = new BattleSimulation(new FightRoster(f, f, usePlayerRecoveryRules: true));
        var s = new BattleState(0, [FighterState.Create(0, 1000, -60, Facing.Right),
            FighterState.Create(1, 1000, 60, Facing.Left)], BattleState.CurrentStateVersion);
        InputBits forward = seat == 0 ? InputBits.Right : InputBits.Left;
        s = Step(sim, s, seat, InputBits.Down);
        s = Step(sim, s, seat, InputBits.Down | forward);
        s = Step(sim, s, seat, forward | (strong ? InputBits.HeavyPunch : InputBits.LightPunch));
        Assert.Equal(Id(mode, strong), s.Fighter(seat).MoveId);
        Assert.Equal(strong ? 78 : 0, s.Fighter(seat).Power);
        var events = new List<BattleEvent>();
        for (int t = 0; t < 100; t++)
        {
            var result = sim.Step(s, new FrameInput(s.Frame,
                seat == 1 && guard ? forward : InputBits.None, seat == 0 && guard ? forward : InputBits.None));
            s = result.State;
            events.AddRange(result.Events);
        }
        var contact = Assert.Single(events, e => e.Type == (guard ? BattleEventType.ProjectileBlocked : BattleEventType.ProjectileHit));
        Assert.True(contact.Amount > 0);
        // Block event Amount is blockstun (18); chip is the authored 9 damage.
        Assert.Equal(1000 - (guard ? 9 : contact.Amount), s.Fighter(1-seat).Health);
        Assert.Equal((strong ? 78 : 0) + 109, s.Fighter(seat).Power);
        Assert.Equal(15, s.Fighter(1-seat).Power);
        Assert.False(s.Fighter(seat).IsInMove);
        Assert.False(s.Fighter(1-seat).IsInAirTech);
    }

    [Theory]
    [InlineData("default", 0)]
    [InlineData("default", 1)]
    [InlineData("mode2", 0)]
    [InlineData("mode2", 1)]
    public void WhiffSpawnMotionFreezeAndSnapshotReplay(string mode, int seat)
    {
        var f = Load(mode);
        var sim = new BattleSimulation(new FightRoster(f, f), new StageDefinition(-2000, 2000, 0, 32));
        var s = new BattleState(0, [FighterState.Create(0, 1000, -1000, Facing.Right),
            FighterState.Create(1, 1000, 1000, Facing.Left)], BattleState.CurrentStateVersion);
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        s = Step(sim, s, seat, InputBits.Down);
        s = Step(sim, s, seat, InputBits.Down | forward);
        s = Step(sim, s, seat, forward | InputBits.HeavyPunch);
        var move = f.FindMoveById(Id(mode, true))!;
        while (s.Projectiles.Count == 0)
        {
            Assert.True(s.Frame < 30);
            s = Step(sim, s);
        }
        var p = Assert.Single(s.Projectiles);
        Assert.Equal(2 + move.StartupFrames + 1, s.Frame);
        Assert.Equal(FixedPoint.FromInt(mode == "default" ? 5 : 7) * (seat == 0 ? 1 : -1), p.VelocityX);
        Assert.Equal(78, s.Fighter(seat).Power);
        var distance = (s.Fighter(seat).PositionX - FixedPoint.FromInt(seat == 0 ? -1000 : 1000)).ToDouble();
        Assert.InRange(Math.Abs(distance), mode == "default" ? 21.66 : 0, mode == "default" ? 21.68 : 0);
        // Actual actor HitStop cannot grant entry meter again; independent projectile clock remains live.
        var fighters = s.Fighters.Select(x => x with {HitstopRemainingFrames = 3}).ToArray();
        s = new BattleState(s.Frame, fighters, s.StateVersion, projectiles: s.Projectiles, nextProjectileId: s.NextProjectileId);
        var restored = new BattleState(s.Frame, s.Fighters, s.StateVersion, projectiles: s.Projectiles, nextProjectileId: s.NextProjectileId);
        var replay = new BattleSimulation(sim.Roster, new StageDefinition(-2000, 2000, 0, 32));
        for (int t = 0; t < 100; t++)
        {
            var input = FrameInput.Empty(s.Frame);
            var a = sim.Step(s, input);
            var b = replay.Step(restored, input);
            Assert.Equal(a.State.Fighters, b.State.Fighters);
            Assert.Equal(a.State.Projectiles, b.State.Projectiles);
            Assert.Equal(a.Events, b.Events);
            s = a.State; restored = b.State;
        }
        Assert.Equal(1000, s.Fighter(1-seat).Health);
        Assert.Equal(78, s.Fighter(seat).Power);
        Assert.False(s.Fighter(seat).IsInMove);
    }

    [Theory]
    [InlineData("default", 0)]
    [InlineData("default", 1)]
    [InlineData("mode2", 0)]
    [InlineData("mode2", 1)]
    public void StrongUsesTheExistingLightNormalCancelWindow(string mode, int seat)
    {
        var f = Load(mode);
        var sim = new BattleSimulation(new FightRoster(f, f));
        var actors = new[] {FighterState.Create(0, 1000, -180, Facing.Right),
            FighterState.Create(1, 1000, 180, Facing.Left)};
        var jab = f.FindMoveById("TerryStandLightPunch205")!;
        actors[seat] = actors[seat] with {LogicState = FighterLogicState.Startup, MoveId = jab.MoveId,
            MoveStartedFrame = 0, MoveElapsedFrames = 0, PhaseRemainingFrames = jab.StartupFrames};
        var s = new BattleState(0, actors, BattleState.CurrentStateVersion);
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        foreach (var key in new[] {InputBits.Down, InputBits.Down | forward, forward | InputBits.HeavyPunch,
                     InputBits.None, InputBits.None, InputBits.None})
        {
            s = Step(sim, s, seat, key);
            if (s.Fighter(seat).MoveId == Id(mode, true)) break;
        }
        Assert.Equal(Id(mode, true), s.Fighter(seat).MoveId);
        Assert.Equal(78, s.Fighter(seat).Power);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mode2WeakAndStrongClashBeforeEitherCanContactAFighter(bool mirror)
    {
        var f = Load("mode2");
        var sim = new BattleSimulation(new FightRoster(f, f), new StageDefinition(-600, 600, 0, 32));
        var s = new BattleState(0, [FighterState.Create(0, 1000, -180, Facing.Right),
            FighterState.Create(1, 1000, 180, Facing.Left)], BattleState.CurrentStateVersion);
        foreach (var input in new[] {
            new FrameInput(0, InputBits.Down, InputBits.Down),
            new FrameInput(1, InputBits.Down | InputBits.Right, InputBits.Down | InputBits.Left),
            new FrameInput(2, InputBits.Right | (mirror ? InputBits.LightPunch : InputBits.HeavyPunch),
                InputBits.Left | (mirror ? InputBits.HeavyPunch : InputBits.LightPunch))})
            s = sim.Step(s, input).State;
        var events = new List<BattleEvent>();
        for (int i = 0; i < 90; i++)
        {
            var step = sim.Step(s, FrameInput.Empty(s.Frame)); s = step.State; events.AddRange(step.Events);
        }
        Assert.Single(events, e => e.Type == BattleEventType.ProjectileClash);
        Assert.DoesNotContain(events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.All(s.Fighters, actor => Assert.Equal(1000, actor.Health));
        Assert.Empty(s.Projectiles);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void StrongClampsMotionAndProjectileLifetimeAtEitherBoardEdge(int seat)
    {
        foreach (string mode in new[] {"default", "mode2"})
        {
            var f = Load(mode);
            var move = f.FindMoveById(Id(mode, true))!;
            var sim = new BattleSimulation(new FightRoster(f, f), new StageDefinition(-235, 235, 0, 32));
            var actors = new[] {FighterState.Create(0, 1000, -200, Facing.Left),
                FighterState.Create(1, 1000, 200, Facing.Right)};
            actors[seat] = actors[seat] with {LogicState = FighterLogicState.Startup, MoveId = move.MoveId,
                MoveStartedFrame = 0, MoveElapsedFrames = 0, PhaseRemainingFrames = move.StartupFrames};
            // Already entered: preserve the authored outward facing for the edge sample.
            var s = new BattleState(1, actors, BattleState.CurrentStateVersion);
            for (int i = 0; i < 150; i++)
            {
                s = Step(sim, s);
                Assert.All(s.Fighters, actor => Assert.InRange(actor.PositionX.RawValue,
                    FixedPoint.FromInt(-235).RawValue, FixedPoint.FromInt(235).RawValue));
            }
            Assert.Empty(s.Projectiles);
            Assert.All(s.Fighters, actor => Assert.Equal(1000, actor.Health));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Mode2StrongCannotBypassTheWeakProjectilesOccupancyGate(int seat)
    {
        var f = Load("mode2");
        var sim = new BattleSimulation(new FightRoster(f, f), new StageDefinition(-2000, 2000, 0, 32));
        var s = new BattleState(0, [FighterState.Create(0, 1000, -1000, Facing.Right),
            FighterState.Create(1, 1000, 1000, Facing.Left)], BattleState.CurrentStateVersion);
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        foreach (var key in new[] {InputBits.Down, InputBits.Down | forward, forward | InputBits.LightPunch})
            s = Step(sim, s, seat, key);
        while (s.Fighter(seat).IsInMove) s = Step(sim, s);
        Assert.NotEmpty(s.Projectiles);
        foreach (var key in new[] {InputBits.Down, InputBits.Down | forward, forward | InputBits.HeavyPunch})
        {
            s = Step(sim, s, seat, key);
            Assert.NotEqual(Id("mode2", true), s.Fighter(seat).MoveId);
        }
        Assert.Equal(0, s.Fighter(seat).Power);
        Assert.Single(s.Projectiles);
    }

    public static IEnumerable<object[]> CloseContactMatrix() =>
        from seat in new[] {0, 1}
        from strong in new[] {false, true}
        from guard in new[] {false, true}
        from corner in new[] {false, true}
        select new object[] {seat, strong, guard, corner};

    [Theory]
    [MemberData(nameof(CloseContactMatrix))]
    public void Mode2CloseWaveConnectsBeforeFlyingPastTheTarget(int seat, bool strong, bool guard, bool corner)
    {
        var f = Load("mode2");
        var sim = new BattleSimulation(new FightRoster(f, f, usePlayerRecoveryRules: true),
            new StageDefinition(-235, 235, 0, 32));
        int actorX = corner ? 200 : -18;
        int targetX = corner ? 235 : 18;
        var actors = new[] {
            FighterState.Create(0, 1000, seat == 0 ? actorX : -targetX, Facing.Right),
            FighterState.Create(1, 1000, seat == 1 ? -actorX : targetX, Facing.Left)};
        var s = new BattleState(0, actors, BattleState.CurrentStateVersion);
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        foreach (var input in new[] {InputBits.Down, InputBits.Down | forward,
                     forward | (strong ? InputBits.HeavyPunch : InputBits.LightPunch)})
            s = Step(sim, s, seat, input);
        Assert.Equal(Id("mode2", strong), s.Fighter(seat).MoveId);
        var events = new List<BattleEvent>();
        for (int t = 0; t < 100; t++)
        {
            var step = sim.Step(s, new FrameInput(s.Frame,
                seat == 1 && guard ? forward : InputBits.None,
                seat == 0 && guard ? forward : InputBits.None));
            s = step.State;
            events.AddRange(step.Events);
        }
        Assert.Single(events, e => e.Type == (guard ? BattleEventType.ProjectileBlocked : BattleEventType.ProjectileHit));
        Assert.Equal(1000 - (guard ? 9 : strong ? 99 : 84), s.Fighter(1-seat).Health);
    }
}
