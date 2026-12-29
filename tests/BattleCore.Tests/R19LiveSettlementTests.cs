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
    private static BattleSession Match() => SourceRootThrowPair.OpenLive(hidden:true);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void OffWallOwnHitMomentumRemainsClosed(int seat)
    {
        // Walk both roots towards the issuer's back wall. The same valid
        // command now sends the receiver short of the opposite wall.
        var live=Match();
        var walk=seat==0 ? InputBits.Left : InputBits.Right;
        FrameInput Input(int frame)
        {
            if (frame<70) return new(frame,walk,walk);
            if (frame<80) return FrameInput.Empty(frame);
            return Pad(frame-80,seat) with { Frame=frame };
        }
        live.StepExact(174,Input);
        Assert.True(live.CurrentState.Fighter(seat).PositionX*(seat==0 ? 1 : -1)<-158);
        Assert.Throws<NotSupportedException>(()=>live.StepExact(1,Input));
        Assert.Equal(174,live.CurrentState.Frame);
        Assert.Null(live.CurrentState.SourceTargets);
    }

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
