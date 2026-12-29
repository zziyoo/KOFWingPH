using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Simulation;
using NewKOF.O2;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class R19CommandBranchTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Q5MeasuredBranchRejectsUnprovedMechanicsBeforeFirstStep(int seat)
    {
        var plan = Plan(seat, "nearGuard");
        var actor = plan.Roster.Fighter(seat);
        var peer = plan.Roster.Fighter(1 - seat);
        RootReversalPlan ReplaceActor(MoveDefinition jab, int rise)
        {
            var replacement = new FighterDefinition(actor.FighterId, actor.Commands, [jab],
                MovementDefinition.CreateDefault(rise), groundBodyWidths: actor.GroundBodyWidths);
            return new RootReversalPlan(seat == 0 ? new(replacement, peer) : new(peer, replacement),
                plan.Bank(0), plan.Bank(1));
        }

        var original = Assert.Single(actor.Moves);
        Assert.Equal(plan.Key, ReplaceActor(original, 0).Key);
        Assert.Throws<NotSupportedException>(() => ReplaceActor(original, 20));
        var boxed = new MoveDefinition("Jab", "jab", 3, 1, 11, attacks: original.Attacks,
            guardThreatFrames: 1, guardThreatBox: new FixedRect(0, 64, 0, 80));
        Assert.Throws<NotSupportedException>(() => ReplaceActor(boxed, 0));
        var enhanced = new MoveDefinition("Jab", "jab", 3, 1, 11, attacks: [
            new AttackDefinition(44, 70, 15, 20, damage: 78, counterHitBonus: new(extraDamage: 5))]);
        Assert.Throws<NotSupportedException>(() => ReplaceActor(enhanced, 0));
    }

    [Fact]
    public void Q5CounterProjectionIsLimitedToTheOldWitnessAndValidHitKinds()
    {
        var hit = new BattleEvent(1, 16, BattleEventType.Hit, 0, 1, "jab", 50);
        var live = hit with { CounterPhase = CounterHitPhase.Startup };
        Assert.NotEqual(JsonSerializer.Serialize(hit), JsonSerializer.Serialize(live));
        Assert.Equal(live, JsonSerializer.Deserialize<BattleEvent>(JsonSerializer.Serialize(live)));
        foreach (var codec in new[] { ReplayV29.Trace, ReplayV29.Fields })
        {
            string Witness(BattleEvent e) => JsonSerializer.Serialize(e, codec);
            Assert.Equal(Witness(hit), Witness(live));
            Assert.NotEqual(Witness(hit), Witness(live with { Amount = 51 }));
            Assert.Throws<NotSupportedException>(() => Witness(live with { Type = BattleEventType.ThrowDamage }));
            Assert.Throws<NotSupportedException>(() => Witness(live with { SourceObjectId = 1 }));
            Assert.Throws<NotSupportedException>(() => Witness(live with { CounterPhase = (CounterHitPhase)99 }));
        }
    }

    [Fact]
    public void Q5ObjectHitDefsCannotApplyAnOrdinaryStrikeBonus()
    {
        var hit = new AttackDefinition(44, 70, 15, 20, damage: 78);
        Assert.DoesNotContain("CounterHitBonus", JsonSerializer.Serialize(hit));
        var enhanced = new AttackDefinition(44, 70, 15, 20, damage: 78, counterHitBonus: new(extraDamage: 5));
        Assert.Throws<ArgumentException>(() => new SourceObjectCombatPhase(0, 1, 1, [], [enhanced]));
    }
}
