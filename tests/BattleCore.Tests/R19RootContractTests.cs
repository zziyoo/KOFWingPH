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

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void MovingScreenLimitIsNotTheStageWall(int a)
    {
        var tape=new Tape().Walk(a,4,64,false).Walk(1-a,4,100).Cast(a,111);
        var steps=Run(Open(a),tape,445);
        int dir=a==0 ? 1 : -1;
        Assert.Equal(-267.7265625,dir*steps[154].State.Fighter(a).PositionX.ToDouble());
        Assert.Equal(-182.7265625,dir*steps[155].State.Fighter(1-a).PositionX.ToDouble());
        Assert.Equal(11.5,dir*steps[335].State.Fighter(1-a).PositionX.ToDouble());
        Assert.Equal(22.25,dir*steps[352].State.Fighter(1-a).PositionX.ToDouble());
        Assert.Equal(5100,steps[352].State.RootThrow!.Execution!.StateNumber);
        Assert.Equal(8.1,steps[352].State.RootThrow!.Execution!.Slide,4);
        Assert.Equal(5.8522506f,steps[376].State.RootThrow!.Execution!.Slide);
        Assert.Equal(0,steps[352].State.Fighter(1-a).VelocityX.ToDouble());
        Assert.Equal(FighterLogicState.Wakeup,steps[405].State.Fighter(1-a).LogicState);
        Assert.Equal(FighterLogicState.Standing,steps[432].State.Fighter(1-a).LogicState);
        Assert.Equal(0,steps[432].State.Fighter(1-a).VelocityX.ToDouble());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void IssuerCanMoveAtReturnWhileReceiverIsStillDown(int a)
    {
        var tape=new Tape().Walk(a,4,40).Cast(a,51).Walk(a,292,90).Cast(a,389);
        var steps=Run(Open(a),tape,720);
        int dir=a==0 ? 1 : -1;
        Assert.Equal(49.72265625,dir*steps[292].State.Fighter(a).PositionX.ToDouble());
        Assert.Equal(209.98828125,dir*steps[344].State.Fighter(a).PositionX.ToDouble());
        Assert.Single(steps[344].State.SourceTargets!);
        Assert.Empty(steps[345].State.SourceTargets!);
        Assert.Equal(265,dir*steps[362].State.Fighter(a).PositionX.ToDouble());
        Assert.Equal(FighterLogicState.Wakeup,steps[362].State.Fighter(1-a).LogicState);
        Assert.Equal(new[]{94,432},steps.SelectMany(s=>s.Events).Where(e=>e.Type==BattleEventType.ThrowHit).Select(e=>e.Frame));
        Assert.Equal(1058,steps[^1].State.Fighter(1-a).Health);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void OpeningControlsParityAndBothAliasesBelongToTheRestore(int a)
    {
        var profile=new RootThrowContract("Mirror","Mirror",Opening:RootThrowOpening.ExtraControlTick);
        var tape=new Tape().Walk(a,4,40).Cast(a,51);
        var steps=Run(SourceRootThrowPair.OpenContract(true,profile),tape,385);
        Assert.Equal(126,steps[0].State.SourceGameTimeBase);
        Assert.Equal(new[]{246,250,254,258,262,266},steps.Where(x=>x.State.RootThrow!.Execution is {NextPause:2})
            .Select(x=>x.FrameBefore));
        var s=BattleCheckpoint.Read(BattleCheckpoint.Write(steps[248].State));
        Assert.Throws<ArgumentException>(()=>SourceRootThrowPair.OpenContract(false,profile));
        Assert.Throws<ArgumentException>(()=>SourceRootThrowPair.OpenLive(true,restore:s));
        Assert.Throws<ArgumentException>(()=>SourceRootThrowPair.OpenContract(true,profile with {Right="Other"},s));
        Assert.Throws<ArgumentException>(()=>SourceRootThrowPair.OpenContract(true,profile with {Opening=RootThrowOpening.Short},s));
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Write(s with {SourceGameTimeBase=125}));
        var round=s.RootThrow!;
        var ledger=round.Ledger!;
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Write(s with {RootThrow=round with {
            Ledger=ledger with {LeftReceived=ledger.RightReceived,RightReceived=ledger.LeftReceived} }}));
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Write(s with {RootThrow=round with {
            Ledger=ledger with {LastLeft=94,LastRight=94} }}));
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Write(s with {RootThrow=round with {
            Execution=round.Execution! with {NextPause=2} }}));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RestoreRejectsAnImpossibleContactCamera(int a)
    {
        var step=Run(Open(a),new Tape().Walk(a,4,40).Cast(a,51),95)[^1];
        var s=step.State;
        var r=s.RootThrow!;
        Assert.True(r.Execution!.Pending);
        var forged=r with {Ledger=r.Ledger! with {CenterQuarters=a==0 ? -600 : 600}};
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Write(s with {RootThrow=forged}));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RestoreCannotAdvanceASecondMoveDuringGetup(int a)
    {
        var steps=Run(Open(a),new Tape().Walk(a,4,40).Cast(a,51).Cast(a,293),395);
        Assert.Equal(new[]{94,336},steps.SelectMany(s=>s.Events).Where(e=>e.Type==BattleEventType.ThrowAttempt)
            .Select(e=>e.Frame));
        Assert.Single(steps.SelectMany(s=>s.Events).Where(e=>e.Type==BattleEventType.ThrowHit));
        Assert.Equal(1279,steps[^1].State.Fighter(1-a).Health);
        var s=steps[299].State;
        Assert.Equal(FighterLogicState.Startup,s.Fighter(a).LogicState);
        Assert.Equal(37,s.Fighter(a).PhaseRemainingFrames);
        var tree=System.Text.Json.Nodes.JsonNode.Parse(BattleCheckpoint.Write(s))!;
        tree["Fighters"]![a]!["State"]!["PhaseRemainingFrames"]=1;
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(tree.ToJsonString())));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void WideViewSeparatesFloorHitFromBounceAndFriction(int a)
    {
        int dir=a==0 ? 1 : -1;
        var tape=new Tape().Walk(a,4,64,false).Walk(1-a,4,100).Cast(a,111);
        var profile=new RootThrowContract("Aster","Birch",View:RootThrowView.Wide);
        var steps=Run(SourceRootThrowPair.OpenContract(true,profile),tape,445);
        double X(int t) => dir*steps[t].State.Fighter(1-a).PositionX.ToDouble();
        void Close(int t,double want) => Assert.InRange(Math.Abs(X(t)-want),0,.0001);
        Close(351,184.4735);
        for (int t=352;t<=356;t++) Assert.Equal(X(351),X(t));
        Close(357,192.5735);
        Close(374,330.2736);
        Close(375,337.1586);
        Close(404,375.82343);
        Assert.Equal(X(404),X(432));
        Assert.Equal(5101,steps[356].State.RootThrow!.Execution!.StateNumber);
        Assert.Equal(5110,steps[375].State.RootThrow!.Execution!.StateNumber);
        Assert.Empty(steps[405].State.SourceTargets!);
        Assert.Equal(FighterLogicState.Standing,steps[432].State.Fighter(1-a).LogicState);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void InputDistanceChangesContactAndScreenEdge(int a)
    {
        var close=Run(Open(a),new Tape().Walk(a,4,15).Cast(a,51),385);
        var far=Run(Open(a),new Tape().Walk(a,4,10).Cast(a,51),161);
        Assert.Single(close[94].Events.Where(e=>e.Type==BattleEventType.ThrowHit));
        Assert.Equal(93.76953125,(close[94].State.Fighter(1).PositionX-close[94].State.Fighter(0).PositionX).ToDouble());
        Assert.Equal(266,Math.Abs(close[292].State.Fighter(1-a).PositionX.ToDouble()));
        Assert.Single(far[94].Events.Where(e=>e.Type==BattleEventType.ThrowAttempt));
        Assert.DoesNotContain(far.SelectMany(s=>s.Events),e=>e.Type==BattleEventType.ThrowHit);
        Assert.Null(far[94].State.SourceTargets);
    }

    [Fact]
    public void OppositeWalksCannotExceedTheMeasuredViewport()
    {
        var match=Open(0);
        var tape=new Tape().Walk(0,4,26,false).Walk(1,4,26,false);
        Assert.Throws<NotSupportedException>(()=>match.StepExact(30,tape.At));
        Assert.True(match.CurrentState.Fighter(1).PositionX-match.CurrentState.Fighter(0).PositionX<=290);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void UnsupportedPairsFailBeforePublishingATargetOrAnyDamage(int a)
    {
        var tape=new Tape().Walk(a,4,40).Cast(a,51);
        var wide=new RootThrowContract("Aster","Birch",View:RootThrowView.Wide);
        foreach (var match in new[]{Open(1-a,200),SourceRootThrowPair.OpenContract(true,wide)})
        {
            match.StepExact(94,tape.At);
            var before=BattleCheckpoint.Write(match.CurrentState);
            Assert.Throws<NotSupportedException>(()=>match.StepExact(1,tape.At));
            Assert.Equal(before,BattleCheckpoint.Write(match.CurrentState));
            Assert.Null(match.CurrentState.SourceTargets);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PursuitOpensTheViewportDuringRecoveryWithoutASecondBind(int a)
    {
        var tape=new Tape().Walk(a,4,64,false).Walk(1-a,4,100).Cast(a,111).Walk(a,352,58);
        var steps=Run(Open(a),tape,445);
        Assert.Equal(26.25,Math.Abs(steps[357].State.Fighter(1-a).PositionX.ToDouble()));
        Assert.InRange(Math.Abs(steps[405].State.Fighter(1-a).PositionX.ToDouble()),122.2657,122.2660);
        Assert.Single(steps.Where(s=>s.State.RootThrow?.Execution?.BoundTo!=null));
        foreach (int t in new[]{155,353,356,362,405})
        {
            var state=steps[t].State;
            var round=state.RootThrow!;
            var e=round.Execution!;
            Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Write(state with {
                RootThrow=round with { Execution=e with { Slide=e.Slide+1 } } }));
            Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Write(state with {
                RootThrow=round with { Execution=e with { Travel=e.Travel+"1" } } }));
            var recovered=Open(a,state:BattleCheckpoint.Read(BattleCheckpoint.Write(state)));
            recovered.StepExact(1,tape.At);
            Assert.Equal(BattleCheckpoint.Write(steps[t+1].State),BattleCheckpoint.Write(recovered.CurrentState));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ReceiverCommandsCannotReplaceBorrowedOrOwnHitStates(int a)
    {
        var tape=new Tape().Walk(a,4,40).Cast(a,51);
        var match=Open(a);
        foreach (int t in new[]{95,197,247,249,292,345,370})
        {
            match.StepExact(t-match.CurrentState.Frame,tape.At);
            var before=BattleCheckpoint.Write(match.CurrentState);
            Assert.Throws<NotSupportedException>(()=>match.StepExact(1,i=>a==0 ?
                new(i,0,InputBits.LightPunch) : new(i,InputBits.LightPunch,0)));
            Assert.Equal(before,BattleCheckpoint.Write(match.CurrentState));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void NineRealInputsRunFromFullHealthThroughTheLastRelease(int a)
    {
        var tape=new Tape().Walk(a,4,40).Cast(a,51);
        for (int i=0;i<8;i++)
            tape.Walk(a,376+422*i,90).Cast(a,473+422*i);
        var steps=Run(Open(a),tape,3683);
        var events=steps.SelectMany(s=>s.Events).ToArray();
        int[] life=[1279,1058,837,634,448,271,130,15,0];
        Assert.Equal(life.Length,events.Count(e=>e.Type==BattleEventType.ThrowHit));
        Assert.Equal(life.Length,events.Count(e=>e.Type==BattleEventType.ThrowRelease));
        Assert.Equal(life,events.Where(e=>e.Type==BattleEventType.ThrowDamage)
            .Select(e=>steps[e.Frame].State.Fighter(1-a).Health));
        for(int i=0;i<life.Length;i++)
        {
            int frame=196+i*422;
            var before=steps[frame-1].State;
            var restored=Open(a,state:BattleCheckpoint.Read(BattleCheckpoint.Write(before)));
            restored.StepExact(1,tape.At);
            Assert.Equal(BattleCheckpoint.Write(steps[frame].State),BattleCheckpoint.Write(restored.CurrentState));
            Assert.Equal(-221,restored.CurrentState.RootThrow!.Execution!.Payment!.Request);
        }
        Assert.Equal(a,steps[^1].State.Round.WinnerFighterId);
        Assert.Equal(5150,steps[^1].State.RootThrow!.Execution!.StateNumber);
        Assert.Empty(steps[^1].State.SourceTargets!);
    }

    [Theory]
    [InlineData(0,115,0)]
    [InlineData(1,115,0)]
    [InlineData(0,116,1)]
    [InlineData(1,116,1)]
    public void StartingLifeProbesDiscriminateDeathFromSurvival(int a,int life,int remaining)
    {
        var steps=Run(Open(a,life),new Tape().Walk(a,4,40).Cast(a,51),remaining==0 ? 307 : 385);
        Assert.Equal(remaining,steps[196].State.Fighter(1-a).Health);
        Assert.Equal(remaining==0,steps[^1].State.Round.IsFinished);
        Assert.Equal(remaining==0 ? 0 : 12,steps.Count(s=>s.State.RootThrow!.Execution?.Pause>0));
    }

    private sealed class Tape
    {
        private readonly InputBits[,] _pads=new InputBits[3691,2];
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
        if (swap)
        {
            int dir=a==0 ? 1 : -1;
            Assert.Equal(47.12890625,dir*steps[516].State.Fighter(second).PositionX.ToDouble());
            Assert.Equal(62.25,dir*steps[517].State.Fighter(second).PositionX.ToDouble());
            Assert.Equal(-22.75,dir*steps[517].State.Fighter(a).PositionX.ToDouble());
            Assert.Equal(a==0 ? -227.75 : -227.5,dir*steps[714].State.Fighter(a).PositionX.ToDouble());
        }
    }
}
