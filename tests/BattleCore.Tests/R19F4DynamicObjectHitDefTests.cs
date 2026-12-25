using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F4DynamicObjectHitDefTests
{
    static object Number(int n)=>new {kind="number",value=n.ToString(System.Globalization.CultureInfo.InvariantCulture),args=Array.Empty<object>()};
    static object Symbol(string token)=>new {kind="symbol",value=token,args=Array.Empty<object>()};
    static object Eq(object a,object b)=>new { kind="binary",value="=",args=new[]{a,b}};
    static object Sum(object a,object b)=>new { kind="binary",value="+",args=new[]{a,b}};
    static object Var(int i,int max=99)=>new {kind="objectvar",value="var",args=new[]{Number(711),Number(i),Number(0),Number(max)}};
    static object Bounded(object val,int min,int max)=>new {kind="bounded",value="",args=new[]{val,Number(min),Number(max)}};
    static object State()=>new {kind="objectstate",value="",args=new[]{Number(711),Number(77),Number(77)}};
    static object Count()=>new {kind="numhelper",value="",args=new[]{Number(711)}};
    static object Instr(string kind, int t,params (string Key,object Val)[] vals)=>new {
        kind,condition=Eq(Symbol("time"),Number(t)),persistent=0,ignoreHitPause=false,
        values=vals.ToDictionary(x=>x.Key,x=>x.Val)};
    static SourceControllerProgram Program(int state,bool attacking,int attacks,int total,object[] controls,params int[] vars)
    {
        var doc=JsonSerializer.SerializeToElement(new {format=1,state,animation=100,frameStarts=new[]{0},
            initialStateType="S",initialMoveType=attacking?"A":"I",
            initialVariables=vars.ToDictionary(i=>$"var({i})",_=>0),
            attackOwners=Enumerable.Range(0,controls.Length).Where(i=>
                JsonSerializer.SerializeToElement(controls[i]).GetProperty("kind").GetString()=="hitdef").ToArray(),
            controllers=controls});
        return attacking?SourceControllerProgram.Parse(doc,attacks,total):SourceControllerProgram.ParseObject(doc,total);
    }

    static SourceControllerProgram Provider(bool declared=true,bool zero=false)=>Program(77,false,0,100,
        !declared ? [] : [Instr("varset",0,("var(0)",Number(zero?0:2))),
             Instr("varset",2,("var(0)",Number(6))),Instr("varset",8,("var(0)",Number(9)))],
        declared ? [0] : []);
    static SourceControllerProgram Strike(bool repeat,bool pauses,int max)=>Program(80,true,repeat?2:1,20,
        repeat ? [Instr("varset",1,("var(1)",Number(10))),
            Instr("hitdef",1,("damage",Sum(Var(0,max),Bounded(Symbol("var(1)"),0,20))),("guarddamage",Var(0,max))),
            Instr("varset",1,("var(1)",Number(20))), Instr("movehitreset",8),
            Instr("hitdef",8,("damage",Sum(Var(0,max),Bounded(Symbol("var(1)"),0,20))),("guarddamage",Var(0,max)))] :
           pauses ? [Instr("varset",1,("var(1)",Number(10))),
            Instr("hitdef",1,("damage",Sum(Var(0,max),Bounded(Symbol("var(1)"),0,20))),("guarddamage",Var(0,max)),
                ("hitpauseattacker",Var(0,max)),("hitpausedefender",Sum(Var(0,max),Number(1))),
                ("guardpauseattacker",Sum(Var(0,max),Number(2))),("guardpausedefender",Sum(Var(0,max),Number(3)))),
            Instr("varset",1,("var(1)",Number(20)))] :
            [Instr("hitdef",1,("damage",Var(0,max)),("guarddamage",Var(0,max)))],1);

    static BattleSimulation Simulation(int seat,string provider="valid",bool repeat=false,bool pauses=true,
        bool parentWrites=false,bool reverse=false)
    {
        var fail=provider is "range"?1:99;
        var source=provider=="count0" ? Program(80,true,1,20,[Instr("hitdef",1,("damage",Count()))])
            : Strike(repeat,pauses,fail);
        var strike=new MoveDefinition("strike","strike",1,14,5,attacks:repeat ?
            [new(28,28,26,26,3,5,damage:900,contactGroup:1),new(28,28,26,26,10,12,damage:900,contactGroup:2)] :
            [new(28,28,26,26,3,8,damage:900,guardDamage:900,contactGroup:1)],sourceProgram:source);
        var root = new FighterDefinition("r19f4",[new("strike",[],InputBits.LightPunch)], [strike],allowStrikeClash:false);
        var counter = new FighterDefinition("r19f4-counter",[new("counter",[],InputBits.HeavyPunch)],
            [new("counter","counter",1,14,5,reversals:[new(1,8,[new(-70,70,0,70)],3,5)])],allowStrikeClash:false);
        var plan=new SourceObjectPlan(
            parentWrites?
              [new("provider",711,Provider()),
               new("child",712,Program(90,false,0,30,[
                   Instr("parentvarset",1,("var(0)",Number(12))),
                   Instr("parentvaradd",1,("var(0)",Number(3))),
                   Instr("varset",1,("var(3)",Sum(State(),Count())))],3))] :
              [new("provider",711,Provider(provider!="unset",provider=="zero"))],
            parentWrites ? [SourceObjectSpawnRule.OnRoundStart(seat,"provider"),SourceObjectSpawnRule.OnParentTick("provider",1,"child")] :
              provider switch {
                "missing" or "count0"=>[],
                "foreign"=>[SourceObjectSpawnRule.OnRoundStart(1-seat,"provider")],
                "duplicates"=>[SourceObjectSpawnRule.OnRoundStart(seat,"provider"),SourceObjectSpawnRule.OnRoundStart(seat,"provider")],
                _=>[SourceObjectSpawnRule.OnRoundStart(seat,"provider")],
            });
        return new(new FightRoster(seat==1&&reverse?counter:root,seat==0&&reverse?counter:root),new StageDefinition(-640,640,0,1),sourceObjects:plan);
    }

    static BattleState Start(int seat)
    {
        int sign=seat==0?1:-1;
        var fighters=new FighterState[2];
        fighters[seat]=FighterState.Create(seat,1000,0,sign>0?Facing.Right:Facing.Left);
        fighters[1-seat]=FighterState.Create(1-seat,1000,42*sign,sign>0?Facing.Left:Facing.Right);
        return new(0,fighters,BattleState.CurrentStateVersion);
    }
    static BattleState Tick(BattleSimulation sim,BattleState s,int seat,InputBits own=0,InputBits defender=0) =>
        sim.Step(s,new(s.Frame,seat==0?own:defender,seat==1?own:defender)).State;
    static InputBits Back(int seat)=>seat==0?InputBits.Right:InputBits.Left;
    static int Slot(BattleState s,int seat)=>s.SourceObjects!.ReadUnique(seat,711,"var(0)").Value!.Value;
    static BattleState Activate(BattleSimulation sim,int seat,InputBits guard=0)
    {
        var s=Tick(sim,Start(seat),seat,defender:guard);
        s=Tick(sim,s,seat,InputBits.LightPunch,guard);
        return Tick(sim,s,seat,defender:guard);
    }

    [Theory]
    [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void DelayedContactUsesValuesAtControllerActivationEvenAcrossSave(int seat,bool guards)
    {
        var sim=Simulation(seat);var guard=guards?Back(seat):0;
        var s=Activate(sim,seat,guard);
        var capture=s.Fighter(seat).SourceAction!.EvaluatedHitDef!.Value;
        Assert.Equal(12,capture.Damage);Assert.Equal(2,capture.GuardDamage);
        Assert.Equal(20,s.Fighter(seat).SourceAction!.Variables["var(1)"]);
        var fork=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        var clone=Simulation(seat);
        while(s.Fighter(1-seat).Health==1000 && s.Frame<12) {
            s=Tick(sim,s,seat,defender:guard);fork=Tick(clone,fork,seat,defender:guard);
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(fork));
        }
        Assert.Equal(6,Slot(s,seat));
        Assert.Equal(guards?998:988,s.Fighter(1-seat).Health);
        Assert.Equal(guards?4:2,s.Fighter(seat).HitstopRemainingFrames);
        Assert.Equal(guards?5:3,s.Fighter(1-seat).HitstopRemainingFrames);
        for(int i=0;i<17;i++)s=Tick(sim,s,seat,defender:guard);
        Assert.Equal(guards?998:988,s.Fighter(1-seat).Health);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void NewControllerEpochCapturesChangedSlotButSameGroupNeverHitsTwice(int seat)
    {
        var sim=Simulation(seat,repeat:true,pauses:false);var s=Activate(sim,seat);
        var losses=new List<int>();
        int old=1000;
        while(s.Frame<25) {
            s=Tick(sim,s,seat);
            int now=s.Fighter(1-seat).Health;
            if(now<old)losses.Add(old-now);
            old=now;
        }
        Assert.Equal(new[]{12,26},losses);
    }

    [Theory]
    [InlineData("missing",SourceHitDefFault.MissingObject)]
    [InlineData("foreign",SourceHitDefFault.ForeignObject)]
    [InlineData("duplicates",SourceHitDefFault.AmbiguousObject)]
    [InlineData("unset",SourceHitDefFault.UninitializedSlot)]
    [InlineData("range",SourceHitDefFault.OutOfBounds)]
    public void FaultedActivationDoesNotBecomeFallbackStrike(string kind,SourceHitDefFault expected)
    {
        var sim=Simulation(0,provider:kind,pauses:false);
        var s=Activate(sim,0);
        Assert.Equal(expected,s.Fighter(0).SourceAction!.EvaluatedHitDef!.Value.Fault);
        while(s.Frame<12) {
            var step=sim.Step(s,new(s.Frame,0,0));s=step.State;
            Assert.Empty(step.Contacts);Assert.DoesNotContain(step.ContactBoxes,b=>b.AttackerSeat==0);
        }
        Assert.Equal(1000,s.Fighter(1).Health);
    }

    [Fact]
    public void InitializedZeroRemainsValidAndNeverUsesAuthoredFallback()
    {
        var sim=Simulation(0,"zero",pauses:false);var s=Activate(sim,0);
        Assert.Equal(SourceHitDefFault.None,s.Fighter(0).SourceAction!.EvaluatedHitDef!.Value.Fault);
        Assert.Equal(0,s.Fighter(0).SourceAction!.EvaluatedHitDef!.Value.Damage);
        bool connected=false;
        while(s.Frame<12) {
            var step=sim.Step(s,new(s.Frame,0,0));s=step.State;
            connected|=step.Contacts.Count>0;
        }
        Assert.True(connected);Assert.Equal(1000,s.Fighter(1).Health);
    }

    [Fact]
    public void OwnerCardinalityZeroIsARealExplicitValueWithoutAnyObject()
    {
        var sim=Simulation(1,"count0",pauses:false);
        var s=Activate(sim,1);
        Assert.Empty(s.SourceObjects!.Instances);
        Assert.Equal(0,s.Fighter(1).SourceAction!.EvaluatedHitDef!.Value.Damage);
        int contacts=0;
        while(s.Frame<12) {
            var step=sim.Step(s,new(s.Frame,0,0));s=step.State;contacts+=step.ContactBoxes.Count;
        }
        Assert.Equal(1,contacts);Assert.Equal(1000,s.Fighter(0).Health);
    }

    [Theory]
    [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void TrueReversalOnlySeesAValidActivePayload(int seat,bool invalidate)
    {
        var sim=Simulation(seat,invalidate?"missing":"valid",reverse:true);
        var s=Tick(sim,Start(seat),seat);
        s=Tick(sim,s,seat,InputBits.LightPunch,InputBits.HeavyPunch);
        bool reversed=false;
        while(s.Frame<14) {
            s=Tick(sim,s,seat);
            reversed |= s.Fighter(seat).ReversedStrike is not null;
        }
        Assert.Equal(!invalidate,reversed);
        Assert.Equal(1000,s.Fighter(1-seat).Health);
    }

    [Fact]
    public void ArmedMoveThatNeverContactsCannotChangeHealthOrClocks()
    {
        var sim=Simulation(0);
        var start=Start(0);
        start=new(0,[start.Fighter(0),start.Fighter(1) with {PositionX=300}],start.StateVersion);
        var s=Tick(sim,start,0);
        s=Tick(sim,s,0,InputBits.LightPunch);
        bool armed=false;
        for(int i=0;i<20;i++) {
            var step=sim.Step(s,new(s.Frame,0,0));s=step.State;
            armed|=s.Fighter(0).SourceAction?.EvaluatedHitDef?.Fault==SourceHitDefFault.None;
            Assert.Empty(step.Contacts);Assert.Empty(step.ContactBoxes);
            Assert.All(s.Fighters,f=>Assert.Equal(0,f.HitstopRemainingFrames));
        }
        Assert.True(armed);Assert.Equal(1000,s.Fighter(1).Health);
    }

    [Fact]
    public void RestoredActiveCaptureCannotFallbackWhenARequiredFieldIsMissing()
    {
        var sim=Simulation(0);
        var snap=Activate(sim,0);
        var node=System.Text.Json.Nodes.JsonNode.Parse(BattleCheckpoint.Write(snap))!;
        node["Fighters"]![0]!["State"]!["SourceAction"]!["EvaluatedHitDef"]!["Damage"]=null;
        var restored=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(node));
        Assert.Throws<ArgumentException>(()=>Tick(sim,restored,0));
    }

    [Fact]
    public void ParentSetAndAddUseExactParentAndTypedQueriesIgnoreOtherSeat()
    {
        var sim=Simulation(0,parentWrites:true);
        var s=Start(0);
        for(int i=0;i<4;i++)s=Tick(sim,s,0);
        Assert.Equal(15,Slot(s,0));
        var child=s.SourceObjects!.Instances.Single(o=>o.SourceId==712);
        Assert.Equal(78,child.Execution.Variables["var(3)"]);
        Assert.Equal(s.SourceObjects.Instances[0].InstanceId,child.ParentInstanceId);
        var bad=Program(90,false,0,20,[Instr("parentvarset",0,("var(1)",Number(10)))]);
        Assert.Throws<ArgumentException>(()=>new SourceObjectPlan([new("orphan",7,bad)],
            [SourceObjectSpawnRule.OnRoundStart(0,"orphan")]));
    }
}
