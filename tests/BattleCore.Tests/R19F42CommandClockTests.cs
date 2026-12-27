using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;
public sealed class R19F42CommandClockTests
{
    static JsonElement N(string k,string v,params JsonElement[] args)=>JsonSerializer.SerializeToElement(new{kind=k,value=v,args});
    static JsonElement I(int i)=>N("number",i.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static BattleSimulation Sim(int seat,int flags,int hp,int width=1){
        var f=new FighterDefinition("f",[new("go",[],InputBits.HeavyPunch)],[new("m","go",1,1,1)],useCommandPriority:true);
        var p=new SourceObjectPlan([new("u",7,R19F7GlobalCreationTests.Neutral(),persistentLifetime:true)],
            Enumerable.Range(0,2).Select(i=>SourceObjectSpawnRule.OnRoundStart(i,"u")),
            rootScopes:[new SourceRootScope(seat,["var(0)"],[new(0,false,"var(0)",I(1),I(0)),
                new(1,true,"var(0)",N("rootclockedge","C",I(width),I(flags),I(hp)),I(1)),
                new(2,true,"var(0)",N("rootclockedge","C",I(width),I(flags),I(hp)),I(1))],[])]);
        return new(new FightRoster(f,f),sourceObjects:p);
    }
    static int V(BattleState s,int seat)=>s.SourceObjects!.RootVariables![seat]["var(0)"];
    static BattleState Stop(BattleState s,int seat,int n)=>new(s.Frame,s.Fighters.Select((f,i)=>f with{HitstopRemainingFrames=i==seat?n:0}).ToArray(),s.StateVersion,sourceObjects:s.SourceObjects);
    static BattleState Step(BattleSimulation sim,BattleState s,int seat,bool down){
        var b=down?InputBits.HeavyPunch:0;return sim.Step(s,new(s.Frame,seat==0?b:0,seat==1?b:0)).State;
    }
    [Theory][InlineData(0,1,1,0)][InlineData(1,1,1,0)][InlineData(0,2,1,0)][InlineData(1,3,0,0)][InlineData(0,3,1,2)][InlineData(1,3,1,2)]
    public void FreshPhysicalEdgeDuringOwnStop(int seat,int flags,int hp,int expected){
        var sim=Sim(seat,flags,hp);var s=Stop(Step(sim,BattleState.CreateDefault(),seat,false),seat,4);
        for(int i=0;i<4;i++)s=Step(sim,s,seat,i!=0);
        var clone=BattleCheckpoint.Read(BattleCheckpoint.Write(s));Assert.Null(s.Fighter(1-seat).SourceAttackSamples);
        for(int i=0;i<4;i++){bool down=i!=2;s=Step(sim,s,seat,down);clone=Step(sim,clone,seat,down);
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(clone));Assert.Equal(i==0?expected:i==3?2:0,V(s,seat));}
    }
    [Theory][InlineData(1,1,2)][InlineData(2,1,0)][InlineData(3,1,2)][InlineData(3,0,0)]
    public void OldHeldEdgeKeepsOnlyApplicableHitClock(int flags,int hp,int expected){
        var sim=Sim(0,flags,hp,2);var s=Step(sim,BattleState.CreateDefault(),0,false);s=Stop(Step(sim,s,0,true),0,6);
        for(int i=0;i<6;i++)s=Step(sim,s,0,true);
        Assert.Equal(expected,V(Step(sim,s,0,true),0));
    }
    [Theory][InlineData(0,1)][InlineData(4,1)][InlineData(3,2)][InlineData(3,-1)]
    public void RejectInvalidClock(int f,int h)=>Assert.ThrowsAny<ArgumentException>(()=>Sim(0,f,h));
    [Theory][InlineData(true,false,false,2)][InlineData(false,false,false,0)][InlineData(true,true,false,0)][InlineData(true,false,true,0)]
    public void OnlyAnEligiblePauseEndCounts_NoSyntheticEdgeOnThaw(bool window,bool overlap,bool mobile,int expected){
        var sim=Sim(0,3,1);var s=Step(sim,BattleState.CreateDefault(),0,false);
        ScriptedPauseState ordinary=new(1,0,true){BufferSourceCommandsThisTick=window};
        SuperPauseState super=overlap?new(1,1,0):mobile?new(0,1,1){EndCommandBufferFrames=1}:default;
        s=new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:ordinary,superPause:super,sourceObjects:s.SourceObjects);
        s=Step(sim,s,0,true);
        s=BattleCheckpoint.Read(BattleCheckpoint.Write(s));s=Step(sim,s,0,true);
        Assert.Equal(expected,V(s,0));s=Step(sim,s,0,true);Assert.Equal(0,V(s,0));
    }
    [Theory][InlineData(0,0,2)][InlineData(1,0,2)][InlineData(1,2,0)]
    public void SuperPauseFinalTickCountsOnlyForFrozenSeat(int seat,int mobile,int expected){
        var sim=Sim(seat,3,0);var s=Step(sim,BattleState.CreateDefault(),seat,false);
        s=new(s.Frame,s.Fighters,s.StateVersion,superPause:new SuperPauseState(1,2,mobile){EndCommandBufferFrames=1},sourceObjects:s.SourceObjects);
        s=Step(sim,s,seat,false);s=Step(sim,s,seat,true);
        var clone=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        s=Step(sim,s,seat,false);Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(Step(sim,clone,seat,false)));
        Assert.Equal(expected,V(s,seat));
    }
    [Fact] public void MissingOrMalformedMeterRejected(){
        var sim=Sim(1,3,1);var s=Step(sim,BattleState.CreateDefault(),1,false);var raw=System.Text.Json.Nodes.JsonNode.Parse(BattleCheckpoint.Write(s))!;
        Assert.Equal(2205,(int)raw["Format"]!);
        var fighter=raw["Fighters"]![1]!["State"]!.AsObject();
        fighter["SourceCommandClock"]!["Both"]=15;
        Assert.ThrowsAny<Exception>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(raw)));
        fighter.Remove("SourceCommandClock");Assert.ThrowsAny<Exception>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(raw)));
        raw["Format"]=205;
        var stripped=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(raw));
        Assert.Throws<ArgumentException>(()=>Step(sim,stripped,1,false));
    }
}
