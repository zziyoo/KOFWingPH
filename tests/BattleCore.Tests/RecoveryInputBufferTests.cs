using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class RecoveryInputBufferTests
{
    private const InputBits A = InputBits.LightPunch, B = InputBits.LightKick;
    private const InputBits C = InputBits.HeavyPunch, D = InputBits.HeavyKick;
    private const int Start = 100, Finish = 138;

    [Theory]
    [InlineData(0, "AB", "CD", "Blow")]
    [InlineData(1, "CD", "AB", "Roll")]
    [InlineData(0, "AB", "B", "TapB")]
    [InlineData(1, "B", "A", "TapA")]
    [InlineData(0, "AB", "2A", "LowA")]
    [InlineData(1, "A", "AB", "Roll")]
    public void OnlyLatestCompleteActionSurvivesAcrossLongRecovery(int seat, string first, string last, string move)
    {
        var log = Run(Define(), seat, (27, first), (31, last));
        Assert.Equal(new[] { (Start, "Owner"), (Finish, move) }, Starts(log, seat));
    }

    [Theory]
    [InlineData(0, "66", "44", false, FighterLogicState.BackDash)]
    [InlineData(1, "44", "66", true, FighterLogicState.Running)]
    [InlineData(0, "44", "66", false, FighterLogicState.Standing)]
    [InlineData(1, "AB", "66", false, FighterLogicState.Standing)]
    [InlineData(1, "66", "44", false, FighterLogicState.BackDash)]
    public void LatestDirectionUsesTheRealHeldForwardGateAndNeverFallsBack(
        int seat, string first, string last, bool holdForward, FighterLogicState expected)
    {
        var cases = new[] { (5, first), (13, last) };
        var log = Run(Define(), seat, cases, holdForward ? 15 : null);
        Assert.Equal(expected, log[Finish - Start].State.Fighter(seat).LogicState);
        Assert.Single(Starts(log, seat));
    }

    [Theory]
    [InlineData(0, "268", 1)]
    [InlineData(0, "248", -1)]
    [InlineData(1, "268", -1)]
    [InlineData(1, "248", 1)]
    public void FullyReleasedHyperHopKeepsTheIntendedRelativeDirection(int seat, string motion, int worldSign)
    {
        var log = Run(Define(), seat, (6, motion));
        Assert.Equal(FighterLogicState.PreJump, log[Finish - Start].State.Fighter(seat).LogicState);
        var airborne = log.Select(s => s.State.Fighter(seat)).First(fighter => fighter.LogicState == FighterLogicState.Airborne);
        Assert.Equal(JumpKind.HyperHop, airborne.JumpKind);
        Assert.Equal(worldSign, Math.Sign(airborne.VelocityX.RawValue));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void OneDirectionOrAnIncompleteJumpDoesNotEraseACompleteCommand(int seat)
    {
        var log = Run(Define(), seat, (27, "AB"), (30, "6"), (34, "2"));
        Assert.Equal(new[] { (Start, "Owner"), (Finish, "Roll") }, Starts(log, seat));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(1, null)]
    public void ZeroAndHistoricalV1DoNotKeepActionCompletionQueue(int schema, int? frames)
    {
        var log = Run(Define(schema), 0, new[] { (6, "AB"), (10, "248") }, actionBuffer: frames);
        Assert.Single(Starts(log, 0));
        Assert.DoesNotContain(log, s => s.State.Fighter(0).LogicState == FighterLogicState.PreJump);
    }

    [Theory]
    [InlineData(0, 1000, true)]
    [InlineData(1, 0, false)]
    public void LatestMotionStillNeedsMeterAndDoesNotFallBackToAnOlderTap(int seat, int power, bool fires)
    {
        var log = Run(Define(), seat, new[] { (27, "AB"), (31, "236C") }, power: power);
        var starts = Starts(log, seat);
        Assert.Equal(fires ? new[] { (Start, "Owner"), (Finish, "Paid") } : new[] { (Start, "Owner") }, starts);
        Assert.Equal(0, log[^1].State.Fighter(seat).Power);
    }

    [Theory]
    [InlineData(31)]
    [InlineData(35)]
    public void ExcludedTargetDoesNotReplaceAnEarlierAllowedActionOrLeakAsDelayedStock(int press)
    {
        var log = Run(Define(blacklist: true), 0, (27, "A"), (press, "B"));
        Assert.Equal(new[] { (Start, "Owner"), (Finish, "TapA") }, Starts(log, 0));
    }

    [Fact]
    public void FreshManualInputAtTheFirstControlFrameDoesNotGetMistakenForBlacklistedQueueing()
    {
        var log = Run(Define(blacklist: true), 0, (27, "A"), (38, "B"));
        Assert.Equal(new[] { (Start, "Owner"), (Finish, "TapB") }, Starts(log, 0));
    }

    [Theory]
    [InlineData(37, false)]
    [InlineData(38, true)]
    public void ExcludedTargetNeedsANewLegalInputInsteadOfOrdinaryElevenFrameReplay(int press, bool fires)
    {
        var log = Run(Define(blacklist: true), 0, (press, "B"));
        Assert.Equal(fires ? new[] { (Start, "Owner"), (Finish, "TapB") } : new[] { (Start, "Owner") }, Starts(log, 0));
    }


    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void CutInContinuesToRetainTheOwnersOnlyRealInput(bool motion, bool opponent)
    {
        string p = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "data", "characters", "terry98-mvp-d-default", "default.fighter.json"));
        if (!File.Exists(p)) return; // Local imported sprite/character data are deliberately not committed.
        FighterDefinition fighter = motion ? QueuedMoveFixture.Load(p, "TerryPowerWave1000")
            : FighterDataLoader.Load(File.ReadAllText(p), p);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(100, new[] {
            FighterState.Create(0, 1000, -125, Facing.Right) with {Power = 2000},
            FighterState.Create(1, 1000, 125, Facing.Left) with {Power = 2000},
        }, BattleState.CurrentStateVersion);
        if (opponent)
        {
            var fighters = state.Fighters.ToArray();
            var jab = fighter.FindMoveById("TerryStandLightPunch205")!;
            fighters[1] = fighters[1] with { MoveId = jab.MoveId, LogicState = FighterLogicState.Recovery,
                MoveStartedFrame = state.Frame - (jab.TotalFrames - 8), MoveElapsedFrames = jab.TotalFrames - 8,
                PhaseRemainingFrames = 8 };
            state = new BattleState(state.Frame, fighters, state.StateVersion);
        }
        List<string> trace = new();
        var starts = new List<BattleEvent>();
        for (int t = opponent ? 0 : -3; t < 48; t++)
        {
            var own = t == 0 ? A | B | C : motion ? t switch {
                1 => InputBits.Down, 2 => InputBits.Down | InputBits.Right,
                3 => InputBits.Right | A, _ => InputBits.None,
            } : t == 2 ? B : InputBits.None;
            var step = sim.Step(state, new FrameInput(state.Frame, own, opponent && t == 1 ? D : InputBits.None));
            state = step.State;
            var f = state.Fighter(opponent ? 1 : 0);
            var pending = f.RecoveryInput;
            starts.AddRange(step.Events.Where(e => e.Type == BattleEventType.MoveStarted));
            trace.Add($"{t}/{state.Frame - 1}: {f.LogicState} {f.MoveId} {f.PhaseRemainingFrames} slot={pending?.Kind}:{pending?.Command?.Match.CommandId} ct={pending?.CompletedAt} [{string.Join(',', f.RecognitionState.Buffer.Select(b => $"{b.Match.CommandId}:{b.Match.RecognizedFrame}:{b.Match.ButtonFrame}:{b.Consumed}"))}]");
        }
        var expected = motion ? "TerryPowerWave1000" : "TerryStandLightKick230";
        Assert.True(starts.Any(e => opponent ? e.MoveId!.StartsWith("TerryStandHeavyKick") && e.Frame == 116 : e.MoveId == expected && e.Frame == 130), string.Join(Environment.NewLine, trace));
    }

    [Fact]
    public void AResolvedMotionSurvivesACrossUpAndAnAuthoredMoveFacesTheOpponentOnStart()
    {
        var f = Define();
        var sim = new BattleSimulation(new FightRoster(f, f));
        var state = new BattleState(Start, new[] {
            FighterState.Create(0, 1000, -100, Facing.Right) with { Power = 1000 },
            FighterState.Create(1, 1000, 100, Facing.Left),
        }, BattleState.CurrentStateVersion);
        for (int t = 0; t <= 38; t++)
        {
            if (t == 30)
            {
                var fighters = state.Fighters.ToArray();
                fighters[1] = fighters[1] with { LogicState = FighterLogicState.Airborne,
                    PositionY = 150, VelocityX = -29, JumpKind = JumpKind.HighJump };
                state = new BattleState(state.Frame, fighters, state.StateVersion);
            }
            var step = sim.Step(state, new FrameInput(state.Frame, t switch {
                0 => D, 27 => InputBits.Down, 28 => InputBits.Down | InputBits.Right,
                29 => InputBits.Right | C, _ => InputBits.None,
            }, InputBits.None));
            state = step.State;
        }
        Assert.True(state.Fighter(1).PositionX < state.Fighter(0).PositionX);
        Assert.Equal("Paid", state.Fighter(0).MoveId);
        Assert.Equal(Facing.Left, state.Fighter(0).Facing);
        Assert.Equal(Finish, state.Fighter(0).MoveStartedFrame);
    }


    [Theory]
    [InlineData(70)]
    [InlineData(1200)]
    public void ARealCounterHitOrKoClearsTheArmedCommandRatherThanReleasingItAfterStun(int counterDamage)
    {
        var f = Define(counterDamage: counterDamage);
        var sim = new BattleSimulation(new FightRoster(f, f));
        var state = new BattleState(Start, new[] {
            FighterState.Create(0, 1000, -22, Facing.Right),
            FighterState.Create(1, 1000, 22, Facing.Left),
        }, BattleState.CurrentStateVersion);
        var started = new List<BattleEvent>();
        bool captured = false, hit = false;
        for (int t = 0; t < 59; t++)
        {
            var step = sim.Step(state, new FrameInput(state.Frame, t == 0 ? D : t == 2 ? A | B : InputBits.None,
                t == 1 ? C : InputBits.None));
            state = step.State;
            if (t == 2) captured = state.Fighter(0).RecoveryInput?.Command?.Match.CommandId == "AB";
            if (step.Events.Any(e => e.Type == BattleEventType.Hit && e.SourceFighterId == 1))
            {
                hit = true;
                Assert.Null(state.Fighter(0).RecoveryInput);
                Assert.Equal(Math.Max(0, 1000 - counterDamage), state.Fighter(0).Health);
            }
            started.AddRange(step.Events.Where(e => e.Type == BattleEventType.MoveStarted && e.SourceFighterId == 0));
        }
        Assert.True(captured);
        Assert.True(hit);
        Assert.Equal("Owner", Assert.Single(started).MoveId);
        Assert.Equal(counterDamage >= 1000, state.Round.IsFinished);
    }

    [Fact]
    public void ABlacklistedMoveCanStillUseItsExplicitCancelAndClearsTheOldOwner()
    {
        var log = Run(Define(blacklist: true, authoredCancel: true), 0, (2, "AB"), (4, "B"));
        Assert.Equal(new[] { (Start, "Owner"), (104, "TapB") }, Starts(log, 0));
        Assert.Null(log[4].State.Fighter(0).RecoveryInput);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADelayedMultiButtonDecodeCannotReadAnExcludedGestureDuringRecovery(bool excluded)
    {
        var log = Run(Define(delayedChord: true, blacklistChord: excluded), 0, (36, "AB"));
        var expected = excluded ? new[] { (Start, "Owner") } : new[] { (Start, "Owner"), (140, "Roll") };
        Assert.Equal(expected, Starts(log, 0));
        log = Run(Define(delayedChord: true, blacklistChord: excluded), 0, (40, "AB"));
        Assert.Equal(new[] { (Start, "Owner"), (144, "Roll") }, Starts(log, 0));
    }


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReleasedRunCannotBeRevivedByOneLaterForwardEdge(bool newDoubleTap)
    {
        var actions = new[] { (5, "44"), (13, "66"), (29, newDoubleTap ? "66" : "6") };
        var log = Run(Define(), 0, actions, newDoubleTap ? 31 : 29);
        Assert.Equal(newDoubleTap ? FighterLogicState.Running : FighterLogicState.Standing,
            log[Finish - Start].State.Fighter(0).LogicState);
        Assert.Single(Starts(log, 0));
    }

    private static List<BattleStepResult> Run(FighterDefinition definition, int seat, params (int Tick, string Keys)[] actions) =>
        Run(definition, seat, actions, null);

    private static List<BattleStepResult> Run(FighterDefinition definition, int seat, (int Tick, string Keys)[] actions,
        int? hold = null, int? actionBuffer = null, int power = 0)
    {
        var sim = new BattleSimulation(new FightRoster(definition, definition, actionBuffer));
        var state = new BattleState(Start, new[] {
            FighterState.Create(0, 1000, -140, Facing.Right) with {Power = power},
            FighterState.Create(1, 1000, 140, Facing.Left) with {Power = power},
        }, BattleState.CurrentStateVersion);
        InputBits forward = seat == 0 ? InputBits.Right : InputBits.Left;
        InputBits back = seat == 0 ? InputBits.Left : InputBits.Right;
        var scripted = new Dictionary<int, InputBits> { [0] = D };
        foreach (var (tick, keys) in actions)
        {
            InputBits[] edges = keys switch
            {
                "A" => [A], "B" => [B], "AB" => [A | B], "CD" => [C | D], "2A" => [InputBits.Down | A],
                "66" => [forward, InputBits.None, forward], "44" => [back, InputBits.None, back],
                "268" => [InputBits.Down, forward, InputBits.Up], "248" => [InputBits.Down, back, InputBits.Up],
                "2" => [InputBits.Down], "6" => [forward],
                "236C" => [InputBits.Down, InputBits.Down | forward, forward | C],
                _ => throw new InvalidOperationException(keys),
            };
            for (int i = 0; i < edges.Length; i++) scripted[tick + i] = edges[i];
        }
        var log = new List<BattleStepResult>();
        for (int t = 0; t < 55; t++)
        {
            InputBits keys = scripted.GetValueOrDefault(t) | (hold <= t ? forward : InputBits.None);
            var step = sim.Step(state, new FrameInput(state.Frame, seat == 0 ? keys : InputBits.None, seat == 1 ? keys : InputBits.None));
            log.Add(step);
            state = step.State;
        }
        return log;
    }

    private static IReadOnlyList<(int, string)> Starts(List<BattleStepResult> log, int seat) => log
        .SelectMany(s => s.Events).Where(e => e.Type == BattleEventType.MoveStarted && e.SourceFighterId == seat)
        .Select(e => (e.Frame, e.MoveId!)).ToArray();

    private static FighterDefinition Define(int schema = 2, bool blacklist = false, int counterDamage = 0,
        bool authoredCancel = false, bool delayedChord = false, bool blacklistChord = false)
    {
        var data = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json")))!.AsObject();
        data["fighterId"] = "RecoveryFixture";
        data["schemaVersion"] = schema;
        data["useCommandPriority"] = true;
        data["movement"]!["advancedMovement"] = JsonNode.Parse("""
            {"runForwardSpeed":{"numerator":6,"denominator":1},"runStartupFrames":3,"runStopFrames":3,"runMinimumFrames":14,
             "doubleTapWindowFrames":10,"downPrefixWindowFrames":12,"jumpDirectionBufferFrames":10,
             "hyperJumpHorizontalMultiplier":{"numerator":3,"denominator":2},
             "backDashHorizontalSpeed":{"numerator":10,"denominator":1},"backDashVerticalSpeed":{"numerator":4,"denominator":1},
             "backDashGravity":{"numerator":1,"denominator":2},"backDashHorizontalRetention":{"numerator":9,"denominator":10},
             "backDashStartupFrames":3,"backDashLandingFrames":3}
            """);
        var commands = new JsonArray(); var moves = new JsonArray();
        Add("Source", "Owner", """["HeavyKick"]""", 3, recovery: 32);
        Add("A", "TapA", """["LightPunch"]""", 3);
        Add("B", "TapB", """["LightKick"]""", 3);
        Add("AB", "Roll", """["LightPunch","LightKick"]""", 14, exact: true);
        Add("CD", "Blow", """["HeavyPunch","HeavyKick"]""", 13, exact: true);
        Add("Paid", "Paid", """["HeavyPunch"]""", 12, directions: """["Down","DownForward","Forward"]""");
        moves.Add(JsonNode.Parse("""{"moveId":"LowA","commandId":"A","allowedFrom":"Crouching","startupFrames":2,"activeFrames":4,"recoveryFrames":8,"attacks":[],"cancels":[],"throws":[],"projectiles":[]}"""));
        moves[1]!["allowedFrom"] = "Standing";
        moves[5]!["powerCost"] = 1000;
        moves[5]!["faceOpponentOnStart"] = true;
        if (blacklist) moves[2]!["excludeFromActionBuffer"] = true;

        if (delayedChord)
        {
            commands[3]!["matchHeldChord"] = true;
            commands[3]!["chordWindowFrames"] = 4;
            commands[1]!["exactButtons"] = true;
            commands[2]!["exactButtons"] = true;
        }
        if (blacklistChord) moves[3]!["excludeFromActionBuffer"] = true;
        if (authoredCancel) moves[0]!["cancels"] = JsonNode.Parse("""
            [{"targetMoveId":"TapB","windowFirstFrame":2,"windowLastFrame":5,"phases":"Active",
              "requiresHitConfirm":false,"requiresBlockConfirm":false,"allowWhiff":true,"maximumInputAge":2}]
            """);
        if (counterDamage > 0)
        {
            JsonNode attack = data["moves"]![0]!["attacks"]![0]!.DeepClone();
            attack["counterDamage"] = counterDamage;
            attack["damage"] = 20;
            attack["hitstunFrames"] = 4;
            Add("Counter", "Counter", """["HeavyPunch"]""", 3);
            moves[moves.Count - 1]!["attacks"] = new JsonArray(attack);
        }

        // This fixture deliberately opts in even the chords and paid motion to exercise the generic
        // arbiter. The shipped profiles leave those moves direct-only. Positive samples are in-window.
        if (schema == 2)
            foreach (var move in moves) move!["actionBufferFrames"] = 11;
        data["commands"] = commands; data["moves"] = moves;
        return FighterDataLoader.Load(data.ToJsonString());
        void Add(string cmd, string move, string buttons, int priority, int recovery = 8, bool exact = false, string directions = "[]")
        {
            commands.Add(JsonNode.Parse($$"""
                {"commandId":"{{cmd}}","directions":{{directions}},"buttons":{{buttons}},
                 "maxSequenceFrames":22,"buttonToleranceFrames":0,"priority":{{priority}},"bufferLifetimeFrames":1,
                 "chargeHoldFrames":0,"chargeReleaseToleranceFrames":0,"exactButtons":{{(exact ? "true" : "false")}}}
                """));
            moves.Add(JsonNode.Parse($$"""
                {"moveId":"{{move}}","commandId":"{{cmd}}","allowedFrom":"GroundIdle","startupFrames":2,"activeFrames":4,"recoveryFrames":{{recovery}},"attacks":[],"cancels":[],"throws":[],"projectiles":[]}
                """));
        }
    }
}
