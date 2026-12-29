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
using NewKOF.Game;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class PlayerRecoveryRulesTests
{
    private const InputBits A = InputBits.LightPunch, B = InputBits.LightKick;
    private const InputBits C = InputBits.HeavyPunch, D = InputBits.HeavyKick;
    private const InputBits AB = A | B;

    private static (BattleSimulation Sim, BattleState State) Game(bool scripted = false,
        int defenderHealth = 1000, bool mirror = false, bool secondUniversal = false,
        bool waveUniversal = false, bool forceKnockdown = false, int rise = 0)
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
        var fighter = new FighterDefinition("RecoveryRulesProbe", commands, moves, movement: MovementDefinition.CreateDefault(rise),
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
    [InlineData(0, 1, true)]
    [InlineData(0, -1, false)]
    [InlineData(1, 1, false)]
    [InlineData(1, -1, true)]
    public void AutomaticRollAtEitherWallRisesTwentyFromContactOnlyOnce(int seat, int side, bool launched)
    {
        var (sim, initial) = Game(rise: 20);
        FighterState[] fighters = initial.Fighters.ToArray();
        fighters[seat] = fighters[seat] with {
            Facing = side == 1 ? Facing.Left : Facing.Right,
            PositionX = 640 * side, VelocityX = 2 * side,
            LogicState = launched ? FighterLogicState.AirHitstun : FighterLogicState.Airborne,
            PositionY = launched ? 32 : 20, VelocityY = launched ? -13 : 8,
            HitLaunchGravity = launched ? FixedPoint.FromFraction(1, 2) : null,
            JumpKind = launched ? JumpKind.None : JumpKind.HighJump
        };
        fighters[1 - seat] = fighters[1 - seat] with {
            Facing = side == 1 ? Facing.Right : Facing.Left, PositionX = 578 * side
        };
        var state = new BattleState(initial.Frame, fighters, initial.StateVersion);
        state = Step(sim, state, seat == 0 ? InputBits.None : A, seat == 0 ? A : InputBits.None).State;
        var legacy = new BattleSimulation(new FightRoster(sim.Roster.Player1, sim.Roster.Player2));
        FighterState original = Step(legacy, state).State.Fighter(seat);
        Assert.False(original.IsInAirTech);
        var hit = Step(sim, state);
        state = hit.State;
        var contact = state.Fighter(seat);
        Assert.Equal(1, contact.RecoveryAfterHit.AutomaticAirTechTicks);
        Assert.Equal(original.PositionY, contact.PositionY); // No teleport on contact.
        Assert.Equal(original.VelocityX, contact.VelocityX);
        Assert.Equal(FixedPoint.FromRaw(launched ? 276708 : 309476), contact.VelocityY);
        Assert.Equal(2, contact.HitstopRemainingFrames);
        var peak = contact.PositionY;
        for (int frame = 1; frame <= 80; ++frame)
        {
            var before = state.Fighter(seat);
            var step = Step(sim, state);
            state = step.State;
            var after = state.Fighter(seat);
            Assert.DoesNotContain(step.Events, e => e.Type == BattleEventType.Hit);
            Assert.Equal(640 * side, after.PositionX);
            if (frame <= 2)
            {
                Assert.Equal(contact.PositionY, after.PositionY);
                Assert.Equal(contact.VelocityY, after.VelocityY);
                Assert.Equal(1, after.RecoveryAfterHit.AutomaticAirTechTicks);
                continue;
            }
            if (after.PositionY == FixedPoint.Zero) break;
            Assert.Equal(before.VelocityY - FixedPoint.FromFraction(1, 2), after.VelocityY);
            Assert.Equal(frame - 1, after.RecoveryAfterHit.AutomaticAirTechTicks);
            if (after.PositionY > peak) peak = after.PositionY;
            if (frame == 2 + 9) Assert.Equal(peak, after.PositionY);
        }
        Assert.InRange((peak - contact.PositionY).RawValue, 20 * FixedPoint.Scale - 4, 20 * FixedPoint.Scale + 4);
        var landed = state.Fighter(seat);
        Assert.Equal(FighterLogicState.Standing, landed.LogicState);
        Assert.Equal(default, landed.RecoveryAfterHit);
        Assert.Equal(FixedPoint.Zero, landed.VelocityY);
        Assert.Null(landed.HitLaunchGravity);
    }

    [Fact]
    public void RecordedJabAndRollbackDuringHitstopProduceTheSameAutomaticFlight()
    {
        var (sim, initial) = Game(rise: 20);
        var start = WithAirborneDefender(initial);
        var recording = new TrainingRecordings();
        recording.StartRecording(start.Frame);
        var state = start;
        var steps = new List<BattleStepResult>();
        for (int i = 0; i < 50; ++i)
        {
            InputBits bits = i == 0 ? A : InputBits.None;
            recording.Current.Record(bits, state.Fighter(0).Facing);
            steps.Add(Step(sim, state, bits));
            state = steps[^1].State;
        }
        recording.StopRecording();
        Assert.True(steps[1].State.Fighter(1).VelocityY > 0);
        Assert.True(steps[2].State.Fighter(1).HitstopRemainingFrames > 0);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(1).LogicState);
        foreach (int cursor in new[] { 0, 1, 3, 10 })
        {
            Assert.True(recording.StartPlayback(loop: false));
            Assert.True(recording.Seek(cursor));
            var replay = new BattleSimulation(sim.Roster);
            state = cursor == 0 ? start : steps[cursor - 1].State;
            for (int i = cursor; i < steps.Count; ++i)
            {
                Assert.True(recording.TryNext(state.Fighter(0).Facing, out var input));
                var next = Step(replay, state, input);
                Assert.Equal(steps[i].State.Fighters, next.State.Fighters);
                Assert.Equal(steps[i].Events, next.Events);
                state = next.State;
            }
        }
    }

    [Theory]
    [InlineData(false, 25, 2)]
    [InlineData(true, 25, 2)]
    [InlineData(false, 0, 1)]
    [InlineData(true, 0, 1)]
    public void RiseIsDefenderAuthoredAndZeroKeepsTheOriginalVelocity(bool launcher, int numerator, int denominator)
    {
        var (_, initial) = Game();
        var file = Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json");
        var document = JsonNode.Parse(File.ReadAllText(file))!;
        Assert.Equal(FixedPoint.Zero, FighterDataLoader.Load(document.ToJsonString()).Movement.AutomaticAirTechRise);
        var movement = document["movement"]!;
        movement["automaticAirTechRise"] = new JsonObject { ["numerator"] = numerator, ["denominator"] = denominator };
        movement["jumpGravity"] = new JsonObject { ["numerator"] = 56, ["denominator"] = 100 };
        movement["velocityBeforeGravity"] = true; // Only applies while jumping, not in AirHitstun.
        var target = FighterDataLoader.Load(document.ToJsonString());
        var expected = FixedPoint.FromFraction(numerator, denominator);
        Assert.Equal(expected.ToDouble(), FighterAuthoring.FromDefinition(target).Movement.AutomaticAirTechRise);
        var attack = new AttackDefinition(40, 40, 70, 110, damage: 20, launchVelocityY: launcher ? 8 : 0,
            launchGravity: launcher ? FixedPoint.FromFraction(3, 4) : null, knockdownFrames: launcher ? 7 : 0);
        var source = new FighterDefinition("JabProbe", [new CommandDefinition("A", [], A)],
            [new MoveDefinition("Jab", "A", 1, 1, 1, attacks: [attack])]);
        var sim = new BattleSimulation(new FightRoster(source, target, usePlayerRecoveryRules: true));
        var state = Step(sim, WithAirborneDefender(initial), A).State;
        var baseline = Step(new BattleSimulation(new FightRoster(source, target)), state).State.Fighter(1);
        state = Step(sim, state).State;
        var contact = state.Fighter(1);
        Assert.Equal(1, contact.RecoveryAfterHit.AutomaticAirTechTicks);
        Assert.Equal(baseline.PositionY, contact.PositionY);
        Assert.Equal(baseline.HitLaunchGravity, contact.HitLaunchGravity);
        Assert.Equal(0, contact.LandingKnockdownFrames);
        if (expected == FixedPoint.Zero)
        {
            Assert.Equal(baseline.VelocityY, contact.VelocityY);
            return;
        }
        var peak = contact.PositionY;
        for (int tick = 1; tick <= 80 && state.Fighter(1).IsAirborne; ++tick)
        {
            state = Step(sim, state).State;
            if (state.Fighter(1).PositionY > peak) peak = state.Fighter(1).PositionY;
        }
        Assert.InRange((peak - contact.PositionY - expected).RawValue, -4L, 4L);
        Assert.False(state.Fighter(1).IsAirborne);
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(97, 1)]
    [InlineData(20, 0)]
    public void InvalidAutomaticRiseFailsAtLoad(int numerator, int denominator)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json");
        var document = JsonNode.Parse(File.ReadAllText(path))!;
        document["movement"]!["automaticAirTechRise"] =
            new JsonObject { ["numerator"] = numerator, ["denominator"] = denominator };
        Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(document.ToJsonString()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AirTechUsesActualSurvivalInPracticeAcrossLandingAndASecondJump(bool preventKnockout)
    {
        VerifySurvival(preventKnockout, 0);
        VerifySurvival(preventKnockout, 20);
    }

    private static void VerifySurvival(bool preventKnockout, int rise)
    {
        var (baseSim, initial) = Game(defenderHealth: 10, rise: rise);
        var sim = new BattleSimulation(baseSim.Roster, training: new TrainingRules {
            PreventKnockout = preventKnockout, HealthRecoveryPerFrame = 0,
        });
        var state = WithAirborneDefender(initial);
        state = Step(sim, state, A).State;
        var contact = Step(sim, state);
        state = contact.State;

        Assert.Equal(10, Assert.Single(contact.Events, e => e.Type == BattleEventType.Hit).Amount);
        Assert.Equal(preventKnockout ? 1 : 0, state.Fighter(1).Health);
        Assert.Equal(!preventKnockout, state.Round.IsFinished);
        if (!preventKnockout)
        {
            Assert.False(state.Fighter(1).IsInAirTech);
            Assert.True(state.Fighter(1).VelocityY < FixedPoint.Zero);
            return;
        }

        Assert.Equal(1, state.Fighter(1).RecoveryAfterHit.AutomaticAirTechTicks);
        Assert.Equal(rise > 0, state.Fighter(1).VelocityY > FixedPoint.Zero);
        Assert.Equal(0, AirTechPose.Resolve(state.Fighter(1), true, false)?.Tick);
        for (int i = 0; i < 90 && (state.Fighter(0).IsInMove || state.Fighter(1).IsAirborne); i++)
            state = Step(sim, state).State;
        Assert.Equal(FighterLogicState.Standing, state.Fighter(1).LogicState);
        Assert.False(state.Fighter(1).IsInAirTech);
        Assert.Equal(1, state.Fighter(1).Health);

        // True neutral jump again; no forced snapshot reset between the two rolls.
        for (int i = 0; i < 10 && !state.Fighter(1).IsAirborne; i++)
            state = Step(sim, state, target: InputBits.Up).State;
        Assert.True(state.Fighter(1).PositionY > 0);
        state = Step(sim, state, A).State;
        contact = Step(sim, state);
        Assert.Equal(1, Assert.Single(contact.Events, e => e.Type == BattleEventType.Hit).Amount);
        Assert.Equal(1, contact.State.Fighter(1).Health);
        Assert.False(contact.State.Round.IsFinished);
        Assert.Equal(1, contact.State.Fighter(1).RecoveryAfterHit.AutomaticAirTechTicks);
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

    // Restore old R17-Q snapshots (626A/C -> close 5C and jumping into 5A).
    // Already in the roll: never inject velocity again, even at pose zero in hitstop.
    [Theory]
    [InlineData(1605632, -753664, true, 3, 7)]  // 24.5 high, falling at 11.5
    [InlineData(393216, -851968, true, 1, 2)]   // 6 high, falling at 13
    [InlineData(2401240, 508560, false, 31, 33)] // still rising; no authored binding, default one-turn fallback
    public void OnlyAutomaticRollLimitsDescentAfterHitstop(
        long height, long velocity, bool launched, int ordinaryTicks, int rollTicks)
    {
        var motion = new MovementDefinition(2, 2, 3, 4, 7, FixedPoint.FromFraction(56, 100), 3);
        var fighter = new FighterDefinition("FallProbe", [], [], movement: motion);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter, usePlayerRecoveryRules: true));
        var victim = FighterState.Create(1, 1000, 100, Facing.Left) with {
            LogicState = FighterLogicState.AirHitstun, PositionY = FixedPoint.FromRaw(height),
            VelocityX = 2, VelocityY = FixedPoint.FromRaw(velocity), HitstopRemainingFrames = 13,
            HitLaunchGravity = launched ? FixedPoint.FromFraction(1, 2) : null
        };

        int FlightTicks(bool roll)
        {
            var state = new BattleState(100, [FighterState.Create(0, 1000, -100, Facing.Right),
                victim with { RecoveryAfterHit = roll ? new HitRecoveryState(AutomaticAirTechTicks: 1) : default }
            ], BattleState.CurrentStateVersion);
            for (int i = 0; i < 13; i++)
            {
                state = Step(sim, state).State;
                var frozen = state.Fighter(1);
                Assert.Equal(victim.PositionY, frozen.PositionY);
                Assert.Equal(victim.VelocityY, frozen.VelocityY);
                Assert.Equal(roll ? 1 : 0, frozen.RecoveryAfterHit.AutomaticAirTechTicks);
            }

            for (int tick = 1; tick <= 90; tick++)
            {
                FighterState before = state.Fighter(1);
                state = Step(sim, state).State;
                FighterState after = state.Fighter(1);
                Assert.Equal(before.PositionX + victim.VelocityX, after.PositionX);
                if (roll && tick < sim.Roster.AirTechAnimationFramesFor(1))
                    Assert.True(after.PositionY >= before.PositionY - 4);
                if (before.VelocityY > motion.JumpGravity)
                    Assert.Equal(before.PositionY + before.VelocityY - motion.JumpGravity, after.PositionY);
                if (after.PositionY == FixedPoint.Zero)
                {
                    Assert.Equal(FighterLogicState.Standing, after.LogicState);
                    Assert.False(after.IsInAirTech);
                    Assert.Equal(FixedPoint.Zero, after.VelocityY);
                    return tick;
                }
                Assert.Equal(roll, after.IsInAirTech);
                Assert.Equal(victim.VelocityX, after.VelocityX);
                Assert.Equal(before.VelocityY - (victim.HitLaunchGravity ?? motion.JumpGravity), after.VelocityY);
            }
            throw new InvalidOperationException("Air recovery never landed.");
        }

        Assert.Equal(ordinaryTicks, FlightTicks(false));
        Assert.Equal(rollTicks, FlightTicks(true));
    }

    [Fact]
    public void ScriptedLauncherStillFallsAtItsAuthoredSpeedBeforeAnyRoll()
    {
        var (sim, state) = Game(scripted: true);
        state = Rising(sim, state);
        bool sawFastDescent = false;
        for (int i = 0; i < 30; i++)
        {
            var before = state.Fighter(1);
            state = Step(sim, state).State;
            var after = state.Fighter(1);
            Assert.False(after.IsInAirTech);
            if (after.PositionY == FixedPoint.Zero) break;
            if (after.VelocityY < -4)
            {
                sawFastDescent = true;
                Assert.Equal(before.PositionY + after.VelocityY, after.PositionY);
            }
        }
        Assert.True(sawFastDescent);
    }

    [Fact]
    public void DifferentAuthoredRollLengthsResumeNaturalFlightAtTheirOwnPoseBoundaries()
    {
        var (baseSim, initial) = Game();
        var shortClip = new SpriteClipBinding(43, false, 0, 1, null, false);
        var longClip = shortClip with { StartTick = 1 };
        int p1Frames = shortClip.FirstPassFrames(new SpriteTimeline([9, 2, 3, -1], 0, false, firstFrame: 1));
        int p2Frames = longClip.FirstPassFrames(new SpriteTimeline([9, 3, 5, -1], 0, false, firstFrame: 1));
        var sim = new BattleSimulation(new FightRoster(baseSim.Roster.Player1, baseSim.Roster.Player2,
            usePlayerRecoveryRules: true, p1AirTechAnimationFrames: p1Frames, p2AirTechAnimationFrames: p2Frames));
        var state = new BattleState(initial.Frame,
            [ ..initial.Fighters.Select(f => f with {
                LogicState = FighterLogicState.AirHitstun, PositionY = 220, VelocityY = -8,
                RecoveryAfterHit = new HitRecoveryState(AutomaticAirTechTicks: 1)
            }) ], initial.StateVersion);

        for (int tick = 1; tick <= 8; tick++)
        {
            var next = Step(sim, state).State;
            for (int seat = 0; seat < 2; seat++)
            {
                var before = state.Fighter(seat);
                var after = next.Fighter(seat);
                var natural = before.VelocityY - FixedPoint.FromFraction(1, 2);
                int rollEnd = seat == 0 ? 5 : 7;
                Assert.Equal(before.PositionY + (tick < rollEnd ? -4 : natural), after.PositionY);
                Assert.Equal(natural, after.VelocityY);
                Assert.Equal(tick + 1, after.RecoveryAfterHit.AutomaticAirTechTicks);
                Assert.True(after.IsInAirTech);
            }
            state = next;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FallbackAirRollUsesNaturalFallOnTheFirstTickAfterItsLastPose(bool scriptedGravity)
    {
        int rollFrames = PlayerHitRecovery.DefaultGroundTech.DurationFrames;
        var (sim, initial) = Game();
        var victim = initial.Fighter(1) with {
            PositionX = 80,
            PositionY = 220,
            VelocityX = 1,
            VelocityY = -8,
            HitLaunchGravity = scriptedGravity ? FixedPoint.FromFraction(1, 2) : null,
            LogicState = FighterLogicState.AirHitstun,
            RecoveryAfterHit = new HitRecoveryState(AutomaticAirTechTicks: rollFrames - 1),
            HitstopRemainingFrames = 2
        };
        var state = new BattleState(initial.Frame, [initial.Fighter(0), victim],
            BattleState.CurrentStateVersion, superPause: new SuperPauseState(0, 3, 0));

        // Neither super freeze nor the remaining hitstop advances the authored pose clock.
        for (int i = 0; i < 5; i++)
        {
            state = Step(sim, state).State;
            var after = state.Fighter(1);
            Assert.Equal(victim.PositionY, after.PositionY);
            Assert.Equal(victim.VelocityY, after.VelocityY);
            Assert.Equal(victim.RecoveryAfterHit, after.RecoveryAfterHit);
        }

        state = Step(sim, state).State;
        var lastPose = state.Fighter(1);
        Assert.Equal(rollFrames, lastPose.RecoveryAfterHit.AutomaticAirTechTicks);
        Assert.Equal(victim.PositionY - 4, lastPose.PositionY);

        var restored = new BattleState(state.Frame, state.Fighters, state.StateVersion);
        var complete = Step(sim, state).State.Fighter(1);
        var replay = Step(new BattleSimulation(sim.Roster), restored).State.Fighter(1);
        var frameGravity = FixedPoint.FromFraction(1, 2);
        Assert.Equal(lastPose.PositionY + victim.VelocityY - frameGravity * (scriptedGravity ? 1 : 2),
            complete.PositionY);
        Assert.Equal(victim.VelocityY - frameGravity * 2, complete.VelocityY);
        Assert.Equal(victim.PositionX + 2, complete.PositionX);
        Assert.Equal(rollFrames + 1, complete.RecoveryAfterHit.AutomaticAirTechTicks);
        Assert.True(complete.IsInAirTech); // End of the motion clip is not a change in hit eligibility.
        Assert.Equal(complete, replay);
    }

    [Fact]
    public void FallbackDoesNotKeepTumblingAfterOneTurn()
    {
        var (_, initial) = Game();
        int duration = PlayerHitRecovery.DefaultGroundTech.DurationFrames;
        var finished = initial.Fighter(1) with {
            RecoveryAfterHit = new HitRecoveryState(AutomaticAirTechTicks: duration + 6),
        };
        Assert.Equal(0, AirTechPose.Resolve(finished, false, false)!.Value.FallbackRotationDegrees);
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
    [InlineData(false)]
    [InlineData(true)]
    public void ASeparateNormalRestartsAirTechAfterUniversalContactInTheSameFlight(bool projectile)
    {
        VerifyRestart(projectile, 0);
        VerifyRestart(projectile, 20);
    }

    private static void VerifyRestart(bool projectile, int rise)
    {
        var (sim, initial) = Game(secondUniversal: !projectile, waveUniversal: projectile, rise: rise);
        var state = WithAirborneDefender(initial);
        state = Step(sim, state, A).State;
        var first = Step(sim, state);
        state = first.State;
        Assert.Equal("StandLight", Assert.Single(first.Events, e => e.Type == BattleEventType.Hit).MoveId);
        var pose = AirTechPose.Resolve(state.Fighter(1), true, false);
        Assert.Equal(AirTechPose.AuthoredSpriteClip, pose?.SpriteClip);
        Assert.Equal(0, pose?.Tick);

        if (projectile)
        {
            // Let the first fighter's second contact group pass during the
            // protected roll. Otherwise it can legitimately catch the new launch.
            for (int i = 0; i < 20 && state.Fighter(0).IsInMove; i++)
            {
                var beforeWave = Step(sim, state);
                Assert.DoesNotContain(beforeWave.Events, e => e.Type == BattleEventType.Hit);
                state = beforeWave.State;
                Assert.True(state.Fighter(1).IsInAirTech);
            }
            Assert.False(state.Fighter(0).IsInMove);
            state = new BattleState(state.Frame, state.Fighters, state.StateVersion, projectiles: [
                new ProjectileState(1, 0, "WaveEntity", "Wave", state.Fighter(1).PositionX, state.Fighter(1).PositionY + 30,
                    0, 0, 60)
            ], nextProjectileId: 2);
        }

        var interrupted = false;
        for (int i = 0; i < 20 && (!interrupted || state.Fighter(0).IsInMove || state.Fighter(1).HitstopRemainingFrames > 0); i++)
        {
            var next = Step(sim, state);
            state = next.State;
            Assert.True(state.Fighter(1).PositionY > 0); // No artificial reset or landing between hits.
            if (next.Events.Any(e => e.Type == (projectile ? BattleEventType.ProjectileHit : BattleEventType.Hit)))
            {
                interrupted = true;
                Assert.False(state.Fighter(1).IsInAirTech);
                Assert.Null(AirTechPose.Resolve(state.Fighter(1), true, false));
            }
        }
        Assert.True(interrupted);
        state = Step(sim, state, A).State;
        var second = Step(sim, state);
        var target = second.State.Fighter(1);
        Assert.True(target.PositionY > 0);
        Assert.Equal("StandLight", Assert.Single(second.Events, e => e.Type == BattleEventType.Hit).MoveId);
        Assert.True(target.LastHitAttackStartFrame > first.State.Fighter(1).LastHitAttackStartFrame);
        Assert.Equal(1, target.RecoveryAfterHit.AutomaticAirTechTicks);
        if (rise > 0) Assert.Equal(first.State.Fighter(1).VelocityY, target.VelocityY);
        Assert.Equal(0, AirTechPose.Resolve(target, true, false)?.Tick);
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
        // Ground recovery ends in crouch/stand frames and must never be used in the air.
        Assert.Null(AirTechPose.Resolve(falling, false, true)?.SpriteClip);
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
