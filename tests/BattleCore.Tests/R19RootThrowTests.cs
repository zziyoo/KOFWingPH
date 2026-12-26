using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19RootThrowTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ContactCheckpointCarriesPendingBorrowAcrossSeats(int seat)
    {
        var hit = Contact(seat);
        var wire = BattleCheckpoint.Write(hit.State);
        using var doc = System.Text.Json.JsonDocument.Parse(wire);
        Assert.True(doc.RootElement.TryGetProperty("RootThrow", out var root),
            "The root relation alone has no pending library or receiver state.");
        Assert.Equal(1502, root.GetProperty("StateNumber").GetInt32());
        Assert.Equal(seat, root.GetProperty("LibrarySeat").GetInt32());
        Assert.Equal(1-seat, root.GetProperty("ReceiverSeat").GetInt32());
        Assert.True(root.GetProperty("Pending").GetBoolean());
    }

    // A zero-damage settlement exercises the actual BattleCore throw resolver.
    // No acquisition, target ID or synthetic BattleEvent is supplied to the resolver.
    private static FightRoster Roster()
    {
        FighterDefinition Fighter(string name) => new(name,
            [new("grab", [], InputBits.HeavyKick)],
            [new("capture", "grab", 2, 2, 5, throws: [new("touch", 70, techable: false)])]);
        return new FightRoster(Fighter("left"), Fighter("right"));
    }

    private static SourceRootThrowPair Pair() => new(Roster(), "capture", 1500, 7, hidden:true);

    private static BattleStepResult Contact(int seat, bool far = false, bool clash = false)
    {
        var sim = Pair();
        var s = new BattleState(0, [FighterState.Create(0, 1000, 0, Facing.Right),
            FighterState.Create(1, 1000, far ? 110 : 38, Facing.Left)], BattleState.CurrentStateVersion);
        var first = new FrameInput(0, seat == 0 || clash ? InputBits.HeavyKick : 0,
            seat == 1 || clash ? InputBits.HeavyKick : 0);
        s = sim.StepToContact(s, first).State;
        s = sim.StepToContact(s, FrameInput.Empty(1)).State;
        return sim.StepToContact(s, FrameInput.Empty(2));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SettledRootThrowAcquiresExactlyOneReceiver(int seat)
    {
        var hit = Contact(seat);
        Assert.Single(hit.Events, e => e.Type == BattleEventType.ThrowHit);
        Assert.DoesNotContain(Contact(seat, far: true).Events, e => e.Type == BattleEventType.ThrowHit);
        Assert.DoesNotContain(Contact(seat, clash: true).Events, e => e.Type == BattleEventType.ThrowHit);
        var relation = Assert.Single(hit.State.SourceTargets ?? []);
        Assert.Equal(seat, relation.AttackerSeat);
        Assert.Equal(1-seat, relation.TargetSeat);
        Assert.Equal(0, relation.TargetInstanceId);
        Assert.Equal(1500, relation.HitId);
        var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(hit.State));
        Assert.Equal(relation, Assert.Single(restored.SourceTargetedBy!));
        Assert.Equal(relation.Target, Assert.Single(SourceTargetRelations.SelectForController(restored, relation.Attacker, 1500)));
        Assert.Equal(7, relation.Target.RoundSerial);
        Assert.Null(Contact(seat, far:true).State.SourceTargets);
        Assert.Null(Contact(seat, clash:true).State.SourceTargets);
        Assert.Throws<NotSupportedException>(() => Pair().StepToContact(restored, FrameInput.Empty(restored.Frame)));
        Assert.Throws<ArgumentException>(() => new SourceRootThrowPair(Roster(), "capture", 1500, 7, hidden:false));
    }
}
