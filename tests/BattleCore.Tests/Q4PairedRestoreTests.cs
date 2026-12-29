using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class R19CommandBranchTests
{
    [R19NormalPursuitTests.PursuitTheory]
    [InlineData(0, "pause")]
    [InlineData(1, "super")]
    public void Q4MixedClocksPreserveThrowImmunityAndSinglePayment(int seat, string name)
    {
        var plan = Plan(seat, name);
        var sim = BattleSimulation.ForRootReversal(plan);
        var dispatch = Start(seat, name);
        var program = R19NormalPursuitTests.Program();
        var settings = new NormalThrowSettings(seat) { Pursue = true };
        var run = program.Open(true, settings);
        FrameInput Keys(int t) => R19NormalPursuitTests.Tape(t, seat, 216, true);

        for (int i = 0; i <= Opening + End(name); i++)
        {
            var before = run.CurrentState;
            var input = Input(seat, name, i);
            var next = sim.Step(dispatch, input);
            run.StepExact(1, Keys);
            if (i is 215 or 216 or 431 or 432 or 441 or 446)
            {
                if (i == 215) Assert.Equal(1, run.CurrentState.NormalThrow!.Mask.Slot1Ticks);
                if (i == 216) Assert.Equal(i, Assert.Single(run.CurrentState.SourceTargets!).AcquiredFrame);
                if (i == 431) Assert.Equal(187, Assert.Single(run.LastCommittedStep!.Events,
                    e => e.Type == BattleEventType.ThrowDamage).Amount);
                if (i > 431)
                {
                    Assert.Equal(431, before.NormalThrow!.Payment!.Frame);
                    Assert.Equal(939, run.CurrentState.Fighter(1-seat).Health);
                    Assert.Empty(run.LastCommittedStep!.Events);
                }
                if (i == 446) Assert.Equal(117, Assert.Single(next.Events).Amount);
                var saved = BattleCheckpoint.WritePair(dispatch, before);
                var expected = BattleCheckpoint.WritePair(next.State, run.CurrentState);
                for (int mask = 0; mask < 4; mask++)
                {
                    var node = JsonNode.Parse(saved)!;
                    if ((mask & 1) != 0) node["Dispatch"] = JsonNode.Parse(BattleCheckpoint.WriteHistorical(dispatch));
                    if ((mask & 2) != 0) node["Throws"] = JsonNode.Parse(BattleCheckpoint.WriteHistorical(before));
                    var pair = BattleCheckpoint.ReadPair(JsonSerializer.SerializeToUtf8Bytes(node), normal: program);
                    Assert.Equal(saved, BattleCheckpoint.WritePair(pair.Dispatch, pair.Throws));
                    var fork = program.Open(true, settings, pair.Throws);
                    if (i == 215)
                    {
                        var early = program.Open(true, settings, pair.Throws);
                        early.StepExact(1, t => R19NormalPursuitTests.Tape(t, seat, 215));
                        var protectedState = early.CurrentState;
                        Assert.Null(protectedState.SourceTargets);
                        Assert.Empty(early.LastCommittedStep!.Events);
                        Assert.Throws<NotSupportedException>(() => early.StepExact(1));
                        Assert.Same(protectedState, early.CurrentState);
                    }
                    fork.StepExact(1, Keys);
                    var replay = BattleSimulation.ForRootReversal(plan).Step(pair.Dispatch, input);
                    Assert.Equal(run.LastCommittedStep!.Events.ToArray(), fork.LastCommittedStep!.Events.ToArray());
                    Assert.Equal(next.Events.ToArray(), replay.Events.ToArray());
                    Assert.Equal(expected, BattleCheckpoint.WritePair(replay.State, fork.CurrentState));
                }
            }
            dispatch = next.State;
        }
    }
}
