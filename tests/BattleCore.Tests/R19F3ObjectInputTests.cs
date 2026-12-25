using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F3ObjectInputTests
{
    internal static SourceControllerProgram Latch()
    {
        using var data=JsonDocument.Parse("""
        {"format":1,"state":86,"animation":18,"frameStarts":[0],"initialStateType":"S","initialMoveType":"I",
         "initialVariables":{"var(0)":0},"attackOwners":[],"controllers":[
         {"kind":"varset","persistent":1,"ignoreHitPause":false,"condition":{"kind":"group","value":"&&","args":[
           {"kind":"command","value":"press","args":[]},{"kind":"group","value":"&&","args":[
           {"kind":"command","value":"holdfwd","args":[]},{"kind":"unary","value":"!","args":[{"kind":"command","value":"holddown","args":[]}]}]}]},
          "values":{"var(0)":{"kind":"number","value":"4","args":[]}}},
         {"kind":"varadd","persistent":1,"ignoreHitPause":false,"condition":{"kind":"binary","value":">","args":[
           {"kind":"symbol","value":"var(0)","args":[]},{"kind":"number","value":"0","args":[]}]},
          "values":{"var(0)":{"kind":"number","value":"-1","args":[]}}}]}
        """);
        return SourceControllerProgram.ParseObject(data.RootElement,100);
    }

    internal static FighterDefinition Fighter(int windowStart=2,int windowEnd=8)
    {
        var busy = new MoveDefinition("busy","busy",1,9,2,cancels:[
            new("direct",windowStart,windowEnd,allowWhiff:true),new("latched",windowStart,windowEnd,allowWhiff:true),
            new("competition",windowStart,windowEnd,allowWhiff:true)],actionBufferFrames:0);
        return new("f3-owned",[
            new("busy",[],InputBits.HeavyPunch,bufferLifetimeFrames:0),
            new("direct",[CommandDirection.Forward],InputBits.LightPunch,priority:5,bufferLifetimeFrames:0,matchHeldDirection:true),
            new("object",[],InputBits.LightKick,priority:3,bufferLifetimeFrames:0),
            new("competition",[],InputBits.HeavyKick,priority:9,bufferLifetimeFrames:0),
            new("burst",[],InputBits.LightKick|InputBits.HeavyKick,priority:20,bufferLifetimeFrames:0,exactButtons:true)
        ],[busy,new("direct","direct",1,1,2,actionBufferFrames:0),new("latched","object",1,1,2,actionBufferFrames:0),
            new("competition","competition",1,1,2,actionBufferFrames:0),
            new("burst","burst",1,1,10,maxMode:new(1000,3,60,5),actionBufferFrames:0)],useCommandPriority:true);
    }

    static BattleSimulation Sim(int first=2,int last=8,
        SourceObjectPause advance=SourceObjectPause.None,SourceObjectPause sample=SourceObjectPause.None, bool both=true)
    {
        var fighter=Fighter(first,last);
        var profile=new SourceObjectInputProfile(InputBits.LightPunch,"var(0)",faceOpponent:true,
            sampleDuring:sample,advanceDuring:advance);
        var spawn=both? new[]{SourceObjectSpawnRule.OnRoundStart(0,"latch"),SourceObjectSpawnRule.OnRoundStart(1,"latch")}
            :new[]{SourceObjectSpawnRule.OnRoundStart(1,"latch")};
        var plan=new SourceObjectPlan([new("latch",711,Latch(),profile)],spawn,commandRoutes:[
            new(0,711,"var(0)","object"),new(1,711,"var(0)","object")]);
        return new(new FightRoster(fighter,fighter),new StageDefinition(-640,640,0,1),sourceObjects:plan);
    }

    static InputBits Direction(int x)=>x>0?InputBits.Right:InputBits.Left;
    static Facing Face(int x)=>x>0?Facing.Right:Facing.Left;
    static BattleState Tick(BattleSimulation sim,BattleState s,int seat,InputBits own=0,InputBits other=0) =>
        sim.Step(s,new(s.Frame,seat==0?own:other,seat==1?own:other)).State;
    static SourceObjectInstance Obj(BattleState s,int seat)=>s.SourceObjects!.Instances.Single(o=>o.OwnerSeat==seat);
    static int Value(BattleState s,int seat)=>Obj(s,seat).Execution.Variables["var(0)"];

    static BattleState Cross(BattleSimulation sim,int seat,int sign)
    {
        var roots = new FighterState[2];
        roots[seat]=FighterState.Create(seat,1000,0,Face(sign));
        roots[1-seat]=FighterState.Create(1-seat,1000,70*sign,Face(-sign)) with {
            LogicState=FighterLogicState.Airborne, PositionY=150,VelocityX=-50*sign,JumpKind=JumpKind.HighJump};
        var s=new BattleState(23,roots,BattleState.CurrentStateVersion);
        s=Tick(sim,s,seat,InputBits.HeavyPunch);
        Assert.Equal(24,s.Frame);
        Assert.True(sign*s.Fighter(1-seat).PositionX.RawValue>0);
        s=Tick(sim,s,seat);
        Assert.Equal(25,s.Frame);
        Assert.True(sign*s.Fighter(1-seat).PositionX.RawValue<0);
        Assert.Equal("busy",s.Fighter(seat).MoveId);
        Assert.Equal(Face(sign),s.Fighter(seat).Facing);
        return s;
    }

    [Theory]
    [InlineData(0,1)] [InlineData(1,-1)]
    public void LiveCrossingHasSeparateRootAndObjectClockAndFacing(int seat,int sign)
    {
        var sim=Sim(); var cross=Cross(sim,seat,sign);
        Assert.Equal(Face(-sign),Obj(cross,seat).Facing);
        var helper=Tick(sim,cross,seat,Direction(-sign)|InputBits.LightPunch);
        Assert.Equal("busy",helper.Fighter(seat).MoveId);
        Assert.Equal(3,Value(helper,seat));Assert.Equal(0,Value(helper,1-seat));
        Assert.DoesNotContain(helper.Fighter(seat).RecognitionState.Buffer,x=>x.Match.CommandId=="object");
        var saved=BattleCheckpoint.Read(BattleCheckpoint.Write(helper));
        var used=Tick(sim,helper,seat);
        Assert.Equal("latched",used.Fighter(seat).MoveId);Assert.Equal(2,Value(used,seat));
        Assert.Equal(BattleCheckpoint.Write(used),BattleCheckpoint.Write(Tick(Sim(),saved,seat)));
        Assert.DoesNotContain(used.Fighter(seat).RecognitionState.Buffer,x=>x.Match.CommandId=="object");

        var direct=Tick(sim,cross,seat,Direction(sign)|InputBits.LightPunch);
        Assert.Equal("direct",direct.Fighter(seat).MoveId);Assert.Equal(0,Value(direct,seat));
    }

    [Theory]
    [InlineData(0,1)] [InlineData(1,-1)]
    public void ObjectLatchCannotOverrideEligibilityPriorityOwnerOrExpiry(int seat,int sign)
    {
        var sim=Sim(last:2);var cross=Cross(sim,seat,sign);
        var armed=Tick(sim,cross,seat,Direction(-sign)|InputBits.LightPunch);
        Assert.Equal(3,Value(armed,seat));
        Assert.Equal("busy",Tick(sim,armed,seat).Fighter(seat).MoveId);
        var longWindow=Sim();cross=Cross(longWindow,seat,sign);
        armed=Tick(longWindow,cross,seat,Direction(-sign)|InputBits.LightPunch);
        Assert.Equal("competition",Tick(longWindow,armed,seat,InputBits.HeavyKick).Fighter(seat).MoveId);
        var expire=Sim(first:6);cross=Cross(expire,seat,sign);
        armed=Tick(expire,cross,seat,Direction(-sign)|InputBits.LightPunch);
        for(int age=2;age>=0;age--){armed=Tick(expire,armed,seat);Assert.Equal(age,Value(armed,seat));}
        Assert.Equal("busy",Tick(expire,armed,seat).Fighter(seat).MoveId);
        var noProvider=Sim(both:false);
        cross=Cross(noProvider,0,1);
        armed=Tick(noProvider,cross,0,InputBits.Left|InputBits.LightPunch);
        Assert.Equal("busy",Tick(noProvider,armed,0).Fighter(0).MoveId);
    }

    [Theory]
    [InlineData(SourceObjectPause.Hitstop)] [InlineData(SourceObjectPause.Scripted)]
    [InlineData(SourceObjectPause.Super)]
    public void PauseClockNeverManufacturesAPhysicalEdgeOnThaw(SourceObjectPause mode)
    {
        var enabled=Sim(advance:mode,sample:mode);var disabled=Sim();
        var physical=InputBits.Right|InputBits.LightPunch;
        var noEdge=InputBits.Right;
        BattleState Pause(BattleState s)=>new(s.Frame,
            [s.Fighter(0) with {HitstopRemainingFrames=mode==SourceObjectPause.Hitstop?1:0},s.Fighter(1)],
            s.StateVersion, scriptedPause:mode==SourceObjectPause.Scripted ? new(1,0,true):default,
            superPause:mode==SourceObjectPause.Super ? new(0,1,0):default,sourceObjects:s.SourceObjects);
        var e=Tick(enabled,Tick(enabled,BattleState.CreateDefault(),0),0,noEdge);
        var d=Tick(disabled,Tick(disabled,BattleState.CreateDefault(),0),0,noEdge);
        int other=Obj(e,1).StateTicks;
        e=Tick(enabled,Pause(e),0,physical);d=Tick(disabled,Pause(d),0,physical);
        Assert.Equal(3,Value(e,0));Assert.Equal(0,Value(d,0));
        Assert.Equal(other+1,Obj(e,1).StateTicks);
        e=Tick(enabled,e,0,physical);d=Tick(disabled,d,0,physical);
        Assert.Equal(2,Value(e,0));Assert.Equal(0,Value(d,0));
    }
    [Theory]
    [InlineData(0,1)] [InlineData(1,-1)]
    public void ActualMaxEarlyReturnKeepsObjectProfilesIndependent(int seat,int sign)
    {
        var enabled=Sim(advance:SourceObjectPause.MaxActivation,sample:SourceObjectPause.MaxActivation);
        var disabled=Sim();
        var start=BattleState.CreateDefault();
        var roots=start.Fighters.Select(f=>f with {Power=2000}).ToArray();
        start=new BattleState(0,roots,start.StateVersion,roundTimerRemainingFrames:100);
        var e=Tick(enabled,start,seat);var d=Tick(disabled,start,seat);
        var mark=Direction(sign)|InputBits.LightPunch;
        var burst=InputBits.LightKick|InputBits.HeavyKick;
        e=Tick(enabled,e,seat,mark,burst);d=Tick(disabled,d,seat,mark,burst);
        Assert.Equal("burst",e.Fighter(1-seat).MoveId);Assert.Equal("burst",d.Fighter(1-seat).MoveId);
        Assert.Equal(99,e.RoundTimerRemainingFrames);
        Assert.Equal(3,Value(e,seat));Assert.Equal(0,Value(d,seat));
        for(int i=0;i<6;i++){e=Tick(enabled,e,seat,mark);d=Tick(disabled,d,seat,mark);}
        Assert.Equal(0,Value(e,seat));Assert.Equal(0,Value(d,seat));
    }
    [Fact]
    public void TheClockMayDecayWithoutSamplingAndOtherSeatKeepsItsOwnBaseline()
    {
        var sim=Sim(advance:SourceObjectPause.Scripted);
        var s=Tick(sim,BattleState.CreateDefault(),0);
        s=Tick(sim,s,0,InputBits.Right|InputBits.LightPunch,InputBits.Left|InputBits.LightPunch);
        Assert.Equal(3,Value(s,0));Assert.Equal(3,Value(s,1));
        var pause=new BattleState(s.Frame,s.Fighters,s.StateVersion,
            scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
        s=Tick(sim,pause,0,0,InputBits.Left|InputBits.LightPunch);
        Assert.Equal(2,Value(s,0));Assert.Equal(2,Value(s,1));
        pause=new BattleState(s.Frame,s.Fighters,s.StateVersion,
            scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
        s=Tick(sim,pause,0,InputBits.Right|InputBits.LightPunch);
        Assert.Equal(1,Value(s,0));Assert.Equal(1,Value(s,1));
        s=Tick(sim,s,0,InputBits.Right|InputBits.LightPunch);
        Assert.Equal(0,Value(s,0));Assert.Equal(0,Value(s,1));
    }

    [Fact]
    public void ObjectInputCheckpointRejectsMissingInputRecordAndFutureEdge()
    {
        var s=Tick(Sim(),BattleState.CreateDefault(),0);
        var json=System.Text.Json.Nodes.JsonNode.Parse(BattleCheckpoint.Write(s))!;
        Assert.Equal(3,(int)json["Format"]!);
        Assert.Equal(32,(int)json["StateVersion"]!);
        json["SourceObjects"]!["Instances"]![0]!["Input"]!["LastLatchFrame"]=s.Frame;
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(json)));
        json=System.Text.Json.Nodes.JsonNode.Parse(BattleCheckpoint.Write(s))!;
        json["SourceObjects"]!["Instances"]![0]!.AsObject().Remove("Input");
        var restored=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(json));
        Assert.Throws<ArgumentException>(()=>Tick(Sim(),restored,0));
    }

    [Fact]
    public void RepeatedSourceSlotOrRepeatedRouteCannotChooseAnArbitraryInstance()
    {
        var fighter=Fighter();
        var profile=new SourceObjectInputProfile(InputBits.LightPunch,"var(0)");
        var def=new SourceObjectDefinition("latch",711,Latch(),profile);
        var both = new[] {SourceObjectSpawnRule.OnRoundStart(0,"latch"),SourceObjectSpawnRule.OnRoundStart(0,"latch")};
        Assert.Throws<ArgumentException>(()=>new SourceObjectPlan([def],both,commandRoutes:[
            new(0,711,"var(0)","object"),new(0,712,"var(0)","object")]));
        var distinct=new SourceObjectDefinition("other",712,Latch(),profile);
        Assert.Throws<ArgumentException>(()=>new SourceObjectPlan([def,distinct],both,commandRoutes:[
            new(0,711,"var(0)","object"),new(0,712,"var(0)","object")]));
        var plan=new SourceObjectPlan([def],both,commandRoutes:[new(0,711,"var(0)","object")]);
        var sim=new BattleSimulation(new FightRoster(fighter,fighter),sourceObjects:plan);
        var s=Tick(sim,BattleState.CreateDefault(),0,InputBits.HeavyPunch);
        s=Tick(sim,s,0,InputBits.Right|InputBits.LightPunch);
        Assert.Equal(SourceObjectReadKind.Ambiguous,s.SourceObjects!.ReadUnique(0,711,"var(0)").Kind);
        Assert.All(s.SourceObjects.Instances, h=>Assert.Equal(3,h.Execution.Variables["var(0)"]));
        Assert.Equal("busy",Tick(sim,s,0).Fighter(0).MoveId);
    }
}
