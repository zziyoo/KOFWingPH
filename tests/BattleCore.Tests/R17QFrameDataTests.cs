using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R17QFrameDataTests
{
    [Fact]
    public void ProjectileRecoveryStartsAfterFinalEmissionInsteadOfInternalActivePhase()
    {
        var hit = new AttackDefinition(0, 10, 5, 5);
        var move = new MoveDefinition("Wave", "A", 43, 101, 1,
            projectiles: [new ProjectileDefinition("Wave", hit, FixedPoint.One,
                spawnAtActiveFrame: 46, lifetimeFrames: 200)]);
        var fighter = new FighterDefinition("Test", [new CommandDefinition("A", [], InputBits.LightPunch)], [move]);
        var row = Assert.Single(MoveListBuilder.BuildRows(new FightRoster(fighter, fighter), 0));
        Assert.Equal(89, row.StartupFrames);
        Assert.Equal(1, row.ActiveFrames);
        Assert.Equal(55, row.RecoveryFrames);
    }

    [Fact]
    public void GapsAndTrailingInactiveTicksDoNotCountAsAttackFrames()
    {
        var move = new MoveDefinition("Strike", "A", 3, 10, 1, attacks: [
            new AttackDefinition(0, 10, 5, 5, firstActiveFrame: 2, lastActiveFrame: 3),
            new AttackDefinition(0, 10, 5, 5, firstActiveFrame: 7, lastActiveFrame: 7)]);
        var fighter = new FighterDefinition("Test", [new CommandDefinition("A", [], InputBits.LightPunch)], [move]);
        var row = Assert.Single(MoveListBuilder.BuildRows(new FightRoster(fighter, fighter), 0));
        Assert.Equal(5, row.StartupFrames);
        Assert.Equal(3, row.ActiveFrames);
        Assert.Equal(3, row.RecoveryFrames);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public void DefenderStunMatchesTheActualSettlementNotHitstopOrAttackerTiming(
        bool launch, bool guard, bool launchOnAirOnly)
    {
        var move = new MoveDefinition("Blow", "A", 1, 3, 8, attacks: [
            new AttackDefinition(40, 40, 70, 110, damage: 20, hitstunFrames: 21,
                blockstunFrames: 12, hitstopFrames: 4, launchVelocityY: launch ? 6 : 0,
                knockdownFrames: launch ? 9 : 0, launchOnAirborneOnly: launchOnAirOnly)]);
        var fighter = new FighterDefinition("Test", [new CommandDefinition("A", [], InputBits.LightPunch)], [move]);
        var roster = new FightRoster(fighter, fighter, usePlayerRecoveryRules: true);
        var sim = new BattleSimulation(roster);
        var battle = new BattleState(30, [FighterState.Create(0, 1000, -31, Facing.Right),
            FighterState.Create(1, 1000, 31, Facing.Left)], BattleState.CurrentStateVersion);
        var held = guard ? InputBits.Right : InputBits.None;
        var start = sim.Step(battle, new FrameInput(30, InputBits.LightPunch, held));
        var target = sim.Step(start.State, new FrameInput(31, InputBits.None, held)).State.Fighter(1);
        Assert.Equal(4, target.HitstopRemainingFrames);
        var row = Assert.Single(MoveListBuilder.BuildRows(roster, 0));
        var stun = Assert.Single(row.FrameData.StunWindows);
        Assert.Equal(new MoveFrameWindow(2, 4), stun.OwnerFrames);
        Assert.Equal(launchOnAirOnly, stun.LaunchOnAirborneOnly);
        Assert.True(row.AutoAirTechOnAirHit);
        Assert.False(Assert.Single(MoveListBuilder.BuildRows(new FightRoster(fighter, fighter), 0)).AutoAirTechOnAirHit);
        if (guard)
        {
            Assert.Equal(FighterLogicState.Blockstun, target.LogicState);
            Assert.Equal(12, stun.BlockstunFrames);
            Assert.Equal(target.StunRemainingFrames, stun.BlockstunFrames);
        }
        else if (launch && !launchOnAirOnly)
        {
            Assert.Equal(FighterLogicState.AirHitstun, target.LogicState);
            Assert.True(stun.UntilLanding);
            Assert.Null(stun.HitstunFrames);
        }
        else
        {
            Assert.Equal(FighterLogicState.Hitstun, target.LogicState);
            Assert.False(stun.UntilLanding);
            Assert.Equal(21, stun.HitstunFrames);
            Assert.Equal(target.StunRemainingFrames, stun.HitstunFrames);
        }
    }

    [Fact]
    public void ProjectileTimelineUsesEachLiveHitSpanInsteadOfItsPlaceholderHit()
    {
        var fallback = new AttackDefinition(0, 10, 5, 5, hitstunFrames: 30, blockstunFrames: 31);
        var box = new FixedRect(16, 79, 1, 48);
        var timeline = new ProjectileTimeline(11, [
            new ProjectileHitSpan(1, 8, box, new AttackDefinition(0, 10, 5, 5, blockstunFrames: 18,
                hitstunFrames: 19, launchVelocityY: 6, knockdownFrames: 8)),
            new ProjectileHitSpan(9, 12, box, new AttackDefinition(0, 10, 5, 5, blockstunFrames: 13,
                hitstunFrames: 19))]);
        var wave = new MoveDefinition("Wave", "A", 3, 12, 6, projectiles: [
            new ProjectileDefinition("Wave", fallback, 1, spawnAtActiveFrame: 2, timeline: timeline),
            new ProjectileDefinition("Simple", fallback, 1, spawnAtActiveFrame: 11)]);
        var spans = MoveFrameData.From(wave).StunWindows;
        Assert.Equal(3, spans.Count);
        Assert.Equal(new MoveFrameWindow(6, 6), spans[0].OwnerFrames);
        Assert.Equal(new MoveFrameWindow(1, 8), spans[0].ProjectileAge);
        Assert.Equal(new MoveFrameWindow(9, 12), spans[1].ProjectileAge);
        Assert.Null(spans[2].ProjectileAge);
        Assert.True(spans[0].UntilLanding);
        Assert.Equal(new int?[] { 18, 13, 31 }, spans.Select(s => s.BlockstunFrames));
        Assert.Equal(new int?[] { null, 19, 30 }, spans.Select(s => s.HitstunFrames));
    }

    [Fact]
    public void NonAttacksAndThrowsNeverBorrowFictitiousStunValues()
    {
        Assert.Empty(MoveFrameData.From(new MoveDefinition("Idle", "A", 1, 1, 1)).StunWindows);
        var grab = new MoveDefinition("Grab", "A", 1, 1, 1, throws: [new ThrowDefinition("G", 80)]);
        var stun = Assert.Single(MoveFrameData.From(grab).StunWindows);
        Assert.Equal(MoveStunSource.Throw, stun.Source);
        Assert.False(stun.UntilLanding);
        Assert.Null(stun.BlockstunFrames);
        Assert.Null(stun.HitstunFrames);
    }

    [Fact]
    public void SeparateContactGroupsKeepTheirOwnStunInActualFrameOrder()
    {
        var move = new MoveDefinition("Strike", "A", 1, 7, 1, attacks: [
            new AttackDefinition(0, 10, 5, 5, firstActiveFrame: 4, lastActiveFrame: 6,
                blockstunFrames: 17, hitstunFrames: 12, contactGroup: 2),
            new AttackDefinition(0, 10, 5, 5, firstActiveFrame: 0, lastActiveFrame: 3,
                blockstunFrames: 18, hitstunFrames: 13, contactGroup: 1)]);
        var spans = MoveFrameData.From(move).StunWindows;
        Assert.Equal(new int?[] { 18, 17 }, spans.Select(s => s.BlockstunFrames));
        Assert.Equal(new int?[] { 13, 12 }, spans.Select(s => s.HitstunFrames));
    }
}
