using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19ImportedThrowTests
{
    private static RootThrowPackage Load() => RootThrowPackage.Read(File.ReadAllBytes(
        Path.GetFullPath("../../../../../tools/R19RootThrowImport/fixtures/linked.json", AppContext.BaseDirectory)));

    private static BattleStepResult Step(BattleSession session, int seat = -1, InputBits keys = InputBits.HeavyKick)
    {
        session.StepExact(1, t => new FrameInput(t, seat == 0 ? keys : 0, seat == 1 ? keys : 0));
        return session.LastCommittedStep!;
    }

    [Theory]
    [InlineData(0, 381)]
    [InlineData(1, 663)]
    public void ActualThrowOwnsAndPaysOnceThenReleases(int seat, int expected)
    {
        var pair = Load();
        var session = pair.Open(true);
        var replay = pair.Open(true);
        var events = new List<BattleEvent>();
        for (int i = 0; i < 32; i++)
        {
            int key = i == 0 ? seat : -1;
            var step = Step(session, key);
            var twin = Step(replay, key);
            events.AddRange(step.Events);
            Assert.Equal(step.Events.ToArray(), twin.Events.ToArray());
            var bytes = BattleCheckpoint.Write(step.State);
            Assert.Equal(bytes, BattleCheckpoint.Write(twin.State));
            replay = pair.Open(true, BattleCheckpoint.Read(bytes));
        }
        Assert.Single(events, e => e.Type == BattleEventType.ThrowHit && e.Amount == 0);
        Assert.Single(events, e => e.Type == BattleEventType.ThrowDamage);
        Assert.Single(events, e => e.Type == BattleEventType.ThrowRelease);
        Assert.Equal(expected, session.CurrentState.Fighter(1-seat).Health);
        Assert.Null(session.CurrentState.SourceTargets);
        Assert.All(session.CurrentState.Fighters, f => Assert.Equal(FighterLogicState.Standing, f.LogicState));
    }

    [Fact]
    public void WhiffDoesNotMintReceipt()
    {
        var pair = Load() with { Spawn = 105 };
        var battle = pair.Open(true);
        for (int i = 0; i < 16; i++)
            Assert.Null(Step(battle, i == 0 ? 0 : -1).State.SourceTargets);
    }
}
