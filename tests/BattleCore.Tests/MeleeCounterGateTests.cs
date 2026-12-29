using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.PlayableDuelGate;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class MeleeCounterGateTests
{
    private const InputBits A = LightPunch;
    private const InputBits Abc = A | LightKick | HeavyPunch;
    private const string Jab = "TerryStandLightPunch205";

    private static FighterDefinition EnhancedJab(bool launch = false) => Load("default", root =>
    {
        var jab = root["moves"]!.AsArray().Single(m => (string?)m!["moveId"] == Jab)!;
        var bonus = JsonNode.Parse("""{"extraDamage":7,"extraHitstunFrames":4,"extraHitstopFrames":2}""")!;
        if (launch)
            bonus["launch"] = JsonNode.Parse("""
                {"velocityX":{"numerator":5,"denominator":2},"velocityY":{"numerator":6,"denominator":1},
                 "knockdownFrames":12,"wakeupFrames":4}
                """);
        jab["attacks"]![0]!["counterHitBonus"] = bonus;
    });

    private sealed class Duel(int source, int sign, FighterDefinition attacker, FighterDefinition defender, int hp = 1000)
    {
        private readonly FightRoster roster = new(source == 0 ? attacker : defender, source == 0 ? defender : attacker,
            usePlayerRecoveryRules: true);

        public BattleStepResult[] Play(Func<int, InputBits> remote, int punch = 0, int frames = 54)
        {
            FighterState[] fighters = new FighterState[2];
            fighters[source] = FighterState.Create(source, 1000, -17 * sign, sign > 0 ? Facing.Right : Facing.Left)
                with { Power = 2000, Health = hp };
            fighters[1 - source] = FighterState.Create(1 - source, 1000, 17 * sign, sign > 0 ? Facing.Left : Facing.Right)
                with { Power = 2000, Health = hp };
            var initial = new BattleState(0, fighters, BattleState.CurrentStateVersion);
            return Run(roster, initial, frames, f => Keys(f, source, f == punch ? A : None, remote(f)));
        }

        // Restore the last agreed frame from the *prediction*, never the corrected run.
        public void Replay(BattleStepResult[] prediction, BattleStepResult[] direct, int first)
        {
            var agreed = prediction[first - 1].State;
            var bytes = BattleCheckpoint.WriteHistorical(agreed);
            Assert.Equal(BattleCheckpoint.Write(agreed), bytes);
            var restored = BattleCheckpoint.Read(bytes);
            var sim = new BattleSimulation(roster);
            foreach (var frame in direct.Skip(first))
            {
                var replay = sim.Step(restored, frame.Input);
                EqualFrame(frame, replay);
                restored = replay.State;
            }
        }
    }

    [Theory]
    [InlineData(0, 1)] [InlineData(0, -1)] [InlineData(1, 1)] [InlineData(1, -1)]
    public void SimultaneousJabsPayEachSideOnceAndTakeMaximumPause(int source, int sign)
    {
        var duel = new Duel(source, sign, EnhancedJab(), Load("mode2"));
        var trace = duel.Play(f => f == 0 ? A : None);
        var hits = trace.SelectMany(s => s.Events).Where(e => e.Type == BattleEventType.Hit).ToArray();
        Assert.Equal(new[] { 0, 1 }, hits.Select(e => e.TargetFighterId));
        Assert.All(hits, e =>
        {
            Assert.Equal(5, e.Frame);
            Assert.Equal(Jab, e.MoveId);
            Assert.Equal(CounterHitPhase.Active, e.CounterPhase);
            Assert.Equal(e.SourceFighterId == source ? 53 : 46, e.Amount);
            var victim = trace[e.Frame].State.Fighter(e.TargetFighterId);
            Assert.Equal(1000 - e.Amount, victim.Health);
            Assert.Equal(2061, victim.Power); // 46 for landing a jab + 15 for receiving one
            Assert.Equal(1, victim.Combo.Count);
            Assert.Equal(e.SourceFighterId == source ? 15 : 11, victim.StunRemainingFrames);
            Assert.Equal(e.SourceFighterId == source ? 15 : 13, victim.HitstopRemainingFrames);
            Assert.Equal(-1, victim.HitConfirmFrame);
            Assert.Equal(victim.Health, trace[^1].State.Fighter(e.TargetFighterId).Health);
        });
        duel.Replay(trace, trace, 5);
        duel.Replay(trace, trace, 9);
    }

    [Theory]
    [InlineData(0, 1)] [InlineData(0, -1)] [InlineData(1, 1)] [InlineData(1, -1)]
    public void UnmodifiedRb2AndMode2CanTradeIntoDoubleKo(int source, int sign)
    {
        var duel = new Duel(source, sign, Load("mode1"), Load("mode2"), hp: 1);
        var trace = duel.Play(f => f == 0 ? A : None, frames: 8);
        var events = trace.SelectMany(s => s.Events).ToArray();
        var hits = events.Where(e => e.Type == BattleEventType.Hit).ToArray();
        Assert.Equal(new[] { 0, 1 }, hits.Select(e => e.TargetFighterId));
        Assert.All(hits, hit => Assert.Equal((5, CounterHitPhase.Active, 1), (hit.Frame, hit.CounterPhase, hit.Amount)));
        Assert.Single(events, e => e.Type == BattleEventType.DoubleKnockout);
        Assert.Single(events, e => e.Type == BattleEventType.RoundEnded);
        Assert.All(trace.Skip(6), step => Assert.Empty(step.Events));
        Assert.All(trace[^1].State.Fighters, f => Assert.Equal(0, f.Health));
        duel.Replay(trace, trace, 5);
    }

    [Theory]
    [InlineData(0, 1)] [InlineData(0, -1)] [InlineData(1, 1)] [InlineData(1, -1)]
    public void LateInputReplacesCounterAndKoWithGuardAndViceVersa(int source, int sign)
    {
        int target = 1 - source;
        var duel = new Duel(source, sign, EnhancedJab(), Load("mode2"), hp: 50);
        var counter = duel.Play(f => f == 1 ? A : None, frames: 6);
        var guarded = duel.Play(f => f < 1 ? None : sign > 0 ? Right : Left);
        var hit = Assert.Single(counter.SelectMany(s => s.Events), e => e.Type == BattleEventType.Hit);
        Assert.Equal(CounterHitPhase.Startup, hit.CounterPhase);
        Assert.Equal(50, hit.Amount);
        Assert.Single(counter[^1].Events, e => e.Type == BattleEventType.Knockout);
        Assert.Equal(source, counter[^1].State.Round.WinnerFighterId);
        var events = guarded.SelectMany(s => s.Events).ToArray();
        var block = Assert.Single(events, e => e.Type == BattleEventType.Blocked);
        Assert.DoesNotContain(events, e => e.CounterHit || e.Type is BattleEventType.Hit or BattleEventType.Knockout);
        var victim = guarded[block.Frame].State.Fighter(target);
        Assert.Equal(10, victim.StunRemainingFrames);
        Assert.Equal(11, victim.HitstopRemainingFrames);
        Assert.Equal(50, guarded[^1].State.Fighter(target).Health);
        Assert.False(guarded[^1].State.Round.IsFinished);
        duel.Replay(counter, guarded, 1);
        duel.Replay(guarded, counter, 1);
    }

    [Theory]
    [InlineData(0, 1)] [InlineData(0, -1)] [InlineData(1, 1)] [InlineData(1, -1)]
    public void InterruptingMaxAfterFlashPreservesScriptDamageWithoutLiveBonus(int source, int sign)
    {
        int target = 1 - source;
        var opponent = Load("mode2");
        var duel = new Duel(source, sign, EnhancedJab(launch: true), opponent);
        static InputBits Burst(int f) => f == 2 ? Abc : None;
        var trace = duel.Play(Burst);
        var baseline = new Duel(source, sign, Load("default"), opponent).Play(Burst);
        var hit = Assert.Single(trace.SelectMany(s => s.Events), e => e.Type == BattleEventType.Hit);
        Assert.Equal(14, hit.Frame);
        var before = trace[hit.Frame - 1].State;
        Assert.Equal("TerryMaxActivate750", before.Fighter(target).MoveId);
        Assert.Equal(FighterLogicState.Active, before.Fighter(target).LogicState);
        Assert.True(before.Fighter(source).DamageScript.CounterAge > 0);
        Assert.False(hit.CounterHit);
        Assert.Equal(46, hit.Amount);
        var victim = trace[hit.Frame].State.Fighter(target);
        Assert.Equal(FighterLogicState.Hitstun, victim.LogicState);
        Assert.Equal(11, victim.StunRemainingFrames);
        Assert.Equal(13, victim.HitstopRemainingFrames);
        Assert.Equal(1015, victim.Power);
        for (int f = 0; f < trace.Length; f++)
            EqualFrame(baseline[f], trace[f]);
        duel.Replay(trace, trace, 7);
    }

    [Theory]
    [InlineData(0, 1)] [InlineData(0, -1)] [InlineData(1, 1)] [InlineData(1, -1)]
    public void AirCounterLaunchOverridesAutomaticRiseUntilLanding(int source, int sign)
    {
        var peer = Load("mode2", root => root["movement"]!["automaticAirTechRise"] =
            JsonNode.Parse("""{"numerator":20,"denominator":1}"""));
        var duel = new Duel(source, sign, EnhancedJab(launch: true), peer);
        var trace = duel.Play(f => f switch { 0 => Up, 9 => HeavyPunch, _ => None }, punch: 7, frames: 85);
        var hit = Assert.Single(trace.SelectMany(s => s.Events), e => e.Type == BattleEventType.Hit);
        var target = 1 - source;
        Assert.Equal(CounterHitPhase.Startup, hit.CounterPhase);
        Assert.Equal("TerryAirHeavyPunch610", trace[hit.Frame - 1].State.Fighter(target).MoveId);
        Assert.Equal(53, hit.Amount);
        var victim = trace[hit.Frame].State.Fighter(target);
        Assert.Equal(FighterLogicState.AirHitstun, victim.LogicState);
        Assert.Equal(0, victim.StunRemainingFrames);
        Assert.Equal(12, victim.LandingKnockdownFrames);
        Assert.Equal(4, victim.LandingWakeupFrames);
        Assert.Equal(2.5 * sign, victim.VelocityX.ToDouble());
        Assert.Equal(6, victim.VelocityY);
        Assert.DoesNotContain(trace, s => s.State.Fighter(target).IsInAirTech);
        Assert.Contains(trace, s => s.State.Fighter(target).LogicState == FighterLogicState.Knockdown);
        Assert.Equal(FighterLogicState.Standing, trace[^1].State.Fighter(target).LogicState);
        duel.Replay(trace, trace, hit.Frame);
    }
}
