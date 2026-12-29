using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19MNativeTailRoundStateTests
{
    static object E(string kind,string value,params object[] args)=>new{kind,value,args};
    static object N(int n)=>E("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object Z(object a)=>E("unary","!",a);
    static object Phase(int n)=>Eq(E("symbol","roundstate"),N(n));
    static object Either(object a,object b)=>E("group","||",a,b);
    static object Both(object a,object b)=>E("group","&&",a,b);
    static object Eq(object a,object b)=>E("binary","=",a,b);
    static object Read(int slot=59,string kind="rootvar",string type="var")=>E(kind,type,N(slot),N(-1),N(1));
    static object Local(int slot)=>E("symbol",$"var({slot})");
    static object Cmd(string id)=>E("helpercommand",id);
    static object Write(int slot,object cond,object value)=>new {kind="varset",persistent=1,ignoreHitPause=false,condition=cond,values=new Dictionary<string,object>{{ $"var({slot})",value}}};
    static FighterDefinition Fighter()=>new("root-read-host",
        [new("go",[],InputBits.LightPunch),new("kick",[],InputBits.LightKick),new("burst",[],InputBits.LightKick|InputBits.HeavyKick,priority:20,exactButtons:true)],
        [new("go-move","go",3,2,5),
         new("kick-move","kick",3,2,5,sourceProgram:SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(new {
            format=1,state=222,animation=0,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
            initialVariables=new Dictionary<string,int>(),attackOwners=Array.Empty<int>(),controllers=Array.Empty<object>()}),0,10)),
         new("burst","burst",1,1,10,maxMode:new(1000,3,60,5),actionBufferFrames:0)],useCommandPriority:true);
    static string Plan(int readSlot=59,string kind="rootvar",string type="var")=>JsonSerializer.Serialize(new{
        schemaVersion=2,fighterId="root-read-host",
        definitions=new[]{new{id="mode",sourceId=31,totalFrames=120,input=new{
            nativeCommands=new[]{new{id="negative",press=1,hold=0,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true},
                new{id="positive",press=0,hold=4,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true}},
            allowSameNameVariants=false,faceOpponent=false},
            program=new{format=1,state=31,animation=0,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
                initialVariables=new Dictionary<string,int>{{"var(0)",0},{"var(1)",0}},attackOwners=Array.Empty<int>(),
                controllers=new object[]{
                    Write(0,Either(Cmd("negative"),Both(Either(Phase(0),Phase(1)),Cmd("positive"))),N(-1)),
                    Write(0,Both(Both(Z(Local(0)),Z(Read(readSlot,kind,type))),Cmd("positive")),N(1)),
                    Write(1,Phase(2),N(2)),
                    new{kind="terminal",persistent=1,ignoreHitPause=false,condition=E("binary","!=",Read(readSlot,kind,type),N(0)),values=new Dictionary<string,object>()}
                }}}},
        spawnRules=new[]{new{phase="RootMinusOneTail",targetDefinitionId="mode",order=20,earlierCommandIds=new[]{"go","kick","burst"},
            sync=new{order=30,helperSlot="var(0)",rootSlot="var(59)",ignoreHitPause=true},ignoreHitPause=false,pauseClock=new{pauseMoveTime=-1,superMoveTime=-1},
            condition=Both(Z(E("numhelper","",N(31))),Z(Read()))}},
        rootVariableSlots=new[]{"var(59)"},rootNativeIntegers=new{slots=new[]{59},persistFrom=60},
        globalControllers=Array.Empty<object>(),commandGuards=new[]{new{commandId="go",condition=N(0)}},commandRoutes=Array.Empty<object>()});
    static BattleSimulation Sim(string? left=null){
        var f=Fighter();var roster=new FightRoster(f,f);
        var p=SourceObjectPlanLoader.Load(new(f,left??Plan(),"left"),new(f,Plan(),"right"))!;
        return new(roster,sourceObjects:p.ForRoster(roster));
    }
    static BattleState Tick(BattleSimulation sim,BattleState s,InputBits a=0,InputBits b=0)=>sim.Step(s,new(s.Frame,a,b)).State;
    static SourceObjectInstance[] Own(BattleState s,int seat)=>s.SourceObjects!.Instances.Where(x=>x.OwnerSeat==seat).ToArray();
    static int Bank(BattleState s,int seat)=>s.SourceObjects!.RootVariables![seat]["var(59)"];
    static int LocalValue(BattleState s,int seat,int slot)=>Assert.Single(Own(s,seat)).Execution.Variables[$"var({slot})"];

    [Fact]
    public void LiveRoundOnlyHoldDoesNotActivateIntroNegativeBranch(){
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault());
        Assert.Equal(2,LocalValue(s,0,1));Assert.Equal(2,LocalValue(s,1,1));
        s=Tick(sim,s,InputBits.LightPunch|InputBits.HeavyPunch,InputBits.HeavyPunch);
        Assert.Equal(-1,Bank(s,0));Assert.Equal(1,Bank(s,1));
        Assert.Equal(2,LocalValue(s,0,1));Assert.Equal(2,LocalValue(s,1,1));
        var replay=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        s=Tick(sim,s);replay=Tick(Sim(),replay);
        Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(replay));
        Assert.Empty(s.SourceObjects!.Instances);
    }
    [Fact]
    public void LiveRoundIndependentlyClockedPauseDoesNotBecomeIntro(){
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault());
        var paused=new BattleState(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
        s=Tick(sim,paused,InputBits.HeavyPunch);
        Assert.Equal(1,LocalValue(s,0,0));Assert.Equal(2,LocalValue(s,0,1));Assert.Equal(0,Bank(s,0));
        s=Tick(sim,s);Assert.Equal(1,Bank(s,0));Assert.Equal(2,LocalValue(s,0,1));
    }
    [Fact]
    public void ActiveSourceRootBirthAndLateActionRemainLiveRound(){
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault(),InputBits.LightKick);
        Assert.Equal("kick-move",s.Fighter(0).MoveId);Assert.Empty(Own(s,0));Assert.Equal(2,LocalValue(s,1,1));
        s=Tick(sim,s);
        Assert.Equal("A",s.Fighter(0).SourceAction!.MoveType);Assert.Equal(2,LocalValue(s,0,1));
        s=Tick(sim,s,InputBits.HeavyPunch);Assert.Equal(0,Bank(s,0));Assert.Equal(1,LocalValue(s,0,0));Assert.Equal(2,LocalValue(s,0,1));
        s=Tick(sim,s);Assert.Equal(1,Bank(s,0));Assert.Empty(Own(s,0));
    }
    [Fact]
    public void SyntheticInputOnlyOpeningIsRejectedWithoutCommittingAFrame(){
        var session=new BattleSession(simulation:Sim());session.Scheduler.Pause();
        var before=BattleCheckpoint.Write(session.CurrentState);var buffer=new InputBuffer();
        Assert.Throws<NotSupportedException>(()=>session.PrimeOpeningInputs([new FrameInput(0,InputBits.HeavyPunch,0)],buffer));
        Assert.Equal(before,BattleCheckpoint.Write(session.CurrentState));Assert.Equal(0,session.Scheduler.TotalSteps);
        Assert.Empty(buffer.History);
    }
    [Theory]
    [InlineData("raw")]
    [InlineData("late-phase")]
    [InlineData("untyped")]
    [InlineData("computed")]
    public void RejectUnboundOrNonliteralRoundState(string mutation){
        var packet=JsonNode.Parse(Plan())!.AsObject();var ctrls=packet["definitions"]![0]!["program"]!["controllers"]!.AsArray();
        object expr=mutation switch {"late-phase"=>Phase(4),"computed"=>Eq(E("symbol","roundstate"),E("binary","+",N(1),N(1))),_=>Phase(2)};
        ctrls.Clear();
        ctrls.Add(JsonSerializer.SerializeToNode(mutation=="raw"?Write(1,N(1),E("symbol","roundstate")):Write(1,expr,N(2))));
        if(mutation=="untyped"){
            packet.Remove("rootNativeIntegers");
            packet["spawnRules"]![0]!["condition"]=JsonSerializer.SerializeToNode(Z(E("numhelper","",N(31))));
        }
        Assert.Throws<ArgumentException>(()=>Sim(packet.ToJsonString()));
    }
}
