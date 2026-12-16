using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class ProjectileDebugBoxTests
{
    private static readonly AttackDefinition Attack = new(0, 0, 1, 1);
    private static ProjectileDefinition Definition(bool spawnHit = false) =>
        new("Wave", Attack, 5, lifetimeFrames: 12,
            timeline: new ProjectileTimeline(6,
                [new ProjectileHitSpan(2, 3, new FixedRect(28, 107, 1, 40), Attack),
                 new ProjectileHitSpan(4, 4, new FixedRect(-3, 56, 2, 96), Attack)],
                contactOnSpawnFrame: spawnHit));

    private static ProjectileState Entity(int age, Facing facing) =>
        new(1, 0, "Wave", "WaveMove", 100, 10, 0, 0, 12 - age, facing);

    [Theory]
    [InlineData(2, Facing.Right, 128, 207, 11, 50)]
    [InlineData(2, Facing.Left, -7, 72, 11, 50)]
    [InlineData(4, Facing.Right, 97, 156, 12, 106)]
    [InlineData(4, Facing.Left, 44, 103, 12, 106)]
    public void OverlayUsesCurrentContactGeometryAndSpawnFacing(int age, Facing facing,
        int l, int r, int b, int t) =>
        Assert.Equal(new FixedRect(l, r, b, t), BattleSimulation.ProjectileHitboxForDisplay(Entity(age, facing), Definition()));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(11)]
    public void NoYellowBoxInInactivePhases(int age) =>
        Assert.Null(BattleSimulation.ProjectileHitboxForDisplay(Entity(age, Facing.Right), Definition()));

    [Fact]
    public void NativeSpawnContactMirrorsFirstSpanAtAgeZero() =>
        Assert.Equal(new FixedRect(-7, 72, 11, 50),
            BattleSimulation.ProjectileHitboxForDisplay(Entity(0, Facing.Left), Definition(spawnHit: true)));

    [Fact]
    public void SpentReversedAndPausedEntitiesAreNotYellowAttacks()
    {
        var state = Entity(2, Facing.Right);
        var definition = Definition();
        Assert.Null(BattleSimulation.ProjectileHitboxForDisplay(state with { HasContact = true }, definition));
        Assert.Null(BattleSimulation.ProjectileHitboxForDisplay(state with { Reversed = true }, definition));
        Assert.Null(BattleSimulation.ProjectileHitboxForDisplay(state with { EntityHitstopRemainingFrames = 1 }, definition));
    }

    [Fact]
    public void LegacyNoTimelineStillShowsSymmetricCollisionBounds() =>
        Assert.Equal(new FixedRect(90, 110, -20, 40),
            BattleSimulation.ProjectileHitboxForDisplay(Entity(2, Facing.Left) with { SpawnFacing = null },
                new ProjectileDefinition("Wave", new AttackDefinition(0, 0, 10, 30), 5, lifetimeFrames: 12)));
}

