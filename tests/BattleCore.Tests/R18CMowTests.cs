using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R18CMowTests
{
    private static FighterDefinition Load(string mode)
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data/characters",
            $"terry98-mvp-d-{mode}", $"{mode}.fighter.json"));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    [Theory]
    [InlineData(0, false)] [InlineData(0, true)] [InlineData(1, false)] [InlineData(1, true)]
    public void TwoScopedGesturesAreRequiredToReachFinisher(int seat, bool strong)
    {
        var harness = new Harness(seat, strong, 420);
        harness.Launch();
        harness.GestureAt(strong ? 6 : 4, wrong: true);
        harness.GestureAt(strong ? 11 : 8);
        harness.UntilState(strong ? 1561 : 1551);
        for (int i = 0; i < 14; i++) harness.Step();
        Assert.Equal(strong ? 1561 : 1551, harness.Action);
        Assert.DoesNotContain(1552, harness.States);
    }

    [Theory]
    [InlineData(0, false)] [InlineData(0, true)] [InlineData(1, false)] [InlineData(1, true)]
    public void IndependentGesturesAndWindowBoundaries(int seat, bool strong)
    {
        var late = new Harness(seat, strong, 420);
        late.Launch();
        late.GestureAt(strong ? 22 : 15);
        for (int i = 0; i < 40; i++) late.Step();
        Assert.DoesNotContain(strong ? 1561 : 1551, late.States);
        var h = new Harness(seat, strong, 420);
        h.Launch();
        h.GestureAt(strong ? 21 : 14);
        h.UntilState(strong ? 1561 : 1551);
        h.Step();
        h.GestureAt(11);
        h.UntilState(1552);
        Assert.Equal(new[] { strong ? 1560 : 1550, strong ? 1561 : 1551, 1552 }, h.States);
        Assert.Equal(1000, h.State.Fighter(1 - seat).Health);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void RootSurvivesFreezeAndCapturesARealSecondPress(bool strong)
    {
        var h = new Harness(0, strong, 45);
        h.Launch();
        for (int n = 0; n < 30 && h.Actor.HitstopRemainingFrames == 0; n++) h.Step();
        Assert.True(h.Actor.HitstopRemainingFrames >= 3);
        int age = h.Actor.MoveElapsedFrames;
        h.Step(h.Front); h.Step(); h.Step(h.Front | h.Kick);
        Assert.Equal(age, h.Actor.MoveElapsedFrames);
        Assert.Equal(strong ? 1560 : 1550, h.Action);
        h.VerifyThawReplay();
        h.UntilState(strong ? 1561 : 1551);
        Assert.Contains(h.Events, a => a.Type == BattleEventType.Hit);
    }

    [Fact]
    public void ModeIsolatesInternalActionsAndFinalInputDoesNotWorkAtIdle()
    {
        var f = Load("mode2");
        var off = Load("default");
        foreach (int n in new[]{1550, 1551, 1552, 1560, 1561})
            Assert.Null(off.FindMoveById("TerryMowCharge"+n));
        foreach (int n in new[]{1551, 1552, 1561})
            Assert.True(f.FindMoveById("TerryMowCharge"+n)!.IsFollowUp);
        var h = new Harness(0, false, 420);
        h.Step(h.Front); h.Step(); h.Step(h.Front | h.Kick);
        Assert.Empty(h.States);
    }

    [Fact]
    public void ManualFollowUpsListTheirActualInputInsteadOfAutoDeriving()
    {
        var f=Load("mode2"); var roster=new FightRoster(f,f);
        var rows=MoveListBuilder.BuildRows(roster,0)
            .Where(r=>r.Move.MoveId.StartsWith("TerryMowCharge")).ToDictionary(r=>r.Move.MoveId);
        Assert.Equal(5,rows.Count);
        Assert.Equal("66B",rows["TerryMowCharge1551"].Entry.Notation);
        Assert.Equal("66D",rows["TerryMowCharge1561"].Entry.Notation);
        Assert.Contains("66B",rows["TerryMowCharge1552"].Entry.Notation);
        Assert.Contains("66D",rows["TerryMowCharge1552"].Entry.Notation);
        Assert.All(rows.Values, row=>Assert.Equal(MoveListPage.Special,row.Page));
        Assert.All(rows.Values.Where(r=>r.Move.IsFollowUp),row=>
            Assert.Equal(MoveListCondition.None,row.Entry.Conditions & MoveListCondition.AutoDerived));
    }

    [Theory]
    [InlineData(0,false)] [InlineData(1,true)]
    public void FullChainAtWallConvertsFinisherToProtectedFlightAndUnprotectedSlide(int seat, bool strong)
    {
        var h = new Harness(seat,strong,44,wall:true);
        h.Launch(); h.GestureAt(strong?14:8); h.UntilState(strong?1561:1551);
        h.GestureAt(8);
        h.UntilState(1552);
        var history=new List<FighterState>();
        for(int t=0;t<115;t++) {h.Step(); history.Add(h.State.Fighter(1-seat));}
        Assert.Contains(h.Events,e=>e.Type==BattleEventType.Hit && e.MoveId=="TerryMowCharge1552");
        Assert.Contains(history,f=>f.LaunchReaction?.Phase==LaunchReactionPhase.Shake && f.LaunchReaction?.Profile.Slide is not null);
        var flight=history.First(f=>f.LaunchReaction?.Phase==LaunchReactionPhase.Fall && f.LaunchReaction?.Profile.Slide is not null);
        Assert.Equal(4,flight.VelocityY.ToDouble(),4);
        Assert.True(BattleSimulation.IsMoveInvulnerable(Load("mode2"),flight,HitImmunity.All));
        var slide=history.Where(f=>f.LaunchReaction?.Phase==LaunchReactionPhase.Lying && f.LaunchReaction?.Profile.Slide is not null)
            .GroupBy(f=>f.LaunchReaction!.Value.Ticks).Select(g=>g.First()).ToArray();
        Assert.Equal(32,slide.Length);
        Assert.False(BattleSimulation.IsMoveInvulnerable(Load("mode2"),slide[0],HitImmunity.Strike));
        Assert.Contains(slide,f=>f.VelocityX!=FixedPoint.Zero);
        Assert.Equal(FixedPoint.Zero,slide[20].VelocityX);
        Assert.DoesNotContain(history,f=>f.LaunchReaction?.Phase==LaunchReactionPhase.Bounce);
        Assert.Null(history[^1].LaunchReaction);
    }

    [Theory]
    [InlineData(0,false)] [InlineData(1,true)]
    public void GuardedChainDoesNotApplyTheForcedSlide(int seat, bool strong)
    {
        var h = new Harness(seat,strong,38,wall:true);
        h.HoldingGuard = true;
        h.Launch();
        while(h.Actor.MoveElapsedFrames<(strong?16:9) && h.Actor.HitstopRemainingFrames==0) h.Step();
        Assert.True(h.Actor.HitstopRemainingFrames >= 3);
        h.Step(h.Front); h.Step(); h.Step(h.Front|h.Kick);
        h.UntilState(strong?1561:1551);
        h.GestureAt(8); h.UntilState(1552);
        for (int i=0;i<85;i++)
        {
            h.Step(); Assert.Null(h.State.Fighter(1-seat).LaunchReaction);
        }
        Assert.Contains(h.Events,e=>e.Type==BattleEventType.Blocked && e.MoveId=="TerryMowCharge1552");
        Assert.DoesNotContain(h.Events,e=>e.Type==BattleEventType.Hit && e.MoveId=="TerryMowCharge1552");
    }

    internal sealed class Harness
    {
        public readonly InputBits Front, Back, Kick, WrongKick;
        public readonly List<int> States = new();
        public readonly List<BattleEvent> Events = new();
        public readonly int Seat;
        public readonly bool Strong;
        public bool HoldingGuard;
        private readonly BattleSimulation _simulation;
        public BattleState State { get; private set; }
        public FighterState Actor => State.Fighter(Seat);
        public int Action => Actor.MoveId is { } id && id.StartsWith("TerryMowCharge")
            ? int.Parse(id["TerryMowCharge".Length..]) : 0;

        public Harness(int seat, bool strong, int gap, bool wall = false)
        {
            Seat = seat; Strong = strong;
            Front = seat == 0 ? InputBits.Right : InputBits.Left;
            Back = seat == 0 ? InputBits.Left : InputBits.Right;
            Kick = strong ? InputBits.HeavyKick : InputBits.LightKick;
            WrongKick = strong ? InputBits.LightKick : InputBits.HeavyKick;
            var f = Load("mode2");
            _simulation = new BattleSimulation(new FightRoster(f,f,usePlayerRecoveryRules:true),
                new StageDefinition(-1000,1000,0,32));
            int stageOffset=wall?(seat==0?999-gap:-999+gap):0;
            State = new BattleState(0,
                [FighterState.Create(0,1000,-gap+stageOffset,Facing.Right),FighterState.Create(1,1000,gap+stageOffset,Facing.Left)],
                BattleState.CurrentStateVersion);
        }

        public void Step(InputBits keys = InputBits.None, InputBits other = InputBits.None)
        {
            if (HoldingGuard) other |= Front;
            var r = _simulation.Step(State, new FrameInput(State.Frame, Seat==0?keys:other, Seat==0?other:keys));
            State = r.State; Events.AddRange(r.Events);
            if (Action != 0 && (States.Count == 0 || States[^1] != Action)) States.Add(Action);
        }

        public void Launch()
        {
            foreach (var keys in new[]{Back,Back|InputBits.Down,InputBits.Down,InputBits.Down|Front,Front|Kick})
                Step(keys);
            Assert.Equal(Strong ? 1560 : 1550, Action);
        }

        public void GestureAt(int tick, bool wrong = false)
        {
            for (int n = 0; n < 90 && Actor.MoveElapsedFrames < tick - 3; n++) Step();
            Step(Front); Step(); Step(Front | (wrong ? WrongKick : Kick));
        }

        public void VerifyThawReplay()
        {
            var a=State; var b=State;
            for(int i=0;i<30;i++)
            {
                var ra=_simulation.Step(a,new FrameInput(a.Frame,InputBits.None,InputBits.None));
                var rb=_simulation.Step(b,new FrameInput(b.Frame,InputBits.None,InputBits.None));
                Assert.Equal(ra.Events.ToArray(),rb.Events.ToArray());
                Assert.Equal(ra.State.Fighters.ToArray(),rb.State.Fighters.ToArray());
                a=ra.State; b=rb.State;
            }
            Assert.Contains("TerryMowCharge",a.Fighter(Seat).MoveId);
            Assert.NotEqual(State.Fighter(Seat).MoveId,a.Fighter(Seat).MoveId);
        }

        public void UntilState(int expected)
        {
            for (int n = 0; n < 60 && Action != expected; n++) Step();
            Assert.Equal(expected, Action);
        }
    }
}
