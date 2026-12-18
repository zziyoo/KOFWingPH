using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19SupplementalReplayTests
{
    private const string Jab = "OwnedMultiState73", Double = "OwnedMultiState88",
        Run = "OwnedMultiState77", Pose = "OwnedMultiState164";
    private static JsonNode Read(string file) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../../", file)))!;

    public static IEnumerable<object[]> Scenarios() =>
        Read("tools/R19E/fixtures/owned-supplemental.json")["cases"]!.AsArray()
            .SelectMany(c => new[] { new object[] { c!["name"]!.GetValue<string>(), 0 }, new object[] { c!["name"]!.GetValue<string>(), 1 } });

    [Theory]
    [MemberData(nameof(Scenarios))]
    public void ReplayFromNeutralWithOnlyPhysicalInputs(string name, int seat)
    {
        var spec = Read("tools/R19E/fixtures/owned-supplemental.json");
        var fixture = Read("tests/fixtures/whole-import/generated/fighter.json");
        foreach(var field in spec["movementOverrides"]!.AsObject())
            fixture["movement"]![field.Key]=field.Value!.DeepClone();
        foreach (var change in spec["moveOverrides"]!.AsObject())
        {
            var move=fixture["moves"]!.AsArray().Single(m=>m!["moveId"]!.GetValue<string>()==change.Key)!;
            foreach(var field in change.Value!.AsObject()) move[field.Key]=field.Value!.DeepClone();
        }

        var c=spec["cases"]!.AsArray().Single(x=>x!["name"]!.GetValue<string>()==name)!;
        int distance=c["distance"]!.GetValue<int>();
        var def=FighterDataLoader.LoadDocument(fixture.ToJsonString(), "owned-supplemental").Definition;
        var simulation=new BattleSimulation(new FightRoster(def,def));
        var state=new BattleState(0,[FighterState.Create(0,1000,-distance,Facing.Right),
            FighterState.Create(1,1000,distance,Facing.Left)],BattleState.CurrentStateVersion);
        var schedule=c["events"]!.AsArray().Select(x=>x!.GetValue<string>().Split(':')).ToLookup(e=>int.Parse(e[0]));
        var states=new List<BattleState>{state};
        var bits=new InputBits[2];
        for(int t=0;t<80;t++)
        {
            foreach(var e in schedule[t])
            {
                int index=e[1]=="actor"?seat:1-seat;
                InputBits mask=e[3] switch {
                    "InitialForward"=>index==0?InputBits.Right:InputBits.Left,
                    "NewForward"=>index==0?InputBits.Left:InputBits.Right,
                    _=>Enum.Parse<InputBits>(e[3]) };
                if(e[2]=="down")bits[index]|=mask;
                else bits[index]&=~mask;
            }
            state=simulation.Step(state,new FrameInput(t,bits[0],bits[1])).State;
            states.Add(state);
        }
        var actor=states.Select(s=>s.Fighter(seat)).ToArray();
        var other=states.Select(s=>s.Fighter(1-seat)).ToArray();
        Assert.Null(actor[^1].MoveId);
        Assert.Equal(FighterLogicState.Standing, actor[^1].LogicState);
        if (name.StartsWith("reversal",StringComparison.Ordinal))
        {
            Assert.Contains(actor,f=>f.MoveId==Jab);
            Assert.Contains(other,f=>f.MoveId==Pose && f.MoveElapsedFrames==2);
            var confirmed=actor.Where(f=>f.ReversedStrike is not null).ToArray();
            if(name=="reversal-active")
            {
                Assert.Single(confirmed.Select(f=>f.ReversedStrike!.Value.Frame).Distinct());
                Assert.Equal(2,confirmed[0].ReversedStrike!.Value.MoveTick);
                Assert.Equal(4,confirmed[0].HitstopRemainingFrames);
                Assert.Equal(3,other[Array.FindIndex(actor,f=>f.ReversedStrike is not null)].HitstopRemainingFrames);
                Assert.Equal(1000, other[^1].Health);
            }
            else
            {
                Assert.Empty(confirmed);
                int hit=Array.FindIndex(other,f=>f.Health<1000);
                Assert.True(hit>0);
                Assert.Equal(Pose,other[hit-1].MoveId);
                Assert.True(other[hit-1].MoveElapsedFrames>=2);
                Assert.Equal(971,other[^1].Health);
            }
        }
        else if(name.StartsWith("cancel",StringComparison.Ordinal))
        {
            var direct=actor.Zip(actor.Skip(1)).Where(x=>x.First.MoveId==Jab && x.Second.MoveId==Double).ToArray();
            if(name=="cancel-hit")
            {
                var (before,after)=Assert.Single(direct);
                Assert.InRange(before.MoveElapsedFrames,5,6);Assert.Equal(0,after.MoveElapsedFrames);
                Assert.NotEqual(before.MoveStartedFrame,after.MoveStartedFrame);
                Assert.Equal(Double,after.SourceAction!.MoveId);
                Assert.Equal(-1,after.HitConfirmFrame);
                Assert.True(other[^1].Health<=971);
            }
            else
            {
                // A queued command may legitimately fire on the full-recovery boundary;
                // only crossing at ticks 5–6 without confirmation would be a cancel.
                Assert.All(direct,x=>Assert.Equal(8,x.First.MoveElapsedFrames));
                Assert.Contains(actor,f=>f.MoveId==Jab && f.MoveElapsedFrames==8);
                Assert.Equal(1000,other[^1].Health);
            }
        }
        else
        {
            Assert.Contains(actor,f=>f.IsAirborne);
            var run=actor.Where(f=>f.MoveId==Run).ToArray();
            Assert.NotEmpty(run);
            Assert.Equal(seat==0?Facing.Left:Facing.Right, run[0].Facing);
            Assert.True(seat==0?actor[39].PositionX>other[39].PositionX:actor[39].PositionX<other[39].PositionX);
            Assert.True(seat==0?run[^1].PositionX<run[0].PositionX:run[^1].PositionX>run[0].PositionX);
            Assert.Equal(16,run[^1].MoveElapsedFrames);
            Assert.Equal(1000,other[^1].Health);
        }
    }
}
