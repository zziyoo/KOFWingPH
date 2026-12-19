using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public sealed class R19F41GlobalEdgeTests
{
    static JsonElement N(string kind,string value,params JsonElement[] args)=>JsonSerializer.SerializeToElement(new {kind,value,args});
    static JsonElement I(int n)=>N("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static BattleSimulation Sim(int width=3,FighterDefinition? custom=null,int? sourceSeat=null){
        var f=custom??new FighterDefinition("f",[new("go",[],InputBits.HeavyPunch)],[new("m","go",1,1,1)],useCommandPriority:true);
        var p=new SourceObjectPlan([new("u",7,R19F7GlobalCreationTests.Neutral(),persistentLifetime:true)],
            Enumerable.Range(0,2).Select(i=>SourceObjectSpawnRule.OnRoundStart(i,"u")),
            rootScopes:Enumerable.Range(0,2).Where(i=>sourceSeat==null || i==sourceSeat).Select(i=>new SourceRootScope(i,["var(0)"],[
                new(0,false,"var(0)",I(1),I(0)),new(1,true,"var(0)",N("rootedge","C",I(width)),I(1)),
                new(2,true,"var(0)",N("rootedge","C",I(width)),I(1))],[])));
        return new(new FightRoster(f,f),sourceObjects:p);
    }
    static BattleState Pause(BattleState s,int seat,bool global)=>new(s.Frame,s.Fighters.Select((f,i)=>f with{HitstopRemainingFrames=(!global&&i==seat)?1:0}).ToArray(),
        s.StateVersion,scriptedPause:global?new(1,0,true):default,sourceObjects:s.SourceObjects);
    static int V(BattleState s,int i)=>s.SourceObjects!.RootVariables![i]["var(0)"];
    [Theory][InlineData(0)][InlineData(1)]
    public void NonconsumingPressedEdgeOutlivesReleaseAndOrdinaryActionConsumption(int seat){
        var sim=Sim();var s=BattleState.CreateDefault();BattleState? saved=null;
        bool[] down=[false,true,false,false,false,true,true,true,true,false,true];
        int[] expect=[0,2,2,2,0,2,2,2,0,0,2];
        for(int i=0;i<down.Length;i++){
            InputBits bits=down[i]?InputBits.HeavyPunch:0;
            var f=new FrameInput(s.Frame,seat==0?bits:0,seat==1?bits:0);
            s=sim.Step(s,f).State;Assert.Equal(expect[i],V(s,seat));Assert.Equal(0,V(s,1-seat));
            if(i==1){Assert.Equal("m",s.Fighter(seat).MoveId);saved=BattleCheckpoint.Read(BattleCheckpoint.Write(s));}
            else if(saved!=null){saved=sim.Step(saved,f).State;Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(saved));}
        }
    }
    [Theory][InlineData(false,1,2)][InlineData(true,1,2)][InlineData(true,3,0)][InlineData(false,3,0)]
    public void ClockSamplesDuringFreezeButWriterOnlyRunsOnEligibleFrames(bool global,int ticks,int thaw){
        var sim=Sim();var s=sim.Step(BattleState.CreateDefault(),new(0,0,0)).State;
        for(int j=0;j<ticks;j++){
            s=Pause(s,0,global);
            s=sim.Step(s,new(s.Frame,j==0?InputBits.HeavyPunch:0,j==0?InputBits.HeavyPunch:0)).State;
            Assert.Equal(0,V(s,0));Assert.Equal(global?0:2,V(s,1));
            s=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        }
        s=sim.Step(s,new(s.Frame,0,0)).State;Assert.Equal(thaw,V(s,0));
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void SuperPauseAndScriptedOverlapDoNotStretchSourceWindow(int seat){
        var sim=Sim();var s=sim.Step(BattleState.CreateDefault(),new(0,0,0)).State;
        s=new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),superPause:new(seat,3,0),sourceObjects:s.SourceObjects);
        for(int tick=0;tick<3;tick++) {
            var edge=tick==2?InputBits.HeavyPunch:0;
            s=sim.Step(s,new(s.Frame,seat==0?edge:0,seat==1?edge:0)).State;
            Assert.Equal(0,V(s,seat));
        }
        for(int tick=0;tick<3;tick++){
            s=sim.Step(s,new(s.Frame,0,0)).State;Assert.Equal(tick<2?2:0,V(s,seat));
        }
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void ActualMaxBurstChargesNoExtraSourceClockCredit(int owner){
        var f=StandardMaxActivationProfileTests.Load("Clockwork","Flash",2,4);
        var sim=Sim(custom:f);
        var initial=BattleState.CreateDefault();
        var s=new BattleState(0,initial.Fighters.Select(a=>a with{Power=2000}).ToArray(),initial.StateVersion);
        s=sim.Step(s,new(0,0,0)).State;
        InputBits abc=InputBits.LightPunch|InputBits.LightKick|InputBits.HeavyPunch;
        for(int tick=0;tick<5;tick++){
            var burst=tick==0?abc:0;
            var tap=tick==2?InputBits.HeavyPunch:0;
            s=sim.Step(s,new(s.Frame,owner==0?burst:tap,owner==1?burst:tap)).State;
            Assert.Equal("Flash",s.Fighter(owner).MoveId);
            Assert.Equal(0,V(s,1-owner));
        }
        s=sim.Step(s,new(s.Frame,0,0)).State;Assert.Equal(0,V(s,1-owner));
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void MixedRosterDoesNotActivateSourceSamplingOnTheUnconfiguredSeat(int owner){
        var sim=Sim(sourceSeat:owner);
        var state=sim.Step(BattleState.CreateDefault(),new(0,InputBits.HeavyPunch,InputBits.HeavyPunch)).State;
        Assert.NotNull(state.Fighter(owner).SourceAttackSamples);Assert.Null(state.Fighter(1-owner).SourceAttackSamples);
        var clone=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        state=sim.Step(clone,new(state.Frame,0,0)).State;
        Assert.Equal(2,V(state,owner));Assert.Null(state.Fighter(1-owner).SourceAttackSamples);
    }
    [Fact]
    public void MissingSeatOrDisguisedLegacyWireRejected(){
        var sim=Sim();var s=sim.Step(BattleState.CreateDefault(),new(0,InputBits.HeavyPunch,0)).State;
        var b=System.Text.Json.Nodes.JsonNode.Parse(BattleCheckpoint.Write(s))!;
        Assert.Equal(305,(int)b["Format"]!);
        b["Fighters"]![0]!["State"]!.AsObject().Remove("SourceAttackSamples");
        Assert.ThrowsAny<Exception>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(b)));
        b["Fighters"]![1]!["State"]!.AsObject().Remove("SourceAttackSamples");
        Assert.ThrowsAny<Exception>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(b)));
        b["Format"]=5;
        var disguised=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(b));
        Assert.Throws<ArgumentException>(()=>sim.Step(disguised,new(disguised.Frame,0,0)));
    }
    [Theory][InlineData(0)][InlineData(8)]
    public void RefuseUnprovedWindow(int n)=>Assert.Throws<ArgumentException>(()=>Sim(n));
}
