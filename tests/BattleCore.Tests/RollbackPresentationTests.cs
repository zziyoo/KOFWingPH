using System.Runtime.CompilerServices;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Netplay;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class RollbackPresentationTests
{
    private static RollbackSession Terry(int delay = 0, int spacing = 20, int targetHealth = 1000,
        [CallerFilePath] string test = "")
    {
        var file = Path.Combine(Path.GetDirectoryName(test)!,
            "../../data/characters/terry98-mvp-d-default/default.fighter.json");
        var fighter = FighterDataLoader.Load(File.ReadAllText(file), file);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter, usePlayerRecoveryRules: true),
            StageDefinition.CreatePlayerArena(-380, 380, 60, true), playRoundEndOutro: true);
        var initial = new BattleState(0, [
            FighterState.Create(0, 1000, -spacing, Facing.Right),
            FighterState.Create(1, 1000, spacing, Facing.Left) with { Health = targetHealth }
        ], BattleState.CurrentStateVersion, roundTimerRemainingFrames: 5940);
        return new(sim, initial, 0, delay, 24);
    }

    // Exercise the actual suffix reader and pose clock without loading Godot sprite assets.
    private sealed class Screen
    {
        private readonly AnimationSet _set = PresentationDataLoader.Load(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "presentation", "TerryDefault.json")), "TerryDefault.json");
        private readonly FighterVisualClock _confirmed = new();
        private readonly RollbackSession _session;
        private FighterVisualClock _preview = null!;

        public readonly PredictedPoseTimeline Timeline;
        public readonly List<FeedbackKind> Feedback = [];
        public readonly FeedbackDirector Director = new();
        private readonly int _seat;
        public int VisualFrame { get; private set; }
        public int ConfirmedClock => _confirmed.LastLogicFrame;
        public string Clip { get; private set; } = "";
        public BattleState Drawn { get; private set; } = null!;

        public Screen(RollbackSession session, int seat)
        {
            _session = session;
            _seat = seat;
            Timeline = new(() => _preview = _confirmed.Fork(), frame => Observe(_preview, frame));
            session.Confirmed += c =>
            {
                Observe(_confirmed, new PresentationFrame(1, c.Frame, c.Before, c.Step.State, c.Step.Events));
                foreach (var e in c.Step.Events)
                    if (Director.TryConsume(1, e, out var cue)) Feedback.Add(cue.Kind);
            };
        }

        private void Observe(FighterVisualClock clock, PresentationFrame frame)
        {
            Assert.Equal(clock.LastLogicFrame + 1, frame.LogicFrame);
            var fighter = frame.StateAfter.Fighter(_seat);
            clock.Observe(frame.LogicFrame, fighter.LogicState, fighter.MoveId,
                FighterVisualClock.IsFrozen(frame, _seat, false), AnimationResolver.ResolveClipName(fighter, _set));
            Drawn = frame.StateAfter;
        }

        public void Draw()
        {
            var clock = Timeline.Project(_session, 1) ? _preview : _confirmed;
            Assert.Equal(_session.NextFrame - 1, clock.LastLogicFrame);
            Assert.Equal(_session.ConfirmedFrame, _confirmed.LastLogicFrame);
            Drawn = _session.CurrentState;
            VisualFrame = clock.VisualFrame;
            Clip = AnimationResolver.Resolve(Drawn.Fighter(_seat), _set, VisualFrame).ClipName;
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(8)]
    public void LocalJabShowsStartupAndHitOnTheSameTickAsMovement(int delay)
    {
        var session = Terry(delay);
        var attacker = new Screen(session, 0);
        var defender = new Screen(session, 1);
        for (int i = 0; i < delay + 10; i++)
        {
            Assert.True(session.TryAdvance(i == 0 ? LightPunch : None));
            attacker.Draw();
            defender.Draw();
            if (i < delay + 2) Assert.Equal("idle", attacker.Clip);
            if (i == delay + 2)
            {
                Assert.Equal(FighterLogicState.Startup, attacker.Drawn.Fighter(0).LogicState);
                Assert.Equal("attack", attacker.Clip);
                Assert.Equal(0, attacker.VisualFrame);
            }
            if (i >= delay + 5)
            {
                Assert.Equal("hurt", defender.Clip);
                Assert.Equal(0, defender.VisualFrame); // HitPause
            }
        }
        Assert.Equal(delay - 1, attacker.ConfirmedClock);
        Assert.Empty(defender.Feedback);
        int ticks = defender.Timeline.ObservedSteps;
        for (int i = 0; i < 20; i++) defender.Draw();
        Assert.Equal(ticks, defender.Timeline.ObservedSteps);
        for (int i = delay; i < delay + 10; i++) Assert.True(session.ReceiveInput(i, None));
        defender.Draw();
        Assert.Equal(FeedbackKind.Hit, Assert.Single(defender.Feedback));
        Assert.Equal(0, defender.Director.SuppressedCount);
    }

    [Fact]
    public void JumpAndCrossoverAdvanceFromConfirmedPoseWithoutReplayingUnchangedPrefix()
    {
        var session = Terry();
        var screen = new Screen(session, 0);
        for (int i = 0; i <= 45; i++)
        {
            if (i >= 6) Assert.True(session.ReceiveInput(i - 6, None));
            Assert.True(session.TryAdvance(i < 10 ? Right | Up : None));
            screen.Draw();
            if (i == 0)
            {
                Assert.Equal("jump", screen.Clip);
                Assert.Equal(FighterLogicState.PreJump, screen.Drawn.Fighter(0).LogicState);
            }
            if (i == 5)
            {
                Assert.Equal("jump", screen.Clip);
                Assert.True(screen.Drawn.Fighter(0).PositionY.RawValue > 0);
            }
        }
        Assert.Equal(Facing.Left, screen.Drawn.Fighter(0).Facing);
        Assert.Equal(Facing.Right, screen.Drawn.Fighter(1).Facing);
        Assert.Equal(46, screen.Timeline.ObservedSteps);
        Assert.Equal(0, screen.Timeline.Rebuilds);
    }

    [Fact]
    public void CancelRestartsAnimationClockImmediatelyEvenWithAFullWindow()
    {
        var session = Terry(spacing: 70);
        var screen = new Screen(session, 0);
        for (int i = 0; i < 24; i++)
        {
            Assert.True(session.TryAdvance(TerryDemo.Input(i, 0)));
            screen.Draw();
            if (i == 14)
            {
                Assert.Equal("TerryBackKnuckle300", screen.Drawn.Fighter(0).MoveId);
                Assert.True(screen.VisualFrame > 0);
            }
            if (i == 15)
            {
                Assert.Equal("TerryPowerWave1000", screen.Drawn.Fighter(0).MoveId);
                Assert.Equal(0, screen.VisualFrame);
            }
        }
        Assert.True(session.IsWaiting);
        Assert.Equal(-1, screen.ConfirmedClock);
        Assert.Equal(24, screen.Timeline.MaxLead);
        Assert.Throws<ArgumentOutOfRangeException>(() => session.SpeculativeStep(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.SpeculativeStep(session.NextFrame));
    }

    [Fact]
    public void SameFrameCorrectionReplacesLethalHitAndOutroWithGuardBeforeConfirmation()
    {
        var session = Terry(targetHealth: 1);
        var trace = new InputFeedbackTrace(1, 0, session.CurrentState);
        session.Confirmed += c => trace.Confirm(c.Step.State, 30 + c.Frame);
        var screen = new Screen(session, 1);
        for (int i = 0; i < 10; i++) Assert.True(session.TryAdvance(i == 0 ? LightPunch : None));
        screen.Draw();
        Assert.True(screen.Drawn.RoundOutro.IsActive);
        Assert.Equal(0, screen.Drawn.Fighter(1).Health);
        Assert.Equal("hurt", screen.Clip);
        Assert.Empty(screen.Feedback);
        var first = screen.Drawn;
        trace.Draw(first, session.ConfirmedFrame, "attack#1", 10);
        trace.Draw(first, session.ConfirmedFrame, "attack#1", 11);
        Assert.Equal(1, trace.PredictedKo);

        // The guard arrives before the missing prefix, so the corrected pose is still speculative.
        Assert.True(session.ReceiveInput(5, Right));
        screen.Draw();
        Assert.Equal(first.Frame, screen.Drawn.Frame);
        Assert.NotSame(first, screen.Drawn);
        trace.Draw(screen.Drawn, session.ConfirmedFrame, "attack#1", 20);
        Assert.Equal(1, trace.RevokedKo);
        Assert.Equal(1, screen.Timeline.Rebuilds);
        Assert.False(screen.Drawn.RoundOutro.IsActive);
        Assert.Equal(1, screen.Drawn.Fighter(1).Health);
        Assert.Equal("guard", screen.Clip);
        Assert.Empty(screen.Feedback);

        for (int i = 0; i < 10; i++)
        {
            Assert.True(session.ReceiveInput(i, i == 5 ? Right : None));
            Assert.True(session.ReceiveInput(i, i == 5 ? Right : None));
            screen.Draw();
        }
        Assert.Equal("guard", screen.Clip);
        Assert.Equal(1, trace.RevokedKo);
        Assert.Equal(FeedbackKind.Blocked, Assert.Single(screen.Feedback));
        Assert.Equal(0, screen.Director.SuppressedCount);
        Assert.False(session.ConfirmedState.Round.IsFinished);
        Assert.Throws<ArgumentOutOfRangeException>(() => session.SpeculativeStep(session.ConfirmedFrame));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    public void FeedbackStartsAtSampleAndWaitsForJabStartupAndItsOwnPostDraw(int delay)
    {
        var session = Terry(delay);
        var screen = new Screen(session, 0);
        var trace = new InputFeedbackTrace(1, 0, session.CurrentState);
        session.Confirmed += c => trace.Confirm(c.Step.State, 300 + c.Frame);
        trace.Input(LightPunch, 40); // includes time spent waiting to sample
        for (int frame = 0; frame < delay + 5; frame++)
        {
            int now = 100 + 16 * frame;
            var bits = frame == 0 ? LightPunch : None;
            trace.Sample(frame, frame + delay, bits, now);
            Assert.True(session.TryAdvance(bits));
            screen.Draw();
            trace.Draw(screen.Drawn, session.ConfirmedFrame, screen.Clip, now + 2);
            if (frame <= delay + 2) Assert.Null(Assert.Single(trace.Edges).Post);
            trace.PostDraw(now + 6);
            trace.PostDraw(now + 9);
        }
        var jab = Assert.Single(trace.Edges);
        Assert.Equal(delay + 2, jab.DrawFrame);
        Assert.Equal(16d * (delay + 2) + 6, jab.Post);
        Assert.Equal(60d, jab.EventToSample);
        Assert.Equal(jab.Post + 60, jab.EventToPost);
        Assert.True(jab.Speculative);
        Assert.Null(jab.Confirm);
        for (int frame = delay; frame < session.NextFrame; frame++)
            Assert.True(session.ReceiveInput(frame, None));
        Assert.Equal(200d + delay, jab.Confirm);
        Assert.False(jab.Corrected);
    }

    [Fact]
    public void FeedbackKeepsTheFirstMatchingKeyEventAcrossAStallAndSeparatesScriptedInput()
    {
        var session = Terry();
        var trace = new InputFeedbackTrace(1, 0, session.CurrentState);
        trace.Input(Right, 10, "pad-axis");
        trace.Input(HeavyPunch, 12, "keyboard");
        trace.Input(None, 13, "keyboard");
        trace.Input(HeavyPunch, 14, "keyboard"); // two downs coalesced before sampling
        trace.Sample(0, 2, Right | HeavyPunch, 528);
        var punch = Assert.Single(trace.Edges);
        Assert.Equal("attack", punch.Kind);
        Assert.Equal("keyboard", punch.Source);
        Assert.Equal(2, punch.EventId);
        Assert.Equal(12d, punch.EventAt);
        Assert.Equal(516d, punch.EventToSample);
        Assert.Null(punch.EventToPost);

        trace.Sample(1, 3, None, 540);
        trace.Input(Up, 541, "pad-button");
        trace.Sample(2, 4, Up, 550);
        Assert.Equal(4, trace.Edges[1].EventId);
        Assert.Equal("pad-button", trace.Edges[1].Source);
        trace.Sample(3, 5, Right, 570); // captured held level, no corresponding down
        Assert.Equal("unsourced", trace.Edges[2].Source);
        Assert.Null(trace.Edges[2].EventId);
        Assert.Null(trace.Edges[2].EventToSample);

        var script = new InputFeedbackTrace(2, 0, session.CurrentState, "script");
        script.Sample(0, 2, HeavyPunch, 10);
        var scripted = Assert.Single(script.Edges);
        Assert.Equal("script", scripted.Source);
        Assert.Null(scripted.EventAt);
        Assert.Null(scripted.EventToPost);
    }

    [Fact]
    public void FeedbackDistinguishesNewMoveInstanceFromOngoingAttackAndBufferedDirection()
    {
        var session = Terry(spacing: 70);
        var screen = new Screen(session, 0);
        var trace = new InputFeedbackTrace(1, 0, session.CurrentState);
        for (int frame = 0; frame <= 18; frame++)
        {
            var bits = TerryDemo.Input(frame, 0);
            trace.Sample(frame, frame, bits, 20 * frame);
            Assert.True(session.TryAdvance(bits));
            screen.Draw();
            trace.Draw(screen.Drawn, session.ConfirmedFrame, screen.Clip, 20 * frame + 1);
            trace.PostDraw(20 * frame + 3);
        }
        var attacks = trace.Edges.Where(e => e.Kind == "attack").ToArray();
        Assert.Equal(2, attacks.Length);
        Assert.Equal("TerryBackKnuckle300", attacks[0].Shown.Move);
        Assert.Equal("TerryPowerWave1000", attacks[1].Shown.Move);
        Assert.Equal(15, attacks[1].DrawFrame);
        Assert.Equal(3d, attacks[1].Post);
        Assert.Null(attacks[1].EventToPost); // scripted samples are not hardware events
        Assert.Null(trace.Edges.Single(e => e.Target == 13).Post);
    }

    [Fact]
    public void FeedbackRequiresIntentForWalkAndChecksTheDrawnPoseAtConfirmation()
    {
        var session = Terry(spacing: 70);
        var initial = session.CurrentState;
        var trace = new InputFeedbackTrace(1, 0, initial);
        var neutral = new BattleState(1, initial.Fighters, BattleState.CurrentStateVersion);
        var pushed = new BattleState(1, [
            initial.Fighter(0) with { PositionX = -69 }, initial.Fighter(1)
        ], BattleState.CurrentStateVersion);
        trace.Sample(0, 0, Right, 0);
        trace.Draw(pushed, -1, "idle#1", 2);
        trace.PostDraw(3);
        var walk = Assert.Single(trace.Edges);
        Assert.Null(walk.Post);
        trace.Draw(neutral, -1, "idle#1", 4);
        Assert.True(session.TryAdvance(Right));
        trace.Draw(session.CurrentState, -1, "walk#0", 6);
        trace.PostDraw(8);
        trace.Confirm(neutral, 9);
        Assert.Equal(8d, walk.Post);
        Assert.True(walk.Corrected);
    }
}
