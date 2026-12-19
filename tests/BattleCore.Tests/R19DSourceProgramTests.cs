using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Presentation;

namespace NewKOF.BattleCore.Tests;

public sealed class R19DSourceProgramTests
{
    private static JsonObject Number(int value) => new() { ["kind"]="number", ["value"]=value.ToString(), ["args"]=new JsonArray() };
    private static JsonObject Symbol(string value) => new() { ["kind"]="symbol",["value"]=value,["args"]=new JsonArray() };
    private static JsonObject Compare(string key,int value) => new() { ["kind"]="binary",["value"]="=",["args"]=new JsonArray(Symbol(key),Number(value)) };
    private static JsonObject Controller(string kind,JsonObject condition,int persistent,bool paused,JsonObject values) =>
        new() { ["kind"]=kind,["condition"]=condition,["persistent"]=persistent,["ignoreHitPause"]=paused,["values"]=values };
    private static JsonObject Document(int condition)
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var doc=JsonNode.Parse(File.ReadAllText(Path.Combine(root,"tests/fixtures/generic-import/generated/fighter.json")))!.AsObject();
        var move=doc["moves"]![0]!;
        var owners=new JsonArray();
        foreach(var attack in move["attacks"]!.AsArray()) owners.Add(0);
        move["sourceProgram"]=new JsonObject {
            ["format"]=1,["state"]=73,["animation"]=200,
            ["frameStarts"]=new JsonArray(0,3,5),["initialMoveType"]="A",["initialStateType"]="S",
            ["initialVariables"]=new JsonObject { ["var(0)"]=0 },["attackOwners"]=owners,
            ["controllers"]=new JsonArray(new JsonObject { ["kind"]="hitdef",["condition"]=Number(condition),
                ["persistent"]=0,["ignoreHitPause"]=false,["values"]=new JsonObject() }) };
        return doc;
    }

    [Theory]
    [InlineData(0,1000)] [InlineData(1,942)]
    public void NativeDamageRequiresActualHitDefExecution(int condition,int health)
    {
        var fighter=FighterDataLoader.LoadDocument(Document(condition).ToJsonString(),"owned-source").Definition;
        var sim=new BattleSimulation(new FightRoster(fighter,fighter));
        var state=new BattleState(0,[FighterState.Create(0,1000,-24,Facing.Right),FighterState.Create(1,1000,24,Facing.Left)],BattleState.CurrentStateVersion);
        void Step(InputBits bits) => state=sim.Step(state,new FrameInput(state.Frame,bits,0)).State;
        Step(InputBits.Down);Step(InputBits.Down|InputBits.Right);Step(InputBits.Right|InputBits.LightPunch);
        for(int i=0;i<25;i++)Step(0);
        Assert.Equal(health,state.Fighter(1).Health);
        Assert.Null(state.Fighter(0).MoveId);
        var replay=new BattleState(0,[FighterState.Create(0,1000,-24,Facing.Right),FighterState.Create(1,1000,24,Facing.Left)],BattleState.CurrentStateVersion);
        InputBits[] inputs=[InputBits.Down,InputBits.Down|InputBits.Right,InputBits.Right|InputBits.LightPunch,..Enumerable.Repeat(InputBits.None,25)];
        foreach(var bits in inputs)replay=sim.Step(replay,new FrameInput(replay.Frame,bits,0)).State;
        Assert.Equal(state.Fighter(0),replay.Fighter(0));
        Assert.Equal(state.Fighter(1),replay.Fighter(1));
    }

    [Fact]
    public void EditorViewRetainsExecutableDataAndRejectsUnsupportedExpressions()
    {
        var json=Document(1);
        var view=FighterAuthoring.Load(json.ToJsonString(),"owned-editor");
        Assert.True(view.Ok);
        Assert.NotNull(JsonNode.Parse(view.View!.ToJson())!["moves"]![0]!["sourceProgram"]);
        json["moves"]![0]!["sourceProgram"]!["controllers"]![0]!["condition"]=Symbol("unimplemented_runtime_value");
        Assert.False(FighterAuthoring.Load(json.ToJsonString(),"unknown-expression").Ok);
    }

    [Fact]
    public void SourceSoundOnlyFollowsAnExecutedControllerInTheCurrentInstance()
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var binding=JsonNode.Parse(File.ReadAllText(Path.Combine(root,"tests/fixtures/generic-import/generated/binding.json")))!;
        binding["moveSounds"]=new JsonObject { ["ImportedFixtureState200"]=new JsonArray(new JsonObject {
            ["tick"]=0,["sound"]="res://data/test.wav",["original"]="0,0",["sourceController"]=0 }) };
        var cue=Assert.Single(SpriteBinding.Parse(binding.ToJsonString(),"imported-fixture").SoundsFor("ImportedFixtureState200"));
        var method=cue.GetType().GetMethod("ExecutedTick");
        Assert.NotNull(method);
        var fighter=FighterState.Create(0,1000,-24,Facing.Right);
        Assert.Null(method!.Invoke(cue,[fighter]));
    }

    [Fact]
    public void SourceStatePromotesSnapshotVersionAndCannotBeWrittenAsLegacyState()
    {
        var fighter=FighterDataLoader.LoadDocument(Document(1).ToJsonString(),"snapshot").Definition;
        var sim=new BattleSimulation(new FightRoster(fighter,fighter));
        var state=new BattleState(0,[FighterState.Create(0,1000,-24,Facing.Right),FighterState.Create(1,1000,24,Facing.Left)],29);
        foreach(var bits in new[]{InputBits.Down,InputBits.Down|InputBits.Right,InputBits.Right|InputBits.LightPunch})
            state=sim.Step(state,new FrameInput(state.Frame,bits,0)).State;
        Assert.Equal(30,state.StateVersion);
        Assert.Throws<ArgumentException>(()=>new BattleState(state.Frame,state.Fighters,29));
    }

    [Fact]
    public void ConstructedSourceSnapshotOwnsItsVariableAndControllerCollections()
    {
        var values=new Dictionary<string,int> { ["var(0)"]=1 };int[] ticks=[0];
        var source=new SourceActionState("test",0,values,ticks,0,"A","S");
        values["var(0)"]=99;ticks[0]=99;
        Assert.Equal(1,source.Variables["var(0)"]);Assert.Equal(0,source.FiredTicks[0]);
    }

    [Fact]
    public void InvalidSourceSnapshotCannotIndexAnAbsentControllerRecord()
    {
        var actor=FighterState.Create(0,1000,-24,Facing.Right) with {
            LogicState=FighterLogicState.Startup,MoveId="test",MoveStartedFrame=0,PhaseRemainingFrames=1,
            SourceAction=new SourceActionState("test",0,new Dictionary<string,int>(),[],0,"A","S") };
        Assert.Throws<ArgumentException>(()=>new BattleState(0,[actor,FighterState.Create(1,1000,24,Facing.Left)],30));
    }

    [Fact]
    public void LastSourceTickWritesExecuteBeforeNativeTerminalCleanup()
    {
        var doc=Document(0);var program=doc["moves"]![0]!["sourceProgram"]!;
        program["controllers"]!.AsArray().Add(Controller("varset",Compare("animtime",0),0,false,new JsonObject { ["var(0)"]=Number(77) }));
        var fighter=FighterDataLoader.LoadDocument(doc.ToJsonString(),"terminal-write").Definition;
        var sim=new BattleSimulation(new FightRoster(fighter,fighter));
        var state=new BattleState(0,[FighterState.Create(0,1000,-24,Facing.Right),FighterState.Create(1,1000,24,Facing.Left)],30);
        foreach(var bits in new[]{InputBits.Down,InputBits.Down|InputBits.Right,InputBits.Right|InputBits.LightPunch})
            state=sim.Step(state,new FrameInput(state.Frame,bits,0)).State;
        for(int i=0;i<15;i++)state=sim.Step(state,new FrameInput(state.Frame,0,0)).State;
        Assert.Equal(77,state.Fighter(0).SourceAction!.Variables["var(0)"]);
        Assert.Null(state.Fighter(0).SourceAction!.MoveId);
    }

    [Theory] [InlineData("time","/")] [InlineData("movetype","+")] [InlineData("time","+")]
    public void LoaderRejectsUnsafeArithmeticBeforeSimulation(string symbol,string operation)
    {
        var doc=Document(1);
        doc["moves"]![0]!["sourceProgram"]!["controllers"]![0]!["condition"]=new JsonObject {
            ["kind"]="binary",["value"]=operation,["args"]=operation=="/" ? new JsonArray(Number(1),Symbol(symbol)) : new JsonArray(Symbol(symbol),Number(symbol=="time"?int.MaxValue:1)) };
        Assert.False(FighterAuthoring.Load(doc.ToJsonString(),"bad-typed-program").Ok);
    }

    [Fact]
    public void OpponentMoveTypeIgnoresARecordFromAnEndedInstance()
    {
        var doc=Document(1);var p=doc["moves"]![0]!["sourceProgram"]!;
        p["controllers"]!.AsArray().Add(Controller("varset",new JsonObject { ["kind"]="binary",["value"]="=",
            ["args"]=new JsonArray(Symbol("p2movetype"),new JsonObject { ["kind"]="string",["value"]="A",["args"]=new JsonArray() }) },
            0,false,new JsonObject { ["var(0)"]=Number(5) }));
        using var json=System.Text.Json.JsonDocument.Parse(p.ToJsonString());
        var program=SourceControllerProgram.Parse(json.RootElement,doc["moves"]![0]!["attacks"]!.AsArray().Count,9);
        var actor=FighterState.Create(0,1000,-24,Facing.Right) with { MoveId="new",MoveStartedFrame=50,LogicState=FighterLogicState.Startup };
        var target=FighterState.Create(1,1000,24,Facing.Left) with { MoveId="other",MoveStartedFrame=50,LogicState=FighterLogicState.Startup,
            SourceAction=new SourceActionState(null,0,new Dictionary<string,int>(),[-1],-1,"I","S") };
        Assert.Equal(5,program.Advance(actor,target,false).SourceAction!.Variables["var(0)"]);
    }

    [Fact]
    public void SourceIdleMoveTypeDoesNotReceiveCounterDamageDuringNativeActivePhase()
    {
        var inactive=Document(1);inactive["moves"]![0]!["sourceProgram"]!["initialMoveType"]="I";
        var incoming=Document(1);incoming["moves"]![0]!.AsObject().Remove("sourceProgram");
        foreach(var attack in incoming["moves"]![0]!["attacks"]!.AsArray()) {
            attack!["damage"]=10;attack["counterDamage"]=99;
            attack["halfWidth"]=new JsonObject { ["numerator"]=80,["denominator"]=1 };
        }
        var actor=FighterDataLoader.LoadDocument(inactive.ToJsonString(),"inactive").Definition;
        var opponent=FighterDataLoader.LoadDocument(incoming.ToJsonString(),"incoming").Definition;
        var sim=new BattleSimulation(new FightRoster(actor,opponent));
        var state=new BattleState(0,[FighterState.Create(0,1000,-24,Facing.Right),FighterState.Create(1,1000,24,Facing.Left)],BattleState.CurrentStateVersion);
        foreach(var bits in new[]{(InputBits.Down,InputBits.Down),(InputBits.Down|InputBits.Right,InputBits.Down|InputBits.Left),
            (InputBits.Right|InputBits.LightPunch,InputBits.Left|InputBits.LightPunch)})
            state=sim.Step(state,new FrameInput(state.Frame,bits.Item1,bits.Item2)).State;
        bool contact=false;
        for(int i=0;i<15;i++) {
            state=sim.Step(state,new FrameInput(state.Frame,0,0)).State;
            if(state.Fighter(0).Health<1000 && !contact) {
                contact=true;
                Assert.Null(state.Fighter(0).SourceAction!.MoveId);
                Assert.Equal(-1,state.Fighter(0).SourceAction!.ActiveHitDef);
            }
        }
        Assert.Equal(990,state.Fighter(0).Health);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void ControllerOrderAndPauseWritesUseIndependentImmutableActorState(int seat)
    {
        var doc=Document(1);var program=doc["moves"]![0]!["sourceProgram"]!;
        program["initialVariables"]=new JsonObject { ["var(0)"]=0,["var(1)"]=0,["var(2)"]=0 };
        program["attackOwners"]=new JsonArray(Enumerable.Repeat(1,doc["moves"]![0]!["attacks"]!.AsArray().Count).Select(x=>JsonValue.Create(x)).ToArray());
        program["controllers"]=new JsonArray(
            Controller("varset",Number(1),0,false,new JsonObject { ["var(0)"]=Number(1) }),
            Controller("hitdef",Compare("var(0)",1),0,false,new JsonObject()),
            Controller("varadd",Compare("movehit",1),0,true,new JsonObject { ["var(1)"]=Number(1) }),
            Controller("varadd",Compare("movehit",1),1,true,new JsonObject { ["var(2)"]=Number(1) }));
        var fighter=FighterDataLoader.LoadDocument(doc.ToJsonString(),"owned-order").Definition;
        var sim=new BattleSimulation(new FightRoster(fighter,fighter));
        var initial=new BattleState(0,[FighterState.Create(0,1000,-24,Facing.Right),FighterState.Create(1,1000,24,Facing.Left)],BattleState.CurrentStateVersion);
        var state=initial;var forward=seat==0?InputBits.Right:InputBits.Left;
        void Step(InputBits bits) => state=sim.Step(state,new FrameInput(state.Frame,seat==0?bits:0,seat==1?bits:0)).State;
        Step(InputBits.Down);Step(InputBits.Down|forward);Step(forward|InputBits.LightPunch);
        var first=state;
        for(int i=0;i<25;i++)Step(0);
        var source=System.Text.Json.JsonSerializer.SerializeToNode(state.Fighter(seat))!["SourceAction"]!;
        Assert.NotNull(source);
        Assert.Equal(1,source["Variables"]!["var(1)"]!.GetValue<int>());
        Assert.True(source["Variables"]!["var(2)"]!.GetValue<int>()>=2);
        Assert.Equal(942,state.Fighter(1-seat).Health);
        Assert.Null(System.Text.Json.JsonSerializer.SerializeToNode(state.Fighter(1-seat))!["SourceAction"]);
        Assert.Null(System.Text.Json.JsonSerializer.SerializeToNode(initial.Fighter(seat))!["SourceAction"]);
        Assert.Equal(0,System.Text.Json.JsonSerializer.SerializeToNode(first.Fighter(seat))!["SourceAction"]!["Variables"]!["var(1)"]!.GetValue<int>());
    }
}
