using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using Xunit;
using static NewKOF.BattleCore.Tests.ContactGroupContractTests;

namespace NewKOF.BattleCore.Tests;

public sealed class TrainingContactMeterTests
{
    private static JsonNode Segmented(int group = 0)
    {
        var doc = Document("docs/examples/SegmentedStrike.fighter.json");
        foreach (var box in Attacks(doc)) box!["contactGroup"] = group;
        return doc;
    }

    private static JsonArray Attacks(JsonNode doc) => doc["moves"]![0]!["attacks"]!.AsArray();

    // Observe the actual MatchSession commits, including the two frozen steps after each impact.
    private sealed class Trace
    {
        public readonly TrainingMeterHistory Meter = new();
        public readonly FightRoster Roster;
        public readonly BattleStepResult[] Steps;
        public readonly List<MeterFrame> Frames = new();

        public Trace(JsonNode doc, int seat = 0, int distance = 20, bool blockFirst = true,
            bool hold = false, bool source = false, bool repeat = false)
        {
            var fighter = FighterDataLoader.LoadDocument(doc.ToJsonString(), "meter").Definition;
            Roster = new FightRoster(fighter, fighter);
            var match = Start(doc, distance, frame =>
            {
                Meter.Observe(frame, Roster);
                Meter.Observe(frame, Roster);
                Frames.Add(Meter.Latest);
            });
            Steps = Play(match, seat, blockFirst, repeat: repeat, source: source,
                guardFromFrame: hold ? 6 : int.MaxValue);
            Assert.Equal(Steps.Length, Meter.Count);
            Assert.Equal(Steps.Select(s => s.FrameBefore), Frames.Select(f => f.Frame));
            Assert.Equal(Settled(Steps).Select(e => e.Frame),
                Frames.Where(f => f.Side(seat).Has(MeterMark.Contact)).Select(f => f.Frame));
        }

        public MeterCell At(int frame, int seat = 0) => Frames[frame].Side(seat);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void GuardedWholeMoveStillShowsANewSegmentEvenWhenItMisses(int seat)
    {
        var doc = Segmented();
        Attacks(doc)[1]!["offsetForward"]!["numerator"] = 150;
        var trace = new Trace(doc, seat);
        Assert.Equal(new[] { 6, 22 }, Settled(trace.Steps).Select(e => e.Frame));
        foreach (int frame in new[] { 15, 16 })
        {
            Assert.Empty(trace.Steps[frame].Contacts);
            Assert.Equal(MeterPhase.Active, trace.At(frame, seat).Phase);
        }
    }

    [Theory]
    [InlineData(7)]
    [InlineData(31)]
    public void GuardedPositiveGroupDoesNotShowDuplicateBoxesOrRepeatedSegmentAsLive(int group)
    {
        var doc = Segmented(group);
        var boxes = Attacks(doc);
        boxes[1]!["contactSegment"] = 1;
        boxes.Add(boxes[0]!.DeepClone());
        var trace = new Trace(doc);
        Assert.Equal(new[] { 6, 22 }, Settled(trace.Steps).Select(e => e.Frame));
        Assert.Equal(2, FighterBoxes.GetActiveHitboxesWithIndex(trace.Steps[9].State.Fighter(0),
            trace.Roster.Fighter(0)).Count);
        foreach (int frame in new[] { 9, 15, 16 })
            Assert.Equal(MeterPhase.Recovery, trace.At(frame).Phase);
    }

    [Fact]
    public void SourceLatchHidesFreshPayloadUntilMoveHitReset()
    {
        var doc = Document(Imported);
        doc["moves"]![0]!["sourceProgram"]!["controllers"]![2]!["condition"] =
            JsonNode.Parse("""{"kind":"number","value":"0","args":[]}""");
        var trace = new Trace(doc, distance: 30, blockFirst: false, source: true);
        Assert.Single(Settled(trace.Steps));
        Assert.Equal(3, Assert.Single(trace.Steps[9].Contacts).AttackIndex);
        Assert.Equal(MeterPhase.Recovery, trace.At(9).Phase);
        Assert.Equal(StrikeStatus.SourceLatched, trace.At(9).Strike.Status);
        var reset = new Trace(Document(Imported), distance: 30, blockFirst: false, source: true);
        Assert.True(reset.At(9).Has(MeterMark.Contact));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 31)]
    [InlineData(1, 0)]
    [InlineData(1, 31)]
    public void GuardSpendsOneSegmentWhileHitLocksTheWholeGroup(int seat, int group)
    {
        var doc = Segmented(group);
        Attacks(doc)[2]!["contactSegment"] = 31;
        var held = new Trace(doc, seat, hold: true);
        Assert.Equal(new[] { 6, 15, 24 }, Settled(held.Steps).Select(e => e.Frame));
        Assert.Equal(994, held.Steps[^1].State.Fighter(1 - seat).Health);
        foreach (var (frame, segment) in new[] { (6, 1), (15, 2), (24, 31) })
        {
            Assert.Equal(MeterPhase.Active, held.At(frame, seat).Phase);
            Assert.Equal(MeterPhase.Block, held.At(frame, 1 - seat).Phase);
            Assert.Equal(new StrikeObservation(StrikeStatus.SegmentSpent, group, segment), held.At(frame, seat).Strike);
            Assert.True(held.At(frame + 1, seat).Frozen);
            Assert.True(held.At(frame + 2, seat).Frozen);
            Assert.Equal(MeterPhase.Recovery, held.At(frame + 3, seat).Phase);
            Assert.Equal(held.At(frame, seat).Strike, held.At(frame + 3, seat).Strike);
        }
        Assert.Equal(0x40000003u, held.Steps[24].State.Fighter(1 - seat).SettledContactSegments);
        int Ready(int id) => held.Frames.Skip(25).First(f => f.Side(id).Phase == MeterPhase.Ready).Frame;
        Assert.Equal(Ready(1) - Ready(0), held.Meter.AdvantageP1);

        var release = new Trace(doc, seat);
        Assert.Equal(new[] { (6, BattleEventType.Blocked), (15, BattleEventType.Hit) },
            Settled(release.Steps).Select(e => (e.Frame, e.Type)));
        Assert.Equal(981, release.Steps[^1].State.Fighter(1 - seat).Health);
        Assert.Equal(StrikeStatus.SegmentSpent, release.At(9, seat).Strike.Status);
        Assert.Equal(MeterPhase.Active, release.At(15, seat).Phase);
        Assert.Equal(MeterPhase.Hit, release.At(15, 1 - seat).Phase);
        Assert.Equal(new StrikeObservation(StrikeStatus.HitLocked, group, 2), release.At(15, seat).Strike);
        Assert.Single(release.Steps[24].Contacts);
        Assert.Equal(MeterPhase.Ready, release.At(24, 1 - seat).Phase);
        Assert.Equal(new StrikeObservation(StrikeStatus.HitLocked, group, 31), release.At(24, seat).Strike);
        Assert.Equal(MeterPhase.Recovery, release.At(24, seat).Phase);
    }

    [Fact]
    public void SimultaneousSpentAndLiveBoxesInEitherOrderStillShowTheLiveWhiff()
    {
        foreach (bool spentFirst in new[] { true, false })
        {
            var doc = Segmented();
            var boxes = Attacks(doc);
            var spent = boxes[1]!.DeepClone();
            spent["contactSegment"] = 1;
            boxes[1]!["offsetForward"]!["numerator"] = 150;
            boxes.Insert(spentFirst ? 1 : 2, spent);
            var trace = new Trace(doc);
            Assert.Single(trace.Steps[15].Contacts);
            Assert.Empty(trace.Steps[15].ContactBoxes);
            Assert.Equal(new StrikeObservation(StrikeStatus.HitOnlyReady, 0, 2), trace.At(15).Strike);
            Assert.Equal(MeterPhase.Active, trace.At(15).Phase);
            Assert.Equal(StrikeStatus.HitLocked, trace.At(22).Strike.Status);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InterleavedLabelsLockIndependentlyAndRespectExplicitLegacyMode(bool hitOnly)
    {
        var doc = WithGroups(1, 2, 1);
        if (hitOnly)
            for (int i = 0; i < 3; i++) Attacks(doc)[i]!["contactSegment"] = i + 1;
        var old = new Trace(doc);
        doc["schemaVersion"] = 3;
        if (!hitOnly) doc["moves"]![0]!["contactLock"] = "HitOrBlock";
        var current = new Trace(doc);
        Assert.Equal(old.Frames, current.Frames);
        Assert.Equal(hitOnly ? StrikeStatus.SegmentSpent : StrikeStatus.ContactLocked, current.At(9).Strike.Status);
        Assert.Equal(hitOnly ? StrikeStatus.HitLocked : StrikeStatus.ContactLocked, current.At(15).Strike.Status);
        Assert.Equal(2, current.At(15).Strike.Group);
        Assert.Equal(hitOnly ? MeterPhase.Active : MeterPhase.Recovery, current.At(24).Phase);
        Assert.Equal(1, current.At(24).Strike.Group);
        Assert.Equal(hitOnly ? new[] { 2, 17, 23 } : new[] { 2, 17 }, Settled(current.Steps).Select(e => e.Amount));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FirstWhiffDoesNotConsumeOrCarryHistoryIntoTheNextExecution(bool segmented)
    {
        var doc = segmented ? Segmented() : Document();
        var trace = new Trace(doc, distance: 50, blockFirst: false, repeat: true);
        Assert.Equal(new[] { 13, 53 }, Settled(trace.Steps).Select(e => e.Frame));
        foreach (int offset in new[] { 0, 40 })
        {
            Assert.Equal(segmented ? StrikeStatus.HitOnlyReady : StrikeStatus.HitOrBlockReady,
                trace.At(offset + 6).Strike.Status);
            Assert.Equal(MeterPhase.Active, trace.At(offset + 7).Phase);
            Assert.Equal(segmented ? StrikeStatus.HitLocked : StrikeStatus.ContactLocked,
                trace.At(offset + 22).Strike.Status);
            Assert.Equal(MeterPhase.Recovery, trace.At(offset + 22).Phase);
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    public void StepExactAndRewindFromGuardOrImpactMatchCommittedCells(int seat, bool segmented)
    {
        var doc = segmented ? Segmented() : Document();
        var trace = new Trace(doc, seat, repeat: true);
        var meter = new TrainingMeterHistory();
        var exact = Start(doc, framePresented: f => meter.Observe(f, trace.Roster));
        foreach (var step in trace.Steps)
        {
            exact.StepExact(1, _ => step.Input);
            Assert.Equal(trace.Frames[step.FrameBefore], meter.Latest);
            Assert.Equal(BattleCheckpoint.Write(step.State), BattleCheckpoint.Write(exact.CurrentRound!.CurrentState));
        }

        foreach (int start in segmented ? new[] { 6, 15 } : new[] { 6 })
        {
            // First commit rewinds the live history to a snapshot inside hitstop.
            var state = BattleCheckpoint.Read(BattleCheckpoint.Write(trace.Steps[start].State));
            var sim = new BattleSimulation(trace.Roster);
            foreach (var step in trace.Steps.Skip(start + 1))
            {
                var next = sim.Step(state, step.Input);
                var frame = new PresentationFrame(1, state.Frame, state, next.State, next.Events);
                meter.Observe(frame, trace.Roster);
                Assert.Equal(state.Frame - start, meter.Count);
                Assert.Equal(trace.Frames[state.Frame].Side(seat), meter.Latest.Side(seat));
                Assert.Equal(BattleCheckpoint.Write(step.State), BattleCheckpoint.Write(next.State));
                state = next.State;
            }
        }
    }

    [Fact]
    public void ACorrectedCommitAtTheSameFrameReplacesTheOldLock()
    {
        var guarded = new Trace(Segmented());
        var hit = new Trace(Segmented(), blockFirst: false);
        var meter = new TrainingMeterHistory();
        foreach (var trace in new[] { hit, guarded })
        {
            var step = trace.Steps[6];
            var frame = new PresentationFrame(1, 6, trace.Steps[5].State, step.State, step.Events);
            meter.Observe(frame, trace.Roster);
            meter.Observe(frame, trace.Roster);
            Assert.Equal(1, meter.Count);
            Assert.Equal(trace.At(6).Strike, meter.Latest.P1.Strike);
        }
        Assert.Equal(StrikeStatus.SegmentSpent, meter.Latest.P1.Strike.Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MirroringPositionsMidMoveKeepsTheTargetAndLocks(bool guarded)
    {
        var doc = Segmented(7);
        Attacks(doc)[1]!["contactSegment"] = 1;
        var trace = new Trace(doc, blockFirst: guarded);
        var before = trace.Steps[10].State;
        var swapped = new BattleState(before.Frame, before.Fighters.Select(f => f with
        {
            Facing = f.Facing == Facing.Left ? Facing.Right : Facing.Left,
            PositionX = -f.PositionX
        }).ToArray(), before.StateVersion);
        var sim = new BattleSimulation(trace.Roster);
        foreach (var step in trace.Steps.Skip(11).Take(15))
        {
            var next = sim.Step(swapped, step.Input);
            trace.Meter.Observe(new PresentationFrame(1, swapped.Frame, swapped, next.State, next.Events), trace.Roster);
            Assert.Equal(step.Events, next.Events);
            var cell = trace.Meter.Latest.P1;
            var expected = trace.At(swapped.Frame);
            Assert.Equal((expected.Phase, expected.Marks, expected.Strike), (cell.Phase, cell.Marks, cell.Strike));
            swapped = next.State;
        }
    }

    [Fact]
    public void ACheckpointWithoutSegmentHistoryCannotReopenAnIncompatibleLiveBox()
    {
        // A v2 guard has the same start stamp and a zero group mask. It carries
        // no evidence that a specific v3 segment is still available.
        var old = new Trace(Document());
        var before = BattleCheckpoint.Read(BattleCheckpoint.Write(old.Steps[6].State));
        var fighter = FighterDataLoader.LoadDocument(Segmented().ToJsonString(), "mismatched-roster").Definition;
        var roster = new FightRoster(fighter, fighter);
        var sim = new BattleSimulation(roster);
        var meter = new TrainingMeterHistory();
        foreach (var original in old.Steps.Skip(7).Take(10))
        {
            var step = sim.Step(before, original.Input);
            meter.Observe(new PresentationFrame(1, before.Frame, before, step.State, step.Events), roster);
            Assert.Empty(step.ContactBoxes);
            if (before.Frame == 15)
            {
                Assert.Single(step.Contacts);
                Assert.Equal(StrikeStatus.MissingHistory, meter.Latest.P1.Strike.Status);
                Assert.Equal(MeterPhase.Recovery, meter.Latest.P1.Phase);
            }
            before = step.State;
        }
    }
}
