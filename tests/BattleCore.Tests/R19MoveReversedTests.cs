using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

// Core evidence only. Neither fighter runs the archive's negative states.
public sealed class R19MoveReversedTests
{
    private const int Freeze = 11;
    private const int Group = 3;

    private static FightRoster Roster(int seat, bool reset)
    {
        var strike = new MoveDefinition("Strike", "Strike", 1, 6, 2,
            attacks: [new AttackDefinition(20, 40, 30, 30, lastActiveFrame: 0, damage: 10,
                hitstopFrames: Freeze, contactGroup: Group)],
            contactResetTicks: reset ? [3] : []);
        var counter = new MoveDefinition("Catch", "Catch", 1, 6, 2,
            reversals: [new MoveReversal(1, 1, [new FixedRect(-50, 50, 0, 100)], Freeze, Freeze)]);
        var actor = new FighterDefinition("Actor", [new CommandDefinition("Strike", [], InputBits.HeavyPunch)], [strike]);
        var other = new FighterDefinition("Peer", [new CommandDefinition("Catch", [], InputBits.LightPunch)], [counter]);
        return seat == 0 ? new(actor, other) : new(other, actor);
    }

    private static BattleStepResult[] Play(int seat, bool late, bool reset)
    {
        var roster = Roster(seat, reset);
        var sim = new BattleSimulation(roster);
        var state = new BattleState(0, [FighterState.Create(0, 1000, -20, Facing.Right),
            FighterState.Create(1, 1000, 20, Facing.Left)], BattleState.CurrentStateVersion);
        var results = new List<BattleStepResult>();
        for (int frame = 0; frame < 27; frame++)
        {
            var a = frame is 0 or 23 ? InputBits.HeavyPunch : InputBits.None;
            var b = frame == (late ? 1 : 0) ? InputBits.LightPunch : InputBits.None;
            var input = new FrameInput(frame, seat == 0 ? a : b, seat == 0 ? b : a);
            var bytes = BattleCheckpoint.Write(state);
            var restored = BattleCheckpoint.Read(bytes);
            Assert.Equal(bytes, BattleCheckpoint.Write(restored));
            var expected = sim.Step(state, input);
            var replay = new BattleSimulation(roster).Step(restored, input);
            Assert.Equal(expected.Events.ToArray(), replay.Events.ToArray());
            Assert.Equal(BattleCheckpoint.Write(expected.State), BattleCheckpoint.Write(replay.State));
            results.Add(expected);
            state = expected.State;
        }
        return results.ToArray();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SameFreezeAndStrikeClockDoNotIdentifyWhichStrikeWasReversed(int seat)
    {
        var yes = Play(seat, late: false, reset: false);
        var no = Play(seat, late: true, reset: false);
        Assert.Null(yes[0].State.Fighter(seat).ReversedStrike);
        var reversal = Assert.Single(yes.SelectMany(r => r.Events), e => e.Type == BattleEventType.Reversed);
        Assert.Equal((1 - seat, seat), (reversal.SourceFighterId, reversal.TargetFighterId));
        Assert.Contains(yes[1].Events, e => e.Type == BattleEventType.Reversed);
        Assert.Contains(no[1].Events, e => e.Type == BattleEventType.Hit);
        Assert.DoesNotContain(no.SelectMany(r => r.Events), e => e.Type == BattleEventType.Reversed);
        Assert.All(no, r => Assert.Null(r.State.Fighter(seat).ReversedStrike));
        Assert.All(yes, r => Assert.Null(r.State.Fighter(1 - seat).ReversedStrike));
        for (int t = 1; t <= 1 + Freeze; t++)
        {
            var a = yes[t].State.Fighter(seat);
            var b = no[t].State.Fighter(seat);
            Assert.Equal((a.MoveId, a.MoveElapsedFrames, a.HitstopRemainingFrames, a.Health),
                (b.MoveId, b.MoveElapsedFrames, b.HitstopRemainingFrames, b.Health));
            Assert.Equal((1, Freeze + 1 - t), (a.MoveElapsedFrames, a.HitstopRemainingFrames));
            Assert.Equal((1, 1, Group), (a.ReversedStrike!.Value.Frame, a.ReversedStrike.Value.MoveTick,
                a.ReversedStrike.Value.Group));
        }
        // A later tick has no new event. The previous contact survives even after thaw.
        Assert.DoesNotContain(yes[2].Events, e => e.Type == BattleEventType.Reversed);
        Assert.NotNull(yes[Freeze + 2].State.Fighter(seat).ReversedStrike);
        Assert.False(yes[22].State.Fighter(seat).IsInMove);
        Assert.Null(yes[22].State.Fighter(seat).ReversedStrike);
        Assert.Equal("Strike", yes[23].State.Fighter(seat).MoveId);
        Assert.Null(yes[23].State.Fighter(seat).ReversedStrike);
        Assert.Contains(yes[24].Events, e => e.Type == BattleEventType.Hit);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void InMoveResetClearsOnlyAtAuthoredTickAfterFreeze(int seat)
    {
        var reset = Play(seat, late: false, reset: true);
        var keep = Play(seat, late: false, reset: false);
        for (int t = 1; t <= Freeze + 4; t++)
        {
            var current = reset[t].State.Fighter(seat);
            var control = keep[t].State.Fighter(seat);
            Assert.Equal((current.MoveStartedFrame, current.MoveElapsedFrames),
                (control.MoveStartedFrame, control.MoveElapsedFrames));
            Assert.NotNull(control.ReversedStrike);
            Assert.Equal(t < Freeze + 3, current.ReversedStrike.HasValue);
        }
        Assert.Equal(3, reset[Freeze + 3].State.Fighter(seat).MoveElapsedFrames);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void MissingContactFieldCannotBeRecoveredFromTheFreeze(int seat)
    {
        var frames = Play(seat, late: false, reset: false);
        var saved = BattleCheckpoint.Write(frames[2].State);
        var tree = JsonNode.Parse(saved)!;
        var actor = tree["Fighters"]![seat]!["State"]!.AsObject();
        Assert.True(actor.Remove("ReversedStrike"));
        Assert.Throws<JsonException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)));
        var actual = BattleCheckpoint.Read(saved).Fighter(seat);
        Assert.Equal(1, actual.ReversedStrike!.Value.Frame);
    }
}
