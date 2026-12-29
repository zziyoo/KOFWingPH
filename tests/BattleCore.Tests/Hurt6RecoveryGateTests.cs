using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.PlayableDuelGate;

namespace NewKOF.BattleCore.Tests;

public sealed class Hurt6RecoveryGateTests
{
    private const InputBits A = InputBits.LightPunch, B = InputBits.LightKick;
    private const InputBits C = InputBits.HeavyPunch, D = InputBits.HeavyKick;

    private static FighterDefinition Victim(int rise) => Load("mode2", root =>
        root["movement"]!["automaticAirTechRise"] = new JsonObject { ["numerator"] = rise, ["denominator"] = 1 });

    private static BattleStepResult[] Play(FighterDefinition striker, FighterDefinition victim, int seat, int sign,
        Func<int, InputBits> attack, Func<int, InputBits> defend, int frames = 90, int hp = 1000)
    {
        var roster = new FightRoster(seat == 0 ? striker : victim, seat == 0 ? victim : striker,
            usePlayerRecoveryRules: true);
        var sim = new BattleSimulation(roster);
        int wall = (int)(sign > 0 ? sim.Stage.MaxX : sim.Stage.MinX).ToDouble();
        var source = FighterState.Create(seat, 1000, wall - sign * 48, sign > 0 ? Facing.Right : Facing.Left)
            with { Power = 2000 };
        var target = FighterState.Create(1 - seat, hp, wall, sign > 0 ? Facing.Left : Facing.Right);
        var initial = new BattleState(0, seat == 0 ? [source, target] : [target, source], BattleState.CurrentStateVersion);
        return Run(roster, initial, frames, t => Keys(t, seat, attack(t), defend(t)));
    }

    private static InputBits JumpC(int t) => t switch { < 5 => InputBits.Up, 7 => C, _ => 0 };

    private static InputBits Jab(int t) => t == 5 ? A : 0;

    private static FighterState CheckCounter(BattleStepResult[] steps, int seat, string move)
    {
        var events = steps.SelectMany(s => s.Events).ToArray();
        var hit = Assert.Single(events, e => e.Type is BattleEventType.Hit or BattleEventType.ProjectileHit);
        Assert.Equal(hit, Assert.Single(events, e => e.CounterHit));
        Assert.Equal(CounterHitPhase.Startup, hit.CounterPhase);
        Assert.Equal(10, hit.Frame);
        Assert.Equal(move, hit.MoveId);
        Assert.Equal(seat, hit.SourceFighterId);
        Assert.Equal(1 - seat, hit.TargetFighterId);
        Assert.True(hit.Amount > 0);
        int hp = steps[0].State.Fighter(1 - seat).Health;
        Assert.All(steps.Skip(hit.Frame), s => Assert.Equal(hp - hit.Amount, s.State.Fighter(1 - seat).Health));
        return steps[hit.Frame].State.Fighter(1 - seat);
    }

    private const string Punch = "TerryStandLightPunch200";
    private const string Sweep = "TerryCrouchHeavyKick440";

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, -1)]
    public void ExistingTerryKeepsJumpVelocityAndExplicitZeroMatchesEveryFrame(int seat, int sign)
    {
        var striker = Load("default");
        var original = Load("mode2");
        Assert.Equal(FixedPoint.Zero, original.Movement.AutomaticAirTechRise);
        var omitted = Play(striker, original, seat, sign, Jab, JumpC, 60);
        var zero = Play(striker, Victim(0), seat, sign, Jab, JumpC, 60);
        for (int i = 0; i < zero.Length; ++i) EqualFrame(omitted[i], zero[i]);

        var contact = CheckCounter(omitted, seat, Punch);
        var before = omitted[9].State.Fighter(1 - seat);
        Assert.Equal("TerryAirHeavyPunch610", before.MoveId);
        Assert.Equal(before.PositionY + before.VelocityY, contact.PositionY);
        Assert.Equal(before.VelocityY - original.Movement.JumpGravity, contact.VelocityY);
        Assert.Equal(1, contact.RecoveryAfterHit.AutomaticAirTechTicks);
        Assert.Equal(FighterLogicState.Standing, omitted[^1].State.Fighter(1 - seat).LogicState);
    }

    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(0, -1, false)]
    [InlineData(1, 1, false)]
    [InlineData(1, -1, true)]
    public void JabInterruptsJumpCAndOnlyLiftsOnceAcrossSuperOrMaxFlash(int seat, int sign, bool super)
    {
        InputBits forward = sign > 0 ? InputBits.Right : InputBits.Left;
        InputBits back = sign > 0 ? InputBits.Left : InputBits.Right;
        InputBits Attack(int t) => t switch
        {
            13 when super => InputBits.Down,
            14 when super => back,
            15 when super => forward | A,
            30 when !super => A | B | C,
            _ => Jab(t)
        };

        var steps = Play(Load("default"), Victim(20), seat, sign, Attack, JumpC);
        var contact = CheckCounter(steps, seat, Punch);
        var targets = steps.Select(s => s.State.Fighter(1 - seat)).ToArray();
        Assert.Equal(targets[9].PositionY + targets[9].VelocityY, contact.PositionY);
        Assert.Equal(328990L, contact.VelocityY.RawValue); // 14/25 gravity, Q16.16.
        Assert.Equal(13, contact.HitstopRemainingFrames);
        Assert.Equal(11, steps[10].State.Fighter(seat).HitstopRemainingFrames);
        Assert.Equal(1, contact.RecoveryAfterHit.AutomaticAirTechTicks);
        Assert.All(targets, f => Assert.Equal(contact.PositionX, f.PositionX));

        int start = super ? 22 : 30;
        int duration = super ? 28 : 9;
        Assert.Equal(super ? "TerryPowerGeyserWeak3000" : "TerryMaxActivate750",
            steps[start].State.Fighter(seat).MoveId);
        if (super) Assert.Equal(duration, steps[start].State.SuperPause.RemainingFrames);
        for (int t = start; t < start + duration; ++t)
        {
            Assert.Equal(targets[start - 1].PositionY, targets[t].PositionY);
            Assert.Equal(targets[start - 1].VelocityY, targets[t].VelocityY);
            Assert.Equal(targets[start - 1].RecoveryAfterHit, targets[t].RecoveryAfterHit);
        }

        var peak = targets.MaxBy(f => f.PositionY)!;
        Assert.Equal(9, peak.RecoveryAfterHit.AutomaticAirTechTicks);
        Assert.Equal(FixedPoint.FromInt(20), peak.PositionY - contact.PositionY);
        Assert.Equal(FighterLogicState.Standing, targets[^1].LogicState);
        Assert.Equal(default, targets[^1].RecoveryAfterHit);
        Assert.Equal(FixedPoint.Zero, targets[^1].VelocityY);
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(1, 1)]
    public void LethalAirCounterNeverStartsHurt6(int seat, int sign)
    {
        var steps = Play(Load("default"), Victim(20), seat, sign, Jab, JumpC, 36, hp: 1);
        var contact = CheckCounter(steps, seat, Punch);
        Assert.Equal(0, contact.Health);
        Assert.Single(steps.SelectMany(s => s.Events), e => e.Type == BattleEventType.Knockout);
        Assert.All(steps, s => Assert.False(s.State.Fighter(1 - seat).IsInAirTech));
    }

    [Theory]
    [InlineData(0, 1, false)]
    [InlineData(0, -1, true)]
    [InlineData(1, 1, true)]
    [InlineData(1, -1, false)]
    public void ExplicitCounterLaunchBeatsAutomaticLiftAndHonorsGroundRollPermission(int seat, int sign, bool force)
    {
        var striker = Load("default", root =>
        {
            var hit = Attack(root, Punch);
            hit["forceKnockdown"] = force;
            hit["counterHitBonus"] = JsonNode.Parse("""
                {"launch":{"velocityX":{"numerator":2,"denominator":1},"velocityY":{"numerator":6,"denominator":1},
                "knockdownFrames":12,"wakeupFrames":4}}
                """);
        });
        var steps = Play(striker, Victim(20), seat, sign, Jab, t => t == 48 ? A | B : JumpC(t), 60);
        var contact = CheckCounter(steps, seat, Punch);
        Assert.Equal(FixedPoint.FromInt(6), contact.VelocityY);
        Assert.Equal(FixedPoint.FromInt(2 * sign), contact.VelocityX);
        Assert.Equal(12, contact.LandingKnockdownFrames);
        Assert.Equal(force, contact.RecoveryAfterHit.ForcedKnockdown);
        var targets = steps.Select(s => s.State.Fighter(1 - seat)).ToArray();
        Assert.All(targets, f => Assert.False(f.IsInAirTech));
        Assert.All(targets.Skip(10), f => Assert.Equal(contact.PositionX, f.PositionX));
        Assert.Equal(!force, targets.Any(f => f.LaunchReaction?.Phase == LaunchReactionPhase.Tech));
        Assert.Equal(force, targets.Any(f => f.LogicState == FighterLogicState.Knockdown));
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(1, 1)]
    public void CloseHeavyPunchNeedsTaggedSecondGroupAndCannotRearmCounterOrHurt6(int seat, int sign)
    {
        const string Close = "TerryStandHeavyPunch215";
        static InputBits Heavy(int t) => t == 5 ? C : 0;
        var target = Victim(20);
        var firstOnly = Play(Load("default"), target, seat, sign, Heavy, JumpC, 60);
        var first = CheckCounter(firstOnly, seat, Close);
        Assert.Equal(1, first.RecoveryAfterHit.AutomaticAirTechTicks);

        var tagged = Load("default", root =>
        {
            var second = Attack(root, Close, 1);
            second["universalFollowUp"] = true;
            second["counterHitBonus"] = new JsonObject { ["extraDamage"] = 1000 };
        });
        var follow = Play(tagged, target, seat, sign, Heavy, JumpC, 60);
        var hits = follow.SelectMany(s => s.Events).Where(e => e.Type == BattleEventType.Hit).ToArray();
        Assert.Equal(2, hits.Length);
        Assert.Equal(CounterHitPhase.Startup, hits[0].CounterPhase);
        Assert.Equal(CounterHitPhase.None, hits[1].CounterPhase);
        Assert.Equal(Close, hits[1].MoveId);
        int caught = hits[1].Frame;
        for (int t = 0; t < caught; ++t) EqualFrame(firstOnly[t], follow[t]);
        Assert.True(firstOnly[caught].State.Fighter(1 - seat).IsInAirTech);
        int health = first.Health - hits[1].Amount;
        Assert.InRange(health, 1, first.Health - 1);
        foreach (var step in follow.Skip(caught))
        {
            var after = step.State.Fighter(1 - seat);
            Assert.False(after.IsInAirTech);
            Assert.Equal(health, after.Health);
            Assert.DoesNotContain(step.Events, e => e.CounterHit);
        }
    }

    private static JsonNode Attack(JsonNode root, string id, int index = 0) =>
        root["moves"]!.AsArray().Single(m => (string?)m!["moveId"] == id)!["attacks"]![index]!;

    [Theory]
    [InlineData(0, 1, false)]
    [InlineData(1, -1, true)]
    public void ScriptedSweepUsesItsOwnGroundOrManualAirRecovery(int seat, int sign, bool manual)
    {
        var striker = Load("default", root =>
        {
            if (!manual) return;
            var hit = Attack(root, Sweep);
            hit["forceKnockdown"] = true;
            hit["launchReaction"]!["airTech"] = JsonNode.Parse("""
                {"buttons":["LightPunch","LightKick"],"minimumReactionFrames":0,
                "minimumHeight":{"numerator":10,"denominator":1},"durationFrames":5,"protectionFrames":2,
                "horizontalSpeed":{"numerator":3,"denominator":1},"upwardSpeed":{"numerator":2,"denominator":1},
                "gravity":{"numerator":1,"denominator":1}}
                """);
        });
        InputBits Kick(int t) => t == 0 ? InputBits.Down | D : 0;
        InputBits Defend(int t) => t == 8 ? InputBits.Down | D : t == (manual ? 27 : 53) ? A | B : 0;
        var steps = Play(striker, Victim(20), seat, sign, Kick, Defend);
        var contact = CheckCounter(steps, seat, Sweep);
        Assert.Equal(LaunchReactionPhase.Shake, contact.LaunchReaction?.Phase);
        Assert.Equal(FixedPoint.FromInt(8), contact.VelocityY);
        var targets = steps.Select(s => s.State.Fighter(1 - seat)).ToArray();
        Assert.All(targets, f => Assert.Equal(0, f.RecoveryAfterHit.AutomaticAirTechTicks));
        if (manual)
        {
            Assert.Null(contact.LaunchReaction!.Value.Profile.GroundTech);
            Assert.Equal(LaunchReactionPhase.AirTech, targets[27].LaunchReaction?.Phase);
            Assert.Equal(FixedPoint.FromInt(2), targets[27].VelocityY);
            Assert.DoesNotContain(targets, f => f.LaunchReaction?.Phase == LaunchReactionPhase.Tech);
        }
        else
        {
            Assert.Equal(LaunchReactionPhase.Tech, targets[55].LaunchReaction?.Phase);
            Assert.Equal(FixedPoint.Zero, targets[55].PositionY);
            Assert.DoesNotContain(targets, f => f.LaunchReaction?.Phase == LaunchReactionPhase.AirTech);
        }
        Assert.Equal(FighterLogicState.Standing, targets[^1].LogicState);
    }
}
