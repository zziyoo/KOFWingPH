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
    }
}
