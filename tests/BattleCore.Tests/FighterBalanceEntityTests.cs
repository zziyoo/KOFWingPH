using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class FighterBalanceEntityTests
{
    private static (BattleSimulation Sim, BattleStepResult Spawn) Cast(
        bool timeline, bool onSpawn = false, bool reflect = false, bool guard = false, int casterHealth = 1000)
    {
        var hit = new AttackDefinition(108, 40, 14, 16, damage: timeline ? 0 : 40,
            hitstunFrames: 9, blockstunFrames: 5, getPowerHit: 13, givePowerHit: 7,
            getPowerGuard: 11, givePowerGuard: 3);
        var clock = timeline ? new ProjectileTimeline(40, [
            new ProjectileHitSpan(1, 39, new FixedRect(-14, 14, -16, 16), hit, guardDamage: 20,
                dynamicDamage: new DynamicAttackDamage(40, 40, false, useVariance: false))
        ], contactOnSpawnFrame: onSpawn, latchesDynamicDamageAtSpawn: onSpawn) : null;
        var shot = new ProjectileDefinition("Pulse", hit, 8, timeline: clock,
            interaction: new ProjectileInteractionProfile(reflectable: true));
        var caster = new FighterDefinition("Prism", [new CommandDefinition("Fire", [], InputBits.LightPunch)],
            [new MoveDefinition("Cast", "Fire", 1, 2, 1, projectiles: [shot])],
            damageRules: new DynamicDamageRules(DamageRatio.One, new(2, 1), new(1, 2), DamageRatio.One, 0, 0),
            outgoingDamageMultiplier: 1.5m, incomingDamageMultiplier: 0.6m);
        var reflector = new FighterDefinition("Lens", [new CommandDefinition("Turn", [], InputBits.LightKick)],
            [new MoveDefinition("Return", "Turn", 1, 6, 1, reversals: [
                new MoveReversal(0, 6, [new FixedRect(-30, 30, 0, 80)], 0, 0, ProjectileResponse.Reflect)])],
            damageRules: new DynamicDamageRules(DamageRatio.One, DamageRatio.One, new(3, 4), DamageRatio.One, 0, 0),
            outgoingDamageMultiplier: 2.5m, incomingDamageMultiplier: 0.8m);
        var sim = new BattleSimulation(new FightRoster(caster, reflector));
        var start = new BattleState(0, [
            FighterState.Create(0, 1000, -60, Facing.Right) with { Health = casterHealth },
            FighterState.Create(1, 1000, 60, Facing.Left)
        ], BattleState.CurrentStateVersion);
        var active = sim.Step(start, new FrameInput(0, InputBits.LightPunch,
            reflect ? InputBits.LightKick : InputBits.None));
        return (sim, sim.Step(active.State, new FrameInput(1, InputBits.None,
            guard ? InputBits.Right : InputBits.None)));
    }

    [Theory]
    [InlineData(false, false, false, 48)] // fixed projectile
    [InlineData(false, false, true, 0)]
    [InlineData(true, false, false, 72)] // Helper at contact: 40 × 2 × 3/4 → 60, then 1.5 × 0.8
    [InlineData(true, false, true, 18)]  // chip: 20 × 3/4 → 15
    [InlineData(true, true, false, 72)] // native spawn tick with latched payload
    [InlineData(true, true, true, 18)]
    public void EntityScalesOnlyTheSettledDamage(bool timeline, bool onSpawn, bool guard, int damage)
    {
        var (sim, spawn) = Cast(timeline, onSpawn, guard: guard);
        var entity = Assert.Single(spawn.State.Projectiles);
        Assert.Equal(onSpawn ? 40L : (long?)null, entity.DynamicDamagePayload);
        var step = onSpawn ? spawn : sim.Step(spawn.State,
            new FrameInput(spawn.State.Frame, InputBits.None, guard ? InputBits.Right : InputBits.None));
        AssertContact(step, 0, guard, damage);
        var next = sim.Step(step.State, FrameInput.Empty(step.State.Frame));
        Assert.Equal(1000 - damage, next.State.Fighter(1).Health);
        Assert.DoesNotContain(next.Events, e => e.Type is BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked);
    }

    [Theory]
    [InlineData(false, 60)] // original dynamic attack stays ×2, native defense ×1/2, new owner ×2.5, target ×0.6
    [InlineData(true, 15)]
    public void ReflectedHelperUsesCurrentOwnerEvenAfterRestore(bool guard, int damage)
    {
        var (sim, spawn) = Cast(timeline: true, reflect: true);
        var turn = sim.Step(spawn.State, FrameInput.Empty(spawn.State.Frame));
        var returned = Assert.Single(turn.State.Projectiles);
        Assert.Equal((0, 1, 1), (returned.DefinitionOwner, returned.OwnerFighterId, returned.ReflectionCount));
        Assert.Equal(40L, returned.DynamicDamagePayload);
        var reflected = Assert.Single(turn.Events, e => e.Type == BattleEventType.ProjectileReflected);
        Assert.Equal(returned.ProjectileId, reflected.ProjectileId);
        Assert.All(turn.State.Fighters, f => Assert.Equal(1000, f.Health));

        var live = turn.State;
        var replay = new BattleSimulation(sim.Roster);
        var restored = new BattleState(live.Frame, live.Fighters, live.StateVersion,
            projectiles: live.Projectiles, nextProjectileId: live.NextProjectileId);
        while (live.Frame < 40)
        {
            var input = new FrameInput(live.Frame, guard ? InputBits.Left : InputBits.None, InputBits.None);
            var step = sim.Step(live, input);
            var copy = replay.Step(restored, input);
            Assert.Equal(step.Events, copy.Events);
            Assert.Equal(step.State.Fighters, copy.State.Fighters);
            Assert.Equal(step.State.Projectiles, copy.State.Projectiles);
            if (step.State.Fighter(0).Health < 1000)
            {
                AssertContact(step, 1, guard, damage);
                return;
            }
            live = step.State;
            restored = copy.State;
        }
        Assert.Fail("Reflected entity did not reach its original caster.");
    }

    [Theory]
    [InlineData(false, 60)]
    [InlineData(true, 15)]
    public void ReflectedDamageAtKoThresholdCreditsOnlyTheNewOwner(bool guard, int health)
    {
        var (sim, spawn) = Cast(timeline: true, reflect: true, casterHealth: health);
        var turn = sim.Step(spawn.State, FrameInput.Empty(spawn.State.Frame));
        Assert.Single(turn.Events, e => e.Type == BattleEventType.ProjectileReflected);
        var state = turn.State;
        var events = new List<BattleEvent>();
        while (state.Frame < 40)
        {
            var step = sim.Step(state, new FrameInput(state.Frame, guard ? InputBits.Left : InputBits.None, InputBits.None));
            events.AddRange(step.Events);
            state = step.State;
        }
        var contact = Assert.Single(events, e => e.Type is BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked);
        Assert.Equal(guard ? BattleEventType.ProjectileBlocked : BattleEventType.ProjectileHit, contact.Type);
        Assert.Equal((1, 0, guard ? 5 : health), (contact.SourceFighterId, contact.TargetFighterId, contact.Amount));
        Assert.Equal(RoundOutcome.P2Win, state.Round.Outcome);
        Assert.Equal(1, Assert.Single(events, e => e.Type == BattleEventType.Knockout).SourceFighterId);
        Assert.Single(events, e => e.Type == BattleEventType.RoundEnded);
    }

    private static void AssertContact(BattleStepResult step, int owner, bool guard, int damage)
    {
        var contact = Assert.Single(step.Events, e => e.Type is BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked);
        Assert.Equal(guard ? BattleEventType.ProjectileBlocked : BattleEventType.ProjectileHit, contact.Type);
        Assert.Equal((owner, 1 - owner), (contact.SourceFighterId, contact.TargetFighterId));
        Assert.Equal(guard ? 5 : damage, contact.Amount); // ProjectileBlocked carries blockstun.
        var target = step.State.Fighter(1 - owner);
        Assert.Equal(1000 - damage, target.Health);
        Assert.Equal(guard ? 5 : 9, target.StunRemainingFrames);
        Assert.Equal(guard ? 3 : 7, target.Power);
        Assert.Equal(guard ? 11 : 13, step.State.Fighter(owner).Power);
    }
}
