using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class TrainingReplayTests
{
    private sealed class Practice
    {
        internal readonly TrainingRules Rules = new();
        internal readonly TrainingMeterHistory Meter = new();
        internal readonly TrainingReplay Replay;
        internal readonly MatchSession Live;
        private readonly FightRoster _roster;
        private PresentationFrame _frame;

        internal Practice(bool scriptedStop = false, FighterDefinition? fighter = null)
        {
            fighter ??= new FighterDefinition("Test", [new CommandDefinition("A", [], InputBits.LightPunch)],
                [new MoveDefinition("punch", "A", 2, 2, 3, attacks:
                    [new AttackDefinition(40, 40, 70, 100, damage: 12,
                        hitstunFrames: 10, blockstunFrames: 4, hitstopFrames: 2)])]);
            _roster = new FightRoster(fighter, fighter);
            var stage = StageDefinition.CreateDefault();
            Live = new MatchSession(new MatchRules(1, 1, enableTimeout: false), (_, _) => _roster,
                initialStateFactory: _ => new BattleState(0, [
                    FighterState.Create(0, 1000, -31, Facing.Right) with { Power = 2000 },
                    FighterState.Create(1, 1000, 31, Facing.Left) with { Health = 700 }
                ], BattleState.CurrentStateVersion, scriptedPause: new(scriptedStop ? 1 : 0, 0, scriptedStop)),
                framePresented: frame => _frame = frame, stageFactory: _ => stage,
                trainingRules: Rules, roundEndOutro: true);
            Live.StartMatch();
            Replay = new TrainingReplay(_roster, stage, Live.CurrentSourceRound);
        }

        internal void Power(int? p1, int? p2)
        {
            Rules.RequestPower(p1, p2);
            Replay.RequestPower(p1, p2);
        }

        internal PresentationFrame Tick(InputBits p1 = 0, InputBits p2 = 0, bool capture = true)
        {
            var input = new FrameInput(Live.CurrentBattleState!.Frame, p1, p2);
            Live.StepExact(1, _ => input);
            Meter.Observe(_frame, _roster);
            if (capture) Replay.Observe(_frame, input, Rules, Meter.Latest, Meter.AdvantageP1);
            return _frame;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RandomAccessRecomputesBothInputsAndContactsWithoutAdvancingLiveRound(bool guard)
    {
        var p = new Practice();
        for (int i = 0; i < 24; i++)
            p.Tick(i == 0 ? InputBits.LightPunch : 0, guard && i <= 2 ? InputBits.Right : 0);

        var replay = p.Replay;
        var live = p.Live.CurrentBattleState;
        Assert.Equal(InputBits.LightPunch, replay[0].Input.Player1);
        Assert.Equal(guard ? InputBits.Right : InputBits.None, replay[2].Input.Player2);
        Assert.True(replay[2].Meter.P1.Has(MeterMark.Contact));
        Assert.True(replay[3].Meter.P2.Has(MeterMark.HitPause));
        Assert.Null(replay[2].AdvantageP1);
        Assert.Equal((2, 1, 0), replay.ObservedMove(2, 0));
        Assert.Equal(replay.ObservedMove(2, 0), replay.ObservedMove(3, 0));
        Assert.Null(replay.ObservedMove(3, 1));
        Assert.Null(replay.ObservedMove(23, 0));
        Assert.NotNull(replay[23].AdvantageP1);
        Assert.Equal(p.Meter.AdvantageP1, replay[23].AdvantageP1);
        foreach (int i in new[] { 23, 3, 0, 1, 2 })
        {
            Assert.True(replay.TryReplay(i, out var frame));
            Assert.NotSame(replay[i].Frame.StateAfter, frame.StateAfter);
            Assert.Equal(BattleCheckpoint.Write(replay[i].Frame.StateAfter), BattleCheckpoint.Write(frame.StateAfter));
            Assert.Same(frame.StateAfter, replay.LastVerifiedSession!.CurrentState);
            Assert.Equal(replay[i].Input, replay.LastVerifiedSession.LastCommittedStep!.Input);
        }
        Assert.Contains(replay.LastVerifiedSession!.LastCommittedStep!.Events,
            e => e.Type == (guard ? BattleEventType.Blocked : BattleEventType.Hit));
        Assert.Same(live, p.Live.CurrentBattleState);
        Assert.Equal(24, p.Live.CurrentRound!.Scheduler.TotalSteps);
    }

    [Fact]
    public void RulesAreRecordedPerTickAndOneTimePowerWaitsForTheFirstSettlement()
    {
        var p = new Practice(scriptedStop: true);
        p.Power(100, 500);
        p.Power(null, 200);
        p.Rules.InfinitePower = true;
        p.Rules.HealthRecoveryPerFrame = 7;
        Assert.Equal(2000, p.Tick().StateAfter.Fighter(0).Power);
        var applied = p.Tick();
        Assert.Equal(100, applied.StateAfter.Fighter(0).Power);
        Assert.Equal(200, applied.StateAfter.Fighter(1).Power);
        Assert.Equal(FighterState.MaxPower, p.Tick().StateAfter.Fighter(1).Power);
        p.Rules.InfinitePower = false;
        p.Power(50, null);
        p.Tick();
        p.Rules.PowerRecoveryPerFrame = 5;
        Assert.Equal(55, p.Tick().StateAfter.Fighter(0).Power);
        p.Rules.HealthRecoveryPerFrame = 0;
        long recovery = p.Rules.AppliedRecoveryTotal;
        Assert.True(recovery > 0);
        for (int i = p.Replay.Count - 1; i >= 0; i--) Assert.True(p.Replay.TryReplay(i, out _));
        Assert.Equal(recovery, p.Rules.AppliedRecoveryTotal);
    }

    [Fact]
    public void MaxCutInKeepsPowerRequestThroughAllFrozenTicks()
    {
        var fighter = StandardMaxActivationProfileTests.Load("Clockwork", "Flash", 2, 4);
        var p = new Practice(fighter: fighter);
        p.Power(null, 600);
        for (int i = 0; i <= 4; i++)
        {
            var frame = p.Tick(i == 0 ? InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch : 0);
            Assert.Equal(i < 4 ? 0 : 600, frame.StateAfter.Fighter(1).Power);
            Assert.True(p.Replay.TryReplay(i, out _));
        }
    }

    [Fact]
    public void RingDropsOldestAndBreaksOnGapsWithoutInventingFrames()
    {
        var p = new Practice();
        var replay = p.Replay;
        for (int i = 0; i < 605; i++) p.Tick();
        Assert.Equal(600, replay.Count);
        Assert.Equal(5, replay[0].Frame.LogicFrame);
        Assert.True(replay.TryReplay(599, out var newest));
        Assert.Equal(604, newest.LogicFrame);
        replay.Observe(replay[599].Frame, replay[599].Input, p.Rules, p.Meter.Latest, p.Meter.AdvantageP1);
        Assert.Equal(5, replay[0].Frame.LogicFrame);
        p.Tick(capture: false);
        p.Tick();
        Assert.Equal(1, replay.Count);
        Assert.Equal(606, replay[0].Frame.LogicFrame);
        Assert.True(replay.TryReplay(0, out _));
        replay.Reset();
        Assert.Equal(0, replay.Count);
        Assert.Null(replay.LastVerifiedSession);
        Assert.False(replay.TryReplay(-1, out _));
        Assert.False(replay.TryReplay(0, out _));
    }

    [Fact]
    public void DesyncOrUnpairedInputCannotExposeAnUnverifiedSession()
    {
        var p = new Practice();
        p.Tick();
        Assert.True(p.Replay.TryReplay(0, out _));
        var committed = p.Tick(InputBits.LightPunch, capture: false);
        p.Replay.Observe(committed, FrameInput.Empty(committed.LogicFrame), p.Rules, p.Meter.Latest, null);
        Assert.False(p.Replay.TryReplay(1, out _));
        Assert.Null(p.Replay.LastVerifiedSession);
        var next = p.Tick(capture: false);
        p.Replay.Observe(next, FrameInput.Empty(next.LogicFrame + 1), p.Rules, p.Meter.Latest, null);
        Assert.Equal(0, p.Replay.Count);
    }

    [Fact]
    public void AnUnrecordedPowerRequestFailsStateValidationEvenIfNoEventsWereGenerated()
    {
        var p = new Practice();
        p.Rules.RequestPower(2450, null); // simulate an omitted external command
        var committed = p.Tick();
        Assert.Empty(committed.Events);
        Assert.False(p.Replay.TryReplay(0, out _));
        Assert.Null(p.Replay.LastVerifiedSession);
        Assert.Equal(2450, p.Live.CurrentBattleState!.Fighter(0).Power);
        p.Tick();
        Assert.True(p.Replay.TryReplay(1, out _));
    }
}
