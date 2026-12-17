using System.Text.Json;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Training;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R15TrainingTests
{
    private static FighterDefinition LoadTerry(string mode = "default")
    {
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "../../../../../data/characters", $"terry98-mvp-d-{mode}", $"{mode}.fighter.json"));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    // ── P1: dummy recorder ─────────────────────────────────────────

    [Fact]
    public void Recorder_ReplaysExactLogicalFramesIncludingHoldsAndChords()
    {
        var recorder = new DummyRecorder();
        recorder.StartRecording(100);
        Assert.True(recorder.Recording);
        InputBits[] recorded =
        {
            InputBits.Right,
            InputBits.Right | InputBits.LightPunch,
            InputBits.Right | InputBits.LightPunch | InputBits.LightKick,
            InputBits.Right,
            InputBits.None,
            InputBits.Down,
            InputBits.Down | InputBits.Right,
            InputBits.LightPunch | InputBits.LightKick,
        };
        foreach (InputBits bits in recorded)
            recorder.Record(bits, Facing.Right);
        recorder.StopRecording();
        Assert.Equal(recorded.Length, recorder.FrameCount);
        Assert.False(recorder.Recording);

        Assert.True(recorder.StartPlayback(loop: false));
        for (int i = 0; i < recorded.Length; i++)
        {
            Assert.True(recorder.TryNext(Facing.Right, out InputBits bits));
            Assert.Equal(recorded[i], bits);
        }
        Assert.False(recorder.TryNext(Facing.Right, out _));
        Assert.False(recorder.Playing);
        Assert.Equal(recorded.Length, recorder.Frames.Count);
    }

    [Fact]
    public void Recorder_RelativeModeMirrorsDirections_WorldModeKeepsThem()
    {
        var recorder = new DummyRecorder();
        recorder.StartRecording(0);
        recorder.Record(InputBits.Right | InputBits.HeavyPunch, Facing.Right);
        recorder.Record(InputBits.Down | InputBits.Right | InputBits.LightKick, Facing.Right);
        recorder.StopRecording();

        recorder.DirectionMode = DummyRecordDirectionMode.Relative;
        Assert.True(recorder.StartPlayback(false));
        Assert.True(recorder.TryNext(Facing.Left, out InputBits mirrored));
        Assert.Equal(InputBits.Left | InputBits.HeavyPunch, mirrored);
        Assert.True(recorder.TryNext(Facing.Left, out InputBits mirroredDown));
        Assert.Equal(InputBits.Down | InputBits.Left | InputBits.LightKick, mirroredDown);

        recorder.DirectionMode = DummyRecordDirectionMode.World;
        Assert.True(recorder.StartPlayback(false));
        Assert.True(recorder.TryNext(Facing.Left, out InputBits world));
        Assert.Equal(InputBits.Right | InputBits.HeavyPunch, world);
    }

    [Fact]
    public void Recorder_LoopStopClearAndReRecordSemantics()
    {
        var recorder = new DummyRecorder();
        Assert.False(recorder.StartPlayback(false));
        recorder.StartRecording(0);
        recorder.Record(InputBits.Right, Facing.Right);
        recorder.Record(InputBits.LightPunch, Facing.Right);
        recorder.StopRecording();

        Assert.True(recorder.StartPlayback(loop: true));
        var seq = new List<InputBits>();
        for (int i = 0; i < 6; i++)
        {
            Assert.True(recorder.TryNext(Facing.Right, out InputBits bits));
            seq.Add(bits);
        }
        Assert.Equal(new[]
        {
            InputBits.Right, InputBits.LightPunch, InputBits.Right,
            InputBits.LightPunch, InputBits.Right, InputBits.LightPunch,
        }, seq);
        Assert.Equal(3, recorder.CompletedLoops);
        Assert.True(recorder.Playing);

        recorder.StopPlayback();
        Assert.False(recorder.Playing);
        Assert.Equal(0, recorder.Cursor);

        recorder.Clear();
        Assert.False(recorder.HasRecording);
        Assert.False(recorder.StartPlayback(false));

        recorder.StartRecording(10);
        recorder.Record(InputBits.Left, Facing.Left);
        recorder.StopRecording();
        Assert.Equal(1, recorder.FrameCount);
        recorder.StartRecording(20);
        Assert.Equal(0, recorder.FrameCount);
        recorder.Record(InputBits.Down, Facing.Left);
        recorder.StopRecording();
        Assert.Equal(1, recorder.FrameCount);
        Assert.True(recorder.StartPlayback(false));
        Assert.True(recorder.TryNext(Facing.Right, out InputBits only));
        Assert.Equal(InputBits.Down, only);
    }

    [Fact]
    public void Recorder_StopsAtFrameCapWithoutLosingExistingClip()
    {
        var recorder = new DummyRecorder();
        recorder.StartRecording(0);
        for (int i = 0; i < DummyRecorder.MaxFrames; i++)
            recorder.Record(InputBits.None, Facing.Right);
        Assert.True(recorder.Recording);
        recorder.Record(InputBits.LightPunch, Facing.Right);
        Assert.False(recorder.Recording);
        Assert.True(recorder.RecordingFull);
        Assert.Equal(DummyRecorder.MaxFrames, recorder.FrameCount);
    }

    // ── P1: playback uses normal input rules ───────────────────────

    private static FighterDefinition SimpleFighter(string id, string moveId, string commandId,
        InputBits button, CommandDirection[]? directions = null, int startup = 3, int active = 2, int recovery = 8,
        int cost = 0, bool requiresMax = false, int powerCostFrame = 0)
    {
        var command = new CommandDefinition(commandId, directions ?? Array.Empty<CommandDirection>(), button,
            maxSequenceFrames: 20, buttonToleranceFrames: 3, priority: 10, bufferLifetimeFrames: 4);
        var hit = new AttackDefinition(45, 80, 30, 25, firstActiveFrame: 0, lastActiveFrame: 1,
            height: AttackHeight.Mid, damage: 50, hitstunFrames: 14, blockstunFrames: 10, hitstopFrames: 5);
        var move = new MoveDefinition(moveId, commandId, startup, active, recovery,
            MoveAllowedStates.Standing | MoveAllowedStates.Crouching,
            attacks: new[] { hit }, powerCost: cost, powerCostFrame: powerCostFrame,
            requiresMaxMode: requiresMax);
        return new FighterDefinition(id, new[] { command }, new[] { move });
    }

    [Fact]
    public void RecordedInputs_ReplayDeterministicallyThroughBattleSimulation()
    {
        FighterDefinition attacker = SimpleFighter("TestAtk", "AtkPunch", "5A", InputBits.LightPunch);
        FighterDefinition dummy = SimpleFighter("TestDummy", "DummyPunch", "5A", InputBits.LightPunch);
        var roster = new FightRoster(attacker, dummy);
        var sim = new BattleSimulation(roster);
        var initial = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 40, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);

        var recorder = new DummyRecorder();
        recorder.StartRecording(0);
        var recorded = new List<InputBits>();
        // Record P2 walk forward, then light punch via the normal battle simulation.
        BattleState state = initial;
        for (int frame = 0; frame < 40; frame++)
        {
            InputBits p2 = frame is >= 2 and <= 8 ? InputBits.Right
                : frame is >= 10 and <= 13 ? InputBits.LightPunch : InputBits.None;
            recorder.Record(p2, state.Fighter(1).Facing);
            recorded.Add(p2);
            FrameInput input = new(frame, frame is >= 30 and <= 32 ? InputBits.LightPunch : InputBits.None, p2);
            state = sim.Step(state, input).State;
        }
        recorder.StopRecording();

        BattleState Replay(Action<DummyRecorder> configure)
        {
            configure(recorder);
            Assert.True(recorder.StartPlayback(false));
            BattleState replay = initial;
            for (int frame = 0; frame < 40; frame++)
            {
                Assert.True(recorder.TryNext(replay.Fighter(1).Facing, out InputBits bits));
                FrameInput input = new(frame,
                    frame is >= 30 and <= 32 ? InputBits.LightPunch : InputBits.None, bits);
                replay = sim.Step(replay, input).State;
            }
            return replay;
        }

        BattleState a = Replay(r => r.DirectionMode = DummyRecordDirectionMode.World);
        BattleState b = Replay(r => r.DirectionMode = DummyRecordDirectionMode.World);
        Assert.Equal(a.Fighters, b.Fighters);
        Assert.Equal(state.Fighters, a.Fighters);
        // Relative playback with the same facing is identical as well.
        BattleState c = Replay(r => r.DirectionMode = DummyRecordDirectionMode.Relative);
        Assert.Equal(state.Fighters, c.Fighters);
    }

    [Fact]
    public void RelativePlayback_MirrorsMotionAfterSideSwap()
    {
        FighterDefinition attacker = SimpleFighter("TestAtk2", "AtkWave", "236A", InputBits.LightPunch,
            new[] { CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward });
        FighterDefinition dummy = SimpleFighter("TestDummy2", "DummyWave", "236A", InputBits.LightPunch,
            new[] { CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward });
        var roster = new FightRoster(attacker, dummy);
        var sim = new BattleSimulation(roster);

        InputBits[] motion = { InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right, InputBits.Right | InputBits.LightPunch };
        var recorder = new DummyRecorder();
        recorder.StartRecording(0);
        foreach (InputBits bits in motion)
            recorder.Record(bits, Facing.Right);
        recorder.StopRecording();

        // Dummy starts on the left side facing Right in the recording; playback puts it on the
        // right side facing Left, so Relative mode must emit Left-based forward motion.
        recorder.DirectionMode = DummyRecordDirectionMode.Relative;
        Assert.True(recorder.StartPlayback(false));
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 40, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
        bool p2Started = false;
        for (int frame = 0; frame < 20 && recorder.Playing; frame++)
        {
            Assert.True(recorder.TryNext(state.Fighter(1).Facing, out InputBits bits));
            var result = sim.Step(state, new FrameInput(frame, InputBits.None, bits));
            p2Started |= result.Events.Any(e => e.Type == BattleEventType.MoveStarted && e.SourceFighterId == 1);
            state = result.State;
        }
        Assert.True(p2Started);

        // World mode replays Right-based motion, which cannot produce the forward motion while facing Left.
        recorder.DirectionMode = DummyRecordDirectionMode.World;
        Assert.True(recorder.StartPlayback(false));
        state = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 40, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
        bool p2WorldStarted = false;
        for (int frame = 0; frame < 20 && recorder.Playing; frame++)
        {
            Assert.True(recorder.TryNext(state.Fighter(1).Facing, out InputBits bits));
            var result = sim.Step(state, new FrameInput(frame, InputBits.None, bits));
            p2WorldStarted |= result.Events.Any(e => e.Type == BattleEventType.MoveStarted && e.SourceFighterId == 1);
            state = result.State;
        }
        Assert.False(p2WorldStarted);
    }

    // ── P0: dummy AI driver uses formal AI + input path ────────────

    private sealed class DummyAiSource : IInputSource
    {
        private readonly TrainingDummyAiDriver _driver;
        private readonly FightRoster _roster;
        private readonly Func<BattleState> _state;
        public FrameInput? LastPrepared { get; private set; }
        public DummyAiSource(TrainingDummyAiDriver driver, FightRoster roster, Func<BattleState> state)
        {
            _driver = driver; _roster = roster; _state = state;
        }
        public FrameInput Prepare(int frame)
        {
            InputBits bits = _driver.Prepare(_state(), _roster);
            LastPrepared = new FrameInput(frame, InputBits.None, bits);
            return LastPrepared.Value;
        }
        public void Commit(FrameInput input)
        {
            if (LastPrepared is null || input != LastPrepared.Value)
                throw new InvalidOperationException("bad commit");
            _driver.Commit();
            LastPrepared = null;
        }
    }

    [Fact]
    public void DummyAiDriver_UsesOrdinaryInputsAndIsDeterministic()
    {
        FighterDefinition attacker = SimpleFighter("AiDummy", "AiJab", "AiCmd", InputBits.LightPunch,
            startup: 4, active: 2, recovery: 10);
        FighterDefinition opponent = SimpleFighter("AiOpponent", "OppJab", "OppCmd", InputBits.LightPunch);
        var roster = new FightRoster(attacker, opponent);
        var initial = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 40, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);

        List<BattleEvent> Run()
        {
            var events = new List<BattleEvent>();
            var session = new BattleSession(initial, simulation: new BattleSimulation(roster),
                eventsCommitted: (_, _, emitted) => events.AddRange(emitted));
            var driver = new TrainingDummyAiDriver(AiDifficulty.Expert, AiTactic.Offensive, 1, 0,
                opponent.FighterId, seed: 7);
            var source = new DummyAiSource(driver, roster, () => session.CurrentState);
            session.StepExact(120, inputSource: source);
            Assert.True(driver.NextFrame > 0);
            return events;
        }

        List<BattleEvent> first = Run();
        List<BattleEvent> second = Run();
        Assert.Contains(first, e => e.Type == BattleEventType.MoveStarted && e.SourceFighterId == 1 && e.MoveId == "OppJab");
        Assert.Equal(first, second);
    }

    // ── P3: training stats + real frame advantage ──────────────────

    private static List<(BattleState State, IReadOnlyList<BattleEvent> Events)> Simulate(
        FightRoster roster, BattleState initial, Func<int, FrameInput> inputs, int frames)
    {
        var sim = new BattleSimulation(roster);
        var history = new List<(BattleState, IReadOnlyList<BattleEvent>)>();
        BattleState state = initial;
        for (int frame = 0; frame < frames; frame++)
        {
            BattleStepResult result = sim.Step(state, inputs(state.Frame));
            history.Add((result.State, result.Events));
            state = result.State;
        }
        return history;
    }

    private static TrainingStatsTracker ObserveAll(FightRoster roster, BattleState initial,
        Func<int, FrameInput> inputs, int frames)
    {
        var tracker = new TrainingStatsTracker();
        BattleState state = initial;
        var sim = new BattleSimulation(roster);
        for (int frame = 0; frame < frames; frame++)
        {
            BattleStepResult result = sim.Step(state, inputs(state.Frame));
            tracker.Observe(new PresentationFrame(1, state.Frame, state, result.State, result.Events));
            state = result.State;
        }
        return tracker;
    }

    private static BattleState TrainingDuel(int distance = 40)
    {
        return new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -distance, Facing.Right),
            FighterState.Create(1, 1000, 0, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
    }

    [Fact]
    public void StatsTracker_ReportsRealHitAdvantageAndDamage()
    {
        FighterDefinition p1 = SimpleFighter("StatsAtk", "Jab", "5A", InputBits.LightPunch,
            startup: 2, active: 2, recovery: 18);
        FighterDefinition p2 = SimpleFighter("StatsDef", "Jab", "5A", InputBits.LightPunch);
        var roster = new FightRoster(p1, p2);
        BattleState initial = TrainingDuel(40);
        var tracker = ObserveAll(roster, initial,
            frame => new FrameInput(frame, frame < 3 ? InputBits.LightPunch : InputBits.None, InputBits.None), 80);

        Assert.Equal(TrainingMoveOutcome.Hit, tracker.LastOutcome[0]);
        Assert.True(tracker.LastHitDamage[0] > 0);
        Assert.Equal(tracker.LastHitDamage[0], tracker.ComboDamage[0]);
        Assert.Equal(tracker.LastHitDamage[0], tracker.TotalDamage[0]);
        Assert.NotNull(tracker.HitAdvantage[0]);
        Assert.Null(tracker.BlockAdvantage[0]);

        // Recompute expected advantage from actual committed states.
        var sim = new BattleSimulation(roster);
        BattleState state = initial;
        int? attackerReady = null, defenderReady = null;
        int contactFrame = -1;
        for (int frame = 0; frame < 80; frame++)
        {
            BattleStepResult result = sim.Step(state,
                new FrameInput(frame, frame < 3 ? InputBits.LightPunch : InputBits.None, InputBits.None));
            if (contactFrame < 0 && result.Events.Any(e => e.Type == BattleEventType.Hit))
                contactFrame = frame;
            if (contactFrame >= 0)
            {
                if (attackerReady is null && result.State.Fighter(0).LogicState is FighterLogicState.Standing or FighterLogicState.Crouching)
                    attackerReady = result.State.Frame;
                if (defenderReady is null && result.State.Fighter(1).LogicState is FighterLogicState.Standing or FighterLogicState.Crouching)
                    defenderReady = result.State.Frame;
            }
            state = result.State;
        }
        Assert.Equal(defenderReady - attackerReady, tracker.HitAdvantage[0]);
    }

    [Fact]
    public void StatsTracker_SeparatesHitAndBlockAdvantageByActualRecovery()
    {
        FighterDefinition p1 = SimpleFighter("StatsAtk2", "Jab", "5A", InputBits.LightPunch,
            startup: 2, active: 2, recovery: 14);
        FighterDefinition p2 = SimpleFighter("StatsDef2", "Jab", "5A", InputBits.LightPunch);
        var roster = new FightRoster(p1, p2);
        BattleState initial = TrainingDuel(40);
        // P2 holds back (Right while facing Left) to guard.
        var tracker = ObserveAll(roster, initial,
            frame => new FrameInput(frame, frame < 3 ? InputBits.LightPunch : InputBits.None, InputBits.Right), 80);

        Assert.Equal(TrainingMoveOutcome.Block, tracker.LastOutcome[0]);
        Assert.NotNull(tracker.BlockAdvantage[0]);
        Assert.Null(tracker.HitAdvantage[0]);
        Assert.Equal(0, tracker.TotalDamage[0]);
    }

    [Fact]
    public void StatsTracker_ReportsWhiffAndCancelOutcomes()
    {
        FighterDefinition p1 = SimpleFighter("StatsWhiff", "Jab", "5A", InputBits.LightPunch,
            startup: 2, active: 2, recovery: 12);
        FighterDefinition p2 = SimpleFighter("StatsWhiffDef", "Jab", "5A", InputBits.LightPunch);
        var roster = new FightRoster(p1, p2);
        var tracker = ObserveAll(roster, TrainingDuel(400),
            frame => new FrameInput(frame, frame < 3 ? InputBits.LightPunch : InputBits.None, InputBits.None), 40);
        Assert.Equal(TrainingMoveOutcome.Whiff, tracker.LastOutcome[0]);

        // Cancel outcome: next MoveStarted arrives while previous move was still active.
        var cancelTracker = new TrainingStatsTracker();
        BattleState before = new(0, new[]
        {
            FighterState.Create(0, 1000, -40, Facing.Right) with
            {
                LogicState = FighterLogicState.Active, MoveId = "A", PhaseRemainingFrames = 2, MoveStartedFrame = 0
            },
            FighterState.Create(1, 1000, 0, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
        BattleState after = new BattleState(1, new[]
        {
            before.Fighter(0) with
            {
                LogicState = FighterLogicState.Startup, MoveId = "B", PhaseRemainingFrames = 3, MoveStartedFrame = 1
            },
            before.Fighter(1),
        }, before.StateVersion);
        cancelTracker.Observe(new PresentationFrame(1, 0, before, after, new[]
        {
            new BattleEvent(0, 0, BattleEventType.MoveStarted, 0, 1, "B", 0),
        }));
        Assert.Equal(TrainingMoveOutcome.Cancel, cancelTracker.LastOutcome[0]);
    }

    [Fact]
    public void StatsTracker_TracksMeterSpendAndGain()
    {
        var tracker = new TrainingStatsTracker();
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 40, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
        BattleState spent = new BattleState(1,
            new[] { state.Fighter(0) with { Power = 1000 }, state.Fighter(1) }, state.StateVersion);
        BattleState next = new BattleState(2,
            new[] { spent.Fighter(0) with { Power = 400 }, spent.Fighter(1) }, state.StateVersion);
        BattleState gained = new BattleState(3,
            new[] { next.Fighter(0) with { Power = 520 }, next.Fighter(1) }, state.StateVersion);
        tracker.Observe(new PresentationFrame(1, 0, state, spent));
        tracker.Observe(new PresentationFrame(1, 1, spent, next));
        tracker.Observe(new PresentationFrame(1, 2, next, gained));
        Assert.Equal(600, tracker.LastPowerSpend[0]);
        Assert.Equal(120, tracker.LastPowerGain[0]);
    }

    // ── P2: dynamic move list ──────────────────────────────────────

    [Fact]
    public void MoveList_TerryCoversAllCategoriesWithoutDuplicatesOrOmissions()
    {
        FighterDefinition terry = LoadTerry();
        IReadOnlyList<MoveListEntry> entries = MoveListBuilder.Build(terry);
        foreach (MoveListCategory category in Enum.GetValues<MoveListCategory>())
            Assert.Contains(entries, e => e.Category == category);

        var moveIds = entries.SelectMany(e => e.MoveIds).ToList();
        Assert.Equal(terry.Moves.Count, moveIds.Count);
        Assert.Equal(moveIds.Count, moveIds.Distinct(StringComparer.Ordinal).Count());
        Assert.All(terry.Moves, move => Assert.Contains(move.MoveId, moveIds));

        // The pause list expands variants rather than borrowing timing from the primary entry.
        var seats = new FightRoster(terry, LoadTerry("mode2"));
        for (int seat = 0; seat < 2; seat++)
        {
            var rows = MoveListBuilder.BuildRows(seats, seat);
            Assert.Equal(seats.Fighter(seat).Moves.Count, rows.Count);
            Assert.Equal(18, rows.Count(row => row.ActionBufferFrames == 11));
            Assert.Equal(seat == 0 ? 12 : 10, rows.Count(row => row.ActionBufferFrames == 5));
            Assert.All(rows, row =>
            {
                Assert.Equal(row.Move.ActionBufferFrames ?? 0, row.ActionBufferFrames);
                Assert.Equal(row.Move.StartupFrames + row.Move.ActiveFrames + row.Move.RecoveryFrames,
                    row.FrameData.TotalFrames);
            });
        }

        // Same-command close/far variants collapse into one row while crouch/air stay separate.
        var standLight = entries.Single(e => e.MoveIds.Contains("TerryStandLightPunch205"));
        Assert.Contains("TerryStandLightPunch200", standLight.MoveIds);
        Assert.Equal("A", standLight.Notation);
        Assert.Equal(MoveListCategory.Normal, standLight.Category);
        var crouchLight = entries.Single(e => e.MoveIds.Contains("TerryCrouchLightPunch400"));
        Assert.NotEqual(standLight.MoveIds[0], crouchLight.MoveIds[0]);

        // Normal + MAX state share the same command row with explicit resource/condition data.
        var geyser = entries.Single(e => e.MoveIds.Contains("TerryPowerGeyserWeak3000"));
        Assert.Contains("TerryMaxPowerGeyser3050Weak", geyser.MoveIds);
        Assert.Equal(MoveListCategory.Super, geyser.Category);
        Assert.Equal(1000, geyser.PowerCost);
        Assert.Equal(1000, geyser.PowerCostInMaxMode);
        Assert.True(geyser.Conditions.HasFlag(MoveListCondition.HasMaxStateVariant));
        Assert.True(geyser.Conditions.HasFlag(MoveListCondition.ClearsMaxMode));
        Assert.NotEmpty(geyser.VariantNames);

        // MAX activation, throw, follow-ups, alias notation and movement entries.
        Assert.Single(entries, e => e.Category == MoveListCategory.Max &&
            e.MoveIds.Contains("TerryMaxActivate750"));
        Assert.Contains(entries, e => e.Category == MoveListCategory.Throw &&
            e.MoveIds.Contains("TerryHeavyPunchThrow800"));
        var followUp = entries.Single(e => e.MoveIds.Contains("TerryMaxBusterWolf3255"));
        Assert.Equal(MoveListCategory.FollowUp, followUp.Category);
        Assert.True(followUp.IsFollowUp);
        Assert.Equal("TerryMaxBusterWolf3250", followUp.ParentMoveId);
        Assert.False(string.IsNullOrEmpty(followUp.ParentNotation));
        var buster = entries.Single(e => e.MoveIds.Contains("TerryPowerBusterWolf3200"));
        Assert.Equal("↓↘→↓↘→A/C", buster.Notation);

        // Follow-up moves never appear as independent command rows.
        Assert.DoesNotContain(entries, e => e.Category != MoveListCategory.FollowUp &&
            e.MoveIds.Any(id => id is "TerryPowerBusterWolf3205" or "TerryMaxBusterWolf3255"));
    }

    [Fact]
    public void MoveList_UsesAuthoredNameThenLocalizationThenFallback()
    {
        var command = new CommandDefinition("NameCmd", Array.Empty<CommandDirection>(), InputBits.LightPunch, priority: 5);
        var hit = new AttackDefinition(45, 80, 30, 25, firstActiveFrame: 0, lastActiveFrame: 1,
            damage: 30, hitstunFrames: 12, blockstunFrames: 8);
        var authored = new MoveDefinition("SynthHeroAuthoredMove99", "NameCmd", 3, 2, 8,
            attacks: new[] { hit }, displayName: "Hero Authored");
        var unnamed = new MoveDefinition("SynthHeroRisingKick", "NameCmd", 3, 2, 8,
            attacks: new[] { hit });
        // Two variants of the same command would trigger ordering rules only when body distance differs;
        // use one fighter per assertion scenario.
        var defAuthored = new FighterDefinition("SynthHero", new[] { command }, new[] { authored });
        var defUnnamed = new FighterDefinition("SynthHero", new[] { command }, new[] { unnamed });

        var authoredEntry = MoveListBuilder.Build(defAuthored, key => "LOCALIZED").Single(e => e.Category == MoveListCategory.Normal);
        Assert.Equal("Hero Authored", authoredEntry.Name);

        var localizedEntry = MoveListBuilder.Build(defUnnamed, key => key == "move.SynthHeroRisingKick" ? "Localized Kick" : null).Single(e => e.Category == MoveListCategory.Normal);
        Assert.Equal("Localized Kick", localizedEntry.Name);

        var fallbackEntry = MoveListBuilder.Build(defUnnamed, _ => null).Single(e => e.Category == MoveListCategory.Normal);
        Assert.Equal("Rising Kick", fallbackEntry.Name);
    }

    [Fact]
    public void MoveList_SyntheticCharacterWithDistinctStructuresBuildsAllCategories()
    {
        var commands = new[]
        {
            new CommandDefinition("5A", Array.Empty<CommandDirection>(), InputBits.LightPunch, priority: 5),
            new CommandDefinition("5C", Array.Empty<CommandDirection>(), InputBits.HeavyPunch, priority: 5),
            new CommandDefinition("236A", new[] { CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward }, InputBits.LightPunch, maxSequenceFrames: 20, priority: 8),
            new CommandDefinition("236B", new[] { CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward }, InputBits.LightKick, maxSequenceFrames: 20, priority: 8),
            new CommandDefinition("236236A", new[] { CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward, CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward }, InputBits.LightPunch, maxSequenceFrames: 48, priority: 20),
            new CommandDefinition("ThrowCmd", new[] { CommandDirection.Back, CommandDirection.Forward }, InputBits.HeavyPunch, priority: 5),
            new CommandDefinition("MaxCmd", Array.Empty<CommandDirection>(), InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch, priority: 11),
            new CommandDefinition("FollowCmd", Array.Empty<CommandDirection>(), InputBits.LightKick, priority: 4),
        };
        var hit = new AttackDefinition(45, 80, 30, 25, firstActiveFrame: 0, lastActiveFrame: 1,
            height: AttackHeight.Mid, damage: 40, hitstunFrames: 14, blockstunFrames: 10, hitstopFrames: 5);
        var superHit = new AttackDefinition(55, 90, 40, 35, firstActiveFrame: 0, lastActiveFrame: 2,
            height: AttackHeight.Mid, damage: 120, hitstunFrames: 20, blockstunFrames: 14, hitstopFrames: 9);
        var moves = new[]
        {
            new MoveDefinition("SynthJab", "5A", 3, 2, 8, MoveAllowedStates.Standing, attacks: new[] { hit }),
            new MoveDefinition("SynthSweep", "5C", 5, 2, 14, MoveAllowedStates.Crouching, attacks: new[] { hit }),
            new MoveDefinition("SynthWavePunch", "236A", 10, 2, 16, MoveAllowedStates.GroundIdle, attacks: new[] { hit }),
            new MoveDefinition("SynthSuper", "236236A", 12, 3, 22, MoveAllowedStates.GroundIdle,
                attacks: new[] { superHit }, powerCost: 1000, superPause: new SuperPauseDefinition(12, 12)),
            new MoveDefinition("SynthSuperMax", "236236A", 12, 4, 20, MoveAllowedStates.GroundIdle,
                attacks: new[] { superHit }, powerCost: 1000, powerCostInMaxMode: 500,
                requiresMaxMode: true, clearsMaxMode: true, superTier: SuperTier.Max),
            new MoveDefinition("SynthGrab", "ThrowCmd", 2, 2, 10, MoveAllowedStates.Standing,
                throws: new[] { new ThrowDefinition("SynthGrabThrow", FixedPoint.FromInt(60), 0, 1, 80) }),
            new MoveDefinition("SynthMax", "MaxCmd", 4, 1, 10, MoveAllowedStates.GroundIdle,
                maxMode: new MaxModeDefinition(1000, 0, 600)),
            new MoveDefinition("SynthLauncher", "236B", 8, 3, 20, MoveAllowedStates.GroundIdle,
                attacks: new[] { hit }, contactTransition: new MoveContactTransition("SynthFollow", 0, 20)),
            new MoveDefinition("SynthFollow", "FollowCmd", 4, 2, 10, MoveAllowedStates.GroundIdle,
                attacks: new[] { hit }, isFollowUp: true),
        };
        var fighter = new FighterDefinition("SynthHero", commands, moves);
        IReadOnlyList<MoveListEntry> entries = MoveListBuilder.Build(fighter, _ => null);

        Assert.Equal(moves.Length, entries.SelectMany(e => e.MoveIds).Count());
        Assert.Equal(moves.Length, entries.SelectMany(e => e.MoveIds).Distinct().Count());
        Assert.Contains(entries, e => e.Category == MoveListCategory.Normal && e.MoveIds.Contains("SynthJab"));
        Assert.Contains(entries, e => e.Category == MoveListCategory.Normal && e.MoveIds.Contains("SynthSweep"));
        Assert.Contains(entries, e => e.Category == MoveListCategory.Special && e.MoveIds.Contains("SynthWavePunch"));
        Assert.Contains(entries, e => e.Category == MoveListCategory.Special && e.MoveIds.Contains("SynthLauncher"));
        Assert.Contains(entries, e => e.Category == MoveListCategory.Throw && e.MoveIds.Contains("SynthGrab"));
        Assert.Contains(entries, e => e.Category == MoveListCategory.Max && e.MoveIds.Contains("SynthMax"));
        var super = entries.Single(e => e.MoveIds.Contains("SynthSuper"));
        Assert.Contains("SynthSuperMax", super.MoveIds);
        Assert.Equal(1000, super.PowerCost);
        Assert.Equal(500, super.PowerCostInMaxMode);
        Assert.True(super.Conditions.HasFlag(MoveListCondition.HasMaxStateVariant));
        Assert.True(super.Conditions.HasFlag(MoveListCondition.ClearsMaxMode));
        Assert.True(super.Conditions.HasFlag(MoveListCondition.MaxTier));
        var follow = entries.Single(e => e.MoveIds.Contains("SynthFollow"));
        Assert.Equal(MoveListCategory.FollowUp, follow.Category);
        Assert.Equal("SynthLauncher", follow.ParentMoveId);
        Assert.Equal("↓↘→B", follow.ParentNotation);
        // Fallback names are readable even without any localization or displayName.
        Assert.Contains(entries, e => e.Category == MoveListCategory.Normal && e.Name == "Synth Jab");
        Assert.Contains(entries, e => e.Category == MoveListCategory.Super && e.Name == "Synth Super");
    }

    [Fact]
    public void DisplayName_LoadsFromSchemaV2_AndAuthoringViewExposesIt()
    {
        var terry = LoadTerry();
        const string minimal = """
        {
          "schemaVersion": 2, "fighterId": "EditorName", "displayName": "Name Test",
          "movement": {
            "walkForwardSpeed": {"numerator": 2, "denominator": 1},
            "walkBackwardSpeed": {"numerator": 2, "denominator": 1},
            "preJumpFrames": {"numerator": 3, "denominator": 1},
            "shortHopInitialVelocity": {"numerator": 4, "denominator": 1},
            "highJumpInitialVelocity": {"numerator": 13, "denominator": 2},
            "jumpGravity": {"numerator": 1, "denominator": 2},
            "horizontalJumpSpeed": {"numerator": 3, "denominator": 1}
          },
          "commands": [{
            "commandId": "KickCmd", "directions": [], "buttons": ["LightKick"],
            "maxSequenceFrames": 20, "buttonToleranceFrames": 3, "priority": 10,
            "bufferLifetimeFrames": 8, "chargeHoldFrames": 0, "chargeReleaseToleranceFrames": 3
          }],
          "moves": [{
            "moveId": "EditorNameKick", "commandId": "KickCmd", "displayName": "Named Kick",
            "allowedFrom": "Standing,Crouching", "startupFrames": 6, "activeFrames": 2,
            "recoveryFrames": 12, "powerCost": 0, "attacks": [], "cancels": [], "throws": [], "projectiles": []
          }]
        }
        """;
        var loaded = FighterAuthoring.Load(minimal, "named.json");
        Assert.True(loaded.Ok);
        Assert.Equal("Named Kick", loaded.View!.FindMove("EditorNameKick")!.DisplayName);
        Assert.Equal("Named Kick", loaded.View.ToJson().Contains("Named Kick") ? "Named Kick" : "");
        Assert.True(FighterDataLoader.TryLoadDocument(minimal, "named.json", out var loadedDoc, out _));
        Assert.Equal("Named Kick", loadedDoc.Definition.FindMoveById("EditorNameKick")!.DisplayName);
        Assert.Throws<ArgumentException>(() => new MoveDefinition("Bad", "KickCmd", 1, 1, 1,
            displayName: "   "));

        string legacy = minimal.Replace("\"schemaVersion\": 2", "\"schemaVersion\": 1");
        Assert.False(FighterDataLoader.TryLoadDocument(legacy, "legacy-name.json", out _, out var error));
        Assert.Contains("displayName", error!.FieldPath);
    }

    // ── training isolation ─────────────────────────────────────────

    [Fact]
    public void TrainingRulesAndSettings_DoNotAffectStandardBattlePath()
    {
        FighterDefinition p1 = SimpleFighter("IsoAtk", "Jab", "5A", InputBits.LightPunch, startup: 1, active: 2, recovery: 8);
        FighterDefinition p2 = SimpleFighter("IsoDef", "Jab", "5A", InputBits.LightPunch);
        var roster = new FightRoster(p1, p2);
        var initial = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 0, Facing.Left) with { Health = 10 },
        }, BattleState.CreateDefault().StateVersion);

        // Standard simulation (no TrainingRules) still ends on lethal damage even if a recorder exists.
        var recorder = new DummyRecorder();
        recorder.StartRecording(0);
        recorder.Record(InputBits.Down, Facing.Left);
        recorder.StopRecording();
        var standard = new BattleSimulation(roster);
        BattleState state = initial;
        bool knockout = false;
        for (int frame = 0; frame < 20 && !knockout; frame++)
        {
            var result = standard.Step(state, new FrameInput(frame, frame == 0 ? InputBits.LightPunch : InputBits.None, InputBits.None));
            knockout |= result.Events.Any(e => e.Type == BattleEventType.Knockout);
            state = result.State;
        }
        Assert.True(knockout);

        // TrainingRules only matter when explicitly supplied.
        var training = new TrainingRules { PreventKnockout = true };
        var trainingSim = new BattleSimulation(roster, training: training);
        BattleState trainingState = initial;
        bool trainingKnockout = false;
        for (int frame = 0; frame < 20; frame++)
        {
            var result = trainingSim.Step(trainingState, new FrameInput(frame, frame == 0 ? InputBits.LightPunch : InputBits.None, InputBits.None));
            trainingKnockout |= result.Events.Any(e => e.Type == BattleEventType.Knockout);
            trainingState = result.State;
        }
        Assert.False(trainingKnockout);
        Assert.Equal(1, trainingState.Fighter(1).Health);
    }
}
