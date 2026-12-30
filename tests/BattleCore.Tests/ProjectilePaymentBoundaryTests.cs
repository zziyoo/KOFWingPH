using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

// Core side of reference_payment.py. The owner count proves refire eligibility
// but says nothing about the receiver's native exit controller or payment tick.
public sealed class ProjectilePaymentBoundaryTests
{
    [Fact]
    public async Task UnreviewedPaymentPolicyIsRejected()
    {
        var doc = JsonNode.Parse(await ProjectileOwnerCountTests.Compile("hit", false))!;
        doc["moves"]![0]!["projectiles"]![0]!["paymentSource"] = "ikemenDeferred";
        var error = Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(doc.ToJsonString()));
        Assert.Contains("paymentSource", error.Message);
    }

    [Theory]
    [InlineData("hit", 0)]
    [InlineData("hit", 1)]
    [InlineData("block", 0)]
    [InlineData("block", 1)]
    public async Task CurrentCorePaysAtContactBeforeTheClockAndRefire(string path, int owner)
    {
        var actor = FighterDataLoader.Load(await ProjectileOwnerCountTests.Compile(path, false));
        var roster = new FightRoster(actor, actor);
        bool guard = path == "block";
        foreach (int? clock in new int?[] { null, 10, 11, 12 })
        {
            Verify(roster, owner, guard, 1000, clock, false);
            if (guard) Verify(roster, owner, true, 4, clock, false);
            foreach (bool outro in new[] { false, true })
                Verify(roster, owner, guard, guard ? 3 : 40, clock, outro);
        }
    }

    private static void Verify(FightRoster roster, int owner, bool guard, int life, int? clock, bool outro)
    {
        int target = 1 - owner;
        var actors = new[] { FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 40, Facing.Left) };
        actors[target] = actors[target] with { Health = life };
        var state = new BattleState(0, actors, BattleState.CurrentStateVersion, roundTimerRemainingFrames: clock);
        BattleSimulation Create() => new(roster, new StageDefinition(-160, 160, 0, 20), playRoundEndOutro: outro);
        var sim = Create();
        var steps = new List<BattleStepResult>();
        do
        {
            int f = state.Frame;
            Assert.InRange(f, 0, 250);
            var fire = f == 0 ? LightKick : None;
            // Stay standing up to contact. Down-back on F9 avoids a backward
            // walk in Core with this fixture's identical ground hurtboxes.
            var defend = guard && f == 9 ? Down | (owner == 0 ? Right : Left) : None;
            var step = sim.Step(state, owner == 0 ? new(f, fire, defend) : new(f, defend, fire));
            steps.Add(step);
            state = step.State;
        } while (state.Frame < 12 || state.RoundOutro.IsActive);

        var before = steps[8].State;
        var contact = steps[9].State;
        var next = steps[10].State;
        int remaining = life - (guard ? 3 : 40);
        bool ko = remaining == 0;
        var events = steps.SelectMany(s => s.Events).ToArray();
        Assert.Equal(FighterLogicState.Standing, before.Fighter(target).LogicState);
        Assert.Equal((life, 20, 0), Balance(before));
        Assert.Equal(clock - 9, before.RoundTimerRemainingFrames);
        Assert.Equal(clock - 10, contact.RoundTimerRemainingFrames);
        Assert.Equal((-40, 40), (contact.Fighter(0).PositionXUnits, contact.Fighter(1).PositionXUnits));
        var hit = Assert.Single(events, e => e.Type is BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked);
        Assert.Equal((9, owner, target), (hit.Frame, hit.SourceFighterId, hit.TargetFighterId));
        Assert.Equal(guard ? BattleEventType.ProjectileBlocked : BattleEventType.ProjectileHit, hit.Type);
        Assert.Equal(guard ? 1 : 40, hit.Amount); // Block reports stun, not chip damage.
        var box = Assert.Single(steps[9].ContactBoxes);
        Assert.Equal(1, box.ProjectileId);
        Assert.Equal(guard, box.Blocked);
        Assert.All(steps.Skip(9), s => Assert.Equal((remaining, guard ? 30 : 50, guard ? 8 : 12), Balance(s.State)));

        Assert.Equal(2, contact.NextProjectileId);
        bool finished = ko ? !outro : clock == 10;
        Assert.Equal(finished, contact.Round.IsFinished);
        Assert.Equal(outro, contact.RoundOutro.IsActive);
        if (outro) Assert.Equal(9, contact.RoundOutro.StartFrame);
        if (finished)
        {
            Assert.Empty(contact.Projectiles);
            Assert.Empty(next.Projectiles);
            Assert.Equal(2, next.NextProjectileId);
            Assert.Empty(steps[10].Events);
            Assert.Null(steps[10].ProjectileRemovals);
        }
        else
        {
            var old = Assert.Single(contact.Projectiles);
            Assert.Equal((1, true), (old.ProjectileId, old.HasContact));
            var cue = Assert.Single(steps[10].ProjectileRemovals!);
            Assert.Equal((1, ProjectileRemovalReason.Hit), (cue.ProjectileId, cue.Reason));
            // With 11 ticks the new ID is allocated, then cleared by timeout.
            Assert.Equal(3, next.NextProjectileId);
            if (!ko && clock == 11) Assert.Empty(next.Projectiles);
            else
            {
                var fresh = Assert.Single(next.Projectiles);
                Assert.Equal((2, owner, false), (fresh.ProjectileId, fresh.OwnerFighterId, fresh.HasContact));
            }
        }

        var terminal = events.Where(e => e.Type is BattleEventType.Knockout or BattleEventType.DoubleKnockout
            or BattleEventType.TimeOver or BattleEventType.RoundEnded).ToArray();
        if (ko || clock.HasValue)
        {
            Assert.Equal(new[] { ko ? BattleEventType.Knockout : BattleEventType.TimeOver, BattleEventType.RoundEnded },
                terminal.Select(e => e.Type));
            if (outro) Assert.True(terminal[0].Frame > 10);
            else Assert.Equal(ko ? 9 : clock!.Value - 1, terminal[0].Frame);
            Assert.Equal(terminal[0].Frame, terminal[1].Frame);
            Assert.True(hit.EventId < terminal[0].EventId);
            Assert.Equal(owner, state.Round.WinnerFighterId);
            Assert.Equal(ko ? RoundEndReason.Knockout : RoundEndReason.TimeOver, state.Round.Reason);
            Assert.Empty(state.Projectiles);
        }
        else
        {
            Assert.Empty(terminal);
            Assert.False(state.Round.IsFinished);
        }

        // Restore immediately before and immediately after the payment.
        foreach (var checkpoint in new[] { before, contact })
        {
            var replay = Create();
            var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(checkpoint));
            foreach (var expected in steps.Skip(checkpoint.Frame))
            {
                var actual = replay.Step(restored, expected.Input);
                Assert.Equal(expected.Events, actual.Events);
                Assert.Equal(expected.ProjectileRemovals, actual.ProjectileRemovals);
                Assert.Equal(RollbackCheckpoint.ComputeHash(expected.State), RollbackCheckpoint.ComputeHash(actual.State));
                restored = actual.State;
            }
            Assert.Equal(BattleCheckpoint.Write(state), BattleCheckpoint.Write(restored));
        }

        (int, int, int) Balance(BattleState s) => (s.Fighter(target).Health, s.Fighter(owner).Power, s.Fighter(target).Power);
    }
}
