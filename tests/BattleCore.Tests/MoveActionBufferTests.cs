using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

// Positive tests for the general-purpose frozen-input mechanism explicitly opt in their test
// moves in memory. They neither mutate nor rely on special/AB/CD opt-ins in the shipped profiles.
internal static class QueuedMoveFixture
{
    public static FighterDefinition Load(string path, params string[] ids)
    {
        var json = JsonNode.Parse(File.ReadAllText(path))!;
        foreach (string id in ids)
        {
            var move = json["moves"]!.AsArray().Single(m => m!["moveId"]!.GetValue<string>() == id)!;
            move["actionBufferFrames"] = ActionBufferOptions.DefaultFrames;
        }
        return FighterDataLoader.Load(json.ToJsonString(), path);
    }
}

public sealed class MoveActionBufferTests
{
    private const InputBits A = InputBits.LightPunch, B = InputBits.LightKick, D = InputBits.HeavyKick;

    private static JsonObject Fixture(int? window = null)
    {
        var doc = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json")))!.AsObject();
        doc["schemaVersion"] = 2;
        doc["useCommandPriority"] = true;
        doc["commands"] = JsonNode.Parse("""
            [{"commandId":"Owner","directions":[],"buttons":["HeavyKick"],"priority":1,"bufferLifetimeFrames":2},
             {"commandId":"Tap","directions":[],"buttons":["LightPunch"],"priority":2,"bufferLifetimeFrames":2},
             {"commandId":"Other","directions":[],"buttons":["LightKick"],"priority":3,"bufferLifetimeFrames":2}]
            """);
        doc["moves"] = JsonNode.Parse("""
            [{"moveId":"Owner","commandId":"Owner","startupFrames":2,"activeFrames":3,"recoveryFrames":10,"allowedFrom":"GroundIdle","attacks":[],"cancels":[],"throws":[],"projectiles":[]},
             {"moveId":"Tap","commandId":"Tap","startupFrames":2,"activeFrames":4,"recoveryFrames":6,"allowedFrom":"GroundIdle","attacks":[],"cancels":[],"throws":[],"projectiles":[]},
             {"moveId":"Other","commandId":"Other","startupFrames":3,"activeFrames":5,"recoveryFrames":7,"allowedFrom":"GroundIdle","attacks":[],"cancels":[],"throws":[],"projectiles":[]}]
            """);
        foreach (var command in doc["commands"]!.AsArray())
        {
            command!["maxSequenceFrames"] = 16;
            command["buttonToleranceFrames"] = 0;
            command["chargeHoldFrames"] = 0;
            command["chargeReleaseToleranceFrames"] = 0;
        }
        if (window.HasValue) doc["moves"]![1]!["actionBufferFrames"] = window.Value;
        return doc;
    }

    private static FightRoster Load(JsonObject doc, int? cap = null)
    {
        var fighter = FighterDataLoader.Load(doc.ToJsonString());
        return new FightRoster(fighter, fighter, cap);
    }

    private static string[] Run(FightRoster roster, params (int Frame, InputBits Keys)[] inputs)
    {
        var sim = new BattleSimulation(roster);
        var state = new BattleState(100, [
            FighterState.Create(0, 1000, -120, Facing.Right), FighterState.Create(1, 1000, 120, Facing.Left)
        ], BattleState.CurrentStateVersion);
        List<string> starts = new();
        for (int i = 0; i < 35; i++)
        {
            var keys = inputs.SingleOrDefault(edge => edge.Frame == i).Keys;
            var step = sim.Step(state, new FrameInput(state.Frame, keys, InputBits.None));
            starts.AddRange(step.Events.Where(e => e.Type == BattleEventType.MoveStarted)
                .Select(e => $"{e.Frame}:{e.MoveId}"));
            state = step.State;
        }
        return starts.ToArray();
    }

    [Fact]
    public void MissingMoveWindowNeverQueuesEvenANormalButDirectInputStillWorks()
    {
        var roster = Load(Fixture());
        Assert.Equal(["100:Owner"], Run(roster, (0, D), (14, A)));
        Assert.Equal(["100:Owner", "115:Tap"], Run(roster, (0, D), (15, A)));
    }

    [Theory]
    [InlineData(11, null, 11, 11, true)]
    [InlineData(11, null, 12, 11, false)]
    [InlineData(0, 11, 1, 0, false)]
    [InlineData(11, 0, 1, 0, false)]
    [InlineData(11, 4, 4, 4, true)]
    [InlineData(11, 4, 5, 4, false)]
    [InlineData(3, 12, 4, 3, false)]
    [InlineData(3, 12, 3, 3, true)]
    [InlineData(12, 12, 12, 12, true)]
    public void DisplayedWindowAgreesWithTheLastUsableTick(int configured, int? player,
        int age, int shown, bool starts)
    {
        var roster = Load(Fixture(configured), player);
        var row = MoveListBuilder.BuildRows(roster, 0).Single(e => e.Move.MoveId == "Tap");
        Assert.Equal(shown, row.ActionBufferFrames);
        Assert.Equal(starts ? new[] { "100:Owner", "115:Tap" } : new[] { "100:Owner" },
            Run(roster, (0, D), (15 - age, A)));
    }

    [Fact]
    public void BlacklistWinsEvenWithExplicitFramesAndNeverBlocksManualInput()
    {
        var doc = Fixture(11);
        doc["moves"]![1]!["excludeFromActionBuffer"] = true;
        var roster = Load(doc);
        Assert.Equal(0, MoveListBuilder.BuildRows(roster, 0).Single(e => e.Move.MoveId == "Tap").ActionBufferFrames);
        Assert.Equal(["100:Owner"], Run(roster, (0, D), (14, A)));
        Assert.Equal(["100:Owner", "115:Tap"], Run(roster, (0, D), (15, A)));
    }

    [Fact]
    public void AnUnconfiguredMoveDoesNotDisplaceAnEarlierValidQueueButCanStartManually()
    {
        var roster = Load(Fixture(11));
        Assert.Equal(["100:Owner", "115:Tap"], Run(roster, (0, D), (12, A), (14, B)));
        Assert.Equal(["100:Owner", "115:Other"], Run(roster, (0, D), (12, A), (15, B)));
    }

    [Fact]
    public void AnExplicitCancelStillStartsAnUnconfiguredMove()
    {
        var doc = Fixture();
        doc["moves"]![0]!["cancels"] = JsonNode.Parse("""
            [{"targetMoveId":"Other","windowFirstFrame":2,"windowLastFrame":4,"phases":"Active",
              "requiresHitConfirm":false,"requiresBlockConfirm":false,"allowWhiff":true,"maximumInputAge":2}]
            """);
        Assert.Equal(["100:Owner", "103:Other"], Run(Load(doc), (0, D), (3, B)));
    }

    [Fact]
    public void UnconfiguredSpecialDoesNotDegradeIntoTheEnabledNormalOnRelease()
    {
        var doc = Fixture(11);
        var motion = doc["commands"]![2]!;
        motion["buttons"] = JsonNode.Parse("""["LightPunch"]""");
        motion["directions"] = JsonNode.Parse("""["Down","DownForward","Forward"]""");
        var roster = Load(doc);
        Assert.Equal(["100:Owner"], Run(roster, (0, D), (12, InputBits.Down),
            (13, InputBits.Down | InputBits.Right), (14, InputBits.Right | A)));
        Assert.Equal(["100:Owner", "115:Other"], Run(roster, (0, D), (13, InputBits.Down),
            (14, InputBits.Down | InputBits.Right), (15, InputBits.Right | A)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(13)]
    public void EditorRejectsInvalidMoveWindowsAtTheirExactPath(int value)
    {
        var result = FighterAuthoring.Load(Fixture(value).ToJsonString());
        Assert.False(result.Ok);
        Assert.Equal("moves[1].actionBufferFrames", result.Diagnostic!.FieldPath);
    }

    [Fact]
    public void EditorAndEachSeatReadSegmentDurationsAndBufferFromLoadedMoveOnly()
    {
        var doc = Fixture();
        var first = FighterDataLoader.Load(doc.ToJsonString());
        Assert.Null(FighterAuthoring.Load(doc.ToJsonString()).View!.Moves[1].ActionBufferFrames);
        var move = doc["moves"]![1]!;
        move["startupFrames"] = 9;
        move["activeFrames"] = 3;
        move["recoveryFrames"] = 10;
        move["actionBufferFrames"] = 7;
        var second = FighterDataLoader.Load(doc.ToJsonString());
        Assert.Equal(7, FighterAuthoring.Load(doc.ToJsonString()).View!.Moves[1].ActionBufferFrames);
        var roster = new FightRoster(first, second);
        Assert.Equal((2, 4, 6, 0), Facts(0));
        Assert.Equal((9, 3, 10, 7), Facts(1));

        (int, int, int, int) Facts(int seat)
        {
            var row = MoveListBuilder.BuildRows(roster, seat).Single(e => e.Move.MoveId == "Tap");
            return (row.StartupFrames, row.ActiveFrames, row.RecoveryFrames, row.ActionBufferFrames);
        }
    }

    [Fact]
    public void SameCommandVariantsHaveSeparateIndependentRowsAndNoAveragedFrames()
    {
        var doc = Fixture(11);
        var other = doc["moves"]![2]!;
        other["commandId"] = "Tap";
        other["actionBufferFrames"] = 4;
        doc["groundBodyWidths"] = JsonNode.Parse("""
            {"front":{"numerator":16,"denominator":1},"back":{"numerator":16,"denominator":1}}
            """);
        doc["moves"]![1]!["maximumStartBodyDistance"] = JsonNode.Parse("""{"numerator":18,"denominator":1}""");
        var roster = Load(doc);
        var rows = MoveListBuilder.BuildRows(roster, 0).Where(row => row.Move.CommandId == "Tap").ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Contains(rows, row => row.Entry.Frames == "2/4/6" && row.ActionBufferFrames == 11);
        Assert.Contains(rows, row => row.Entry.Frames == "3/5/7" && row.ActionBufferFrames == 4);
        Assert.All(rows, row => Assert.Single(row.Entry.MoveIds));
        Assert.True(rows.Single(r => r.Move.MoveId == "Other").IsFarVariant);
        Assert.False(rows.Single(r => r.Move.MoveId == "Tap").IsFarVariant);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(11, true)]
    public void ThawUsesTheSameMoveOptInAndDoesNotChargeTheFreeze(int? window, bool expected)
    {
        var sim = new BattleSimulation(Load(Fixture(window)));
        var state = new BattleState(100, [
            FighterState.Create(0, 1000, -120, Facing.Right), FighterState.Create(1, 1000, 120, Facing.Left)
        ], BattleState.CurrentStateVersion, superPause: new SuperPauseState(1, 28, 28));
        for (int i = 0; i < 28; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, i == 0 ? A : InputBits.None, InputBits.None)).State;
            Assert.Null(state.Fighter(0).MoveId);
        }
        var release = sim.Step(state, FrameInput.Empty(state.Frame));
        Assert.Equal(expected ? "Tap" : null, release.State.Fighter(0).MoveId);
        Assert.Equal(release.State.Fighter(0), sim.Step(state, FrameInput.Empty(state.Frame)).State.Fighter(0));
    }
    private static FightRoster NativeRunOverlap(bool aggregateNormal = false)
    {
        var doc = Fixture(11);
        doc["movement"]!["advancedMovement"] = JsonNode.Parse("""
            {"runForwardSpeed":{"numerator":6,"denominator":1},"runStartupFrames":3,"runStopFrames":3,
             "runMinimumFrames":14,"doubleTapWindowFrames":10,"downPrefixWindowFrames":12,
             "jumpDirectionBufferFrames":10,"hyperJumpHorizontalMultiplier":{"numerator":3,"denominator":2},
             "backDashHorizontalSpeed":{"numerator":10,"denominator":1},"backDashVerticalSpeed":{"numerator":4,"denominator":1},
             "backDashGravity":{"numerator":1,"denominator":2},"backDashHorizontalRetention":{"numerator":9,"denominator":10},
             "backDashStartupFrames":3,"backDashLandingFrames":3}
            """);
        doc["commands"]!.AsArray().Add(JsonNode.Parse("""
            {"commandId":"236A","directions":["Down","DownForward","Forward"],"buttons":["LightPunch"],
             "maxSequenceFrames":35,"buttonToleranceFrames":2,"bufferLifetimeFrames":0,"priority":30,
             "chargeHoldFrames":0,"chargeReleaseToleranceFrames":0,
             "matchHeldMotion":true,"keyboardOverlapDirections":true,
             "bufferPolicy":{"preserveDuringHitPause":true,"helperTicks":6,"helperHeldDecay":1,"helperReleasedDecay":2}}
            """));
        doc["moves"]!.AsArray().Add(JsonNode.Parse("""
            {"moveId":"Wave","commandId":"236A","startupFrames":8,"activeFrames":4,"recoveryFrames":17,
             "allowedFrom":"Standing","attacks":[],"cancels":[],"throws":[],"projectiles":[]}
            """));
        if (aggregateNormal)
            doc["commands"]![1]!["chordWindowFrames"] = 2;
        return Load(doc);
    }

    [Fact]
    public void LockedCompletedNativeMotionDoesNotBecomeItsDelayedNormal()
    {
        var roster = NativeRunOverlap(aggregateNormal: true);
        Assert.Equal(["100:Owner"], Run(roster, (0, D), (8, InputBits.Down),
            (11, InputBits.Down | InputBits.Right), (14, InputBits.Right | A)));
        Assert.Equal(["100:Owner", "118:Tap"], Run(roster, (0, D), (8, InputBits.Down),
            (11, InputBits.Down | InputBits.Right), (14, InputBits.Right | A), (16, A)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FreeNativeMotionCanUseItsOneTickRunHandoffWithoutMovePreInput(bool mirror)
    {
        var roster = NativeRunOverlap();
        var sim = new BattleSimulation(roster);
        var players = new[] { FighterState.Create(0, 1000, mirror ? 120 : -120, mirror ? Facing.Left : Facing.Right),
            FighterState.Create(1, 1000, mirror ? -120 : 120, mirror ? Facing.Right : Facing.Left) };
        var state = new BattleState(0, players, BattleState.CurrentStateVersion);
        InputBits forward = mirror ? InputBits.Left : InputBits.Right;
        for (int frame = 0; frame <= 20; frame++)
        {
            InputBits input = frame switch
            {
                0 or 1 => InputBits.Down,
                10 => InputBits.Down | forward,
                18 => forward | A,
                _ => InputBits.None
            };
            state = sim.Step(state, new FrameInput(state.Frame, input, InputBits.None)).State;
            if (frame == 18)
            {
                FighterState player = state.Fighter(0);
                Assert.Equal(FighterLogicState.Running, player.LogicState);
                Assert.Equal(0, player.MovementTicks);
                Assert.Contains(player.RecognitionState.Buffer, r => r.Match.CommandId == "236A" &&
                    r.Match.ButtonFrame == 18 && r.Match.RecognizedFrame == 18 && !r.Consumed);
                Assert.Contains(player.RecognitionState.Presses, p => p.Frame == 18 && !p.PressedWhileActionLocked);
            }
        }
        Assert.Equal(0, MoveListBuilder.BuildRows(roster, 0).Single(r => r.Move.MoveId == "Wave").ActionBufferFrames);
        Assert.Equal("Wave", state.Fighter(0).MoveId);
        Assert.Equal(19, state.Fighter(0).MoveStartedFrame);
    }

    [Fact]
    public void NativeMotionCompletedInHitstopIsNotAFreeStateHandoff()
    {
        var sim = new BattleSimulation(NativeRunOverlap());
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, -120, Facing.Right),
            FighterState.Create(1, 1000, 120, Facing.Left)
        ], BattleState.CurrentStateVersion);
        for (int frame = 0; frame <= 23; frame++)
        {
            InputBits input = frame switch
            {
                0 or 1 => InputBits.Down,
                10 => InputBits.Down | InputBits.Right,
                18 => InputBits.Right | A,
                _ => InputBits.None
            };
            if (frame == 18)
            {
                var player = state.Fighter(0) with
                    { LogicState = FighterLogicState.Running, MovementTicks = 0, HitstopRemainingFrames = 1 };
                state = new BattleState(state.Frame, [player, state.Fighter(1)], state.StateVersion);
            }
            var result = sim.Step(state, new FrameInput(state.Frame, input, InputBits.None));
            Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.MoveStarted && e.MoveId == "Wave");
            state = result.State;
        }
    }
}
