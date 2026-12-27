using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19MNativeHelperPriorityTests
{
    static object N(string kind,string value,params object[] args)=>new{kind,value,args};
    static object I(int n)=>N("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object Reader()=>N("objectvar","var",I(31),I(0),I(0),I(100));
    static object Op(string op,object left,object right)=>N("binary",op,left,right);
    static FighterDefinition Fighter(bool movablePause=false)=>new("priority-root",[new("go",[],InputBits.LightPunch),new("kick",[],InputBits.LightKick),new("burst",[],InputBits.LightKick|InputBits.HeavyKick,priority:20,exactButtons:true)],
        [new("go-move","go",3,2,5),new("kick-move","kick",3,2,5,superPause:movablePause?new(3,1):null),new("burst","burst",1,1,10,maxMode:new(1000,3,60,5),actionBufferFrames:0)],useCommandPriority:true);
    static string Plan(string mode="A",string controller="varadd")=>JsonSerializer.Serialize(new {
        schemaVersion=2,fighterId="priority-root",
        definitions=new[]{new{id="mode",sourceId=31,totalFrames=120,input=new{nativeCommands=new[]{
            new{id="tap",press=1,hold=0,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true}},allowSameNameVariants=false,faceOpponent=false},
            program=new{format=1,state=31,animation=0,frameStarts=new[]{0},initialMoveType=mode,initialStateType="S",
                initialVariables=new Dictionary<string,int>{{"var(0)",0}},attackOwners=Array.Empty<int>(),
                controllers=new[]{new{kind=controller,persistent=1,ignoreHitPause=false,condition=N("helpercommand","tap"),
                    values=new Dictionary<string,object>{{"var(0)",I(1)}}}}}}},
        spawnRules=new object[]{
            new{phase="RoundStart",targetDefinitionId="mode",pauseClock=new{pauseMoveTime=-1,superMoveTime=-1}},
            new{phase="GlobalTick",targetDefinitionId="mode",condition=I(0),order=1,ignoreHitPause=false,pauseClock=new{pauseMoveTime=-1,superMoveTime=-1}}},
        rootVariableSlots=new[]{"var(1)"},
        globalControllers=new[]{new{order=0,kind="VarSet",slot="var(1)",condition=Op("=",N("numhelper","",I(31)),I(1)),value=Reader(),ignoreHitPause=false}},
        commandGuards=new[]{new{commandId="go",condition=Op("=",Reader(),I(1))}},commandRoutes=Array.Empty<object>()});
    static BattleSimulation Sim(string mode="A",string controller="varadd",bool movablePause=false){
        var f=Fighter(movablePause);var roster=new FightRoster(f,f);
        var p=SourceObjectPlanLoader.Load(new(f,Plan(mode,controller),"left"),new(f,Plan(mode,controller),"right"))!;
        return new(roster,sourceObjects:p.ForRoster(roster));
    }
    static BattleState Tick(BattleSimulation sim,BattleState s,InputBits l=0,InputBits r=0)=>sim.Step(s,new(s.Frame,l,r)).State;
    static SourceObjectInstance Obj(BattleState s,int seat)=>s.SourceObjects!.Instances.Single(x=>x.OwnerSeat==seat);
    static int Root(BattleState s,int seat)=>s.SourceObjects!.RootVariables![seat]["var(1)"];
    [Fact]
    public void NativeAttackingHelperPrecedesIdleRootAndGuardConsumesSameFrame(){
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault());
        Assert.Equal("A",Obj(s,0).Execution.MoveType);Assert.Equal(0,Obj(s,0).Execution.Variables["var(0)"]);
        Assert.Equal(1,Obj(s,0).StateTicks);
        s=Tick(sim,s,InputBits.LightPunch);
        Assert.Equal(1,Root(s,0));Assert.Equal(0,Root(s,1));
        Assert.Equal("go-move",s.Fighter(0).MoveId);Assert.Null(s.Fighter(1).MoveId);
        Assert.Equal(1,Obj(s,0).Execution.Variables["var(0)"]);Assert.Equal(2,Obj(s,0).StateTicks);
        var other=BattleCheckpoint.Read(BattleCheckpoint.Write(s));var otherSim=Sim();
        for(int i=0;i<4;i++){s=Tick(sim,s);other=Tick(otherSim,other);Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(other));}
    }
    [Fact]
    public void ExistingOrdinaryRootMovePrecedesOwnHelperButNotOppositeIdleRoot(){
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault(),InputBits.LightKick);
        Assert.Equal("kick-move",s.Fighter(0).MoveId);
        s=Tick(sim,s,InputBits.LightPunch,InputBits.LightPunch);
        Assert.Equal(0,Root(s,0));Assert.Equal(1,Root(s,1));
        Assert.Equal(1,Obj(s,0).Execution.Variables["var(0)"]);Assert.Equal(1,Obj(s,1).Execution.Variables["var(0)"]);
        Assert.Equal("go-move",s.Fighter(1).MoveId);
    }
    [Fact]
    public void LegacyIdleHelperRemainsLateAndUnprovedParentWriteIsRejected(){
        var sim=Sim("I");var s=Tick(sim,BattleState.CreateDefault());s=Tick(sim,s,InputBits.LightPunch);
        Assert.Equal(0,Root(s,0));Assert.Null(s.Fighter(0).MoveId);
        Assert.Equal(1,Obj(s,0).Execution.Variables["var(0)"]);
        Assert.Throws<ArgumentException>(()=>Sim("A","parentvaradd"));
    }
    [Fact]
    public void MaxActivationDiscardsUncommittedEarlyActorWritesAndRestoresAfterRelease(){
        var sim=Sim();var start=BattleState.CreateDefault();
        var s=Tick(sim,new(0,start.Fighters.Select(f=>f with{Power=2000}).ToArray(),start.StateVersion,roundTimerRemainingFrames:100));
        int age=Obj(s,0).StateTicks;
        var bankBefore=s.SourceObjects!.RootVariables![0].ToArray();
        s=Tick(sim,s,InputBits.LightPunch,InputBits.LightKick|InputBits.HeavyKick);
        Assert.Equal("burst",s.Fighter(1).MoveId);
        Assert.Equal(bankBefore,s.SourceObjects!.RootVariables![0].ToArray());Assert.Equal(0,Obj(s,0).Execution.Variables["var(0)"]);Assert.Equal(age,Obj(s,0).StateTicks);
        bool thawed=false;
        for(int i=0;i<12;i++){
            int? timer=s.RoundTimerRemainingFrames;s=Tick(sim,s,InputBits.LightPunch);
            Assert.Equal(0,Obj(s,0).Execution.Variables["var(0)"]);
            if(s.RoundTimerRemainingFrames!=timer){thawed=true;break;}
            Assert.Equal(age,Obj(s,0).StateTicks);
        }
        Assert.True(thawed);
        s=Tick(sim,s);s=Tick(sim,s,InputBits.LightPunch);
        Assert.Equal(1,Obj(s,0).Execution.Variables["var(0)"]);
    }
    [Fact]
    public void MovableSuperPauseRootIsExplicitlyOutsidePriorityDomain(){
        Assert.Throws<ArgumentException>(()=>Sim(movablePause:true));
    }
}
