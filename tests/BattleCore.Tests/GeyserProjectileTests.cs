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
/// MVP-E E3：Power Geyser Helper（原版 State 3020）作为定点、多段命中实体。
///
/// <para>原版无速度、24 tick 生命、AnimElem 3..10 命中、Clsn1 随动画升高；
/// E3 允许 speedX = 0，并把 state3020 绑定为实体动画。</para>
/// </summary>
public sealed class GeyserProjectileTests
{
    private static string Profile() => Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "..",
        "data", "characters", "terry98-mvp-d-default", "default.fighter.json"));

    private static FighterDefinition Load()
    {
        string path = Profile();
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    [Fact]
    public void GeneratedProfile_ContainsStationaryGeyser()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        foreach (string moveId in new[] { "TerryPowerGeyserWeak3000", "TerryPowerGeyserStrong3010" })
        {
            MoveDefinition move = fighter.FindMoveById(moveId)!;
            ProjectileDefinition projectile = Assert.Single(move.Projectiles);
            Assert.Equal("TerryPowerGeyser3020", projectile.ProjectileTypeId);
            Assert.Equal(FixedPoint.Zero, projectile.SpeedX);
            Assert.Equal(FixedPoint.Zero, projectile.SpeedY);
            Assert.Equal(24, projectile.LifetimeFrames);
            Assert.Equal(0, projectile.SpawnAtActiveFrame);
            ProjectileTimeline timeline = projectile.Timeline!;
            Assert.Equal(24, timeline.MovementFrames);
            Assert.Equal(3, timeline.HitSpans.Count);
            Assert.Equal((2, 2), (timeline.HitSpans[0].FirstFrame, timeline.HitSpans[0].LastFrame));
            Assert.Equal((3, 3), (timeline.HitSpans[1].FirstFrame, timeline.HitSpans[1].LastFrame));
            Assert.Equal((4, 10), (timeline.HitSpans[2].FirstFrame, timeline.HitSpans[2].LastFrame));
            // CNS3020: ifelse(root,var(6),48,37), so48 is Counter only.
            Assert.Equal(37, timeline.HitSpans[0].DynamicDamage!.NormalBase);
            Assert.Equal(48, timeline.HitSpans[0].DynamicDamage!.CounterBase);
            Assert.Equal(FixedPoint.FromInt(136), timeline.HitSpans[2].LocalHitbox.MaxY);
        }
    }

    [Fact]
    public void GeyserHitsStandingOpponent()
    {
        if (!File.Exists(Profile()))
            return;
        FighterDefinition fighter = Load();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -30, Facing.Right) with { Power = 1000 },
            FighterState.Create(1, 1000, 30, Facing.Left),
        }, BattleState.CurrentStateVersion);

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
            state = sim.Step(state, new FrameInput(state.Frame, input, InputBits.None)).State;
        for (int i = 0; i < 200; i++)
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;

        Assert.True(state.Fighter(1).Health < 1000,
            $"expected geyser damage, health={state.Fighter(1).Health}");
        Assert.Equal(0, state.Fighter(0).Power);
    }
}
