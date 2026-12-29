using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19MNativeMinusOneCreationTests
{
    static object E(string kind,string value,params object[] args)=>new{kind,value,args};
    static object N(int n)=>E("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object Eq(object a,object b)=>E("binary","=",a,b);
    static FighterDefinition Fighter(SourceControllerProgram? body=null)=>new("tail-root",
        [new("go",[],InputBits.LightPunch),new("kick",[],InputBits.LightKick),
         new("burst",[],InputBits.LightKick|InputBits.HeavyKick,priority:20,exactButtons:true)],
        [new("go-move","go",3,2,5),new("kick-move","kick",3,2,5,sourceProgram:body),
         new("burst","burst",1,1,10,maxMode:new(1000,3,60,5),actionBufferFrames:0)],useCommandPriority:true);
    static string Plan(string[]? earlier=null,string phase="RootMinusOneTail",string moveType="A",bool seed=true,int selector=31,bool requireAbsence=true,int lifetime=120)=>JsonSerializer.Serialize(new {
        schemaVersion=2,fighterId="tail-root",
        definitions=new[]{new{id="mode",sourceId=31,totalFrames=lifetime,input=new{nativeCommands=new[]{
            new{id="tap",press=1,hold=0,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true}},
            allowSameNameVariants=false,faceOpponent=false},
            program=new{format=1,state=31,animation=0,frameStarts=new[]{0},initialMoveType=moveType,initialStateType="S",
                initialVariables=new Dictionary<string,int>{{"var(0)",0}},attackOwners=Array.Empty<int>(),
                controllers=new[]{new{kind="varadd",persistent=1,ignoreHitPause=false,condition=E("helpercommand","tap"),
                    values=new Dictionary<string,object>{{"var(0)",N(1)}}}}}}},
        spawnRules=new[]{new{phase,targetDefinitionId="mode",order=20,earlierCommandIds=earlier??new[]{"go","kick","burst"},
            ignoreHitPause=false,pauseClock=new{pauseMoveTime=-1,superMoveTime=-1},
            condition=requireAbsence?E("group","&&",Eq(E("numhelper","",N(selector)),N(0)),Eq(E("rootvar","var",N(1),N(0),N(10)),N(7))):N(1)}},
        rootVariableSlots=new[]{"var(1)"},
        globalControllers=seed?new object[]{new{order=0,kind="VarSet",slot="var(1)",condition=N(1),value=N(7),ignoreHitPause=false}}:Array.Empty<object>(),
        commandGuards=new[]{new{commandId="go",condition=N(0)}},commandRoutes=Array.Empty<object>()});
    static BattleSimulation Sim(string? plan=null,SourceControllerProgram? body=null){
        var f=Fighter(body);var r=new FightRoster(f,f);
        var p=SourceObjectPlanLoader.Load(new(f,plan??Plan(),"left"),new(f,Plan(),"right"))!;
        return new(r,sourceObjects:p.ForRoster(r));
    }
    static BattleState Tick(BattleSimulation sim,BattleState s,InputBits a=0,InputBits b=0)=>sim.Step(s,new(s.Frame,a,b)).State;
    static SourceObjectInstance[] Own(BattleState s,int seat)=>s.SourceObjects?.Instances.Where(i=>i.OwnerSeat==seat).ToArray()??[];
    [Fact]
    public void EarlierSuccessfulCommandPreemptsOnlyItsOwnTail(){
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault(),InputBits.LightKick);
        Assert.Equal("kick-move",s.Fighter(0).MoveId);Assert.Empty(Own(s,0));Assert.Equal(1,Assert.Single(Own(s,1)).StateTicks);
        s=Tick(sim,s,InputBits.LightKick,InputBits.LightPunch);
        var a=Assert.Single(Own(s,0));var b=Assert.Single(Own(s,1));
        Assert.Equal(1,a.StateTicks);Assert.Equal(0,a.Execution.Variables["var(0)"]);
        Assert.Equal(2,b.StateTicks);Assert.Equal(1,b.Execution.Variables["var(0)"]);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));var other=Sim();
        for(int i=0;i<4;i++){
            s=Tick(sim,s);restored=Tick(other,restored);Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
            Assert.Single(Own(s,0));Assert.Single(Own(s,1));
        }
    }
    [Fact]
    public void RejectedEarlierCommandStillReachesTailAndBirthDoesNotSample(){
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault(),InputBits.LightPunch);
        Assert.Null(s.Fighter(0).MoveId);var a=Assert.Single(Own(s,0));
        Assert.Equal(1,a.StateTicks);Assert.Equal(0,a.Execution.Variables["var(0)"]);
        s=Tick(sim,s,InputBits.LightPunch);
        Assert.Equal(1,Assert.Single(Own(s,0)).Execution.Variables["var(0)"]);
    }
    [Fact]
    public void HitstopSuppressesOnlyOwnCreationUntilRecovery(){
        var sim=Sim();var start=BattleState.CreateDefault();
        var s=new BattleState(0,[start.Fighter(0) with{HitstopRemainingFrames=2},start.Fighter(1)],start.StateVersion);
        s=Tick(sim,s);Assert.Empty(Own(s,0));Assert.Single(Own(s,1));
        s=Tick(sim,s);Assert.Empty(Own(s,0));Assert.Single(Own(s,1));
        s=Tick(sim,s);Assert.Equal(1,Assert.Single(Own(s,0)).StateTicks);Assert.Single(Own(s,1));
    }
    [Fact]
    public void ActualMaxActivationNeverCommitsSpeculativeBirth(){
        var sim=Sim();var start=BattleState.CreateDefault();var s=new BattleState(0,
            start.Fighters.Select(f=>f with{Power=2000}).ToArray(),start.StateVersion,roundTimerRemainingFrames:100);
        s=Tick(sim,s,InputBits.LightKick|InputBits.HeavyKick);
        Assert.Equal("burst",s.Fighter(0).MoveId);Assert.Empty(Own(s,0));Assert.Empty(Own(s,1));
        for(int i=0;i<12 && Own(s,1).Length==0;i++)s=Tick(sim,s);
        Assert.Single(Own(s,1));
    }
    [Fact]
    public void UndeclaredOrMixedCommandOrderAndLegacyHelperFailClosed(){
        Assert.Throws<ArgumentException>(()=>Sim(Plan(["kick","burst"])));
        Assert.Throws<ArgumentException>(()=>Sim(Plan(["go","go","kick","burst"])));
        Assert.Throws<ArgumentException>(()=>Sim(Plan(moveType:"I")));
        Assert.Throws<ArgumentException>(()=>Sim(Plan(phase:"GlobalTick")));
    }
    [Theory]
    [InlineData(false,31,true)]
    [InlineData(true,32,true)]
    [InlineData(true,31,false)]
    public void TailRequiresProvedRootInitializationAndOwnAbsencePredicate(bool seed,int selector,bool absence){
        Assert.Throws<ArgumentException>(()=>Sim(Plan(seed:seed,selector:selector,requireAbsence:absence)));
    }
    [Fact]
    public void EarlierPriorityRetirementAllowsSameTickFreshTailBirth(){
        var sim=Sim(Plan(lifetime:3));var s=Tick(sim,BattleState.CreateDefault());
        int id=Assert.Single(Own(s,0)).InstanceId;
        s=Tick(sim,s,InputBits.LightPunch);
        Assert.Equal(id,Assert.Single(Own(s,0)).InstanceId);Assert.Equal(1,Assert.Single(Own(s,0)).Execution.Variables["var(0)"]);
        s=Tick(sim,s,InputBits.LightPunch);
        var next=Assert.Single(Own(s,0));Assert.True(next.InstanceId>id);
        Assert.Equal(1,next.StateTicks);Assert.Equal(0,next.Execution.Variables["var(0)"]);
        s=Tick(sim,s,InputBits.LightPunch);Assert.Equal(1,Assert.Single(Own(s,0)).Execution.Variables["var(0)"]);
    }
    [Fact]
    public void StateBodyCannotObserveAReservationAsIfAlreadyMaterialized(){
        var body=SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(new {
            format=1,state=222,animation=0,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
            initialVariables=new Dictionary<string,int>{{"var(0)",0}},attackOwners=Array.Empty<int>(),
            controllers=new[]{new{kind="varset",persistent=1,ignoreHitPause=false,
                condition=Eq(E("numhelper","",N(31)),N(0)),values=new Dictionary<string,object>{{"var(0)",N(1)}}}}
            }),0,10);
        Assert.Throws<ArgumentException>(()=>Sim(body:body));
    }
}
