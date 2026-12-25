using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19E0HeldDirectionTests
{
    private static string Document => File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
        "../../../../../tests/fixtures/combat-import/generated/owned-d/fighter.json"));

    // Observe the four output bits independently in a source program, using the recognizer's
    // real sample for each frame; changing Facing must not require releasing/repressing.
    [Theory]
    [InlineData(InputBits.Right | InputBits.Up, 5)]
    [InlineData(InputBits.Right | InputBits.Down, 9)]
    [InlineData(InputBits.Left | InputBits.Up, 6)]
    [InlineData(InputBits.Left | InputBits.Down, 10)]
    public void DiagonalSatisfiesBothAxesAndIsResampledAfterSideSwitch(InputBits held, int expectedFacingRight)
    {
        var root = JsonNode.Parse(Document)!;
        var doc = root["moves"]![0]!["sourceProgram"]!;
        var vars = doc["initialVariables"]!.AsObject();
        var controllers = doc["controllers"]!.AsArray();
        controllers.Clear();
        var names = new[]{"holdfwd","holdback","holdup","holddown"};
        for (int i = 0; i < names.Length; i++) {
            string variable = $"var({i})";
            vars[variable] = 0;
            controllers.Add(new JsonObject {
                ["kind"]="varset", ["persistent"]=1, ["ignoreHitPause"]=false,
                ["condition"]=new JsonObject { ["kind"]="number", ["value"]="1", ["args"]=new JsonArray() },
                ["values"]=new JsonObject { [variable]=new JsonObject {
                    ["kind"]="command", ["value"]=names[i], ["args"]=new JsonArray() } } });
        }
        var move = FighterDataLoader.LoadDocument(root.ToJsonString(), "direction probe").Definition.Moves.Single();
        for(int seat=0;seat<2;seat++) {
            var actor = FighterState.Create(seat,1000,-100,Facing.Right) with { MoveStartedFrame=0, MoveId=move.MoveId };
            var opponent = FighterState.Create(1-seat,1000,100,Facing.Left);
            for(int tick=0; tick<2; tick++) {
                var facing = tick == 0 ? Facing.Right : Facing.Left;
                var sampled = actor.RecognitionState.Advance(held, facing, tick, seat, []);
                actor = move.SourceProgram!.Advance(actor with {
                    Facing=facing, Recognition=sampled, MoveElapsedFrames=tick },opponent,false);
                int mask = Enumerable.Range(0,4).Sum(i=> actor.SourceAction!.Variables[$"var({i})"] << i);
                int expected = tick==0 ? expectedFacingRight :
                    (expectedFacingRight & 12) | (expectedFacingRight & 1) << 1 | (expectedFacingRight & 2) >> 1;
                Assert.Equal(expected, mask);
            }
        }
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void LoopUsesPerformersOwnDirectionAndReleasesWhenTheyLetGo(int seat)
    {
        var def = FighterDataLoader.LoadDocument(Document, "owned-d").Definition;
        var sim = new BattleSimulation(new FightRoster(def,def));
        var state = new BattleState(0, [FighterState.Create(0,1000,-300,Facing.Right),
            FighterState.Create(1,1000,300,Facing.Left)], BattleState.CurrentStateVersion);
        var forward = seat==0 ? InputBits.Right : InputBits.Left;
        for(int tick=0;tick<32;tick++) {
            var input = tick==0 ? InputBits.LightPunch : tick<30 ? forward : InputBits.None;
            state = sim.Step(state,new FrameInput(state.Frame,seat==0?input:0,seat==1?input:0)).State;
            if (tick is >=10 and <30) Assert.Equal(def.Moves.Single().MoveId, state.Fighter(seat).MoveId);
        }
        Assert.Null(state.Fighter(seat).MoveId);
        Assert.Equal(FighterLogicState.Standing,state.Fighter(seat).LogicState);
    }
}
