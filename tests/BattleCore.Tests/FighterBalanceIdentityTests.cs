using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class FighterBalanceIdentityTests
{
    private static AttackDefinition Arc(int height, int group = 1) =>
        new(60, height, 25, 20, 0, 2, damage: 61, guardDamage: 10, hitstunFrames: 12, blockstunFrames: 12,
            contactGroup: group, retainsGroundGuardOnFollowup: true, retainedHitDef: new HitDefExecution("arc", [1, 2, 3]));

    [Theory]
    [InlineData(false, 46, 17)]
    [InlineData(true, 8, 5)]
    public void SharedBoxesAndReexecutionSettleOncePerGroupPerMoveEvenAfterRestore(bool guard, int first, int second)
    {
        // Two boxes share a payload. On tick 3 both still overlap alongside a new eligible group.
        var move = new MoveDefinition("Orbit", "Cast", 1, 4, 2, attacks: [
            Arc(35), Arc(50),
            new AttackDefinition(60, 40, 25, 20, 2, 3, damage: 22, guardDamage: 7, hitstunFrames: 12,
                blockstunFrames: 12, contactGroup: 2, retainedHitDef: new HitDefExecution("tail", [3]))
        ], contactResetTicks: [2]);
        var source = new FighterDefinition("Orbit", [new CommandDefinition("Cast", [], InputBits.LightPunch)],
            [move], outgoingDamageMultiplier: 1.25m);
        var target = new FighterDefinition("Reed", [], [], incomingDamageMultiplier: 0.6m);
        var sim = new BattleSimulation(new FightRoster(source, target));
        var initial = new BattleState(0, [
            FighterState.Create(0, 1000, -30, Facing.Right), FighterState.Create(1, 1000, 30, Facing.Left)
        ], BattleState.CurrentStateVersion);
        FrameInput Input(int frame) => new(frame, frame is 0 or 8 ? InputBits.LightPunch : InputBits.None,
            guard ? InputBits.Right : InputBits.None);

        var opening = sim.Step(sim.Step(initial, Input(0)).State, Input(1));
        var state = opening.State;
        Assert.Equal(2, opening.Contacts.Count);
        Assert.Equal(1u, state.Fighter(1).LastHitContactGroups);
        var retained = state.Fighter(0).HitDefPayloads!;
        Assert.Equal(new HitDefPayload("arc", 1, 61, 10, false), Assert.Single(retained.Payloads));
        var copy = new HitDefPayloadState(retained.MoveId, retained.AttackStartFrame, retained.Payloads);
        var restored = new BattleState(state.Frame,
            [state.Fighter(0) with { HitDefPayloads = copy }, state.Fighter(1)], state.StateVersion);
        var replay = new BattleSimulation(sim.Roster);
        var events = new List<BattleEvent>(opening.Events);
        for (int frame = 2; frame <= 12; frame++)
        {
            var live = sim.Step(state, Input(frame));
            var resumed = replay.Step(restored, Input(frame));
            Assert.Equal(live.State.Fighters, resumed.State.Fighters);
            Assert.Equal(live.Events, resumed.Events);
            events.AddRange(live.Events);
            state = live.State;
            restored = resumed.State;
            if (frame == 2)
            {
                Assert.Equal(2, Assert.Single(state.Fighter(0).HitDefPayloads!.Payloads).ExecutedTick);
                Assert.Equal(1000 - first, state.Fighter(1).Health);
            }
            if (frame == 3)
                Assert.Equal(3, live.Contacts.Count);
        }

        var contacts = events.Where(e => e.Type is BattleEventType.Hit or BattleEventType.Blocked).ToArray();
        Assert.All(contacts, e => Assert.Equal(guard ? BattleEventType.Blocked : BattleEventType.Hit, e.Type));
        Assert.Equal(new[] { (1, first), (3, second), (9, first), (11, second) },
            contacts.Select(e => (e.Frame, e.Amount)));
        Assert.Equal(1000 - 2 * (first + second), state.Fighter(1).Health);
        Assert.Equal(guard ? 0 : 4, state.Fighter(1).Combo.Count);
        Assert.Equal(3u, state.Fighter(1).LastHitContactGroups);
    }

    [Fact]
    public void ConflictingGroupsAndDuplicateExecutionOrDamageTicksAreRejected()
    {
        Assert.Throws<ArgumentException>("attacks", () =>
            new MoveDefinition("Orbit", "Cast", 1, 4, 2, attacks: [Arc(35), Arc(50, group: 2)]));
        Assert.Throws<ArgumentException>("ticks", () => new HitDefExecution("arc", [1, 1]));
        var hit = new ThrowDamageEvent(1, new DynamicAttackDamage(31, 31, false, false));
        Assert.Throws<ArgumentException>("damageEvents", () =>
            new ThrowTimeline(3, 0, [new ThrowBindSegment(0, 2, 40, 0)], [hit, hit],
                new ThrowRelease(3, 5, 1, 2, 1), "Caught", "Released", "Suspended"));
    }
}
