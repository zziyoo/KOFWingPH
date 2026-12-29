using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Training;
using NewKOF.O2;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class ProjectileMatchReplayTests
{
    // With the default starts at ±120, the response ends before the 14-unit attack
    // box reaches it. Only the forward edge of the 36-unit clash box reaches in time.
    private const int ReflectFrame = 15;
    private const int Frames = 60;

    private static FightRoster Roster(bool extendedBox = true, bool enhanced = true)
    {
        string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
            "data", "r17", "R17EditorExample.fighter.json"));
        var caster = JsonNode.Parse(json)!;
        var defender = JsonNode.Parse(json)!;
        if (extendedBox)
            caster["moves"]![4]!["projectiles"]![0]!["interaction"]!["clashHitbox"] = JsonNode.Parse("""
                {
                  "minX": { "numerator": -8, "denominator": 1 },
                  "maxX": { "numerator": 36, "denominator": 1 },
                  "minY": { "numerator": -8, "denominator": 1 },
                  "maxY": { "numerator": 8, "denominator": 1 }
                }
                """);
        if (enhanced)
            defender["moves"]![5]!["reversals"]![0]!["reflectionDamageMultiplier"] = 1.5m;
        return new FightRoster(FighterDataLoader.Load(caster.ToJsonString()),
            FighterDataLoader.Load(defender.ToJsonString()), usePlayerRecoveryRules: true);
    }

    private static BattleStepResult Advance(MatchSession match, InputBits p2)
    {
        match.RoundInputBuffer.Sample(match.CurrentBattleState!.Frame == 0 ? LightKick : None, p2);
        Assert.Equal(1, match.Advance(FixedStepScheduler.FixedStepSeconds, match.RoundInputBuffer));
        return match.CurrentRound!.LastCommittedStep!;
    }

    private static void SameFrame(BattleStepResult expected, BattleStepResult actual)
    {
        Assert.Equal(expected.Input, actual.Input);
        Assert.Equal(expected.Events, actual.Events);
        Assert.Equal(expected.EventAnchors, actual.EventAnchors);
        Assert.Equal(expected.ContactBoxes, actual.ContactBoxes);
        Assert.Equal(BattleCheckpoint.Write(expected.State), BattleCheckpoint.Write(actual.State));
    }

    [Theory]
    [InlineData(false, false, ReflectFrame, 1000, 960)]
    [InlineData(true, false, ReflectFrame, 960, 1000)]
    [InlineData(true, true, ReflectFrame, 940, 1000)]
    [InlineData(false, true, 21, 940, 1000)] // A later response reaches the ordinary attack box.
    public void RecordedResponseUsesTheMoveWindowAndReplaySurvivesRestart(
        bool extendedBox, bool enhanced, int responseFrame, int p1Health, int p2Health)
    {
        var roster = Roster(extendedBox, enhanced);
        var match = new MatchSession(new MatchRules(), (_, _) => roster);
        match.StartMatch();
        var clip = new DummyRecorder();
        clip.StartRecording(0);
        var live = new List<BattleStepResult>();
        for (int frame = 0; frame < Frames; frame++)
        {
            var facing = match.CurrentBattleState!.Fighter(1).Facing;
            var step = Advance(match, frame == responseFrame ? HeavyPunch : None);
            clip.Record(step.Input.Player2, facing);
            live.Add(step);
        }
        clip.StopRecording();
        var events = live.SelectMany(step => step.Events).ToArray();
        bool returned = p2Health == 1000;
        Assert.Equal(returned ? 1 : 0, events.Count(e => e.Type == BattleEventType.ProjectileReflected));
        var hit = Assert.Single(events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal((returned ? 1 : 0, returned ? 0 : 1, enhanced ? 60 : 40),
            (hit.SourceFighterId, hit.TargetFighterId, hit.Amount));
        Assert.Equal(p1Health, live[^1].State.Fighter(0).Health);
        Assert.Equal(p2Health, live[^1].State.Fighter(1).Health);

        match.RestartMatch();
        Assert.True(clip.StartPlayback(loop: false));
        foreach (var step in live)
        {
            Assert.True(clip.TryNext(match.CurrentBattleState!.Fighter(1).Facing, out var bits));
            SameFrame(step, Advance(match, bits));
        }
        Assert.False(clip.Playing);
        Assert.True(match.IsFrameSyncIntact);
    }

    [Fact]
    public void LateReflectReplacesPredictedDamageAndBothWritersResumeTheReturningShot()
    {
        var roster = Roster();
        var match = new MatchSession(new MatchRules(), (_, _) => roster);
        match.StartMatch();
        var initial = BattleCheckpoint.Write(match.CurrentBattleState!);
        var live = Enumerable.Range(0, Frames)
            .Select(frame => Advance(match, frame == ReflectFrame ? HeavyPunch : None)).ToArray();
        var returned = Assert.Single(live, s => s.Events.Any(e => e.Type == BattleEventType.ProjectileReflected)).State;
        var shot = Assert.Single(returned.Projectiles);
        Assert.Equal((1, 0, 1), (shot.OwnerFighterId, shot.DefinitionOwner, shot.ReflectionCount));
        foreach (var codec in new[] { ReplayV29.Trace, ReplayV29.Fields })
            Assert.Throws<NotSupportedException>(() => JsonSerializer.SerializeToUtf8Bytes(returned, codec));

        var beforeInput = BattleCheckpoint.Write(live[ReflectFrame - 1].State);
        var prediction = BattleCheckpoint.Read(beforeInput);
        var sim = new BattleSimulation(roster);
        while (prediction.Frame < 40)
            prediction = sim.Step(prediction, FrameInput.Empty(prediction.Frame)).State;
        Assert.Equal(960, prediction.Fighter(1).Health);
        Assert.Equal(1000, prediction.Fighter(0).Health);

        // Replace the speculative suffix from the late input, then separately
        // restore mid-flight with each writer, after the response already ran.
        foreach (var bytes in new[] { beforeInput, BattleCheckpoint.Write(returned), BattleCheckpoint.WriteHistorical(returned) })
        {
            var state = BattleCheckpoint.Read(bytes);
            var replay = new BattleSimulation(Roster());
            while (state.Frame < Frames)
            {
                var expected = live[state.Frame];
                var corrected = replay.Step(state, expected.Input);
                SameFrame(expected, corrected);
                state = corrected.State;
            }
            Assert.Equal(940, state.Fighter(0).Health);
            Assert.Equal(1000, state.Fighter(1).Health);
            Assert.Empty(state.Projectiles);
        }

        match.RestartMatch();
        match.StepExact(returned.Frame, frame => live[frame].Input);
        Assert.Equal(BattleCheckpoint.Write(returned), BattleCheckpoint.Write(match.CurrentBattleState!));
        match.RestartMatch();
        Assert.Empty(match.RoundInputBuffer.History);
        Assert.Equal(initial, BattleCheckpoint.Write(match.CurrentBattleState!));
    }
}
