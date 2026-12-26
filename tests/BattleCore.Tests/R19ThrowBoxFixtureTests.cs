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

    private static BattleSimulation Fixture(FixedRect grab, bool air = false) =>
        BattleSimulation.OpenBoxFixture(new(air ? FixtureGrabKind.Air : FixtureGrabKind.Command, grab, Receptor), true);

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
        if (!state.Fighter(seat).IsAirborne)
        {
            InputBits forward = seat == 0 ? InputBits.Right : InputBits.Left;
            Step(sim, ref state, seat, InputBits.Down);
            Step(sim, ref state, seat, InputBits.Down | forward);
            Step(sim, ref state, seat, forward);
        }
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
        Assert.Contains(grab.Events, e=>e.Type == BattleEventType.ThrowRelease);
        Assert.Equal(FighterLogicState.AirHitstun, s.Fighter(1-seat).LogicState);
        Assert.True(s.Fighter(1-seat).PositionY>0);
        Assert.Null(s.ThrowLock);
        UntilFree(sim, ref s, seat);
    }

    private static readonly FixedRect Overlap = new(0, 44, 20, 40);
    private static BattleSimulation Box(FixtureGrabKind kind, bool allowStun = false) =>
        BattleSimulation.OpenBoxFixture(new(kind, Overlap, Receptor, allowStun), true);

    private static void UntilFree(BattleSimulation sim, ref BattleState s, int seat)
    {
        for (int i=0; i<70; i++)
        {
            foreach (var f in s.Fighters)
                Assert.False(f.PositionY > 0 && f.LogicState == FighterLogicState.Standing);
            Step(sim, ref s, seat);
        }
        Assert.Null(s.PendingThrow);
        Assert.Null(s.ThrowLock);
        Assert.All(s.Fighters, f=>Assert.Equal(FighterLogicState.Standing, f.LogicState));
        Assert.True(s.Fighter(1).PositionX - s.Fighter(0).PositionX >= 60);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void OnlyARealOverlapCommitsThenReleasesAgainstItsOriginalConfiguration(int seat)
    {
        var sim = Fixture(Overlap);
        var s = Start();
        Assert.Contains(Grab(sim, ref s, seat).Events, e=>e.Type == BattleEventType.ThrowHit);
        Assert.NotNull(s.ThrowLock);
        Assert.Equal(FighterLogicState.Thrown, s.Fighter(1-seat).LogicState);
        var wire = sim.WriteBoxFixture(s);
        Assert.Throws<System.Text.Json.JsonException>(() => Fixture(new(0,43,20,40)).ReadBoxFixture(wire));
        Assert.Throws<System.Text.Json.JsonException>(() => Box(FixtureGrabKind.Normal).ReadBoxFixture(wire));
        var mirror = Fixture(Overlap);
        var restored = mirror.ReadBoxFixture(wire);
        var x = s.Fighter(seat).PositionX;
        for (int j=0; j<2; j++)
        {
            var t = Step(sim, ref s, seat);
            var r = Step(mirror, ref restored, seat);
            Assert.Equal(t.Events, r.Events);
            Assert.Equal(sim.WriteBoxFixture(s), mirror.WriteBoxFixture(restored));
            Assert.Equal(x, s.Fighter(seat).PositionX);
        }
        Assert.Equal(FighterLogicState.AirHitstun, s.Fighter(1-seat).LogicState);
        Assert.True(s.Fighter(1-seat).PositionY > 0);
        UntilFree(sim, ref s, seat);
        for (int j=0; j<20; j++) Step(sim,ref s,seat,seat==0 ? InputBits.Right : InputBits.Left);
        Assert.Equal(60, (s.Fighter(1).PositionX-s.Fighter(0).PositionX).ToDouble());
        Assert.Contains(Grab(sim, ref s, seat).Events, e=>e.Type == BattleEventType.ThrowHit);
    }

    [Fact]
    public void NoReceptorAndVerticalEdgeAreNotHurtboxesOrHorizontalReach()
    {
        foreach (var profile in new ThrowBoxFixture[] {
            new(FixtureGrabKind.Command, Overlap, null),
            new(FixtureGrabKind.Command, new(0, 44, 50, 54), Receptor) })
        {
            var sim = BattleSimulation.OpenBoxFixture(profile, true);
            var s = Start();
            var result = Grab(sim, ref s, 0);
            Assert.Contains(result.Events, e=>e.Type == BattleEventType.ThrowAttempt);
            Assert.DoesNotContain(result.Events, e=>e.Type == BattleEventType.ThrowHit);
            Assert.Null(s.ThrowLock);
        }
        Assert.Throws<ArgumentException>(()=>BattleSimulation.OpenBoxFixture(
            new(FixtureGrabKind.Air, Overlap, Receptor), false));
        Assert.Throws<ArgumentException>(()=>BattleSimulation.OpenBoxFixture(
            new(FixtureGrabKind.Normal, Overlap, Receptor, true), true));
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void OneGroundedRootCannotCompleteAnAirGrab(int seat)
    {
        // The tall receptor still overlaps, so this whiff tests the state gate.
        var sim = BattleSimulation.OpenBoxFixture(new(FixtureGrabKind.Air,
            Overlap,new(-7,20,0,180)),true);
        var s = Start();
        for (int i=0;i<9;i++) Step(sim,ref s,seat,InputBits.Up);
        var attempt = Grab(sim, ref s, seat);
        Assert.Contains(attempt.Events, e=>e.Type==BattleEventType.ThrowAttempt);
        Assert.DoesNotContain(attempt.Events, e=>e.Type==BattleEventType.ThrowHit);
        Assert.Null(s.ThrowLock);
        UntilFree(sim,ref s,seat);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void NormalUsesExistingTechWindowAndCommandDoesNot(int seat)
    {
        const InputBits chord = InputBits.LightPunch | InputBits.LightKick;
        var normal = Box(FixtureGrabKind.Normal);
        var s = Start();
        Step(normal, ref s,seat,InputBits.HeavyKick);
        Step(normal, ref s,seat);
        var attempt = Step(normal,ref s,seat);
        Assert.Contains(attempt.Events,e=>e.Type==BattleEventType.ThrowAttempt);
        Assert.NotNull(s.PendingThrow);
        Assert.Contains(Step(normal,ref s,seat,0,chord).Events, e=>e.Type == BattleEventType.ThrowTech);
        Assert.Null(s.PendingThrow);
        Assert.All(s.Fighters,f=>Assert.Equal(FighterLogicState.Standing,f.LogicState));

        var command = Box(FixtureGrabKind.Command);
        s=Start();
        Assert.Contains(Grab(command,ref s,seat).Events, e=>e.Type == BattleEventType.ThrowHit);
        Assert.DoesNotContain(Step(command,ref s,seat,0,chord).Events, e=>e.Type == BattleEventType.ThrowTech);
        Assert.NotNull(s.ThrowLock);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void CancelCanStartACommandWithoutGuaranteeingAcquisition(bool allowStun)
    {
        var sim=Box(FixtureGrabKind.Command, allowStun);
        var s=Start();
        Step(sim,ref s,0,InputBits.LightPunch);
        Step(sim,ref s,0,InputBits.Down);
        var jab=Step(sim,ref s,0,InputBits.Down | InputBits.Right);
        Assert.Contains(jab.Events,e=>e.Type==BattleEventType.Hit);
        var cancel=Step(sim,ref s,0,InputBits.Right | InputBits.HeavyKick);
        Assert.Contains(cancel.Events,e=>e.Type==BattleEventType.MoveStarted && e.MoveId=="hook");
        Step(sim,ref s,0);
        var attempt=Step(sim,ref s,0);
        Assert.Contains(attempt.Events,e=>e.Type==BattleEventType.ThrowAttempt);
        Assert.Equal(allowStun,attempt.Events.Any(e=>e.Type==BattleEventType.ThrowHit));
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void MissingBodyWidthsDoNotDisableStrikeOrIndependentReach(int seat)
    {
        var fixture = new ThrowBoxFixture(FixtureGrabKind.Command,new(0,82,20,40),Receptor,
            WithBodyWidths:false);
        var body=fixture.Roster().Fighter(1-seat);
        Assert.Null(body.GroundBodyWidths);
        Assert.Null(body.AirBodyWidths);
        var sim=BattleSimulation.OpenBoxFixture(fixture,true);
        var s=Start();
        Step(sim,ref s,seat,InputBits.LightPunch);
        Step(sim,ref s,seat);
        Assert.Contains(Step(sim,ref s,seat).Events,e=>e.Type==BattleEventType.Hit);
        s=Start(90); // outside the legacy 70-unit range, inside the two rectangles
        Assert.Contains(Grab(sim,ref s,seat).Events,e=>e.Type==BattleEventType.ThrowHit);
        UntilFree(sim,ref s,seat);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void PushDisabledDoesNotMakeTheOtherContactChannelsDisappear(bool grab)
    {
        var sim=Box(FixtureGrabKind.Normal);
        var s=Start();
        Step(sim,ref s,0,0,InputBits.HeavyPunch);
        Step(sim,ref s,0,InputBits.Right);
        Assert.True(s.Fighter(1).PositionX-s.Fighter(0).PositionX < 60);
        Step(sim,ref s,0,grab ? InputBits.HeavyKick : InputBits.LightPunch);
        Step(sim,ref s,0);
        var contact=Step(sim,ref s,0);
        if (grab)
        {
            Assert.NotNull(s.PendingThrow);
            Step(sim,ref s,0);
            Assert.Contains(Step(sim,ref s,0).Events,e=>e.Type==BattleEventType.ThrowHit);
        }
        else
            Assert.Contains(contact.Events,e=>e.Type==BattleEventType.Hit);
        UntilFree(sim,ref s,0);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void MeleeBindStillRequiresStrikeContact(bool miss)
    {
        FighterDefinition Body(string id) => new(id,[new("dive", [], InputBits.LightPunch)],
            [new("arc", "dive", 2, 1, 7,
                attacks:[new(45,50,28,24,damage:1,hitstunFrames:10)],
                airMotion:new(1,6,0,5,2,1),
                contactResetTicks:[2],
                contactTransition:new("end",6,6,requiresHit:true),
                strikeCapture:new(2,18,12,60,3,"arc","held","down")),
             new("end","dive",1,1,2,isFollowUp:true)]);
        var sim = new BattleSimulation(new FightRoster(Body("Arc"), Body("Flux")));
        var s = Start(miss ? 160 : 60);
        var events = new List<BattleEvent>();
        bool airborneBind = false, groundRelease = false;
        for (int i=0;i<22;i++)
        {
            var outcome = Step(sim,ref s,0,i==0 ? InputBits.LightPunch : 0);
            events.AddRange(outcome.Events);
            Assert.Null(s.PendingThrow);
            Assert.Null(s.ThrowLock);
            var target = s.Fighter(1);
            airborneBind |= target.LogicState == FighterLogicState.Thrown && target.PositionY > 0;
            groundRelease |= airborneBind && target.LogicState == FighterLogicState.Knockdown && target.PositionY == 0;
            Assert.False(target.PositionY > 0 && target.LogicState == FighterLogicState.Standing);
        }
        Assert.Equal(!miss,events.Any(e=>e.Type == BattleEventType.Hit));
        Assert.DoesNotContain(events,e=>e.Type is BattleEventType.ThrowHit or BattleEventType.ThrowAttempt);
        Assert.Equal(!miss,airborneBind);
        Assert.Equal(!miss,groundRelease);
        UntilFree(sim,ref s,0);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void NormalWillNotAcquireInHitOrBlockStun(bool blocked)
    {
        var sim = Box(FixtureGrabKind.Normal);
        var s = Start();
        var back = blocked ? InputBits.Right : InputBits.None;
        Step(sim,ref s,0,InputBits.LightPunch,back);
        Step(sim,ref s,0,0,back);
        var impact = Step(sim,ref s,0,0,back);
        Assert.Contains(impact.Events,e=>e.Type==(blocked?BattleEventType.Blocked:BattleEventType.Hit));
        // Unlike the command fixture, a buffered button has no normal-throw cancel.
        var button = Step(sim,ref s,0,InputBits.HeavyKick);
        Assert.Equal("jab",s.Fighter(0).MoveId);
        Assert.DoesNotContain(button.Events,e=>e.Type==BattleEventType.ThrowAttempt);
        while (s.Frame < 12) Step(sim,ref s,0);
        if (s.Fighter(0).MoveId != "hook") Step(sim,ref s,0,InputBits.HeavyKick);
        BattleStepResult? active = null;
        while (s.Frame <= 16 && active==null)
        {
            var action = Step(sim,ref s,0);
            if (action.Events.Any(e=>e.Type == BattleEventType.ThrowAttempt)) active=action;
        }
        Assert.NotNull(active);
        Assert.Equal(blocked?FighterLogicState.Blockstun:FighterLogicState.Hitstun,s.Fighter(1).LogicState);
        Assert.Null(s.PendingThrow);
        Assert.DoesNotContain(active.Events,e=>e.Type==BattleEventType.ThrowHit);
    }

    [Fact]
    public void OrdinaryButtonCannotStartAnAirCaptureOnTheGround()
    {
        var sim = Box(FixtureGrabKind.Air);
        var s=Start();
        for (int i=0;i<9;i++) Step(sim,ref s,0,0,InputBits.Up);
        var result = Step(sim,ref s,0,InputBits.HeavyKick);
        Assert.False(s.Fighter(0).IsAirborne);
        Assert.True(s.Fighter(1).IsAirborne);
        Assert.Null(s.Fighter(0).MoveId);
        Assert.DoesNotContain(result.Events,e=>e.Type is BattleEventType.ThrowAttempt or BattleEventType.ThrowHit);
    }

    [Fact]
    public void ExistingMoveImmunityStillForbidsAnOverlappingThrow()
    {
        var sim = Box(FixtureGrabKind.Normal);
        var s=Start();
        Step(sim,ref s,0,InputBits.HeavyKick,InputBits.LightKick);
        Step(sim,ref s,0);
        var result=Step(sim,ref s,0);
        Assert.Equal("shield",s.Fighter(1).MoveId);
        Assert.Contains(result.Events,e=>e.Type==BattleEventType.ThrowAttempt);
        Assert.Null(s.PendingThrow);
        Assert.DoesNotContain(result.Events,e=>e.Type==BattleEventType.ThrowHit);
    }
}
