using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Simulation;
using Xunit;
using static NewKOF.BattleCore.Tests.ContactGroupContractTests;

namespace NewKOF.BattleCore.Tests;

public sealed class ContactGroupAuthoringTests
{
    private static JsonNode Template() => Document("docs/examples/SegmentedStrike.fighter.json");

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void MissingPolicyKeepsOldDefaultsAndNewAuthoringOnlyLocksOnHit(int legacyVersion)
    {
        var legacy = Document();
        legacy["schemaVersion"] = legacyVersion;
        var oldSteps = Play(Start(legacy), 0, blockFirst: true, repeat: true);
        Assert.Equal(new[] { (6, 2), (46, 11) }, Settled(oldSteps).Select(e => (e.Frame, e.Amount)));

        var doc = Template();
        var view = FighterAuthoring.Load(doc.ToJsonString()).View!;
        Assert.Equal(3, view.SchemaVersion);
        Assert.Equal(new[] { 1, 2, 3 }, view.Moves[0].Attacks.Select(a => a.ContactSegment));
        Assert.Equal(1, Assert.Single(view.Moves[1].Attacks).ContactSegment);
        var newSteps = Play(Start(doc), 0, blockFirst: true, repeat: true);
        Assert.Equal(new[] { (6, 2), (15, 17), (46, 11) }, Settled(newSteps).Select(e => (e.Frame, e.Amount)));

        doc["moves"]![0]!["contactLock"] = "HitOnly";
        var explicitHit = Play(Start(doc), 0, blockFirst: true, repeat: true);
        Assert.Equal(Settled(newSteps), Settled(explicitHit));
    }

    [Fact]
    public void ExplicitLegacyPolicyRestoresTheBlockLockWithoutGuessingSegments()
    {
        var doc = Document();
        doc["schemaVersion"] = 3;
        Reject(doc);
        doc["moves"]![0]!["contactLock"] = "HitOrBlock";
        var steps = Play(Start(doc), 1, blockFirst: true, repeat: true);
        Assert.Equal(new[] { (6, BattleEventType.Blocked), (46, BattleEventType.Hit) },
            Settled(steps).Select(e => (e.Frame, e.Type)));
    }

    [Theory]
    [InlineData("HitOrBlock")]
    [InlineData("hitonly")]
    [InlineData("BlockOnly")]
    public void RejectUnknownFlagsOrLegacyLockWithExplicitSegments(string policy)
    {
        var doc = Template();
        doc["moves"]![0]!["contactLock"] = policy;
        Reject(doc);
    }

    [Fact]
    public void IncompleteNewSegmentsAndNewFlagsOnOldDocumentsFailClosed()
    {
        var doc = Template();
        var attacks = doc["moves"]![0]!["attacks"]!;
        attacks[0]!.AsObject().Remove("contactSegment");
        Reject(doc);
        attacks[0]!["contactSegment"] = 0;
        Reject(doc);
        var legacy = Document();
        legacy["moves"]![0]!["contactLock"] = "HitOnly";
        Reject(legacy);
    }

    private static void Reject(JsonNode doc)
    {
        string json = doc.ToJsonString();
        var error = Assert.Throws<FighterDataException>(() => FighterDataLoader.LoadDocument(json, "schema"));
        Assert.Contains("moves[0]", error.FieldPath);
        Assert.False(FighterAuthoring.Load(json).Ok);
    }
}
