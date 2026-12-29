using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.PlayableDuelGate;

namespace NewKOF.BattleCore.Tests;

public sealed class ProjectileCounterGateTests
{
    private const InputBits A = InputBits.LightPunch;
    private const InputBits ABC = A | InputBits.HeavyPunch | InputBits.LightKick;
    private const string Wave = "TerryPowerWave1050";

    private static FightRoster Roster(int owner, bool launch = false)
    {
        // Only the opt-in additions on the real Mode 2 wave's HitDef spans change.
        var source = Load("mode2", root =>
        {
            var move = root["moves"]!.AsArray().Single(m => (string?)m!["moveId"] == Wave)!;
            var spans = move["projectiles"]![0]!["timeline"]!["hitSpans"]!.AsArray();
            foreach (var span in spans)
            {
                var bonus = new JsonObject
                {
                    ["extraDamage"] = 7, ["extraHitstopFrames"] = 3, ["extraHitstunFrames"] = 4
                };
                if (launch)
                    bonus["launch"] = JsonNode.Parse("""
                        {"velocityX":{"numerator":3,"denominator":1},"velocityY":{"numerator":5,"denominator":1},
                         "knockdownFrames":9,"wakeupFrames":2}
                        """);
                span!["hit"]!["counterHitBonus"] = bonus;
            }
        });
        var target = Load("default");
        return new FightRoster(owner == 0 ? source : target, owner == 0 ? target : source,
            usePlayerRecoveryRules: true);
    }

    private static BattleState Start(int owner, int sign, int distance = 156)
    {
        var source = FighterState.Create(owner, 1000, sign * (78 - distance), sign > 0 ? Facing.Right : Facing.Left);
        var target = FighterState.Create(1 - owner, 1000, sign * 78, sign > 0 ? Facing.Left : Facing.Right)
            with { Power = 2000 };
        return new BattleState(0, owner == 0 ? [source, target] : [target, source], BattleState.CurrentStateVersion);
    }

    private static InputBits QuarterCircle(int frame, int sign)
    {
        var toward = sign > 0 ? InputBits.Right : InputBits.Left;
        return frame switch { 0 => InputBits.Down, 1 => InputBits.Down | toward, 2 => toward | A, _ => 0 };
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(0, -1)]
    [InlineData(1, -1)]
    public void LiveContactIsIndependentOfTheSpawnLatch(int owner, int sign)
    {
        int victim = 1 - owner;
        var roster = Roster(owner);
        var targetBack = sign > 0 ? InputBits.Right : InputBits.Left;
        var targetForward = sign > 0 ? InputBits.Left : InputBits.Right;
        // 5A can be over by contact although the native wave latched counter damage.
        // Conversely, a new attack can start in flight without changing that payload.
        foreach (var (at, button, frame, phase, latched) in new[]
        {
            (10, A, 31, CounterHitPhase.None, true),
            (22, A, 31, CounterHitPhase.None, false),    // first recovery tick
            (23, A, 31, CounterHitPhase.Active, false),  // last active tick
            (27, A, 31, CounterHitPhase.Startup, false),
            (1, targetForward | A, 16, CounterHitPhase.Active, true), // 6A hitbox gap, contact at birth
            (28, ABC, 37, CounterHitPhase.None, false),  // first vulnerable MAX tick
            (0, targetBack, 36, CounterHitPhase.None, false) // hold away to guard
        })
        {
            bool guard = button == targetBack;
            bool counter = phase != CounterHitPhase.None;
            var steps = Run(roster, Start(owner, sign), 62, t =>
                Keys(t, owner, QuarterCircle(t, sign), guard || t == at ? button : 0));
            Assert.Equal(Wave, steps[2].State.Fighter(owner).MoveId);
            var wave = Assert.Single(steps[16].State.Projectiles);
            Assert.Equal(latched, wave.DynamicCounterHit);
            Assert.Equal(latched ? 124L : 105L, wave.DynamicDamagePayload);

            var before = steps[frame - 1].State.Fighter(victim);
            if (button == (targetForward | A))
            {
                Assert.Equal("TerryBackKnuckle300", before.MoveId);
                var move = roster.Fighter(victim).FindMoveById("TerryBackKnuckle300")!;
                Assert.Equal(4, before.MoveElapsedFrames + 1 - move.StartupFrames);
                Assert.DoesNotContain(move.Attacks, a => a.FirstActiveFrame <= 4 && a.LastActiveFrame >= 4);
                Assert.Contains(move.Attacks, a => a.LastActiveFrame < 4);
                Assert.Contains(move.Attacks, a => a.FirstActiveFrame > 4);
            }
            if (button == ABC)
            {
                Assert.Equal("TerryMaxActivate750", before.MoveId);
                Assert.Equal((FighterLogicState.Active, 8), (before.LogicState, before.MoveElapsedFrames));
                for (int t = at; t < frame; t++)
                    Assert.Equal(steps[at - 1].State.Projectiles, steps[t].State.Projectiles);
            }
            if (at == 22 || at == 23)
                Assert.Equal((FighterLogicState.Active, at - 21), (before.LogicState, before.PhaseRemainingFrames));

            var events = steps.SelectMany(s => s.Events).ToArray();
            var hit = Assert.Single(events, e => e.Type is BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked);
            Assert.Equal(guard ? BattleEventType.ProjectileBlocked : BattleEventType.ProjectileHit, hit.Type);
            Assert.Equal((frame, owner, victim, phase), (hit.Frame, hit.SourceFighterId, hit.TargetFighterId, hit.CounterPhase));
            Assert.Equal(counter ? 1 : 0, events.Count(e => e.CounterHit));
            int damage = guard ? 9 : (latched ? 99 : 84) + (counter ? 7 : 0);
            Assert.Equal(guard ? 18 : damage, hit.Amount);
            Assert.Equal(109, steps[^1].State.Fighter(owner).Power);
            var target = steps[frame].State.Fighter(victim);
            Assert.Equal(guard ? 18 : counter ? 23 : 19, target.StunRemainingFrames);
            Assert.Equal(guard ? 11 : counter ? 16 : 13, target.HitstopRemainingFrames);
            Assert.Equal(0, steps[frame].State.Fighter(owner).HitstopRemainingFrames);
            Assert.True(Assert.Single(steps[frame].State.Projectiles).HasContact);
            Assert.Empty(steps[frame + 1].State.Projectiles);
            Assert.Equal(1000 - damage, steps[^1].State.Fighter(victim).Health);
        }
    }

    [Theory]
    [InlineData(0, 1)] [InlineData(1, 1)] [InlineData(0, -1)] [InlineData(1, -1)]
    public void WaveLaunchReplacesGroundStunWithoutFreezingOwner(int owner, int sign)
    {
        var steps = Run(Roster(owner, launch: true), Start(owner, sign), 90, t =>
            Keys(t, owner, QuarterCircle(t, sign), t == 27 ? A : 0));
        var hit = Assert.Single(steps.SelectMany(s => s.Events), e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal((31, 91, CounterHitPhase.Startup), (hit.Frame, hit.Amount, hit.CounterPhase));
        var target = steps[hit.Frame].State.Fighter(1 - owner);
        Assert.Equal(0, steps[hit.Frame].State.Fighter(owner).HitstopRemainingFrames);
        Assert.Equal(16, target.HitstopRemainingFrames);
        Assert.Equal(0, target.StunRemainingFrames);
        Assert.Equal(3 * sign, target.VelocityX);
        Assert.Equal(5, target.VelocityY);
        Assert.Equal(9, target.LandingKnockdownFrames);
        Assert.Equal(2, target.LandingWakeupFrames);
        Assert.DoesNotContain(steps, s => s.State.Fighter(1 - owner).IsInAirTech);
        Assert.Contains(steps, s => s.State.Fighter(1 - owner).LogicState == FighterLogicState.Knockdown);
        Assert.Equal(FighterLogicState.Standing, steps[^1].State.Fighter(1 - owner).LogicState);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(0, -1)]
    [InlineData(1, -1)]
    public void MeleeAndWaveAgainstOneTargetOnlyInterruptItsAttackOnce(int owner, int sign)
    {
        var roster = Roster(owner);
        // Deliberately align two independent contacts. Capture an actual in-flight
        // 236A, then place it in the close duel one tick before 5A interrupts 5C.
        var sim = new BattleSimulation(roster);
        var flight = Start(owner, sign);
        for (int t = 0; t < 31; t++)
            flight = sim.Step(flight, Keys(t, owner, QuarterCircle(t, sign), 0)).State;
        var wave = Assert.Single(flight.Projectiles);
        Assert.False(wave.HasContact);
        var duel = Start(owner, sign, distance: 36);
        for (int t = 0; t < 31; t++)
            duel = sim.Step(duel, Keys(t, owner, t == 26 ? A : 0, t == 27 ? InputBits.HeavyPunch : 0)).State;
        var together = new BattleState(duel.Frame, duel.Fighters, duel.StateVersion,
            projectiles: [wave], nextProjectileId: flight.NextProjectileId);
        var steps = Run(roster, together, 40, FrameInput.Empty);
        var events = steps.SelectMany(s => s.Events).ToArray();
        var melee = Assert.Single(events, e => e.Type == BattleEventType.Hit);
        var shot = Assert.Single(events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal((31, 31), (melee.Frame, shot.Frame));
        Assert.Equal(CounterHitPhase.Startup, melee.CounterPhase);
        Assert.Equal(melee, Assert.Single(events, e => e.CounterHit));
        Assert.Equal(CounterHitPhase.None, shot.CounterPhase);
        Assert.Equal(81, shot.Amount); // round(84 * 0.97) against the jab's hit reaction, no +7
        Assert.Equal(155, steps[^1].State.Fighter(owner).Power); // 46 + 109, each credited once
        Assert.Equal(2030, steps[^1].State.Fighter(1 - owner).Power);
        Assert.Equal(2, steps[0].State.Fighter(1 - owner).Combo.Count);
        Assert.Equal(1000 - melee.Amount - shot.Amount, steps[^1].State.Fighter(1 - owner).Health);
    }
}
