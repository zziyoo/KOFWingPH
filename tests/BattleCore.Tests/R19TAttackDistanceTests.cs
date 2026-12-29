using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19TAttackDistanceTests
{
    static JsonObject N(int n)=>new(){["kind"]="number",["value"]=n.ToString(),["args"]=new JsonArray()};
    static JsonObject S(string s)=>new(){["kind"]="symbol",["value"]=s,["args"]=new JsonArray()};
    static JsonObject Eq(string s,int n)=>new(){["kind"]="binary",["value"]="=",["args"]=new JsonArray(S(s),N(n))};
    static JsonObject C(string kind,JsonObject cond,JsonObject values,int persistence=1,bool pause=false)=>
        new(){["kind"]=kind,["condition"]=cond,["values"]=values,["persistent"]=persistence,["ignoreHitPause"]=pause};

    static JsonObject Doc(bool zero=true, bool anim=false)
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var doc=JsonNode.Parse(File.ReadAllText(Path.Combine(root,"tests/fixtures/generic-import/generated/fighter.json")))!.AsObject();
        doc["forwardGuardDistance"]=new JsonObject{["numerator"]=160,["denominator"]=1};
        var move=doc["moves"]![0]!;
        move["guardThreatFrames"]=9;
        JsonArray owners=new();
        foreach(var a in move["attacks"]!.AsArray())owners.Add(0);
        JsonArray controllers=new(C("hitdef",N(1),new JsonObject(),0));
        if(zero)controllers.Add(C("attackdist",anim?Eq("animelemtime(2)",0):Eq("time",3),new JsonObject{["value"]=N(0)},0));
        move["sourceProgram"]=new JsonObject{
            ["format"]=1,["state"]=73,["animation"]=200,["frameStarts"]=new JsonArray(0,3,5),
            ["initialMoveType"]="A",["initialStateType"]="S",["initialVariables"]=new JsonObject(),
            ["attackOwners"]=owners,["controllers"]=controllers};
        return doc;
    }

    [Theory]
    [InlineData(false,false)] [InlineData(true,true)]
    public void RootActualWriteSuppressesOnlyItsOwnCommittedProximityUntilReentry(bool mirrored,bool anim)
    {
        var f=FighterDataLoader.Load(Doc(anim:anim).ToJsonString());
        var target=new FighterDefinition("Target",[],[]);
        var sim=new BattleSimulation(new FightRoster(f,target));
        int sign=mirrored?-1:1;
        Facing facing=mirrored?Facing.Left:Facing.Right;
        InputBits front=mirrored?InputBits.Left:InputBits.Right,back=front;
        var state=new BattleState(0,[FighterState.Create(0,1000,-60*sign,facing),FighterState.Create(1,1000,60*sign,mirrored?Facing.Right:Facing.Left)],BattleState.CurrentStateVersion);
        BattleState Step(InputBits one, InputBits two=0){
            var input=new FrameInput(state.Frame,one,two);
            var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            state=sim.Step(state,input).State;
            Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(sim.Step(restored,input).State));
            return state;
        }
        void Start(){Step(InputBits.Down);Step(InputBits.Down|front);Step(front|InputBits.LightPunch);}
        Start();
        Assert.Equal(0,state.Fighter(0).MoveElapsedFrames);
        var held=state.Fighter(1).PositionX;
        Assert.True(GuardThreat.FromMove(held,state.Fighter(0),f));
        var before=state;
        Step(0,back);
        Assert.Equal(held,state.Fighter(1).PositionX);
        Assert.True(AnimationResolver.ResolveGuardStance(before.Fighter(1),state.Fighter(1),state.Fighter(0),f,f.ForwardGuardDistance,[]));
        Step(0,back);Step(0,back);
        Assert.Equal(3,state.Fighter(0).MoveElapsedFrames);
        Assert.Equal(3,state.Fighter(0).SourceAction!.FiredTicks[1]);
        Assert.Equal(held,state.Fighter(1).PositionX);
        Assert.False(GuardThreat.FromMove(held,state.Fighter(0),f));
        before=state;Step(0,back);
        Assert.Equal(held+sign*target.Movement.WalkBackwardSpeed,state.Fighter(1).PositionX);
        Assert.False(AnimationResolver.ResolveGuardStance(before.Fighter(1),state.Fighter(1),state.Fighter(0),f,f.ForwardGuardDistance,[]));
        Assert.Equal(3,state.Fighter(0).SourceAction!.FiredTicks[1]);
        Assert.False(GuardThreat.FromMove(state.Fighter(1).PositionX,state.Fighter(0),f));
        while(state.Fighter(0).IsInMove)Step(0);
        Start();
        Assert.Equal(-1,state.Fighter(0).SourceAction!.FiredTicks[1]);
        Assert.True(GuardThreat.FromMove(state.Fighter(1).PositionX,state.Fighter(0),f));
    }

    [Fact]
    public void ZeroAttackDistanceDoesNotDeleteHitDefOrAlterDamage()
    {
        int Run(bool zero){
            var f=FighterDataLoader.Load(Doc(zero).ToJsonString());
            var sim=new BattleSimulation(new FightRoster(f,f));
            var state=new BattleState(0,[FighterState.Create(0,1000,-24,Facing.Right),FighterState.Create(1,1000,24,Facing.Left)],BattleState.CurrentStateVersion);
            foreach(var bit in (InputBits[])[InputBits.Down,InputBits.Down|InputBits.Right,InputBits.Right|InputBits.LightPunch,..Enumerable.Repeat(InputBits.None,25)])
                state=sim.Step(state,new FrameInput(state.Frame,bit,0)).State;
            return state.Fighter(1).Health;
        }
        Assert.Equal(942,Run(false));
        Assert.Equal(Run(false),Run(true));
    }

    [Fact]
    public void RawGeneratedControllerRunsAfterRootHitstopAndLeavesOtherThreatsAlone()
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var f=FighterDataLoader.Load(File.ReadAllText(Path.Combine(root,"tests/fixtures/r19t-attack-distance/fighter.json")));
        var target=new FighterDefinition("Target",[],[]);
        var sim=new BattleSimulation(new FightRoster(f,target));
        var s=new BattleState(0,[FighterState.Create(0,1000,-60,Facing.Right),FighterState.Create(1,1000,60,Facing.Left)],BattleState.CurrentStateVersion);
        s=sim.Step(s,new FrameInput(0,InputBits.LightPunch,0)).State;
        Assert.Equal(0,s.Fighter(0).MoveElapsedFrames);
        Assert.True(GuardThreat.FromMove(s.Fighter(1).PositionX,s.Fighter(0),f));
        // An ordinary root freeze before the controller's tick cannot advance the action.
        var frozen=new BattleState(s.Frame,[s.Fighter(0) with {HitstopRemainingFrames=2},s.Fighter(1)],s.StateVersion);
        for(int i=0;i<2;i++){
            frozen=sim.Step(frozen,new FrameInput(frozen.Frame,0,InputBits.Right)).State;
            Assert.Equal(0,frozen.Fighter(0).MoveElapsedFrames);
            Assert.Equal(-1,frozen.Fighter(0).SourceAction!.FiredTicks[2]);
            Assert.True(GuardThreat.FromMove(frozen.Fighter(1).PositionX,frozen.Fighter(0),f));
        }
        var a=frozen;var b=BattleCheckpoint.Read(BattleCheckpoint.Write(frozen));
        for(int t=0;t<2;t++){
            var input=new FrameInput(a.Frame,0,InputBits.Right);
            a=sim.Step(a,input).State;b=sim.Step(b,input).State;
            Assert.Equal(BattleCheckpoint.Write(a),BattleCheckpoint.Write(b));
        }
        Assert.Equal(2,a.Fighter(0).SourceAction!.FiredTicks[2]);
        Assert.False(GuardThreat.FromMove(a.Fighter(1).PositionX,a.Fighter(0),f));
        // An unrelated retained projectile with its own explicit threat stays active.
        var attack=new AttackDefinition(0,0,1,1);
        var entityDef=new ProjectileDefinition("Other",attack,1,lifetimeFrames:25,
            timeline:new ProjectileTimeline(11,[new ProjectileHitSpan(1,2,new FixedRect(0,1,0,1),attack)],guardThreatFrames:13));
        var entity=new ProjectileState(1,0,"Other",a.Fighter(0).MoveId!,0,0,1,0,25,Facing.Right);
        Assert.True(GuardThreat.FromProjectile(a.Fighter(1).PositionX,entity,entityDef,160));
    }

    [Theory]
    [InlineData("nonzero")] [InlineData("pause")] [InlineData("range")] [InlineData("window")] [InlineData("dynamic")] [InlineData("axes")]
    public void UnprovedRootGuardDistanceDeclarationsAreRejected(string change)
    {
        var d=Doc();var m=d["moves"]![0]!;var c=m["sourceProgram"]!["controllers"]![1]!;
        switch(change){
            case "nonzero":c["values"]!["value"]=N(1);break;
            case "pause":c["ignoreHitPause"]=true;break;
            case "range":d.Remove("forwardGuardDistance");break;
            case "window":m["guardThreatFrames"]=4;break;
            case "dynamic":c["condition"]=S("movecontact");break;
            case "axes":c["values"]!["height"]=N(0);break;
        }
        Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(d.ToJsonString()));
    }
}
