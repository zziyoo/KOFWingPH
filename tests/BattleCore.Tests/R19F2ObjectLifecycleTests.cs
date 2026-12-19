using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F2ObjectLifecycleTests
{
    static SourceControllerProgram Program(int state = 70, int total = 16, bool destroy = false)
    {
        string exit = destroy ? """
          ,{"kind":"terminal","ignoreHitPause":false,"persistent":0,"values":{},
            "condition":{"kind":"binary","value":"=","args":[{"kind":"symbol","value":"time","args":[]},{"kind":"number","value":"3","args":[]}]}}
        """ : "";
        var doc = JsonDocument.Parse($$$$"""
        {"format":1,"state":{{{{state}}}},"animation":80,"frameStarts":[0],"initialStateType":"S","initialMoveType":"I",
         "initialVariables":{"var(0)":0},"attackOwners":[],"controllers":[
           {"kind":"varadd","ignoreHitPause":false,"persistent":1,
            "condition":{"kind":"number","value":"1","args":[]},
            "values":{"var(0)":{"kind":"number","value":"1","args":[]}}}{{{{exit}}}}
         ]}
        """);
        return SourceControllerProgram.Parse(doc.RootElement,0,total);
    }

    static SourceObjectPlan Plan(int max=16, int budget=64) => new(
        [new("root", 711, Program(destroy:true)), new("leaf", 711, Program(state:71))],
        [SourceObjectSpawnRule.OnRoundStart(0,"root"), SourceObjectSpawnRule.OnRoundStart(1,"root"),
         SourceObjectSpawnRule.OnParentTick("root",1,"leaf")], maxObjects:max, controllerBudget:budget);

    static BattleState Step(BattleSimulation sim, BattleState s) => sim.Step(s,new FrameInput(s.Frame,0,0)).State;

    [Fact]
    public void SpawnIsVisibleAtCommitButDoesNotRunUntilNextFrame()
    {
        var sim = new BattleSimulation(sourceObjects: Plan());
        var start = BattleState.CreateDefault();
        var fresh = Step(sim,start);
        var domain = fresh.SourceObjects!;
        Assert.Null(start.SourceObjects);
        Assert.Equal(new[] {1,2},domain.Instances.Select(o=>o.InstanceId));
        Assert.Equal(new[] {0,1},domain.Instances.Select(o=>o.OwnerSeat));
        Assert.All(domain.Instances, item => {
            Assert.Null(item.ParentInstanceId);
            Assert.Equal(item.OwnerSeat, item.RootFighterId);
            Assert.Equal(0,item.StateTicks);
        });
        Assert.Equal(new SourceObjectRead(SourceObjectReadKind.Found,0),domain.ReadUnique(0,711,"var(0)"));
        Assert.Equal(SourceObjectReadKind.Uninitialized,domain.ReadUnique(0,711,"var(1)").Kind);
        Assert.Equal(SourceObjectReadKind.Missing,domain.ReadUnique(0,712,"var(0)").Kind);
        var next=Step(sim,fresh);
        Assert.Equal(4,next.SourceObjects!.Instances.Count);
        Assert.Equal(new int?[] {null,null,1,2},next.SourceObjects.Instances.Select(o=>o.ParentInstanceId));
        Assert.Equal(new[] {1,1,0,0},next.SourceObjects.Instances.Select(o=>o.StateTicks));
        Assert.Equal(new[] {1,1,0,0},next.SourceObjects.Instances.Select(o=>o.Execution.Variables["var(0)"]));
        Assert.Equal(SourceObjectReadKind.Ambiguous,next.SourceObjects.ReadUnique(0,711,"var(0)").Kind);
        Assert.Equal(0,domain.Instances[0].Execution.Variables["var(0)"]);
    }

    [Fact]
    public void DestructionCascadesAndReplayPreservesAllocatorAndExecution()
    {
        var first = new BattleSimulation(sourceObjects: Plan());
        var second = new BattleSimulation(sourceObjects: Plan());
        var s=Step(first,Step(first,BattleState.CreateDefault()));
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        Assert.Equal(5,restored.SourceObjects!.NextInstanceId);
        for(int i=0;i<5;i++) {
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
            s=Step(first,s);restored=Step(second,restored);
        }
        Assert.Empty(s.SourceObjects!.Instances);
        Assert.Equal(5,s.SourceObjects.NextInstanceId);
        var reset=Step(first,BattleState.CreateDefault());
        Assert.Equal(new[] {1,2},reset.SourceObjects!.Instances.Select(o=>o.InstanceId));
    }

    [Fact]
    public void ForeignObjectDoesNotProvideAnOwnersZero()
    {
        var single=new SourceObjectPlan([new("owner",5,Program())],[SourceObjectSpawnRule.OnRoundStart(1,"owner")]);
        var state=Step(new BattleSimulation(sourceObjects:single),BattleState.CreateDefault());
        Assert.Equal(SourceObjectReadKind.Foreign,state.SourceObjects!.ReadUnique(0,5,"var(0)").Kind);
        Assert.Equal(new SourceObjectRead(SourceObjectReadKind.Found,0),state.SourceObjects.ReadUnique(1,5,"var(0)"));
    }

    [Theory]
    [InlineData(3,64,"capacity")]
    [InlineData(16,1,"budget")]
    public void ObjectCapacityAndExecutionBudgetsRejectWithoutPartialCommit(int max,int budget,string expected)
    {
        var sim=new BattleSimulation(sourceObjects:Plan(max,budget));
        var start=Step(sim,BattleState.CreateDefault());
        byte[] before=BattleCheckpoint.Write(start);
        Assert.Contains(expected,Assert.Throws<InvalidOperationException>(()=>Step(sim,start)).Message);
        Assert.Equal(before,BattleCheckpoint.Write(start));
    }

    [Fact]
    public void MalformedAllocatorAndParentSnapshotsAreRejected()
    {
        var sim=new BattleSimulation(sourceObjects:Plan());
        var s=Step(sim,Step(sim,BattleState.CreateDefault()));
        var tree=JsonNode.Parse(BattleCheckpoint.Write(s))!;
        tree["SourceObjects"]!["NextInstanceId"]=4;
        Assert.ThrowsAny<ArgumentException>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)));
        tree=JsonNode.Parse(BattleCheckpoint.Write(s))!;
        tree["SourceObjects"]!["Instances"]![2]!["ParentInstanceId"]=2;
        Assert.ThrowsAny<ArgumentException>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)));
    }
    [Fact]
    public void PhysicalMoveCreatesLiteralObjectOnlyAtCommittedEntry()
    {
        var path = Path.Combine(AppContext.BaseDirectory,"../../../../../tests/fixtures/combat-import/generated/owned-c/fighter.json");
        var definition = FighterDataLoader.LoadDocument(File.ReadAllText(path),"object-root").Definition;
        var roster = new FightRoster(definition,definition);
        var rule = SourceObjectSpawnRule.OnRootMoveEntry(0,definition.Moves.First().MoveId,"lit");
        var plan = new SourceObjectPlan([new("lit",77,Program())],[rule]);
        var sim = new BattleSimulation(roster,sourceObjects: plan);
        var s=BattleState.CreateDefault();
        s=sim.Step(s,new FrameInput(s.Frame,InputBits.LightPunch,InputBits.None)).State;
        Assert.Equal(definition.Moves.First().MoveId,s.Fighter(0).MoveId);
        Assert.Equal(0,Assert.Single(s.SourceObjects!.Instances).StateTicks);
        s=Step(sim,s);
        Assert.Equal(1,Assert.Single(s.SourceObjects!.Instances).StateTicks);
        var badPlan = new SourceObjectPlan([new("lit",77,Program())],
            [SourceObjectSpawnRule.OnRootMoveEntry(0,"mystery-move","lit")]);
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(roster,sourceObjects:badPlan));
    }

    [Fact]
    public void CheckpointRejectsAChangedProgramWithSameShape()
    {
        var firstPlan = Plan();
        var otherPlan = new SourceObjectPlan(
            [new("root",711,Program(total:15,destroy:true)),new("leaf",711,Program(state:71))],
            [SourceObjectSpawnRule.OnRoundStart(0,"root"),SourceObjectSpawnRule.OnRoundStart(1,"root"),
             SourceObjectSpawnRule.OnParentTick("root",1,"leaf")],maxObjects:16,controllerBudget:64);
        var s=Step(new BattleSimulation(sourceObjects:firstPlan),BattleState.CreateDefault());
        s=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        Assert.Throws<ArgumentException>(()=>Step(new BattleSimulation(sourceObjects:otherPlan),s));
        Assert.Throws<ArgumentException>(()=>Step(new BattleSimulation(),s));
    }

    [Fact]
    public void HitstopPausesOneOwnerButWorldFreezeRetainsBothAndNoSpawn()
    {
        var sim=new BattleSimulation(sourceObjects:Plan());
        var s=Step(sim,BattleState.CreateDefault());
        var held=new BattleState(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
        var a=Step(sim,held);
        Assert.Same(s.SourceObjects,a.SourceObjects);
        var freeze=new BattleState(a.Frame,a.Fighters,a.StateVersion,superPause:new(1,2,1),sourceObjects:a.SourceObjects);
        var b=Step(sim,freeze);
        Assert.Same(s.SourceObjects,b.SourceObjects);
        var owner=new BattleState(b.Frame,[b.Fighter(0) with {HitstopRemainingFrames=1},b.Fighter(1)],b.StateVersion,sourceObjects:b.SourceObjects);
        var c=Step(sim,owner);
        Assert.Equal(new[] {0,1,0},c.SourceObjects!.Instances.Select(o=>o.StateTicks));
        Assert.Equal(new int?[] {null,null,2},c.SourceObjects.Instances.Select(o=>o.ParentInstanceId));
    }

    [Fact]
    public void TimeoutRetiresObjectsAndPreservesTheRoundAllocatorUntilReset()
    {
        var sim=new BattleSimulation(sourceObjects:Plan());
        var empty=BattleState.CreateDefault();
        var s=Step(sim,new BattleState(0,empty.Fighters,empty.StateVersion,roundTimerRemainingFrames:2));
        Assert.Equal(2,s.SourceObjects!.Instances.Count);
        var final=Step(sim,s);
        Assert.True(final.Round.IsFinished);
        Assert.Empty(final.SourceObjects!.Instances);
        Assert.Equal(3,final.SourceObjects.NextInstanceId);
        Assert.Same(final.SourceObjects,Step(sim,final).SourceObjects);
        var session=new BattleSession(BattleState.CreateDefault(),simulation:sim);
        Assert.Equal(1,session.Advance(1.0/60.0));
        var fresh=session.CurrentState;
        Assert.Equal(new[] {1,2},fresh.SourceObjects!.Instances.Select(o=>o.InstanceId));
    }

    [Fact]
    public void UnknownObjectDefinitionCannotBecomeAnImplicitZero()
    {
        Assert.Throws<ArgumentException>(()=>new SourceObjectPlan([new("declared",5,Program())],
            [SourceObjectSpawnRule.OnRoundStart(0,"absent")]));
    }
}
