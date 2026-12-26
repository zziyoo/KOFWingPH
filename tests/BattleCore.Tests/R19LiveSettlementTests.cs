using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19LiveSettlementTests
{
    private static FightRoster Roster()
    {
        FighterDefinition Fighter(string id) => new(id,
            [new("orbit", [CommandDirection.Down, CommandDirection.DownBack, CommandDirection.Back], InputBits.LightPunch)],
            [new("capture", "orbit", 40, 1, 5, throws: [
                new("touch", 48, techable:false, targetStates:ThrowTargetStates.Standing)])],
            movement:new MovementDefinition(FixedPoint.FromFraction(789,256), 1, 3, 6, 9, 1, 2));
        return new FightRoster(Fighter("Cobalt"), Fighter("Ember"));
    }

    private static BattleSession Match() => new(
        new BattleState(0, [FighterState.Create(0,1500,-70,Facing.Right),
            FighterState.Create(1,1500,70,Facing.Left)], BattleState.CurrentStateVersion),
        simulation:new BattleSimulation(Roster(),new StageDefinition(-295,295,0,30)));

    private static FrameInput Pad(int t, int seat)
    {
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        var back = seat == 0 ? InputBits.Left : InputBits.Right;
        var keys = t switch
        {
            >=4 and <=43 or >=376 and <=465 => forward,
            51 or 473 => InputBits.Down,
            52 or 474 => InputBits.Down | back,
            53 or 475 => back,
            54 or 476 => InputBits.LightPunch,
            _ => InputBits.None
        };
        return seat == 0 ? new(t,keys,0) : new(t,0,keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FullPadsThroughRecoveryAndSecondSettlement(int seat)
    {
        var match = Match();
        var steps = new List<BattleStepResult>();
        for (int t=0;t<800;t++)
        {
            match.StepExact(1, frame => Pad(frame,seat));
            steps.Add(match.LastCommittedStep!);
        }
        Assert.True(match.IsFrameSyncIntact);
        Assert.Equal(new[]{94,516}, steps.SelectMany(s=>s.Events)
            .Where(e=>e.Type==BattleEventType.ThrowHit).Select(e=>e.Frame));
        foreach (var start in new[]{94,516})
        {
            var target = Assert.Single(steps[start].State.SourceTargets ?? []);
            Assert.Equal(1500,target.HitId);
            Assert.Equal(seat,target.AttackerSeat);
            Assert.Equal(start,target.AcquiredFrame);
            Assert.Equal(85,(steps[start+1].State.Fighter(1).PositionX-steps[start+1].State.Fighter(0).PositionX).ToDouble());
            Assert.Equal(start==94?1279:1058, steps[start+102].State.Fighter(1-seat).Health);
            Assert.Single(steps[start+198].State.SourceTargets!);
            Assert.Empty(steps[start+251].State.SourceTargets ?? []);
            Assert.Equal(FighterLogicState.Standing,steps[start+278].State.Fighter(1-seat).LogicState);
        }
    }
}
