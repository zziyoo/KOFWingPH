using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class ControlReturnCompatibilityTests
{
    [Theory]
    [InlineData(5, 5, 5)]
    [InlineData(5, 6, 6)]
    [InlineData(5, 4, 6)]
    [InlineData(3, 3, 3)]
    public void LegacyControlReturnKeepsThresholdAndCommandBuffer(int marker, int press, int start)
    {
        var (simulation, state) = Setup(marker, capture: false);
        var results = Run(simulation, state, press);

        Assert.Equal(new[] { start }, TapStarts(results).Select(e => e.Frame));
    }

    [Fact]
    public void LegacyNaturalExitKeepsCapturedRecoveryInput()
    {
        var (simulation, state) = Setup(5, capture: true);
        var results = Run(simulation, state, 4, InputBits.Up);

        FighterState locked = results[5].State.Fighter(0);
        Assert.Equal(RecoveryInputKind.Jump, locked.RecoveryInput?.Kind);
        Assert.Equal(4, locked.RecoveryInput?.CompletedAt);
        Assert.Equal(FighterLogicState.PreJump, results[6].State.Fighter(0).LogicState);
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    [InlineData(6, true)]
    public void FinalFrameControlOnlyActsOnTheFreshExitInput(int press, bool capture)
    {
        var (simulation, state) = Setup(5, capture, finalFrame: true);
        var results = Run(simulation, state, press);

        FighterState final = results[5].State.Fighter(0);
        Assert.Equal("Pose", final.MoveId);
        Assert.Equal(5, final.MoveElapsedFrames);
        Assert.Equal(1, final.PhaseRemainingFrames);
        Assert.Equal(press == 6 ? new[] { 6 } : Array.Empty<int>(), TapStarts(results).Select(e => e.Frame));
        Assert.Null(results[6].State.Fighter(0).RecoveryInput);
        if (press == 5)
            Assert.DoesNotContain(results[6].State.Fighter(0).RecognitionState.Buffer,
                b => !b.Consumed && b.Match.CommandId == "Tap");
    }

    [Fact]
    public void FinalFrameControlDropsReleasedJumpCapturedDuringRecovery()
    {
        var (simulation, state) = Setup(5, capture: true, finalFrame: true);
        var results = Run(simulation, state, 4, InputBits.Up);

        Assert.Equal(RecoveryInputKind.Jump, results[5].State.Fighter(0).RecoveryInput?.Kind);
        Assert.Equal(FighterLogicState.Standing, results[6].State.Fighter(0).LogicState);
        Assert.Null(results[6].State.Fighter(0).RecoveryInput);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FreshStrikeAfterFinalFrameCanHitOrBeBlocked(bool guard)
    {
        var (simulation, state) = Setup(5, capture: true, finalFrame: true);
        var results = Run(simulation, state, 6,
            opponent: frame => guard && frame >= 6 ? InputBits.Right : InputBits.None);

        BattleEvent contact = Assert.Single(results.SelectMany(step => step.Events),
            e => e.Type is BattleEventType.Hit or BattleEventType.Blocked);
        Assert.Equal(7, contact.Frame);
        Assert.Equal(guard ? BattleEventType.Blocked : BattleEventType.Hit, contact.Type);
        Assert.Equal("Tap", contact.MoveId);
        Assert.Equal(guard ? FighterLogicState.Blockstun : FighterLogicState.Hitstun,
            results[7].State.Fighter(1).LogicState);
    }

    [Fact]
    public void AuthoredCancelStillWinsOnTheLastLockedTick()
    {
        var (simulation, state) = Setup(5, capture: true, finalFrame: true, cancel: true);
        var results = Run(simulation, state, 5);

        Assert.Equal(5, Assert.Single(TapStarts(results)).Frame);
        Assert.Equal("Tap", results[5].State.Fighter(0).MoveId);
        Assert.Equal(0, results[5].State.Fighter(0).MoveElapsedFrames);
    }

    [Theory]
    [InlineData(false, 5, 8)]
    [InlineData(true, 5, null)]
    [InlineData(true, 8, 8)]
    public void PauseFreezesTheActionClockAndReplaysFromTheSameSnapshot(bool finalFrame, int press, int? start)
    {
        var (simulation, state) = Setup(5, capture: true, finalFrame, pause: true);
        var results = Run(simulation, state, press,
            opponent: frame => frame == 3 ? InputBits.HeavyPunch : InputBits.None);
        BattleState paused = results[3].State;
        Assert.True(paused.SuperPause.IsActive);
        Assert.Equal(3, results[4].State.Fighter(0).MoveElapsedFrames);
        Assert.Equal(3, results[5].State.Fighter(0).MoveElapsedFrames);
        Assert.Equal(5, results[7].State.Fighter(0).MoveElapsedFrames);
        Assert.Equal(start is { } frame ? new[] { frame } : Array.Empty<int>(), TapStarts(results).Select(e => e.Frame));

        foreach (BattleStepResult expected in results.Skip(paused.Frame))
        {
            BattleStepResult replayed = simulation.Step(paused, expected.Input);
            Assert.Equal(expected.State.Fighters, replayed.State.Fighters);
            Assert.Equal(expected.State.SuperPause, replayed.State.SuperPause);
            Assert.Equal(expected.Events, replayed.Events);
            paused = replayed.State;
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(3)]
    public void FinalFrameControlRequiresTheFinalDisplayedTick(int? marker)
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new MoveDefinition("Pose", "Pose", 1, 1, 4, controlReturnsAt: marker, controlReturnsOnFinalFrame: true));
        Assert.Equal("controlReturnsOnFinalFrame", error.ParamName);
    }

    [Fact]
    public void ReadOnlyFrameSummaryIncludesFinalLockedTickAndItsCancelWindow()
    {
        var cancel = new CancelDefinition("Tap", 5, 5, MoveCancelPhases.Recovery, allowWhiff: true);
        var source = new MoveDefinition("Pose", "Pose", 1, 1, 4, controlReturnsAt: 5,
            controlReturnsOnFinalFrame: true, cancels: [cancel]);
        var fighter = new FighterDefinition("ControlReturnFixture",
            [new("Pose", [], InputBits.HeavyKick), new("Tap", [], InputBits.LightPunch)],
            [source, new("Tap", "Tap", 1, 1, 3, cancelOnly: true)]);

        Assert.Equal(4, MoveFrameData.From(source).RecoveryFrames);
        Assert.Equal(new MoveFrameWindow(6, 6),
            Assert.Single(MoveCancelSummary.AvailableWindows(fighter, source, CancelWindowCondition.Whiff)));
    }

    private static IEnumerable<BattleEvent> TapStarts(IEnumerable<BattleStepResult> results) =>
        results.SelectMany(step => step.Events).Where(e =>
            e.Type == BattleEventType.MoveStarted && e.SourceFighterId == 0 && e.MoveId == "Tap");

    private static List<BattleStepResult> Run(BattleSimulation simulation, BattleState state, int press,
        InputBits button = InputBits.LightPunch, Func<int, InputBits>? opponent = null)
    {
        var results = new List<BattleStepResult>();
        while (state.Frame < 10)
        {
            InputBits own = state.Frame == 0 ? InputBits.HeavyKick
                : state.Frame == press ? button : InputBits.None;
            BattleStepResult step = simulation.Step(state,
                new FrameInput(state.Frame, own, opponent?.Invoke(state.Frame) ?? InputBits.None));
            results.Add(step);
            state = step.State;
        }
        return results;
    }

    private static (BattleSimulation, BattleState) Setup(int marker, bool capture, bool finalFrame = false,
        bool cancel = false, bool pause = false)
    {
        CommandDefinition[] commands =
        [
            new("Pose", [], InputBits.HeavyKick),
            new("Tap", [], InputBits.LightPunch, bufferLifetimeFrames: capture ? 0 : 4),
        ];
        MoveDefinition[] moves =
        [
            new("Pose", "Pose", 1, 1, 4, controlReturnsAt: marker, controlReturnsOnFinalFrame: finalFrame,
                cancels: cancel ? [new("Tap", 5, 5, MoveCancelPhases.Recovery, allowWhiff: true)] : []),
            new("Tap", "Tap", 1, 1, 3, actionBufferFrames: capture ? 5 : null, cancelOnly: cancel,
                attacks: [new(45, 35, 25, 25, 0, 0, AttackHeight.Mid, 20, 4, 4)]),
        ];
        var fighter = new FighterDefinition("ControlReturnFixture", commands, moves, useStandardActionBuffer: capture);
        var opponent = pause
            ? new FighterDefinition("PauseFixture", [new("Pause", [], InputBits.HeavyPunch)],
                [new("Pause", "Pause", 1, 1, 4, superPause: new SuperPauseDefinition(2, 2))])
            : new FighterDefinition("Idle", [], []);
        var state = new BattleState(0,
            [FighterState.Create(0, 1000, -30, Facing.Right), FighterState.Create(1, 1000, 30, Facing.Left)],
            BattleState.CurrentStateVersion);
        return (new BattleSimulation(new FightRoster(fighter, opponent)), state);
    }
}
