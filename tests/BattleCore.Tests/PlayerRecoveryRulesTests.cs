using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class PlayerRecoveryRulesTests
{
    private const InputBits A = InputBits.LightPunch, B = InputBits.LightKick;
    private const InputBits C = InputBits.HeavyPunch, D = InputBits.HeavyKick;
    private const InputBits AB = A | B;

    private static (BattleSimulation Sim, BattleState State) Game(bool scripted = false,
        int defenderHealth = 1000, bool mirror = false, bool secondUniversal = false,
        bool waveUniversal = false, bool forceKnockdown = false)
    {
        var commands = new[] {
            new CommandDefinition("Jab", [], A), new CommandDefinition("AirKick", [], B),
            new CommandDefinition("CD", [], C | D, exactButtons: true, priority: 10),
            new CommandDefinition("D", [], D, exactButtons: true),
            new CommandDefinition("Wave", [], A | C, exactButtons: true, priority: 10),
            new CommandDefinition("Launcher", [CommandDirection.Forward, CommandDirection.Down, CommandDirection.Forward],
                C, maxSequenceFrames: 10, buttonToleranceFrames: 0)
        };
        var profile = scripted
            ? new LaunchReactionProfile(4, FixedPoint.FromFraction(3, 4), 3, FixedPoint.FromFraction(1, 2),
                13, 25, 8, 3, 2, startInFall: true, groundTech: forceKnockdown
                    ? new GroundTechProfile(5, 28, 16, 8, FixedPoint.FromFraction(85, 100)) : null) : null;
        var moves = new[] {
            new MoveDefinition("StandLight", "Jab", 1, 4, 1, attacks: [
                new AttackDefinition(40, 40, 70, 110, firstActiveFrame: 0, lastActiveFrame: 0,
                    damage: 20, hitstopFrames: 2, contactGroup: 1),
                new AttackDefinition(40, 40, 70, 110, firstActiveFrame: 1, lastActiveFrame: 3,
                    damage: 30, contactGroup: 2, universalFollowUp: secondUniversal,
                    launchVelocityY: secondUniversal ? 9 : 0, knockdownFrames: secondUniversal ? 7 : 0)]),
            new MoveDefinition("AirLight", "AirKick", 1, 3, 1, MoveAllowedStates.Airborne,
                attacks: [new AttackDefinition(30, 30, 70, 110, damage: 20, contactGroup: 1)]),
            new MoveDefinition("Blowback", "CD", 1, 1, 1, attacks: [
                new AttackDefinition(30, 30, 70, 110, damage: 25, launchVelocityY: 7, knockdownFrames: 7)]),
            new MoveDefinition("Grab", "D", 1, 1, 1, throws: [new ThrowDefinition("Grab", 80, damage: 60)]),
            new MoveDefinition("Wave", "Wave", 1, 2, 1, projectiles: [
                new ProjectileDefinition("WaveEntity", new AttackDefinition(0, 0, 12, 12,
                    damage: 25, universalFollowUp: waveUniversal, forceKnockdown: forceKnockdown,
                    launchVelocityY: 7, knockdownFrames: 7), 2, maxAlive: 4)]),
            new MoveDefinition("Rising", "Launcher", 1, 2, 1,
                attacks: [new AttackDefinition(30, 45, 70, 110, damage: 40,
                    launchVelocityY: 8, knockdownFrames: 7, wakeupFrames: 5,
                    launchGravity: 1, launchReaction: profile, forceKnockdown: forceKnockdown)])
        };
        var fighter = new FighterDefinition("RecoveryRulesProbe", commands, moves,
            useCommandPriority: true, useStandardActionBuffer: true);
        int sign = mirror ? -1 : 1;
        Facing left = mirror ? Facing.Left : Facing.Right;
        Facing right = mirror ? Facing.Right : Facing.Left;
        var state = new BattleState(30, [
            FighterState.Create(0, 1000, -31 * sign, left),
            FighterState.Create(1, defenderHealth, 31 * sign, right)
        ], BattleState.CurrentStateVersion);
        return (new BattleSimulation(new FightRoster(fighter, fighter, usePlayerRecoveryRules: true)), state);
    }

    private static BattleStepResult Step(BattleSimulation sim, BattleState state,
        InputBits source = InputBits.None, InputBits target = InputBits.None) =>
        sim.Step(state, new FrameInput(state.Frame, source, target));

    private static BattleState Rising(BattleSimulation sim, BattleState state)
    {
        InputBits forward = state.Fighter(0).Facing == Facing.Right ? InputBits.Right : InputBits.Left;
        state = Step(sim, state, forward).State;
        state = Step(sim, state, InputBits.Down).State;
        state = Step(sim, state, forward | C).State;
        var contact = Step(sim, state);
        Assert.Contains(contact.Events, e => e.Type == BattleEventType.Hit && e.MoveId == "Rising");
        Assert.Equal(FighterLogicState.AirHitstun, contact.State.Fighter(1).LogicState);
        return contact.State;
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ARealGroundNormalAfterRisingLauncherBreaksInsteadOfPermittingItsNextHit(bool scripted, bool mirror)
    {
        var (sim, state) = Game(scripted, mirror: mirror);
        state = Rising(sim, state);
        while (state.Fighter(0).IsInMove)
            state = Step(sim, state).State;
        state = Step(sim, state, A).State;
        var hit = Step(sim, state);
        Assert.Contains(hit.Events, e => e.Type == BattleEventType.Hit && e.MoveId == "StandLight");
        Assert.Equal(940, hit.State.Fighter(1).Health);
        state = hit.State;
        for (int f = 0; f < 7; f++)
        {
            var next = Step(sim, state);
            Assert.DoesNotContain(next.Events, e => e.Type == BattleEventType.Hit);
            state = next.State;
        }
        Assert.Equal(940, state.Fighter(1).Health);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnflaggedLaunchUsesExistingAbGroundTechWindow(bool scripted)
    {
        var (sim, state) = Game(scripted);
        state = Rising(sim, state);
        for (int i = 0; i < 70 && (state.Fighter(1).VelocityY >= FixedPoint.Zero ||
             state.Fighter(1).PositionY > 10); ++i)
            state = Step(sim, state).State;
        state = Step(sim, state, target: AB).State;
        for (int i = 0; i < 4 && state.Fighter(1).LaunchReaction?.Phase != LaunchReactionPhase.Tech; ++i)
            state = Step(sim, state).State;
        Assert.Equal(LaunchReactionPhase.Tech, state.Fighter(1).LaunchReaction?.Phase);
        Assert.Equal(FighterLogicState.Wakeup, state.Fighter(1).LogicState);
    }

    private static BattleState WithAirborneDefender(BattleState state, FighterLogicState pose = FighterLogicState.Airborne) =>
        new(state.Frame, [state.Fighter(0), state.Fighter(1) with {
            LogicState = pose, PositionY = 50, VelocityY = -1,
            JumpKind = pose is FighterLogicState.Airborne or FighterLogicState.AirBlockstun ? JumpKind.HighJump : JumpKind.None,
            StunRemainingFrames = pose == FighterLogicState.AirBlockstun ? 4 : 0
        }], state.StateVersion);

    [Theory]
    [InlineData(FighterLogicState.Airborne, false)]
    [InlineData(FighterLogicState.AirHitstun, false)]
    [InlineData(FighterLogicState.AirBlockstun, false)]
    [InlineData(FighterLogicState.Airborne, true)]
    public void OrdinaryGroundOrAirButtonTriggersRollRegardlessOfPreviousFlight(FighterLogicState pose, bool sourceAirborne)
    {
        var (sim, initial) = Game();
        var state = WithAirborneDefender(initial, pose);
        if (sourceAirborne)
            state = new BattleState(state.Frame, [state.Fighter(0) with {
                LogicState = FighterLogicState.Airborne, PositionY = 35, JumpKind = JumpKind.HighJump
            }, state.Fighter(1)], state.StateVersion);
        state = Step(sim, state, sourceAirborne ? B : A).State;
        var hit = Step(sim, state);
        Assert.Equal(20, Assert.Single(hit.Events, e => e.Type == BattleEventType.Hit).Amount);
        Assert.Equal(1, hit.State.Fighter(1).RecoveryAfterHit.AutomaticAirTechTicks);
        Assert.Null(hit.State.Fighter(1).LaunchReaction);
        Assert.Equal(0, hit.State.Fighter(1).LandingKnockdownFrames);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    public void GroundBlockCdAndLethalHitsDoNotAutoTech(bool airborne, bool guard, bool lethal)
    {
        var (sim, state) = Game(defenderHealth: lethal ? 10 : 1000);
        if (airborne)
            state = WithAirborneDefender(state);
        InputBits press = airborne && !guard && !lethal ? C | D : A;
        InputBits defense = guard ? InputBits.Right : InputBits.None;
        state = Step(sim, state, press, defense).State;
        var contact = Step(sim, state, target: defense);
        Assert.Single(contact.Events, e => e.Type ==
            (guard ? BattleEventType.Blocked : BattleEventType.Hit));
        Assert.False(contact.State.Fighter(1).IsInAirTech);
        if (lethal)
            Assert.True(contact.State.Round.IsFinished);
        if (press == (C | D))
            Assert.Equal(7, contact.State.Fighter(1).LandingKnockdownFrames);
    }

    [Fact]
    public void TagCatchesAirTechExactlyOnceAndAppliesItsOwnKnockback()
    {
        var (sim, initial) = Game(secondUniversal: true);
        var state = WithAirborneDefender(initial);
        state = Step(sim, state, A).State;
        var hit = Step(sim, state);
        Assert.Equal(1, hit.State.Fighter(1).RecoveryAfterHit.AutomaticAirTechTicks);
        var saved = hit.State;
        var restored = new BattleState(saved.Frame, saved.Fighters, saved.StateVersion);
        var rebuilt = new BattleSimulation(sim.Roster);
        int laterHits = 0;
        for (int i = 0; i < 8; ++i)
        {
            var actual = Step(sim, saved);
            var replay = Step(rebuilt, restored);
            Assert.Equal(actual.State.Fighters, replay.State.Fighters);
            Assert.Equal(actual.Events, replay.Events);
            saved = actual.State;
            restored = replay.State;
            if (i < 2)
            {
                // The triggering hit's pause freezes the roll clock; no second damage yet.
                Assert.Equal(1, saved.Fighter(1).RecoveryAfterHit.AutomaticAirTechTicks);
                Assert.Equal(980, saved.Fighter(1).Health);
            }
            foreach (var evt in actual.Events.Where(e => e.Type == BattleEventType.Hit))
            {
                laterHits++;
                Assert.Equal(30, evt.Amount);
                Assert.False(saved.Fighter(1).IsInAirTech);
                Assert.Equal(9, saved.Fighter(1).VelocityY);
                Assert.Equal(7, saved.Fighter(1).LandingKnockdownFrames);
            }
        }
        Assert.Equal(1, laterHits);
        Assert.Equal(950, saved.Fighter(1).Health);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void ProjectilesOnlyCatchAirTechWhenTheirOwnHitIsTagged(bool universal, bool force)
    {
        var (sim, initial) = Game(waveUniversal: universal, forceKnockdown: force);
        var state = WithAirborneDefender(initial);
        state = Step(sim, Step(sim, state, A).State).State;
        Assert.True(state.Fighter(1).IsInAirTech);
        state = new BattleState(state.Frame, state.Fighters, state.StateVersion, projectiles: [
            new ProjectileState(1, 0, "WaveEntity", "Wave", state.Fighter(1).PositionX, state.Fighter(1).PositionY + 30,
                0, 0, 60)
        ], nextProjectileId: 2);
        var contact = Step(sim, state);
        Assert.Equal(universal, contact.Events.Any(e => e.Type == BattleEventType.ProjectileHit));
        Assert.Equal(!universal, contact.State.Fighter(1).IsInAirTech);
        Assert.Equal(universal ? 955 : 980, contact.State.Fighter(1).Health);
        if (force) Assert.True(contact.State.Fighter(1).RecoveryAfterHit.ForcedKnockdown);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ForcedKnockdownDisallowsAbButDoesNotRewriteHitOrPause(bool scripted)
    {
        var (sim, state) = Game(scripted, forceKnockdown: true);
        state = Rising(sim, state);
        for (int i = 0; i < 65 && state.Fighter(1).LogicState == FighterLogicState.AirHitstun; ++i)
        {
            state = Step(sim, state, target: (i & 1) == 0 ? AB : InputBits.None).State;
            Assert.NotEqual(LaunchReactionPhase.Tech, state.Fighter(1).LaunchReaction?.Phase);
        }
        Assert.Equal(960, state.Fighter(1).Health);
        Assert.Equal(FighterLogicState.Knockdown, state.Fighter(1).LogicState);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UniversalContactDoesNotCatchGroundTechEvenWithExplicitZeroProtection(bool scripted)
    {
        var (sim, state) = Game(scripted, secondUniversal: true);
        if (scripted)
        {
            var ground = new GroundTechProfile(5, 10, 2, 2, FixedPoint.FromFraction(85, 100), protectionFrames: 0);
            var profile = new LaunchReactionProfile(4, 0, 3, 1, 10, 5, 3, 2, 1, groundTech: ground);
            var victim = state.Fighter(1) with { LogicState = FighterLogicState.Wakeup, StunRemainingFrames = 9,
                LaunchReaction = new LaunchReactionState(profile, LaunchReactionPhase.Tech, 1) };
            // Seed only the late, tagged attack in this otherwise valid ground-roll snapshot.
            var source = state.Fighter(0) with { LogicState = FighterLogicState.Active, MoveId = "StandLight",
                MoveStartedFrame = state.Frame - 1, MoveElapsedFrames = 1, PhaseRemainingFrames = 4 };
            state = new BattleState(state.Frame, [source, victim], state.StateVersion);
        }
        else
        {
            state = Rising(sim, state);
            while (state.Fighter(1).VelocityY >= FixedPoint.Zero || state.Fighter(1).PositionY > 10)
                state = Step(sim, state).State;
            state = Step(sim, state, target: AB).State;
            while (state.Fighter(1).LaunchReaction?.Phase != LaunchReactionPhase.Tech)
                state = Step(sim, state).State;
            state = Step(sim, state, A).State;
        }
        int health = state.Fighter(1).Health;
        for (int t = 0; t < 4; ++t)
        {
            var next = Step(sim, state);
            Assert.DoesNotContain(next.Events, e => e.Type == BattleEventType.Hit);
            Assert.Equal(health, next.State.Fighter(1).Health);
            state = next.State;
        }
    }

    [Fact]
    public void NoRollOnNormalJumpLandingAndNoGroundThrowDuringAirTech()
    {
        var (sim, initial) = Game();
        var voluntary = WithAirborneDefender(initial);
        for (int t = 0; t < 40 && voluntary.Fighter(1).IsAirborne; ++t)
        {
            voluntary = Step(sim, voluntary, target: (t & 1) == 0 ? AB : InputBits.None).State;
            Assert.NotEqual(LaunchReactionPhase.Tech, voluntary.Fighter(1).LaunchReaction?.Phase);
        }
        Assert.True(voluntary.Fighter(1).LogicState is FighterLogicState.Standing or FighterLogicState.Landing);
        var state = WithAirborneDefender(initial);
        var victim = state.Fighter(1) with
        {
            LogicState = FighterLogicState.AirHitstun, JumpKind = JumpKind.None,
            RecoveryAfterHit = new HitRecoveryState(AutomaticAirTechTicks: 1)
        };
        state = new BattleState(state.Frame, [state.Fighter(0), victim], state.StateVersion);
        state = Step(sim, state, D).State;
        var attempted = Step(sim, state);
        Assert.Contains(attempted.Events, e => e.Type == BattleEventType.ThrowAttempt);
        Assert.DoesNotContain(attempted.Events, e => e.Type == BattleEventType.ThrowHit);
        Assert.Equal(victim.Health, attempted.State.Fighter(1).Health);
        Assert.True(attempted.State.Fighter(1).IsInAirTech);
    }

    [Fact]
    public void AuthoringLoaderExposesRecoveryFlagsWithOptOutAsDefault()
    {
        string evidence = Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json");
        var document = JsonNode.Parse(File.ReadAllText(evidence))!;
        var definition = FighterDataLoader.Load(document.ToJsonString());
        var attack = definition.Moves[0].Attacks[0];
        Assert.False(attack.UniversalFollowUp);
        Assert.False(attack.ForceKnockdown);
        document["moves"]![0]!["attacks"]![0]!["universalFollowUp"] = true;
        document["moves"]![0]!["attacks"]![0]!["forceKnockdown"] = true;
        var authoring = FighterAuthoring.Load(document.ToJsonString());
        Assert.True(authoring.Ok, authoring.Diagnostic?.Reason);
        Assert.True(authoring.View!.Moves[0].Attacks[0].UniversalFollowUp);
        Assert.True(authoring.View.Moves[0].Attacks[0].ForceKnockdown);
    }

    [Fact]
    public void RollPresentationUsesOwnAuthoredClipsAndHasAFacingRelativeFallback()
    {
        var (_, initial) = Game();
        FighterState falling = WithAirborneDefender(initial).Fighter(1) with {
            LogicState = FighterLogicState.AirHitstun, JumpKind = JumpKind.None,
            RecoveryAfterHit = new HitRecoveryState(AutomaticAirTechTicks: 6)
        };
        Assert.Equal("launch_AirTech", AirTechPose.Resolve(falling, true, true)?.SpriteClip);
        Assert.Equal("launch_Tech", AirTechPose.Resolve(falling, false, true)?.SpriteClip);
        Assert.Null(AirTechPose.Resolve(falling, false, false)?.SpriteClip);
        var left = AirTechPose.Resolve(falling, false, false)!.Value;
        var right = AirTechPose.Resolve(falling with { Facing = Facing.Right }, false, false)!.Value;
        Assert.Equal(5, left.Tick);
        Assert.Equal(-left.FallbackRotationDegrees, right.FallbackRotationDegrees);
        Assert.NotEqual(0, left.FallbackRotationDegrees);
        Assert.Null(AirTechPose.Resolve(falling with { RecoveryAfterHit = default }, false, false));
        Assert.Throws<ArgumentException>(() => new BattleState(initial.Frame, [initial.Fighter(0), falling], 28));
    }
}
