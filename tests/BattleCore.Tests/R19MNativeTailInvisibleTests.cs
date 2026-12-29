using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19MNativeTailInvisibleTests
{
    static object E(string kind,string value,params object[] args)=>new{kind,value,args};
    static object N(int n)=>E("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object Z(object a)=>E("unary","!",a);
    static object Both(object a,object b)=>E("group","&&",a,b);
    static object Eq(object a,object b)=>E("binary","=",a,b);
    static object Read(int slot=59,string kind="rootvar",string type="var")=>E(kind,type,N(slot),N(-1),N(1));
    static object Identity()=>E("symbol","ishelper");
    static object Escape(object? cond=null,int target=0,int persistent=1,bool ignore=false)=>new {kind="selfstate",persistent,ignoreHitPause=ignore,condition=cond??Z(Identity()),values=new Dictionary<string,object>{{"target",N(target)}}};
    static object Invis(object? condition=null,int persistent=1,bool ignore=false,string flag="invisible",bool pair=false)=>new {
        kind="assertspecial",persistent,ignoreHitPause=ignore,condition=condition??N(1),
        values=pair?new Dictionary<string,object>{{flag,N(1)},{"noshadow",N(1)}}:new Dictionary<string,object>{{flag,N(1)}}};
    static object Local(int slot)=>E("symbol",$"var({slot})");
    static object Cmd(string id)=>E("helpercommand",id);
    static object Write(int slot,object cond,object value)=>new {kind="varset",persistent=1,ignoreHitPause=false,condition=cond,values=new Dictionary<string,object>{{ $"var({slot})",value}}};
    static FighterDefinition Fighter()=>new("helper-identity-host",
        [new("go",[],InputBits.LightPunch),new("kick",[],InputBits.LightKick),new("burst",[],InputBits.LightKick|InputBits.HeavyKick,priority:20,exactButtons:true)],
        [new("go-move","go",3,2,5),
         new("kick-move","kick",3,2,5,sourceProgram:SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(new {
            format=1,state=222,animation=0,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
            initialVariables=new Dictionary<string,int>(),attackOwners=Array.Empty<int>(),controllers=Array.Empty<object>()}),0,10)),
         new("burst","burst",1,1,10,maxMode:new(1000,3,60,5),actionBufferFrames:0)],useCommandPriority:true);
    static string Plan(int readSlot=59,string kind="rootvar",string type="var")=>JsonSerializer.Serialize(new{
        schemaVersion=2,fighterId="helper-identity-host",
        definitions=new[]{new{id="mode",sourceId=31,totalFrames=120,input=new{
            nativeCommands=new[]{new{id="negative",press=1,hold=0,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true},
                new{id="positive",press=0,hold=4,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true}},
            allowSameNameVariants=false,faceOpponent=false},
            program=new{format=1,state=31,animation=0,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
                initialVariables=new Dictionary<string,int>{{"var(0)",0},{"var(1)",0}},attackOwners=Array.Empty<int>(),
                controllers=new object[]{
                    Escape(),
                    Invis(),
                    Write(0,Cmd("negative"),N(-1)),
                    Write(0,Both(Both(Z(Local(0)),Z(Read(readSlot,kind,type))),Cmd("positive")),N(1)),
                    Write(1,N(1),Read(readSlot,kind,type)),
                    new{kind="terminal",persistent=1,ignoreHitPause=false,condition=Both(Identity(),Read(readSlot,kind,type)),values=new Dictionary<string,object>()}
                }}}},
        spawnRules=new[]{new{phase="RootMinusOneTail",targetDefinitionId="mode",order=20,earlierCommandIds=new[]{"go","kick","burst"},
            sync=new{order=30,helperSlot="var(0)",rootSlot="var(59)",ignoreHitPause=true},ignoreHitPause=false,pauseClock=new{pauseMoveTime=-1,superMoveTime=-1},
            condition=Both(Z(E("numhelper","",N(31))),Z(Read()))}},
        rootVariableSlots=new[]{"var(59)"},rootNativeIntegers=new{slots=new[]{59},persistFrom=60},
        globalControllers=Array.Empty<object>(),commandGuards=new[]{new{commandId="go",condition=N(0)}},commandRoutes=Array.Empty<object>()});
    static (BattleSimulation Simulation,SourceObjectPlan Plan) Game(string? left=null){
        var f=Fighter();var roster=new FightRoster(f,f);
        var p=SourceObjectPlanLoader.Load(new(f,left??Plan(),"left"),new(f,Plan(),"right"))!;
        var plan=p.ForRoster(roster);return (new(roster,sourceObjects:plan),plan);
    }
    static BattleState Tick(BattleSimulation sim,BattleState s,InputBits a=0,InputBits b=0)=>sim.Step(s,new(s.Frame,a,b)).State;
    static SourceObjectInstance[] Own(BattleState s,int seat)=>s.SourceObjects!.Instances.Where(x=>x.OwnerSeat==seat).ToArray();
    static int Bank(BattleState s,int seat)=>s.SourceObjects!.RootVariables![seat]["var(59)"];
    static int LocalValue(BattleState s,int seat,int slot)=>Assert.Single(Own(s,seat)).Execution.Variables[$"var({slot})"];

    static BattleSimulation Sim(string? left=null)=>Game(left).Simulation;
    static void NeverEscaped(BattleState s,int seat){
        var helper=Assert.Single(Own(s,seat));
        Assert.Equal(31,helper.StateNumber);
        Assert.Equal(-1,helper.Execution.FiredTicks[0]);
    }

    [Fact]
    public void InvisibleFlagFiresFromBirthWithoutProjectingAHelperOrChangingRootMode(){
        var (sim,plan)=Game();var s=Tick(sim,BattleState.CreateDefault());
        for(int i=0;i<2;i++){
            NeverEscaped(s,i);var h=Assert.Single(Own(s,i));
            Assert.Equal(0,h.Execution.FiredTicks[1]);
            Assert.Equal(0,Bank(s,i));Assert.Equal(0,LocalValue(s,i,0));
        }
        Assert.Empty(plan.VisualPoses(s));
        s=Tick(sim,s,InputBits.LightPunch,InputBits.HeavyPunch);
        for(int i=0;i<2;i++){
            NeverEscaped(s,i);var h=Assert.Single(Own(s,i));
            Assert.Equal(h.StateTicks-1,h.Execution.FiredTicks[1]);
        }
        Assert.Equal(-1,Bank(s,0));Assert.Equal(1,Bank(s,1));
        Assert.Empty(plan.VisualPoses(s));
        var checkpoint=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        s=Tick(sim,s);checkpoint=Tick(Sim(),checkpoint);
        Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(checkpoint));
        Assert.Empty(s.SourceObjects!.Instances);Assert.Empty(plan.VisualPoses(s));
    }

    [Fact]
    public void IndependentPausedHelperRefreshesInvisibleWhileRootRemainsUnsynced(){
        var (sim,plan)=Game();var s=Tick(sim,BattleState.CreateDefault());
        s=Tick(sim,s,InputBits.LightKick,0);
        var before=Assert.Single(Own(s,0));
        var paused=new BattleState(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
        s=Tick(sim,paused,InputBits.LightPunch,0);
        var h=Assert.Single(Own(s,0));
        Assert.Equal(before.StateTicks+1,h.StateTicks);
        Assert.Equal(h.StateTicks-1,h.Execution.FiredTicks[1]);
        Assert.Equal(0,Bank(s,0));Assert.Equal(-1,LocalValue(s,0,0));
        Assert.Empty(plan.VisualPoses(s));
        var replay=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        s=Tick(sim,s);replay=Tick(Sim(),replay);
        Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(replay));
    }

    [Fact]
    public void CheckpointCannotInventAMissedInvisibleAssertionForASurvivingActor(){
        var sim=Sim();var live=Tick(sim,BattleState.CreateDefault());
        var old=live.SourceObjects!;var h=Assert.Single(Own(live,0));
        var execution=h.Execution;var fired=execution.FiredTicks.ToArray();fired[1]=-1;
        var replacement=new SourceActionState(execution.MoveId,execution.StartedFrame,execution.Variables,
            fired,execution.ActiveHitDef,execution.MoveType,execution.StateType,execution.ContactEpoch,
            execution.MotionFiredTicks);
        var altered=new SourceObjectsState(old.PlanFingerprint,old.NextInstanceId,
            old.Instances.Select(i=>i.InstanceId==h.InstanceId?i with{Execution=replacement}:i).ToArray(),
            old.InputModel,old.CombatModel,old.RootStorage,old.PauseClockModel,old.SpaceModel,old.MachineModel,
            old.FloatMotionModel,old.RootPresence);
        var bad=new BattleState(live.Frame,live.Fighters,live.StateVersion,live.Round,sourceObjects:altered);
        Assert.Contains("Invisible",Assert.Throws<ArgumentException>(()=>Tick(sim,bad)).Message);
    }

    [Theory]
    [InlineData("conditional")]
    [InlineData("once")]
    [InlineData("hitpause")]
    [InlineData("duplicate")]
    [InlineData("pair")]
    [InlineData("shadow-only")]
    [InlineData("visible")]
    [InlineData("untyped")]
    [InlineData("other-phase")]
    [InlineData("inert")]
    [InlineData("unbound-flag-only")]
    public void RejectUnprovedFlagDomains(string mutation){
        var packet=JsonNode.Parse(Plan())!.AsObject();
        var def=packet["definitions"]![0]!.AsObject();
        var program=def["program"]!.AsObject();
        var ctrls=program["controllers"]!.AsArray();
        var rule=packet["spawnRules"]![0]!.AsObject();
        switch(mutation){
            case "conditional":ctrls[1]=JsonSerializer.SerializeToNode(Invis(Eq(E("symbol","time"),N(0))));break;
            case "once":ctrls[1]=JsonSerializer.SerializeToNode(Invis(persistent:0));break;
            case "hitpause":ctrls[1]=JsonSerializer.SerializeToNode(Invis(ignore:true));break;
            case "duplicate":ctrls.Insert(2,ctrls[1]!.DeepClone());break;
            case "pair":ctrls[1]=JsonSerializer.SerializeToNode(Invis(pair:true));break;
            case "shadow-only":ctrls[1]=JsonSerializer.SerializeToNode(Invis(flag:"noshadow"));break;
            case "visible":def["presentation"]=true;break;
            case "inert":program["initialMoveType"]="I";break;
            case "unbound-flag-only":
                // Without identity or reads, the assertion still requires the exact creator.
                var flag=ctrls[1]!.DeepClone();ctrls.Clear();ctrls.Add(flag);
                goto case "untyped";
            case "untyped":
                packet.Remove("rootNativeIntegers");
                rule["condition"]=JsonSerializer.SerializeToNode(Z(E("numhelper","",N(31))));break;
            case "other-phase":
                packet.Remove("rootNativeIntegers");rule["phase"]="GlobalTick";rule.Remove("sync");
                rule.Remove("earlierCommandIds");rule["condition"]=JsonSerializer.SerializeToNode(N(1));break;
        }
        Assert.Throws<ArgumentException>(()=>Sim(packet.ToJsonString()));
    }
}
