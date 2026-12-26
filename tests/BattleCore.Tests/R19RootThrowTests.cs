using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19RootThrowTests
{
    // A zero-damage settlement exercises the actual BattleCore throw resolver.
    // No acquisition, target ID or synthetic BattleEvent is supplied to the resolver.
    private static BattleStepResult Contact(int seat, bool far = false, bool clash = false)
    {
        FighterDefinition Fighter(string name) => new(name,
            [new("grab", [], InputBits.HeavyKick)],
            [new("capture", "grab", 2, 2, 5, throws: [new("touch", 70, techable: false)])]);
        var sim = new BattleSimulation(new FightRoster(Fighter("left"), Fighter("right")));
        var s = new BattleState(0, [FighterState.Create(0, 1000, 0, Facing.Right),
            FighterState.Create(1, 1000, far ? 110 : 38, Facing.Left)], BattleState.CurrentStateVersion);
        var first = new FrameInput(0, seat == 0 || clash ? InputBits.HeavyKick : 0,
            seat == 1 || clash ? InputBits.HeavyKick : 0);
        s = sim.Step(s, first).State;
        s = sim.Step(s, FrameInput.Empty(1)).State;
        return sim.Step(s, FrameInput.Empty(2));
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
    }
}
