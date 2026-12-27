using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19MNativeHelperInputBirthTests
{
    static string Plan(bool? reset,bool nativeClock=true,int version=2)
    {
        var input=new Dictionary<string,object>{{"button","A"},{"slot","var(0)"},{"faceOpponent",false},{"sampleDuring",0},{"advanceDuring",0}};
        if(reset.HasValue)input.Add("resetOnBirth",reset.Value);
        var spawn=new Dictionary<string,object>{{"phase","RoundStart"},{"targetDefinitionId","latch"}};
        if(nativeClock)spawn.Add("pauseClock",new{pauseMoveTime=2,superMoveTime=2});
        var rules=new List<object>{spawn};
        if(version==2)rules.Add(new{phase="GlobalTick",targetDefinitionId="latch",condition=new{kind="number",value="0",args=Array.Empty<object>()},ignoreHitPause=false,pauseClock=new{pauseMoveTime=2,superMoveTime=2}});
        return JsonSerializer.Serialize(new{schemaVersion=version,fighterId="input-birth",definitions=new[]{new{id="latch",sourceId=431,totalFrames=100,program=JsonSerializer.Deserialize<JsonElement>(R19F3ObjectInputTests.Latch().ToJson()),input}},spawnRules=rules,commandRoutes=Array.Empty<object>()});
    }
    static BattleSimulation Sim(bool? left,bool? right,bool nativeClock=true,int version=2)
    {
        var f=new FighterDefinition("input-birth",[],[]);var roster=new FightRoster(f,f);
        var plan=SourceObjectPlanLoader.Load(new(f,Plan(left,nativeClock,version),"left"),new(f,Plan(right,nativeClock,version),"right"))!;
        return new(roster,sourceObjects:plan.ForRoster(roster));
    }
    static BattleState Step(BattleSimulation sim,BattleState s,InputBits p1=0,InputBits p2=0)=>sim.Step(s,new(s.Frame,p1,p2)).State;
    static SourceObjectInstance Obj(BattleState s,int seat)=>s.SourceObjects!.Instances.Single(o=>o.OwnerSeat==seat);
    static int Value(BattleState s,int seat)=>Obj(s,seat).Execution.Variables["var(0)"];
    static InputBits Forward(int seat)=>seat==0?InputBits.Right:InputBits.Left;

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void OptInResetsOnlyTheNewHelpersPhysicalBaselineNotTheLegacySeat(int seat)
    {
        var sim=Sim(seat==0?true:null,seat==1?true:null);
        var p1=Forward(0)|InputBits.LightPunch;var p2=Forward(1)|InputBits.LightPunch;
        var s=Step(sim,BattleState.CreateDefault(),p1,p2);
        // Native clock executes the body on birth, but neither actor samples a command yet.
        Assert.Equal(1,Obj(s,seat).StateTicks);Assert.Equal(0,Value(s,seat));Assert.Equal(0,Value(s,1-seat));
        Assert.Equal(InputBits.None,Obj(s,seat).Input!.Value.HeldButtons);
        Assert.Equal(InputBits.LightPunch,Obj(s,1-seat).Input!.Value.HeldButtons);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        s=Step(sim,s,p1,p2);restored=Step(Sim(seat==0?true:null,seat==1?true:null),restored,p1,p2);
        Assert.Equal(3,Value(s,seat));Assert.Equal(0,Value(s,1-seat));
        Assert.Equal(1,Obj(s,seat).Input!.Value.LastLatchFrame);
        Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
        s=Step(sim,s,p1,p2);Assert.Equal(2,Value(s,seat));Assert.Equal(0,Value(s,1-seat));
        s=Step(sim,s);s=Step(sim,s,p1,p2);Assert.Equal(3,Value(s,seat));Assert.Equal(3,Value(s,1-seat));
    }
    [Fact]
    public void ResetIsExplicitAndOnlyForSitesWithIndependentNativeClock()
    {
        Assert.Contains("independent native clock",Assert.Throws<ArgumentException>(()=>Sim(true,null,nativeClock:false)).Message);
        // v1 cannot silently interpret the new field (even if false).
        Assert.Contains("sidecar v2",Assert.Throws<ArgumentException>(()=>Sim(true,null,nativeClock:false,version:1)).Message);
        var implicitLegacy=Step(Sim(null,null),BattleState.CreateDefault(),Forward(0)|InputBits.LightPunch);
        var explicitLegacy=Step(Sim(false,false),BattleState.CreateDefault(),Forward(0)|InputBits.LightPunch);
        Assert.Equal(BattleCheckpoint.Write(implicitLegacy),BattleCheckpoint.Write(explicitLegacy));
        var fresh=Step(Sim(true,null),BattleState.CreateDefault(),Forward(0)|InputBits.LightPunch);
        Assert.NotEqual(implicitLegacy.SourceObjects!.PlanFingerprint,fresh.SourceObjects!.PlanFingerprint);
        Assert.Throws<ArgumentException>(()=>Step(Sim(null,null),BattleCheckpoint.Read(BattleCheckpoint.Write(fresh))));
    }
}
