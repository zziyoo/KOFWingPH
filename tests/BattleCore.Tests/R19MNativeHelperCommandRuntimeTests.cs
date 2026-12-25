using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19MNativeHelperCommandRuntimeTests
{
    static object E(string kind,string value,params object[] args)=>new{kind,value,args};
    static object Num(int i)=>E("number",i.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object Command(string name)=>E("helpercommand",name);
    static object Write(string kind,string slot,object cond,int value)=>new {kind,persistent=1,ignoreHitPause=false,condition=cond,values=new Dictionary<string,object>{{slot,Num(value)}}};
    static string Plan(string fighterId,int credit=-1,string command="negative",bool legacy=false,int pressBuffer=1)
    {
        var rows=new object[]{
            new{id="negative",press=1,hold=0,release=0,any=false,bufferFrames=pressBuffer,bufferHitPause=true,bufferPauseEnd=true},
            new{id="negative",direction="F",hold=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true},
            new{id="positive",press=2,hold=0,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true},
            new{id="positive",press=1,hold=0,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true}
        };
        var def=new{id="mode",sourceId=31,totalFrames=120,input=new{nativeCommands=rows,allowSameNameVariants=true,faceOpponent=false},
            program=new{format=1,state=31,animation=0,frameStarts=new[]{0},initialMoveType="I",initialStateType="S",
                initialVariables=new Dictionary<string,int>{{"var(0)",0},{"var(1)",0}},attackOwners=Array.Empty<int>(),
                controllers=new[]{
                    Write("varset","var(0)",legacy?E("command","pressA"):Command(command),-1),
                    Write("varset","var(0)",E("group","&&",E("unary","!",E("symbol","var(0)")),Command("positive")),1),
                    Write("varadd","var(1)",Command("negative"),1)
                }}};
        return JsonSerializer.Serialize(new{schemaVersion=2,fighterId,definitions=new[]{def},spawnRules=new object[]{
            new{phase="RoundStart",targetDefinitionId="mode",pauseClock=new{pauseMoveTime=credit,superMoveTime=credit}},
            new{phase="GlobalTick",targetDefinitionId="mode",condition=Num(0),ignoreHitPause=false,pauseClock=new{pauseMoveTime=credit,superMoveTime=credit}}
        },commandRoutes=Array.Empty<object>()});
    }
    static FighterDefinition Fighter()=>R19F3ObjectInputTests.Fighter();
    static BattleSimulation Sim(string? left=null,string? right=null)
    {
        var f=Fighter();var roster=new FightRoster(f,f);
        var p=SourceObjectPlanLoader.Load(new(f,left??Plan(f.FighterId),"left"),new(f,right??Plan(f.FighterId),"right"))!;
        return new(roster,sourceObjects:p.ForRoster(roster));
    }
    static BattleState Tick(BattleSimulation sim,BattleState s,InputBits l=0,InputBits r=0)=>sim.Step(s,new(s.Frame,l,r)).State;
    static SourceObjectInstance Obj(BattleState s,int seat)=>s.SourceObjects!.Instances.Single(o=>o.OwnerSeat==seat);
    static int Var(BattleState s,int seat,int n=0)=>Obj(s,seat).Execution.Variables[$"var({n})"];
    static JsonNode Clock(BattleState s,int seat)=>JsonNode.Parse(BattleCheckpoint.Write(s))!["SourceObjects"]!["Instances"]![seat]!["Input"]!["NativeClock"]!;
    static BattleState Paused(BattleState s,bool normal,bool super,int hit=0)=>new(s.Frame,
        [s.Fighter(0) with{HitstopRemainingFrames=hit},s.Fighter(1)],s.StateVersion,
        scriptedPause:normal?new(1,0,true):default,superPause:super?new(0,1,0):default,sourceObjects:s.SourceObjects);

    [Fact]
    public void RealHelperBirthHasNoCmdThenSameFrameSignedWritesAndIndependentSeatBuffers()
    {
        var sim=Sim();var l=InputBits.Right|InputBits.LightPunch;var r=InputBits.LightKick;
        var s=Tick(sim,BattleState.CreateDefault(),l,r);
        Assert.Equal(0,Var(s,0));Assert.Equal(0,Var(s,1));Assert.Equal(0,(int)Clock(s,0)["Ages"]!);
        Assert.Equal(1,Obj(s,0).StateTicks);
        s=Tick(sim,s,l,r);
        Assert.Equal(-1,Var(s,0));Assert.Equal(1,Var(s,1));Assert.Equal(1,Var(s,0,1));Assert.Equal(0,Var(s,1,1));
        var other=BattleCheckpoint.Read(BattleCheckpoint.Write(s));var sim2=Sim();
        foreach(var (a,b) in new[]{(l,r),(InputBits.Right|InputBits.Up,InputBits.Left),(InputBits.Right,InputBits.Left),(InputBits.None,InputBits.None)}){
            s=Tick(sim,s,a,b);other=Tick(sim2,other,a,b);Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(other));
        }
        // Diagonal entry and release retrigger still-held forward; P2 left is its own forward.
        Assert.Equal(3,Var(s,0,1));Assert.Equal(1,Var(s,1,1));Assert.Equal(-1,Var(s,1));
    }
    [Fact]
    public void IndependentHelperSamplesUnderRootHitstopAndActivePauseBudgetWithoutRootRecognition()
    {
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault());
        s=Tick(sim,Paused(s,true,true,3),InputBits.LightPunch,InputBits.LightKick);
        Assert.Equal(-1,Var(s,0));Assert.Equal(1,Var(s,1));
        Assert.Equal(-1,Obj(s,0).PauseClock!.Value.SuperRemaining);
        Assert.Equal(-1,Obj(s,1).PauseClock!.Value.PauseRemaining);
        s=Tick(sim,Paused(s,true,false),InputBits.LightPunch,InputBits.LightKick);
        Assert.Equal(1,Var(s,0,1));
    }
    [Fact]
    public void MaxFreezeObservesPhysicalLevelWithoutEmittingOrAgingTimers()
    {
        var sim=Sim();var start=BattleState.CreateDefault();
        var s=Tick(sim,new(0,start.Fighters.Select(f=>f with{Power=2000}).ToArray(),start.StateVersion,roundTimerRemainingFrames:100));
        s=Tick(sim,s,InputBits.LightPunch,InputBits.LightKick|InputBits.HeavyKick);
        Assert.Equal("burst",s.Fighter(1).MoveId);Assert.Equal(0,Var(s,0));int prev=Obj(s,0).StateTicks;
        int frozen=0;bool thawed=false;
        for(int i=0;i<10;i++){
            var timer=s.RoundTimerRemainingFrames;
            s=Tick(sim,s,InputBits.LightPunch);Assert.Equal(0,Var(s,0));
            // CommitMaxActivationPause checks the *candidate* tick. The prior
            // fighter may still be labeled flashing on the first unfrozen tick.
            if(s.RoundTimerRemainingFrames!=timer){thawed=true;Assert.Equal(prev+1,Obj(s,0).StateTicks);break;}
            Assert.Equal(prev,Obj(s,0).StateTicks);frozen++;
        }
        Assert.True(thawed);Assert.True(frozen>0);
        s=Tick(sim,s);s=Tick(sim,s,InputBits.LightPunch);Assert.Equal(-1,Var(s,0));
    }
    [Fact]
    public void ActiveNativeCommandBufferDoesNotDecrementDuringActualMaxFreeze()
    {
        var id=Fighter().FighterId;var sim=Sim(Plan(id,pressBuffer:3));var start=BattleState.CreateDefault();
        var s=Tick(sim,new(0,start.Fighters.Select(f=>f with{Power=2000}).ToArray(),start.StateVersion,roundTimerRemainingFrames:100));
        s=Tick(sim,s,InputBits.LightPunch);
        Assert.Equal(3,(int)Clock(s,0)["Remaining"]![0]!);Assert.Equal(1,Var(s,0,1));
        s=Tick(sim,s,InputBits.LightPunch,InputBits.LightKick|InputBits.HeavyKick);
        Assert.Equal("burst",s.Fighter(1).MoveId);Assert.Equal(3,(int)Clock(s,0)["Remaining"]![0]!);
        int frozen=0;bool thawed=false;
        for(int i=0;i<10;i++){
            int? timer=s.RoundTimerRemainingFrames;s=Tick(sim,s,InputBits.LightPunch);
            if(s.RoundTimerRemainingFrames!=timer){
                Assert.Equal(2,(int)Clock(s,0)["Remaining"]![0]!);Assert.Equal(2,Var(s,0,1));thawed=true;break;
            }
            Assert.Equal(3,(int)Clock(s,0)["Remaining"]![0]!);Assert.Equal(1,Var(s,0,1));frozen++;
        }
        Assert.True(thawed);Assert.True(frozen>0);
    }
    [Fact]
    public void ActualGlobalPresenceGateRecreatesWithFreshClockAndNewInstanceAfterRetirement()
    {
        string id=Fighter().FighterId;
        var json=JsonNode.Parse(Plan(id))!;
        json["spawnRules"]!.AsArray().RemoveAt(0);
        json["definitions"]![0]!["totalFrames"]=3;
        json["spawnRules"]![0]!["condition"]=JsonSerializer.SerializeToNode(E("unary","!",E("numhelper","",Num(31))));
        var sim=Sim(json.ToJsonString(),json.ToJsonString());
        var s=Tick(sim,BattleState.CreateDefault(),InputBits.LightPunch);
        int first=Obj(s,0).InstanceId;Assert.Equal(0,Var(s,0));Assert.Equal(0,(int)Clock(s,0)["Ages"]!);
        s=Tick(sim,s,InputBits.LightPunch);
        Assert.Equal(-1,Var(s,0));Assert.Equal(0,Var(s,1));Assert.Equal(first,Obj(s,0).InstanceId);
        s=Tick(sim,s,InputBits.LightPunch);Assert.Empty(s.SourceObjects!.Instances);
        s=Tick(sim,s,InputBits.LightPunch);Assert.True(Obj(s,0).InstanceId>first);
        Assert.Equal(0,Var(s,0));Assert.Equal(0,(int)Clock(s,0)["Ages"]!);
        s=Tick(sim,s,InputBits.LightPunch);Assert.Equal(-1,Var(s,0));Assert.Equal(1,Var(s,0,1));
    }
    static BattleState PausedWindow(BattleState s,int superRemaining,int superEnd,bool script=false,bool scriptEnd=false)=>
        new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:script?new ScriptedPauseState(1,0,true){BufferSourceCommandsThisTick=scriptEnd}:default,
            superPause:superRemaining>0?new SuperPauseState(0,superRemaining,0){EndCommandBufferFrames=superEnd}:default,sourceObjects:s.SourceObjects);
    static int Timer(BattleState s,int seat,int index=0)=>(int)Clock(s,seat)["Remaining"]![index]!;

    [Fact]
    public void ExhaustedFiniteHelperSamplesOutsideAndInsideExactSuperEndWindowThenResumes()
    {
        var id=Fighter().FighterId;var sim=Sim(Plan(id,0),Plan(id,0));
        var s=Tick(sim,BattleState.CreateDefault());int tick=Obj(s,0).StateTicks;
        s=Tick(sim,PausedWindow(s,3,1),InputBits.LightPunch);Assert.Equal(tick,Obj(s,0).StateTicks);
        Assert.Equal(1,Timer(s,0));Assert.Equal(0,Var(s,0));
        s=Tick(sim,PausedWindow(s,2,1));Assert.Equal(0,Timer(s,0));
        s=Tick(sim,PausedWindow(s,1,1),InputBits.LightPunch);Assert.Equal(2,Timer(s,0));Assert.Equal(0,Var(s,0));
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        s=Tick(sim,s,InputBits.LightPunch);restored=Tick(Sim(Plan(id,0),Plan(id,0)),restored,InputBits.LightPunch);
        Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
        Assert.Equal(1,Timer(s,0));Assert.Equal(-1,Var(s,0));Assert.Equal(tick+1,Obj(s,0).StateTicks);
    }

    [Fact]
    public void FiniteMaxIntCreditIsSpentOnlyByActualPauseAndEndCreditNeedsExhaustion()
    {
        var id=Fighter().FighterId;var sim=Sim(Plan(id,1),Plan(id,int.MaxValue));
        var s=Tick(sim,BattleState.CreateDefault());
        s=Tick(sim,PausedWindow(s,3,3),0,InputBits.LightPunch);
        Assert.Equal(0,Obj(s,0).PauseClock!.Value.SuperRemaining);
        Assert.Equal(int.MaxValue-1,Obj(s,1).PauseClock!.Value.SuperRemaining);
        Assert.Equal(1,Timer(s,1));Assert.Equal(-1,Var(s,1)); // acting actor has no pause-end extra
        s=Tick(sim,PausedWindow(s,2,2),InputBits.LightKick);
        Assert.Equal(2,Timer(s,0,2));Assert.Equal(0,Var(s,0));Assert.Equal(int.MaxValue-2,Obj(s,1).PauseClock!.Value.SuperRemaining);
        s=Tick(sim,PausedWindow(s,1,1),InputBits.LightKick);
        Assert.Equal(2,Timer(s,0,2));Assert.Equal(0,Var(s,0));
        s=Tick(sim,s,InputBits.LightKick);Assert.Equal(1,Timer(s,0,2));Assert.Equal(1,Var(s,0));
    }

    [Fact]
    public void ScriptedEndCreditIsExplicitAndSuperPauseTakesPrecedenceInOverlap()
    {
        var id=Fighter().FighterId;var sim=Sim(Plan(id,0),Plan(id,0));var s=Tick(sim,BattleState.CreateDefault());
        s=Tick(sim,PausedWindow(s,0,0,script:true,scriptEnd:false),InputBits.LightPunch);
        Assert.Equal(1,Timer(s,0));Assert.Equal(0,Var(s,0));
        s=Tick(sim,PausedWindow(s,0,0,script:true,scriptEnd:false));Assert.Equal(0,Timer(s,0));
        s=Tick(sim,PausedWindow(s,3,1,script:true,scriptEnd:true),InputBits.LightPunch);
        Assert.Equal(1,Timer(s,0));Assert.Equal(0,Var(s,0));
        s=Tick(sim,PausedWindow(s,0,0,script:true,scriptEnd:true)); // release, no command
        // Existing buffer can be frozen in the explicit end window; first normal tick decrements.
        s=Tick(sim,PausedWindow(s,0,0,script:true,scriptEnd:true),InputBits.LightPunch);
        Assert.Equal(2,Timer(s,0));Assert.Equal(0,Var(s,0));
        s=Tick(sim,s,InputBits.LightPunch);Assert.Equal(1,Timer(s,0));Assert.Equal(-1,Var(s,0));
    }

    [Fact]
    public void PauseEndCreditRespectsIndividualVariantFlagsRatherThanGrantingWholeGroup()
    {
        var id=Fighter().FighterId;var json=JsonNode.Parse(Plan(id,0))!;
        json["definitions"]![0]!["input"]!["nativeCommands"]![0]!["bufferPauseEnd"]=false;
        var sim=Sim(json.ToJsonString(),Plan(id,0));var s=Tick(sim,BattleState.CreateDefault());
        s=Tick(sim,PausedWindow(s,1,1),InputBits.LightPunch);
        Assert.Equal(1,Timer(s,0,0));Assert.Equal(2,Timer(s,0,3));Assert.Equal(0,Var(s,0));
        s=Tick(sim,s,InputBits.LightPunch);Assert.Equal(0,Timer(s,0,0));Assert.Equal(1,Timer(s,0,3));
        Assert.Equal(1,Var(s,0)); // only the pause-end-admitted positive variant survives thaw
    }

    [Fact]
    public void UnprovedCreditsUnknownNamesLegacyMixAndForgedSnapshotsFailClosed()
    {
        var id=Fighter().FighterId;
        var missingBudget=JsonNode.Parse(Plan(id))!;
        missingBudget["spawnRules"]![0]!.AsObject().Remove("pauseClock");
        Assert.ThrowsAny<ArgumentException>(()=>Sim(missingBudget.ToJsonString()));
        Assert.ThrowsAny<ArgumentException>(()=>Sim(Plan(id,command:"missing")));
        Assert.ThrowsAny<ArgumentException>(()=>Sim(Plan(id,legacy:true)));
        foreach(var mutate in new Action<JsonNode>[]{
            n=>n["definitions"]![0]!["input"]!["allowSameNameVariants"]=false,
            n=>n["definitions"]![0]!["input"]!["nativeCommands"]![0]!["press"]=16,
            n=>n["definitions"]![0]!["input"]!["button"]="A",
            n=>n["definitions"]![0]!.AsObject().Remove("input")
        }){
            var rejected=JsonNode.Parse(Plan(id))!;mutate(rejected);
            Assert.ThrowsAny<ArgumentException>(()=>Sim(rejected.ToJsonString()));
        }
        var sim=Sim();var s=Tick(sim,BattleState.CreateDefault());
        var bytes=BattleCheckpoint.Write(s);
        foreach(var mutate in new Action<JsonNode>[]{
            n=>n["SourceObjects"]!["Instances"]![0]!["Input"]!.AsObject().Remove("NativeClock"),
            n=>n["SourceObjects"]!["Instances"]![0]!["Input"]!["NativeClock"]!["ProfileFingerprint"]=new string('A',64),
            n=>n["SourceObjects"]!["Instances"]![0]!["Input"]!["NativeClock"]!["Ages"]=0x1111,
            n=>n["SourceObjects"]!["Instances"]![0]!["Input"]!["LastLatchFrame"]=1,
        }){
            var json=JsonNode.Parse(bytes)!;mutate(json);
            var error=Record.Exception(()=>Tick(sim,BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(json))));
            Assert.True(error is ArgumentException or JsonException,error?.ToString());
        }
    }
    // R19O says these are source logical levels, not physical keyboard defaults.
    // Use numeric wire values in these regressions so the old implementation
    // builds, reaches its fail-closed parser, and demonstrates the red.
    const InputBits ExtraC=(InputBits)(1<<10), ExtraZ=(InputBits)(1<<11);
    static string ExtraPlan(string fighterId,bool admit=true,int credit=-1)
    {
        var plan=JsonNode.Parse(Plan(fighterId,credit))!;
        var def=plan["definitions"]![0]!;
        var profile=def["input"]!;
        if(admit)profile["allowSourceExtraButtons"]=true;
        profile["nativeCommands"]=JsonSerializer.SerializeToNode(new[]{
            new{id="source-c",press=16,hold=0,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true},
            new{id="source-z",press=32,hold=0,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true},
            new{id="source-start",press=64,hold=0,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true},
            new{id="source-hold",press=0,hold=16,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true},
            new{id="source-hold",press=0,hold=32,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true},
            new{id="source-hold",press=0,hold=64,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true},
        });
        def["program"]!["initialVariables"]=JsonSerializer.SerializeToNode(Enumerable.Range(0,4).ToDictionary(i=>$"var({i})",_=>0));
        def["program"]!["controllers"]=JsonSerializer.SerializeToNode(new[]{
            Write("varadd","var(0)",Command("source-c"),1),
            Write("varadd","var(1)",Command("source-z"),1),
            Write("varadd","var(2)",Command("source-start"),1),
            Write("varadd","var(3)",Command("source-hold"),1)
        });
        return plan.ToJsonString();
    }

    [Fact]
    public void ExplicitSourceExtraLevelsAreIndependentOfFourFightButtonsTauntAndEachOther()
    {
        string id=Fighter().FighterId;var plan=ExtraPlan(id);var sim=Sim(plan,plan);
        var s=Tick(sim,BattleState.CreateDefault(),ExtraC,ExtraZ);
        Assert.Equal(0,Var(s,0));Assert.Equal(0,Var(s,1,1)); // no newborn sample
        s=Tick(sim,s,ExtraC,ExtraZ);
        Assert.Equal(1,Var(s,0));Assert.Equal(0,Var(s,0,1));
        Assert.Equal(0,Var(s,1));Assert.Equal(1,Var(s,1,1));
        Assert.Equal(0,Var(s,0,2));Assert.Equal(0,Var(s,1,2));
        Assert.Equal(1,Var(s,0,3));Assert.Equal(1,Var(s,1,3));
        Assert.Equal(InputBits.None,DirectionResolver.Resolve(ExtraC|ExtraZ|InputBits.Start,Facing.Right).Attacks);
        s=Tick(sim,s,ExtraC,InputBits.Taunt|InputBits.LightPunch|InputBits.HeavyPunch|InputBits.LightKick|InputBits.HeavyKick);
        Assert.Equal(1,Var(s,0));Assert.Equal(2,Var(s,0,3)); // held C does not emit a new press
        Assert.Equal(0,Var(s,1,2));Assert.Equal(1,Var(s,1,3)); // four fight keys and taunt never become source extras
        s=Tick(sim,s,InputBits.Start,ExtraC|ExtraZ);
        Assert.Equal(1,Var(s,0,2));Assert.Equal(1,Var(s,1));Assert.Equal(2,Var(s,1,1));Assert.Equal(2,Var(s,1,3));
        Assert.Equal(3,Var(s,0,3)); // same-name hold alternatives are unioned
    }

    [Fact]
    public void ExtraLevelClockRejectsUnadmittedMasksAndResumesFromExactCheckpoint()
    {
        string id=Fighter().FighterId;
        Assert.ThrowsAny<ArgumentException>(()=>Sim(ExtraPlan(id,false)));
        var plan=ExtraPlan(id);var sim=Sim(plan,plan);
        var s=Tick(sim,BattleState.CreateDefault());
        s=Tick(sim,s,ExtraC,InputBits.Start);
        var snapshot=BattleCheckpoint.Write(s);
        var clock=Clock(s,0);
        Assert.NotNull(clock["ExtraAges"]);
        var restored=BattleCheckpoint.Read(snapshot);
        for(int i=0;i<4;i++){
            var l=i<2?ExtraC:ExtraZ;var r=i<1?InputBits.Start:ExtraC;
            s=Tick(sim,s,l,r);restored=Tick(Sim(plan,plan),restored,l,r);
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
        }
        var wrong=JsonNode.Parse(snapshot)!;
        wrong["SourceObjects"]!["Instances"]![0]!["Input"]!["NativeClock"]!.AsObject().Remove("ExtraAges");
        Assert.ThrowsAny<ArgumentException>(()=>Tick(sim,BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wrong))));
        var legacy=Sim();var old=Tick(legacy,BattleState.CreateDefault());
        Assert.Null(Clock(old,0)["ExtraAges"]);
        old=Tick(legacy,old,ExtraC|ExtraZ|InputBits.Start);
        Assert.Equal(0,Var(old,0));Assert.Null(Clock(old,0)["ExtraAges"]);
    }

}
