using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19RootContractTests
{
    private static BattleSession Open(int a, int life=1500, BattleState? state=null) =>
        SourceRootThrowPair.OpenContract(true,new("Aster","Birch",a==0 ? 1500 : life,a==0 ? life : 1500),state);

    private sealed class Tape
    {
        private readonly InputBits[,] _pads=new InputBits[1500,2];
        public Tape Walk(int seat,int start,int length,bool forward=true)
        {
            for(int i=start;i<start+length;i++)
                _pads[i,seat]|=(seat==0)==forward ? InputBits.Right : InputBits.Left;
            return this;
        }
        public Tape Cast(int seat,int start)
        {
            _pads[start,seat]=_pads[start+1,seat]=InputBits.Down;
            Walk(seat,start+1,2,false);
            _pads[start+3,seat]=InputBits.LightPunch;
            return this;
        }
        public FrameInput At(int frame) => new(frame,_pads[frame,0],_pads[frame,1]);
    }

    private static BattleStepResult[] Run(BattleSession battle,Tape pads,int count)
    {
        var steps=new BattleStepResult[count];
        for(int t=0;t<count;t++)
        {
            battle.StepExact(1,pads.At);
            steps[t]=battle.LastCommittedStep!;
        }
        Assert.True(battle.IsFrameSyncIntact);
        return steps;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void EvenGameTimeFatalLandingIsAnOwnLibraryKnockout(int a)
    {
        var steps=Run(Open(a,1),new Tape().Walk(a,4,40).Cast(a,52),308);
        Assert.Equal(220,steps[95].State.SourceGameTimeBase+95);
        Assert.Equal(1502,steps[95].State.RootThrow!.Execution!.StateNumber);
        Assert.Equal(0,steps[197].State.Fighter(1-a).Health);
        Assert.Equal(1406,steps[247].State.RootThrow!.Execution!.StateNumber);
        Assert.All(steps[247..281],s=>Assert.Equal(0,s.State.RootThrow!.Execution!.Pause));
        Assert.Equal(1-a,steps[281].State.RootThrow!.Execution!.LibrarySeat);
        Assert.Equal(5100,steps[281].State.RootThrow!.Execution!.StateNumber);
        Assert.Equal(a,steps[^1].State.Round.WinnerFighterId);
        Assert.Empty(steps[^1].State.SourceTargets!);
    }

    [Theory]
    [InlineData(0,false)]
    [InlineData(1,false)]
    [InlineData(0,true)]
    [InlineData(1,true)]
    public void NaturalRecoveryAllowsRolesToChangeOrTheSameSeatToRepeat(int a,bool swap)
    {
        int second=swap ? 1-a : a;
        var tape=new Tape().Walk(a,4,40).Cast(a,51).Walk(second,376,90).Cast(second,473);
        if (!swap) tape.Walk(a,798,90).Cast(a,895);
        var steps=Run(Open(a),tape,swap ? 810 : 1230);
        var hits=steps.SelectMany(s=>s.Events).Where(e=>e.Type==BattleEventType.ThrowHit).ToArray();
        Assert.Equal(swap ? new[]{94,516} : new[]{94,516,938},hits.Select(h=>h.Frame));
        Assert.Equal(swap ? new[]{a,second} : new[]{a,a,a},hits.Select(h=>h.SourceFighterId));
        foreach (var hit in hits)
        {
            int t=hit.Frame, attacker=hit.SourceFighterId;
            var owner=Assert.Single(steps[t].State.SourceTargets!);
            Assert.Equal(attacker,owner.AttackerSeat);
            Assert.Equal(attacker,steps[t].State.RootThrow!.Execution!.LibrarySeat);
            Assert.Equal(1-attacker,steps[t+198].State.RootThrow!.Execution!.LibrarySeat);
            Assert.Empty(steps[t+251].State.SourceTargets!);
            Assert.Equal(FighterLogicState.Standing,steps[t+278].State.Fighter(1-attacker).LogicState);
        }
        Assert.Equal(hits.Length,steps.SelectMany(s=>s.Events).Count(e=>e.Type==BattleEventType.ThrowDamage));
        Assert.Equal(swap ? 1279 : 837,steps[^1].State.Fighter(1-a).Health);
        Assert.Equal(swap ? 1279 : 1500,steps[^1].State.Fighter(a).Health);
    }
}
