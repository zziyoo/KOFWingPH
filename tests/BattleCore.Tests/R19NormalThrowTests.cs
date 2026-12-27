using System.Text;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19NormalThrowTests
{
    private static NormalThrowProgram? Image()
    {
        var path=Environment.GetEnvironmentVariable("R19_NORMAL_PROGRAM");
        return path==null ? null : NormalThrowProgram.Link(File.ReadAllBytes(path));
    }

    private static FrameInput Pad(int t,int a,int walk=40)
    {
        var forward=a==0 ? InputBits.Right : InputBits.Left;
        var key=t>=4 && t<4+walk ? forward : t==51 ? forward|InputBits.HeavyPunch : 0;
        return new(t,a==0 ? key : 0,a==1 ? key : 0);
    }

    [Fact]
    public void NoImplicitNormalImage() =>
        Assert.Throws<InvalidDataException>(()=>NormalThrowProgram.Link("{}"u8));

    [Theory]
    [InlineData(0,1500,187)]
    [InlineData(1,1500,187)]
    [InlineData(0,200,97)]
    [InlineData(1,200,97)]
    [InlineData(0,1,1)]
    [InlineData(1,1,1)]
    public void NormalOwnsOnePaymentAndReturnsThroughTheTargetsBank(int a,int life,int damage)
    {
        if(Image() is not {} p) return;
        var settings=new NormalThrowSettings(a,life);
        var run=p.Open(true,settings);
        var payments=0;
        var binds=0;
        int b=1-a;
        for(int t=0;t<=217 && !run.CurrentState.Round.IsFinished;t++)
        {
            var pad=Pad(t,a);
            var before=BattleCheckpoint.Write(run.CurrentState);
            var trial=p.Open(true,settings,p.Restore(before));
            trial.StepExact(1,_=>pad);
            run.StepExact(1,_=>pad);
            Assert.Equal(BattleCheckpoint.Write(run.CurrentState),BattleCheckpoint.Write(trial.CurrentState));
            Assert.Equal(run.LastCommittedStep!.Events.ToArray(),trial.LastCommittedStep!.Events.ToArray());
            var state=run.CurrentState;
            var r=state.NormalThrow!;
            if(r.BindOrdinal!=null) binds++;
            if(t==51)
            {
                Assert.Equal(0,Assert.Single(state.SourceTargets!).HitId);
                Assert.True(r.Pending);
                Assert.Equal(a,r.Target.Owner);
                Assert.Equal(820,r.Target.State);
                Assert.Contains(run.LastCommittedStep.Events,e=>e.Type==BattleEventType.ThrowHit && e.Amount==0);
            }
            foreach(var hit in run.LastCommittedStep.Events.Where(e=>e.Type==BattleEventType.ThrowDamage))
            {
                payments++;
                Assert.Equal(101,t);
                Assert.Equal(damage,hit.Amount);
                Assert.Equal(-187,r.Payment!.Request);
            }
            Assert.Equal(t>=101 ? life-damage : life,state.Fighter(b).Health);
            if (t==104) Assert.Equal(822,r.Target.State);
            if (t==133)
            {
                Assert.Equal(5100,r.Target.State);
                Assert.Equal(b,r.Target.Owner);
                Assert.Single(state.SourceTargets!);
            }
            if(t==186) Assert.Null(state.SourceTargets);
            if(t is >=212 and <=216) Assert.Equal(t<216,r.Mask.BlocksThrow);
        }
        Assert.Equal(35,binds);
        Assert.Equal(1,payments);
        Assert.Equal(life==1,run.CurrentState.Round.IsFinished);
        Assert.Null(run.CurrentState.SourceTargets);
        var next=p.Open(true,settings with { Round=2 });
        Assert.Null(next.CurrentState.NormalThrow!.Payment);
        Assert.Equal(life,next.CurrentState.Fighter(b).Health);
        Assert.Throws<ArgumentException>(()=>p.Open(true,settings with { Round=2 },run.CurrentState));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void BodyDistanceAndWidthAreSeparateFromTheMask(int a)
    {
        if(Image() is not {} p) return;
        var settings=new NormalThrowSettings(a);
        var outside=p.Open(true,settings);
        outside.StepExact(51,t=>Pad(t,a,27));
        Assert.Throws<NotSupportedException>(()=>outside.StepExact(1,t=>Pad(t,a,27)));
        Assert.Null(outside.CurrentState.SourceTargets);
        var inside=p.Open(true,settings);
        inside.StepExact(52,t=>Pad(t,a,28));
        Assert.Single(inside.CurrentState.SourceTargets!);
        var wall=p.Open(true,settings);
        wall.StepExact(89,t=>Pad(t,a,235));
        Assert.Equal(114.4453125f,Math.Abs(wall.CurrentState.NormalThrow!.Actor.X));
        Assert.Equal(145f,Math.Abs(wall.CurrentState.NormalThrow!.Target.X));
        wall.StepExact(158,t=>t==246 ? Pad(51,a) with { Frame=t } : Pad(t,a,235));
        Assert.Equal(115f,Math.Abs(wall.CurrentState.NormalThrow!.Actor.X));
        wall.StepExact(1,FrameInput.Empty);
        var held=wall.CurrentState.NormalThrow!;
        Assert.Equal(85f,Math.Abs(held.Actor.X));
        Assert.Equal(135f,Math.Abs(held.Target.X));
        Assert.Equal(held.Actor.Direction*50,held.Target.X-held.Actor.X);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ReceiverForwardYOnFirstBorrowedTickIsNotATech(int a)
    {
        if(Image() is not {} p) return;
        var settings=new NormalThrowSettings(a);
        var run=p.Open(true,settings);
        run.StepExact(52,t=>Pad(t,a));
        var pad=Pad(51,1-a) with { Frame=52 };
        run.StepExact(1,_=>pad);
        var next=p.Open(true,settings,p.Restore(BattleCheckpoint.Write(run.CurrentState)));
        Assert.Single(next.CurrentState.SourceTargets!);
        Assert.Equal(820,next.CurrentState.NormalThrow!.Target.State);
        next.StepExact(49,FrameInput.Empty);
        Assert.Equal(187,next.CurrentState.NormalThrow!.Payment!.Damage);
        Assert.Single(next.LastCommittedStep!.Events,e=>e.Type==BattleEventType.ThrowDamage);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RejectUnfinishableContactBeforeItCreatesAnyRelation(int a)
    {
        if(Image() is not {} p) return;
        foreach(int t in new[]{434,435,599})
        {
            var run=p.Open(true,new(a));
            run.StepExact(t,i=>i<51 ? Pad(i,a) : FrameInput.Empty(i));
            var pad=Pad(51,a) with {Frame=t};
            if(t==434)
            {
                run.StepExact(1,_=>pad);
                run.StepExact(165,FrameInput.Empty);
                var end=p.Restore(BattleCheckpoint.Write(run.CurrentState));
                Assert.True(end.NormalThrow!.Target.Control);
                Assert.False(end.NormalThrow.Mask.BlocksThrow);
                Assert.Null(end.SourceTargets);
            }
            else
            {
                var before=BattleCheckpoint.Write(run.CurrentState);
                Assert.Throws<NotSupportedException>(()=>run.StepExact(1,_=>pad));
                Assert.Equal(before,BattleCheckpoint.Write(run.CurrentState));
                Assert.Null(run.CurrentState.SourceTargets);
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void NoAirOrCompetingThrowFallback(int a)
    {
        if(Image() is not {} p) return;
        foreach(int tick in new[]{43,51})
        {
            var run=p.Open(true,new(a));
            run.StepExact(tick,t=>Pad(t,a));
            var pad=Pad(tick,a);
            var key=tick==43 ? InputBits.Up : Pad(tick,1-a).ForPlayer(1-a);
            var attack=a==0 ? pad with {Player2=key} : pad with {Player1=key};
            Assert.Throws<NotSupportedException>(()=>run.StepExact(1,_=>attack));
            Assert.Equal(tick,run.CurrentState.Frame);
            Assert.Null(run.CurrentState.SourceTargets);
            Assert.Null(run.CurrentState.NormalThrow!.Payment);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RefuseLibraryFrameAndAmountTampering(int a)
    {
        if(Image() is not {} p) return;
        var settings=new NormalThrowSettings(a);
        Assert.Throws<ArgumentException>(()=>p.Open(false,settings));
        var run=p.Open(true,settings);
        run.StepExact(102,i=>Pad(i,a));
        var bytes=BattleCheckpoint.Write(run.CurrentState);
        void Reject(Action<JsonNode> tamper)
        {
            var data=JsonNode.Parse(bytes)!;
            tamper(data);
            Assert.ThrowsAny<ArgumentException>(()=>p.Restore(Encoding.UTF8.GetBytes(data.ToJsonString())));
        }
        Reject(n=>n["NormalThrow"]!["Target"]!["Owner"]=1-a);
        Reject(n=>n["NormalThrow"]!["Target"]!["State"]=5100);
        Reject(n=>n["NormalThrow"]!["Payment"]=null);
        Reject(n=>n["NormalThrow"]!["Payment"]!["Damage"]=374);
        Reject(n=>n["NormalThrow"]!["BindOrdinal"]=7);
        Reject(n=>n["SourceTargets"]![0]!["HitId"]=800);
        Reject(n=>n["NormalThrow"]!["Settings"]!["Issuer"]=1-a);
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(bytes));
    }
}
