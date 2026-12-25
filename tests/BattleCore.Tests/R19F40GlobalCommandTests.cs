using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public sealed class R19F40GlobalCommandTests
{
    static JsonElement N(string kind,string value,params JsonElement[] args)=>JsonSerializer.SerializeToElement(new {kind,value,args});
    static JsonElement I(int v)=>N("number",v.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static JsonElement H(string button="C")=>N("rootheld",button);
    static JsonElement Slot()=>N("rootvar","var",I(0),I(0),I(1));
    static SourceObjectPlan Plan(Func<int,SourceRootScope> scope)=>new(
        [new("u",7,R19F7GlobalCreationTests.Neutral(),persistentLifetime:true)],
        Enumerable.Range(0,2).Select(i=>SourceObjectSpawnRule.OnRoundStart(i,"u")),
        rootScopes:Enumerable.Range(0,2).Select(scope));
    static SourceRootScope Scope(int i)=>new(i,["var(0)"],
        [new(0,false,"var(0)",I(1),I(0)),new(1,false,"var(0)",H(),I(1))],[new("go",Slot())]);
    static BattleSimulation Setup(){
        var f=new FighterDefinition("test",[new("go",[],InputBits.LightPunch)],[new("move","go",1,1,1)],useCommandPriority:true);
        return new(new FightRoster(f,f),sourceObjects:Plan(Scope));
    }
    static BattleState Next(BattleSimulation sim,BattleState s,InputBits l=0,InputBits r=0)=>sim.Step(s,new(s.Frame,l,r)).State;
    static int Read(BattleState s,int seat)=>s.SourceObjects!.RootVariables![seat]["var(0)"];

    [Theory][InlineData(0)][InlineData(1)]
    public void SourceOrderedRealInputGatesSameTickCommandAndRelease(int owner){
        var sim=Setup();var s=BattleState.CreateDefault();
        var both=InputBits.LightPunch|InputBits.HeavyPunch;
        s=Next(sim,s,owner==0?both:InputBits.LightPunch,owner==1?both:InputBits.LightPunch);
        Assert.Equal("move",s.Fighter(owner).MoveId);Assert.Null(s.Fighter(1-owner).MoveId);
        Assert.Equal(1,Read(s,owner));Assert.Equal(0,Read(s,1-owner));
        var recovered=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        for(int n=0;n<8;n++){
            var held=n<3?InputBits.HeavyPunch:InputBits.None;
            var l=owner==0?held:0;var r=owner==1?held:0;
            s=Next(sim,s,l,r);recovered=Next(sim,recovered,l,r);
            Assert.Equal(n<3?1:0,Read(s,owner));Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(recovered));
        }
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void FrozenPressIsNotReplayedAfterRelease(bool global){
        var sim=Setup();var s=Next(sim,BattleState.CreateDefault());
        s=new BattleState(s.Frame,[s.Fighter(0) with{HitstopRemainingFrames=global?0:1},s.Fighter(1)],s.StateVersion,
            scriptedPause:global?new(1,0,true):default,sourceObjects:s.SourceObjects);
        s=Next(sim,s,InputBits.HeavyPunch,InputBits.HeavyPunch);
        Assert.Equal(0,Read(s,0));Assert.Equal(global?0:1,Read(s,1));
        s=Next(sim,s); Assert.Equal(0,Read(s,0));Assert.Equal(0,Read(s,1));
    }
    [Theory][InlineData("unknown")][InlineData("value")][InlineData("cmd-route")][InlineData("hitpause")]
    public void HandAuthoredScopeCannotBypassProofDomain(string bad){
        Assert.Throws<ArgumentException>(()=>Plan(i=>new(i,["var(0)"],
            [new(0,false,"var(0)",H(bad=="unknown"?"Z":"C"),bad=="value"?H():I(1),bad=="hitpause")],
            bad=="cmd-route"?[new("go",H())]:[])));
    }
}
