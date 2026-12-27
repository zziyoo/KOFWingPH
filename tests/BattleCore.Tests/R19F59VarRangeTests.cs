using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;
public sealed class R19F59VarRangeTests
{
    static object E(string kind,string value,params object[] args)=>new{kind,value,args};
    static object N(int n)=>E("number",n.ToString());
    static object When=>E("binary","=",E("symbol","roundsexisted"),N(0));
    static object Range(int lo,int hi,int val,string bank="value",object? when=null)=>new{
        kind="varrangeset",condition=when??N(1),persistent=1,ignoreHitPause=false,
        values=new Dictionary<string,object>{{"first",N(lo)},{"last",N(hi)},{bank,N(val)}}};
    static SourceControllerProgram P(Dictionary<string,int> vars,params object[] rows)=>SourceControllerProgram.Parse(
        JsonSerializer.SerializeToElement(new{format=1,state=456,animation=22,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
            initialVariables=vars,attackOwners=Array.Empty<int>(),controllers=rows}),0,8);
    static FightRoster Roster(SourceControllerProgram p){
        var f=new FighterDefinition("owned",[new("use",[],InputBits.LightPunch)],[new("use","use",1,1,6,sourceProgram:p)]);return new(f,f);
    }
    [Theory][InlineData(-1,100)][InlineData(61,60)][InlineData(5,-1)]
    public void NoopDoesNotClampOrAllocateUnprovedSlots(int lo,int hi) {
        var p=P(new(){{"var(3)",12}},Range(lo,hi,-9));
        var f=p.Advance(FighterState.Create(0,100,0,Facing.Right) with{MoveId="use"},FighterState.Create(1,100,10,Facing.Left),false);
        Assert.Equal(12,Assert.Single(f.SourceAction!.Variables).Value);
    }
    [Theory][InlineData("integer",0)][InlineData("float",16777217)][InlineData("large",61)][InlineData("missing",3)][InlineData("padded",3)][InlineData("unowned",59)]
    public void RawProgramCannotInjectUnsupportedBankOrClaimSlots(string mode,int v) {
        Assert.Throws<ArgumentException>(()=>mode switch {
            "integer"=>P(new(),Range(0,0,0,"integer")), "float"=>P(new(){{"fvar(0)",1}},Range(0,0,v,"fvalue")),
            "large"=>P(new(),Range(v,v,0)), "missing"=>P(new(),Range(v,v,2)),
            "padded"=>P(new(){{"var(03)",0},{"var(3)",0}},Range(v,v,4)),
            _=> P(new(){{"fvar(59)",0}})});
    }
    [Fact] public void RosterAssemblyRejectsASeparatedCrossMovePaddedAlias(){
        var a=P(new(){{"var(3)",0}},Range(3,3,5));var b=P(new(){{"var(03)",9}});
        Assert.Throws<ArgumentException>(()=>new FighterDefinition("owned",[new("a",[],InputBits.LightPunch),new("b",[],InputBits.HeavyPunch)],
            [new("a","a",1,1,6,sourceProgram:a),new("b","b",1,1,6,sourceProgram:b)]));
    }
    [Fact] public void PreRangeProgramsAndTheirPaddedSnapshotKeysRemainLegal(){
        var p=P(new(){{"var(03)",9},{"fvar(03)",12}});
        var state=new SourceActionState(null,0,p.InitialVariables,[], -1,"I","S");state.Validate();
        Assert.Equal(12,state.Variables["fvar(03)"]);
    }
    [Theory][InlineData(0,7)][InlineData(1,43)]
    public void TeamAgeRepeatsOnEligibleTicksAndIsRequiredOnMidRoundRestore(int age,int expected){
        var p=P(new(){{"var(7)",43}},Range(7,7,7,when:When));var roster=Roster(p);
        var match=new SourceMatchContext(age+1,0,0,2,5){TeamRoundAges=new(age,age)};
        var sim=new BattleSimulation(roster,sourceMatch:match);
        var before=new BattleState(0,[FighterState.Create(0,1000,-30,Facing.Right),FighterState.Create(1,1000,30,Facing.Left)],30);
        var input=new FrameInput(0,InputBits.LightPunch,InputBits.LightPunch);
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(roster).Step(before,input));
        var state=sim.Step(before,input).State;
        Assert.All(state.Fighters,f=>Assert.Equal(expected,f.SourceAction!.Variables["var(7)"]));
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        var wrong=new BattleSimulation(roster,sourceMatch:new SourceMatchContext(2-age,0,0,2,5){TeamRoundAges=new(1-age,1-age)});
        Assert.Throws<ArgumentException>(()=>wrong.Step(restored,FrameInput.Empty(restored.Frame)));
        var next=sim.Step(restored,FrameInput.Empty(state.Frame)).State;
        Assert.All(next.Fighters,f=>Assert.Equal(age==0?1:-1,f.SourceAction!.FiredTicks[0]));
        var frozen=new BattleState(state.Frame,state.Fighters.Select(f=>f with{HitstopRemainingFrames=3}).ToArray(),30);
        var stopped=sim.Step(frozen,FrameInput.Empty(frozen.Frame)).State;
        Assert.All(stopped.Fighters,f=>Assert.Equal(age==0?0:-1,f.SourceAction!.FiredTicks[0]));
    }
}
