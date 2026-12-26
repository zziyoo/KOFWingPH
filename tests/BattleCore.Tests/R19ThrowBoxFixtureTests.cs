using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19ThrowBoxFixtureTests
{
    private static readonly FixedRect Receptor = new(-7, 20, 10, 50);

    private static BattleSimulation Fixture(FixedRect grab, bool air = false)
    {
        // D97 only measures 70 horizontally. Probe whether it can represent these contacts.
        var bind = air ? new ThrowTimeline(2, 0, [new(0, 1, 18, 44)], [],
            new ThrowRelease(3, 3, 2, 4, 3), "held", "launch", "hold") : null;
        FighterDefinition Body(string id) => new(id,
            [new("close", [], InputBits.HeavyKick)],
            [new("hook", "close", 2, 1, 4, air ? MoveAllowedStates.Airborne : MoveAllowedStates.GroundIdle,
                throws: [new("grip", 70, techable:false, timeline:bind)])]);
        return new BattleSimulation(new FightRoster(Body("Quartz"), Body("Slate")));
    }

    private static BattleState Start(int gap = 60) => new(0,
        [FighterState.Create(0, 1000, -30, Facing.Right), FighterState.Create(1, 1000, gap-30, Facing.Left)],
        BattleState.CurrentStateVersion);

    private static BattleStepResult Step(BattleSimulation sim, ref BattleState s, int seat,
        InputBits actor = 0, InputBits target = 0)
    {
        var result = sim.Step(s, new FrameInput(s.Frame, seat==0 ? actor : target, seat==0 ? target : actor));
        s = result.State;
        return result;
    }

    private static BattleStepResult Grab(BattleSimulation sim, ref BattleState state, int seat)
    {
        Step(sim, ref state, seat, InputBits.HeavyKick);
        Step(sim, ref state, seat);
        return Step(sim, ref state, seat);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void TouchingWithoutPositiveAreaMustWhiff(int seat)
    {
        var s = Start();
        var edge = Grab(Fixture(new(0, 40, 20, 40)), ref s, seat);
        Assert.Contains(edge.Events, e=>e.Type == BattleEventType.ThrowAttempt);
        Assert.DoesNotContain(edge.Events, e=>e.Type == BattleEventType.ThrowHit);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void AirGrabRequiresBothJumpersAndReleasesIntoHitFlight(int seat)
    {
        var sim = Fixture(new(0, 44, 20, 40), air:true);
        var s = Start();
        for (int i=0;i<9;i++) Step(sim, ref s, seat, InputBits.Up, InputBits.Up);
        Assert.All(s.Fighters, f => Assert.True(f.IsAirborne));
        var grab = Grab(sim, ref s, seat);
        Assert.Contains(grab.Events, e=>e.Type == BattleEventType.ThrowHit);
        Assert.Equal(FighterLogicState.Thrown, s.Fighter(1-seat).LogicState);
        Step(sim, ref s, seat);
        var release = Step(sim, ref s, seat);
        Assert.Contains(release.Events, e=>e.Type == BattleEventType.ThrowRelease);
        Assert.Equal(FighterLogicState.AirHitstun, s.Fighter(1-seat).LogicState);
        Assert.True(s.Fighter(1-seat).PositionY>0);
        Assert.Null(s.ThrowLock);
    }
}
