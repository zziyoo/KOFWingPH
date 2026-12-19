using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19E0StabilityTests
{
    static JsonNode Fighter(string name) => JsonNode.Parse(File.ReadAllText(Path.Combine(
        AppContext.BaseDirectory,"../../../../../tests/fixtures/combat-import/generated",name,"fighter.json")))!;
    static FighterDefinition Load(JsonNode doc) => FighterDataLoader.LoadDocument(doc.ToJsonString(),"owned-e0").Definition;
    static BattleState Start(int distance=100) => new(0,[
        FighterState.Create(0,1000,-distance,Facing.Right),FighterState.Create(1,1000,distance,Facing.Left)],BattleState.CurrentStateVersion);
    static BattleState Step(BattleSimulation sim,BattleState state,InputBits a=0,InputBits b=0) =>
        sim.Step(state,new FrameInput(state.Frame,a,b)).State;
    static JsonObject E(string kind,string value,params JsonNode[] args) => new(){["kind"]=kind,["value"]=value,["args"]=new JsonArray(args)};
    static JsonObject N(int value) => E("number",value.ToString());
    static JsonObject S(string name) => E("symbol",name);
    static JsonObject Eq(string name,int value) => E("binary","=",S(name),N(value));
    static JsonObject C(string kind,JsonNode condition,string? field=null,JsonNode? value=null) =>
        new(){["kind"]=kind,["condition"]=condition,["persistent"]=1,["ignoreHitPause"]=false,
              ["values"]=field is null ? new JsonObject() : new JsonObject{[field]=value}};

    [Fact] public void TerminalClearsVelocityAndCannotAbortFollowingNativeActions()
    {
        var mover=Fighter("owned-d"); var m=mover["moves"]![0]!;
        var native=m.DeepClone();native.AsObject().Remove("sourceProgram");native["moveId"]="Next";native["commandId"]="B";
        mover["moves"]!.AsArray().Add(native);
        var cmd=mover["commands"]![0]!.DeepClone();cmd["commandId"]="B";cmd["buttons"]=new JsonArray("HeavyPunch");mover["commands"]!.AsArray().Add(cmd);
        var f=Load(mover);var sim=new BattleSimulation(new FightRoster(f,f));var st=Start();
        for(int t=0;t<13;t++)st=Step(sim,st,InputBits.Right|(t==0?InputBits.LightPunch:0));
        Assert.Equal(FixedPoint.FromInt(3),st.Fighter(0).SourceVelocityX);
        st=Step(sim,st);var retired=st.Fighter(0);
        Assert.Null(retired.MoveId);Assert.False(retired.SourceVelocitySet);Assert.Equal(FixedPoint.Zero,retired.SourceVelocityX);
        Assert.False(retired.SourceAction!.TerminalRequested);
        st=Step(sim,st,InputBits.HeavyPunch);Assert.Equal("Next",st.Fighter(0).MoveId);
    }

    [Fact] public void InterruptionRetiresMotionOnTheSettlingTick()
    {
        var a=Load(Fighter("owned-d"));var b=Load(Fighter("owned-c"));var sim=new BattleSimulation(new FightRoster(a,b));var st=Start(30);
        for(int t=0;t<26;t++){
            st=Step(sim,st,InputBits.Right|(t==0?InputBits.LightPunch:0),t==6?InputBits.LightPunch:0);
            if(st.Fighter(0).Health<1000)break;
        }
        var victim=st.Fighter(0);Assert.True(victim.Health<1000);Assert.Null(victim.MoveId);
        Assert.False(victim.SourceVelocitySet);Assert.Equal(FixedPoint.Zero,victim.SourceVelocityX);
    }

    [Theory] [InlineData(false)] [InlineData(true)]
    public void CancelUsesNewControllerClockAndAbsentOrExplicitZeroVelocity(bool zero)
    {
        var doc=Fighter("owned-d");var move=doc["moves"]![0]!;var next=move.DeepClone();
        next["moveId"]="Second";next["commandId"]="B";var program=next["sourceProgram"]!;
        if(zero)program["initialVelocity"]=new JsonObject{["x"]=0,["y"]=0};else program.AsObject().Remove("initialVelocity");
        program["controllers"]=new JsonArray(C("veladd",Eq("time",0),"x",N(65536)));
        doc["moves"]!.AsArray().Add(next);var cmd=doc["commands"]![0]!.DeepClone();cmd["commandId"]="B";cmd["buttons"]=new JsonArray("HeavyPunch");doc["commands"]!.AsArray().Add(cmd);
        move["cancels"]=JsonNode.Parse("""[{"targetMoveId":"Second","windowFirstFrame":5,"windowLastFrame":9,"phases":"Recovery","requiresHitConfirm":false,"requiresBlockConfirm":false,"allowWhiff":true}]""");
        var f=Load(doc);var sim=new BattleSimulation(new FightRoster(f,f));var st=Start();
        for(int t=0;t<=6;t++)st=Step(sim,st,InputBits.Right|(t==0?InputBits.LightPunch:t==6?InputBits.HeavyPunch:0));
        Assert.Equal("Second",st.Fighter(0).MoveId);Assert.Equal(FixedPoint.FromInt(zero?1:4),st.Fighter(0).SourceVelocityX);
    }

    [Fact] public void MotionAndRegularControllersObserveOneSourceOrderedTick()
    {
        var doc=Fighter("owned-d");var p=doc["moves"]![0]!["sourceProgram"]!;
        p["initialVariables"]=new JsonObject{["var(0)"]=0,["var(1)"]=0};
        p["controllers"]=new JsonArray(
          C("posadd",Eq("var(0)",1),"x",N(100*65536)), // Before write: must not execute.
          C("varset",N(1),"var(0)",N(1)), C("statetypeset",N(1),"movetype",E("string","A")),
          C("posadd",E("binary","&&",Eq("var(0)",1),E("assign",":=",S("var(1)"),N(2))),"x",N(2*65536)),
          C("velset",E("binary","=",S("movetype"),E("string","A")),"x",N(3*65536)),
          C("hitdef",Eq("var(1)",2)));
        var f=Load(doc);var sim=new BattleSimulation(new FightRoster(f,f));var start=Start();
        var result=Step(sim,start,InputBits.LightPunch).Fighter(0);
        Assert.Equal(start.Fighter(0).PositionX+FixedPoint.FromInt(5),result.PositionX);
        Assert.Equal(2,result.SourceAction!.ActiveHitDef); // Snapshot regular-controller slot.
        Assert.Equal(new[]{-1,0,0},result.SourceAction.MotionFiredTicks);
    }

    [Fact] public void MotionSlotsDoNotRenumberExistingHitDefOwnerBindings()
    {
        var doc=Fighter("owned-c");var p=doc["moves"]![0]!["sourceProgram"]!;
        p["controllers"]!.AsArray().Insert(0,C("posadd",Eq("time",0),"x",N(0)));
        var f=Load(doc);var sim=new BattleSimulation(new FightRoster(f,f));var st=Start(30);
        for(int t=0;t<40;t++)st=Step(sim,st,t==0?InputBits.LightPunch:0);
        Assert.Equal(976,st.Fighter(1).Health); // 11+13; persistent boxes never deal extra damage.
    }

    [Theory] [InlineData(false)] [InlineData(true)]
    public void ResetTakesEffectAtItsSourceLineForAllContactTriggers(bool block)
    {
        var doc=Fighter("owned-c");var p=doc["moves"]![0]!["sourceProgram"]!;
        var counters=p["initialVariables"]!.AsObject();
        var ctrls=p["controllers"]!.AsArray();
        int insert=2;
        for(int k=1;k<=6;k++)counters["var("+k+")"]=0;
        foreach(var key in new[]{"movehit","moveguarded","movecontact"})
            ctrls.Insert(insert,C("varset",Eq("time",5),"var("+(insert++-1)+")",S(key)));
        insert++;int j=4;
        foreach(var key in new[]{"movehit","moveguarded","movecontact"})
            ctrls.Insert(insert++,C("varset",Eq("time",5),"var("+(j++)+")",S(key)));
        for(int i=0;i<p["attackOwners"]!.AsArray().Count;i++)
            if(p["attackOwners"]![i]!.GetValue<int>()==3)p["attackOwners"]![i]=9;
        var f=Load(doc);var sim=new BattleSimulation(new FightRoster(f,f));var st=Start(30);
        for(int t=0;t<40;t++)st=Step(sim,st,t==0?InputBits.LightPunch:0,block?InputBits.Right:0);
        var v=st.Fighter(0).SourceAction!.Variables;
        Assert.True(v[block?"var(2)":"var(1)"]>0);Assert.True(v["var(3)"]>0);
        Assert.Equal(new[]{0,0,0},new[]{v["var(4)"],v["var(5)"],v["var(6)"]});
        Assert.Equal(block?998:976,st.Fighter(1).Health);
    }

    [Theory]
    [InlineData(1,0,false)] // Same group already consumed in an earlier epoch.
    [InlineData(2,1,false)] // Other group consumed in this epoch.
    [InlineData(2,0,true)]  // Fresh group in a new epoch.
    public void ReversalAndStrikeUseTheSameContactHistory(int groups,int defenderEpoch,bool eligible)
    {
        var strike=Load(Fighter("owned-c"));var doc=Fighter("owned-c");var m=doc["moves"]![0]!;
        m.AsObject().Remove("sourceProgram");m["attacks"]=new JsonArray();
        m["reversals"]=JsonNode.Parse("""[{"firstFrame":2,"lastFrame":2,"sourceHitstop":1,"targetHitstop":1,"boxes":[{"minX":{"numerator":-100,"denominator":1},"maxX":{"numerator":100,"denominator":1},"minY":{"numerator":0,"denominator":1},"maxY":{"numerator":120,"denominator":1}}]}]""");
        var counter=Load(doc);var sim=new BattleSimulation(new FightRoster(strike,counter));
        foreach(bool reverse in new[]{true,false}){
            var st=Step(sim,Start(30),InputBits.LightPunch,reverse?InputBits.LightPunch:0);st=Step(sim,st);
            var a=st.Fighter(0);var b=st.Fighter(1);
            st=new BattleState(st.Frame,[a with {SourceAction=a.SourceAction! with {ContactEpoch=1}},
                b with {LastHitAttackStartFrame=a.MoveStartedFrame,LastHitContactGroups=(uint)groups,LastHitContactEpoch=defenderEpoch}],st.StateVersion);
            var result=sim.Step(st,FrameInput.Empty(st.Frame));
            Assert.Equal(eligible,reverse?result.Events.Any(e=>e.Type==BattleEventType.Reversed):result.State.Fighter(1).Health<1000);
        }
    }
}
