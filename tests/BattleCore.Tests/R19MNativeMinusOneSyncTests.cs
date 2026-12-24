using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19MNativeMinusOneSyncTests
{
    static object E(string kind,string value,params object[] args)=>new{kind,value,args};
    static object N(int n)=>E("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object Eq(object a,object b)=>E("binary","=",a,b);
    static FighterDefinition Fighter(SourceControllerProgram? body=null)=>new("tail-root",
        [new("go",[],InputBits.LightPunch),new("kick",[],InputBits.LightKick),
         new("burst",[],InputBits.LightKick|InputBits.HeavyKick,priority:20,exactButtons:true)],
        [new("go-move","go",3,2,5),new("kick-move","kick",3,2,5,sourceProgram:body),
         new("burst","burst",1,1,10,maxMode:new(1000,3,60,5),actionBufferFrames:0)],useCommandPriority:true);
    static string Plan(string[]? earlier=null,string phase="RootMinusOneTail",string moveType="A",bool seed=true,int selector=31,bool requireAbsence=true,int lifetime=120,int syncOrder=30,int initial=0,int write=-1,string rootSlot="var(2)")=>JsonSerializer.Serialize(new {
        schemaVersion=2,fighterId="tail-root",
        definitions=new[]{new{id="mode",sourceId=31,totalFrames=lifetime,input=new{nativeCommands=new[]{
            new{id="tap",press=1,hold=0,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true}},
            allowSameNameVariants=false,faceOpponent=false},
            program=new{format=1,state=31,animation=0,frameStarts=new[]{0},initialMoveType=moveType,initialStateType="S",
                initialVariables=new Dictionary<string,int>{{"var(0)",initial}},attackOwners=Array.Empty<int>(),
                controllers=new[]{new{kind="varset",persistent=1,ignoreHitPause=false,condition=E("helpercommand","tap"),
                    values=new Dictionary<string,object>{{"var(0)",N(write)}}}}}}},
        spawnRules=new[]{new{phase,targetDefinitionId="mode",order=20,earlierCommandIds=earlier??new[]{"go","kick","burst"},
            sync=new{order=syncOrder,helperSlot="var(0)",rootSlot,ignoreHitPause=true},ignoreHitPause=false,pauseClock=new{pauseMoveTime=-1,superMoveTime=-1},
            condition=requireAbsence?E("group","&&",Eq(E("numhelper","",N(selector)),N(0)),Eq(E("rootvar","var",N(1),N(0),N(10)),N(7))):N(1)}},
        rootVariableSlots=new[]{"var(1)","var(2)"},
        globalControllers=seed?new object[]{new{order=0,kind="VarSet",slot="var(1)",condition=N(1),value=N(7),ignoreHitPause=false}}:Array.Empty<object>(),
        commandGuards=new[]{new{commandId="go",condition=N(0)}},commandRoutes=Array.Empty<object>()});
    static BattleSimulation Sim(string? plan=null,SourceControllerProgram? body=null){
        var f=Fighter(body);var r=new FightRoster(f,f);
        var p=SourceObjectPlanLoader.Load(new(f,plan??Plan(),"left"),new(f,Plan(),"right"))!;
        return new(r,sourceObjects:p.ForRoster(r));
    }
    static BattleState Tick(BattleSimulation sim,BattleState s,InputBits a=0,InputBits b=0)=>sim.Step(s,new(s.Frame,a,b)).State;
    static SourceObjectInstance[] Own(BattleState s,int seat)=>s.SourceObjects?.Instances.Where(i=>i.OwnerSeat==seat).ToArray()??[];
    static int? Bank(BattleState s,int seat)=>s.SourceObjects!.RootVariables![seat].TryGetValue("var(2)",out int value)?value:null;
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void IdleRootCopiesOwnHelperSameTickButNeverOnBirth(int value){
        var sim=Sim(Plan(write:value));var s=Tick(sim,BattleState.CreateDefault(),InputBits.LightPunch);
        Assert.Null(Bank(s,0));Assert.Null(Bank(s,1));Assert.Equal(0,Assert.Single(Own(s,0)).Execution.Variables["var(0)"]);
        s=Tick(sim,s,InputBits.LightPunch);Assert.Equal(value,Bank(s,0));Assert.Null(Bank(s,1));
        s=Tick(sim,s,0,InputBits.LightPunch);Assert.Equal(value,Bank(s,0));Assert.Equal(-1,Bank(s,1));
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        Assert.Equal(BattleCheckpoint.Write(Tick(sim,s)),BattleCheckpoint.Write(Tick(Sim(Plan(write:value)),restored)));
    }
    [Fact]
    public void RetirementAndNewZeroHelperDoNotEraseRoot(){
        var sim=Sim(Plan(lifetime:3));var s=Tick(sim,BattleState.CreateDefault());
        s=Tick(sim,s,InputBits.LightPunch);Assert.Equal(-1,Bank(s,0));
        int old=Assert.Single(Own(s,0)).InstanceId;
        s=Tick(sim,s);Assert.True(Assert.Single(Own(s,0)).InstanceId>old);
        Assert.Equal(0,Assert.Single(Own(s,0)).Execution.Variables["var(0)"]);Assert.Equal(-1,Bank(s,0));
    }
    [Fact]
    public void EarlierSuccessfulCommandPreemptsSyncEvenWhenHelperHasWritten(){
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault());
        s=Tick(sim,s,InputBits.LightPunch|InputBits.LightKick);
        Assert.Equal("kick-move",s.Fighter(0).MoveId);
        Assert.Equal(-1,Assert.Single(Own(s,0)).Execution.Variables["var(0)"]);Assert.Null(Bank(s,0));
        s=Tick(sim,s);Assert.Equal(-1,Bank(s,0));
    }
    [Fact]
    public void SyncIgnoresRootHitstopButCreationDoesNot(){
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault());
        s=new BattleState(s.Frame,[s.Fighter(0) with{HitstopRemainingFrames=2},s.Fighter(1)],s.StateVersion,
            sourceObjects:s.SourceObjects);
        s=Tick(sim,s,InputBits.LightPunch);
        Assert.Equal(1,s.Fighter(0).HitstopRemainingFrames);
        Assert.Equal(-1,Bank(s,0));Assert.Null(Bank(s,1));
    }
    [Fact]
    public void RejectWrongOrderNonzeroBirthAndUndeclaredRootSlot(){
        Assert.Throws<ArgumentException>(()=>Sim(Plan(syncOrder:20)));
        Assert.Throws<ArgumentException>(()=>Sim(Plan(initial:1)));
        Assert.Throws<ArgumentException>(()=>Sim(Plan(rootSlot:"var(3)")));
        Assert.Throws<ArgumentException>(()=>Sim(Plan(rootSlot:"var(1)")));
    }
}
