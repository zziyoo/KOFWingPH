using System.Text;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using ImageTheory = NewKOF.BattleCore.Tests.R19RealThrowTests.ImageTheoryAttribute;

namespace NewKOF.BattleCore.Tests;

public sealed class R19DashThrowTests
{
    private static RealThrowProgram Program() =>
        RealThrowProgram.Link(File.ReadAllBytes(Environment.GetEnvironmentVariable("R19_REAL_PROGRAM")!));
    private static RootThrowContract Profile(int a) => new("Left","Right") { DashIssuer=a };
    private static FrameInput Input(int t,int a,int edge,bool inside)
    {
        int tap=edge-(inside ? 72 : 71);
        int stop=edge-43;
        InputBits forward=a==0 ? InputBits.Right : InputBits.Left;
        InputBits back=a==0 ? InputBits.Left : InputBits.Right;
        var key=t is >=4 and <44 || t==tap || t>=tap+3 && t<stop ? forward :
            (t<292 ? t-51 : t-stop) switch {
                0=>InputBits.Down, 1=>InputBits.Down|back, 2=>back, 3=>InputBits.LightPunch, _=>0
            };
        return a==0 ? new(t,key,0) : new(t,0,key);
    }

    [ImageTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void Q3DashUsesItsOwnMarkerThroughLateContactAndPayment(int seat)
    {
        var p = Program();
        var profile = Profile(seat);
        var run = p.Open(true,profile);
        foreach (int tick in new[] { 1, 375, 477 })
        {
            run.StepExact(tick-run.CurrentState.Frame,t => Input(t,seat,373,true));
            QCheckpointTests.Check(run.CurrentState,"Q3/F/LinkedThrow+Dash",state =>
            {
                var fork = p.Open(true,profile,state);
                fork.StepExact(1,t => Input(t,seat,373,true));
                return fork.LastCommittedStep!;
            }, p);
        }
    }

    [ImageTheory]
    [InlineData(0,373,true)]
    [InlineData(1,373,true)]
    [InlineData(0,374,true)]
    [InlineData(1,374,true)]
    [InlineData(0,373,false)]
    [InlineData(1,373,false)]
    [InlineData(0,374,false)]
    [InlineData(1,374,false)]
    public void LateContactUsesOneRealCastAndOneDebitPerTarget(int a,int edge,bool inside)
    {
        var program=Program();
        var profile=Profile(a);
        var run=program.Open(true,profile);
        int b=1-a, stop=edge-43, sprint=stop-(inside ? 26 : 25);
        List<int> hits=[], debits=[], returns=[], releases=[];
        int frozen=0;
        for(int t=0;t<edge+285;t++)
        {
            var prior=run.CurrentState.RootThrow!.Execution;
            run.StepExact(1,tick=>Input(tick,a,edge,inside));
            var state=run.CurrentState;
            var e=state.RootThrow!.Execution;
            var actor=state.Fighter(a);
            var target=state.Fighter(b);
            foreach (var ev in run.LastCommittedStep!.Events)
            {
                if(ev.Type==BattleEventType.ThrowHit) hits.Add(t);
                if(ev.Type==BattleEventType.ThrowDamage) { debits.Add(t); Assert.Equal(221,ev.Amount); }
                if(ev.Type==BattleEventType.ThrowRelease) releases.Add(t);
            }
            if (t>=sprint && t<stop)
            {
                Assert.Equal(FighterLogicState.Running,actor.LogicState);
                Assert.Equal(t-sprint+1,actor.LogicStateTicks);
                Assert.Equal(t-sprint,actor.MovementTicks);
            }
            if (t>=stop && t<stop+3) Assert.Equal(FighterLogicState.RunStop,actor.LogicState);
            if (t>=edge && t<=375)
            {
                Assert.Equal(edge-40,actor.MoveStartedFrame);
                Assert.Equal(t<375,program.Wakeup(state,b).BlocksThrow);
                Assert.Equal(inside ? 99.640625 : 105.97265625,
                    Math.Abs((target.PositionX-actor.PositionX).ToDouble()));
                if (t<375 || !inside) Assert.Null(state.SourceTargets);
            }
            if (e?.Pending==true)
            {
                var link=Assert.Single(state.SourceTargets!);
                Assert.Equal(t,link.AcquiredFrame);
                Assert.Equal(1500,link.HitId);
                Assert.Equal(t==94 ? 54 : edge-40,target.LastThrowStartFrame);
                Assert.Equal(0,e.Time);
                Assert.Null(e.Payment);
            }
            if (e is { StateNumber:5100, Time:1 }) returns.Add(t);
            if (e!=null)
            {
                Assert.Equal(e.StateNumber is 1502 or 1406 ? a : b,e.LibrarySeat);
                if(e.Pause>0)
                {
                    frozen++;
                    Assert.Equal(prior!.Time,e.Time);
                    Assert.Equal(prior.IssuerTime,e.IssuerTime);
                    Assert.Equal(prior.Payment,e.Payment);
                    Assert.Equal(prior.Y,e.Y);
                }
            }
            if (t==sprint || t==stop || t==stop+2 || t==edge || t is 372 or 374 or 375 or 376
                or 476 or 477 or 573 or 626 or 653 || e is { Pause:>0 })
            {
                var wire=BattleCheckpoint.Write(state);
                run=program.Open(true,profile,program.Restore(wire));
                Assert.Equal(wire,BattleCheckpoint.Write(run.CurrentState));
            }
        }
        Assert.Equal(inside ? new[]{94,375} : [94],hits);
        Assert.Equal(inside ? new[]{196,477} : [196],debits);
        Assert.Equal(inside ? new[]{292,573} : [292],returns);
        Assert.Equal(inside ? new[]{345,626} : [345],releases);
        Assert.Equal(inside ? 24 : 12,frozen);
        Assert.Equal(inside ? 1058 : 1279,run.CurrentState.Fighter(b).Health);
        Assert.Null(run.CurrentState.RootThrow!.Execution);
        Assert.Null(run.CurrentState.SourceTargets);
    }

    [ImageTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void CannotForgeActiveAgeRunReceiptOrDebit(int a)
    {
        var program=Program();
        var run=program.Open(true,Profile(a));
        void Reject(Action<JsonNode> edit)
        {
            var root=JsonNode.Parse(BattleCheckpoint.Write(run.CurrentState))!;
            edit(root["RootThrow"]!);
            var changed=Encoding.UTF8.GetBytes(root.ToJsonString());
            Assert.Throws<ArgumentException>(()=>program.Restore(changed));
        }
        void Through(int t) => run.StepExact(t+1-run.CurrentState.Frame,k=>Input(k,a,373,true));
        Through(318);
        Reject(r=>r["Ledger"]!["Dash"]!["Tap"]=302);
        Reject(r=>r["Ledger"]!["Contract"]!["DashIssuer"]=1-a);
        Through(374);
        Reject(r=>r["Ledger"]!["Dash"]!["Stop"]=331);
        Through(375);
        Reject(r=>r["Execution"]!["Grab"]!["ActiveOffset"]=0);
        Reject(r=>r["Execution"]!["Grab"]!["HitId"]=0);
        Reject(r=>r["Execution"]!["LibrarySeat"]=1-a);
        Reject(r=>r["Ledger"]![a==0 ? "LastRight" : "LastLeft"]=94);
        Through(477);
        Reject(r=>r["Execution"]!["Payment"]=null);
        Reject(r=>r["Execution"]!["Payment"]!["Frame"]=196);
        Through(654);
        Reject(r=>r["Ledger"]!["Dash"]!["Tap"]=302);
        Reject(r=>r["Ledger"]!["Dash"]=null);
    }

    [ImageTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void DashOptInDoesNotOpenFurtherInputs(int a)
    {
        var program=Program();
        var p=Profile(a);
        Assert.Throws<ArgumentException>(()=>program.Open(false,p));
        Assert.Throws<ArgumentException>(()=>program.Open(true,p with { View=RootThrowView.Wide }));
        Assert.Throws<ArgumentException>(()=>program.Open(true,p with { LeftLife=200 }));
        Assert.Throws<ArgumentException>(()=>SourceRootThrowPair.OpenContract(true,p));
        var run=program.Open(true,p);
        foreach (var t in new[]{300,304,331,374,375,526,653,654})
        {
            run.StepExact(t-run.CurrentState.Frame,k=>Input(k,a,374,true));
            var bytes=BattleCheckpoint.Write(run.CurrentState);
            run=program.Open(true,p,program.Restore(bytes));
            Assert.Throws<NotSupportedException>(()=>run.StepExact(1,k=>Input(4,a,374,true) with { Frame=k }));
            Assert.Equal(bytes,BattleCheckpoint.Write(run.CurrentState));
            Assert.Throws<ArgumentException>(()=>program.Open(true,p with { DashIssuer=null },run.CurrentState));
        }
    }
}
