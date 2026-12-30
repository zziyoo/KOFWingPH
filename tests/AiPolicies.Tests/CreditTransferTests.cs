using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using Xunit;

namespace NewKOF.AiPolicies.Tests;

public sealed class CreditTransferTests
{
    [Fact]
    public void RemovingContactEvidenceStopsTheTransferEvenWhenV3CountsStillMatch()
    {
        const int epsilon = 45;
        var fixture = EdgePlan.Lesson(0, "Kai", 0);
        var model = new EdgeModel();
        var (game, events) = EdgeArena.Play(fixture, "curriculum", model, epsilon: epsilon);
        var legacy = new Curriculum();
        var baseline = legacy.Read(model, fixture, epsilon, game, events);
        var roster = CreditBoundaryTests.KaiMirror();
        var match = new MatchSession(new MatchRules(roundTimeSeconds: 5), (_, _) => roster);
        match.SelectFighters("Kai", "Kai");
        match.StartMatch();
        int actual = 0, withheld = 0;
        var strictBlocks = new List<int>();
        foreach (var round in game.Reinforcement(0).GroupBy(t => t.Observation.Round))
        {
            var normal = BlockTrace.Replay(fixture, model, epsilon, round.Key, round);
            var fault = BlockTrace.Replay(fixture, model, epsilon, round.Key, round);
            var clean = new CreditRound(roster, normal);
            var incomplete = new CreditRound(roster, fault);
            var session = match.CurrentRound!;
            foreach (var sample in game.Inputs.Where(i => i.Round == round.Key))
            {
                var before = session.CurrentState;
                match.StepExact(1, _ => sample.Input);
                var step = session.LastCommittedStep!;
                clean.Push(before, step);
                // Fault injection is confined to the evidence consumer. HP, events and
                // entity counts stay byte-identical. This is not a valid audit replay.
                var altered = new BattleStepResult(step.FrameBefore, step.FrameAfter, step.Input,
                    step.State, events: step.Events, eventAnchors: step.EventAnchors,
                    contactBoxes: step.ContactBoxes.Where(b => b.ProjectileId == null || b.AttackerSeat != 0).ToArray());
                incomplete.Push(before, altered);
            }
            actual += normal.Transferred;
            withheld += incomplete.Seats[0].UnresolvedDamage;
            Assert.Equal(normal.OriginalReward, normal.TotalReward);
            Assert.Equal(normal.OriginalReward, fault.TotalReward);
            Assert.Equal(0, fault.Transferred);
            Assert.Equal(clean.Seats[0].ProjectileDamage, incomplete.Seats[0].UnresolvedDamage);
            strictBlocks.AddRange(normal.Rewards.OrderBy(p => p.Key).Select(p => p.Value));
            if (match.State.Phase == MatchPhase.BetweenRounds) match.StartNextRound();
        }
        Assert.Equal(80, withheld);
        Assert.Equal(20, actual);
        Assert.Equal(legacy.Transferred, actual);
        Assert.Equal(baseline.Select(b => b.Reward), strictBlocks);
    }
}
