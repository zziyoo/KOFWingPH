using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Simulation;
using Xunit;
using static NewKOF.BattleCore.Tests.ContactGroupContractTests;

namespace NewKOF.BattleCore.Tests;

public sealed class HitOnlyContactGroupTests
{
    private static JsonArray Attacks(JsonNode doc) => doc["moves"]![0]!["attacks"]!.AsArray();

    private static JsonNode Segmented(int first = 0, int second = 0, int third = 0)
    {
        var doc = WithGroups(first, second, third);
        var attacks = Attacks(doc);
        attacks[0]!["contactSegment"] = 1;
        attacks[1]!["contactSegment"] = 2;
        attacks[2]!["contactSegment"] = 31;
        return doc;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void WhiffLeavesTheNextSegmentLiveAndAHitClosesTheMove(int seat)
    {
        var far = Play(Start(Segmented(), 50), seat);
        Assert.Empty(far[6].Contacts);
        Assert.Empty(far[7].Contacts);
        var late = Assert.Single(Settled(far));
        Assert.Equal((13, BattleEventType.Hit, 17), (late.Frame, late.Type, late.Amount));
        Assert.Equal(2, Assert.Single(far[22].Contacts).AttackIndex);
        Assert.Equal(983, far[^1].State.Fighter(1 - seat).Health);

        var close = Play(Start(Segmented()), seat, guardFromFrame: 15);
        var early = Assert.Single(Settled(close));
        Assert.Equal((6, BattleEventType.Hit, 11), (early.Frame, early.Type, early.Amount));
        Assert.Equal(1, Assert.Single(close[15].Contacts).AttackIndex);
        Assert.Equal(2, Assert.Single(close[22].Contacts).AttackIndex);
        Assert.Equal(989, close[^1].State.Fighter(1 - seat).Health);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(0, 31)]
    [InlineData(1, 31)]
    public void BlockSpendsOnlyTheCurrentSegmentEvenWithZeroChip(int seat, int group)
    {
        var doc = Segmented(group, group, group);
        Attacks(doc)[0]!["guardDamage"] = 0;
        var release = Play(Start(doc), seat, blockFirst: true);
        Assert.Equal(new[] { (6, BattleEventType.Blocked, 0), (15, BattleEventType.Hit, 17) },
            Settled(release).Select(e => (e.Frame, e.Type, e.Amount)));
        Assert.Equal(983, release[^1].State.Fighter(1 - seat).Health);

        var held = Play(Start(doc), seat, guardFromFrame: 6);
        var blocks = Settled(held);
        Assert.Equal(new[] { (6, 0), (15, 2), (24, 2) }, blocks.Select(e => (e.Frame, e.Amount)));
        Assert.All(blocks, e => Assert.Equal((BattleEventType.Blocked, seat, 1 - seat),
            (e.Type, e.SourceFighterId, e.TargetFighterId)));
        Assert.Equal(996, held[^1].State.Fighter(1 - seat).Health);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void DuplicateBoxesAndLaterWindowsInASpentSegmentCannotSettleAgain(int seat)
    {
        var doc = Segmented();
        var attacks = Attacks(doc);
        attacks[1]!["contactSegment"] = 1;
        attacks.Add(attacks[0]!.DeepClone());
        var steps = Play(Start(doc), seat, blockFirst: true);
        Assert.Equal(1, Assert.Single(steps[15].Contacts).AttackIndex);
        Assert.Equal(new[] { (6, BattleEventType.Blocked, 2), (22, BattleEventType.Hit, 23) },
            Settled(steps).Select(e => (e.Frame, e.Type, e.Amount)));
        Assert.Equal(975, steps[^1].State.Fighter(1 - seat).Health);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void InterveningGroupPreservesWhetherTheFirstGroupActuallyHit(int seat)
    {
        var doc = Segmented(1, 2, 1);
        var hit = Play(Start(doc), seat);
        Assert.Equal(new[] { 11, 17 }, Settled(hit).Select(e => e.Amount));
        Assert.Equal(2, Assert.Single(hit[24].Contacts).AttackIndex);
        var block = Play(Start(doc), seat, blockFirst: true);
        Assert.Equal(new[] { (BattleEventType.Blocked, 2), (BattleEventType.Hit, 17), (BattleEventType.Hit, 23) },
            Settled(block).Select(e => (e.Type, e.Amount)));
        Assert.Equal(958, block[^1].State.Fighter(1 - seat).Health);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RepeatAndConfirmedCancelHaveFreshSegmentsAndHitGroups(int seat)
    {
        var doc = Segmented(7, 7, 7);
        var follow = doc["moves"]![1]!["attacks"]![0]!;
        follow["contactGroup"] = 7;
        follow["contactSegment"] = 1;
        var repeat = Play(Start(doc), seat, blockFirst: true, repeat: true);
        Assert.Equal(new[] { (6, 2), (15, 17), (46, 11) }, Settled(repeat).Select(e => (e.Frame, e.Amount)));
        var cancel = Play(Start(doc), seat, cancel: true);
        Assert.Equal(new[] { ("WindowStrike", 11), ("FollowUp", 29) },
            Settled(cancel).Select(e => (e.MoveId!, e.Amount)));
        Assert.Equal("FollowUp", cancel[11].State.Fighter(seat).MoveId);
    }

    private static void Reject(JsonNode doc)
    {
        var json = doc.ToJsonString();
        var error = Assert.Throws<FighterDataException>(() => FighterDataLoader.LoadDocument(json, "segment-test"));
        var view = FighterAuthoring.Load(json, "segment-test");
        Assert.False(view.Ok);
        Assert.Equal(error.FieldPath, view.Diagnostic!.FieldPath);
        Assert.Contains("moves[0]", error.FieldPath);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(32)]
    [InlineData(0)]
    [InlineData(null)]
    public void InvalidOrMissingSegmentAlongsidePositiveSegmentsFails(int? value)
    {
        var doc = Segmented();
        if (value.HasValue) Attacks(doc)[1]!["contactSegment"] = value.Value;
        else Attacks(doc)[1]!.AsObject().Remove("contactSegment");
        Reject(doc);
    }

    [Fact]
    public void OneSegmentCannotSpanGroupsAndExplicitGroupsCannotMixWithZero()
    {
        var doc = Segmented(1, 2, 1);
        Attacks(doc)[1]!["contactSegment"] = 1;
        Reject(doc);
        Reject(Segmented(0, 2, 0));
    }

    [Fact]
    public void ImportedHitDefsWithMoveHitResetCannotOptIn()
    {
        var doc = Document(Imported);
        var controllers = doc["moves"]![0]!["sourceProgram"]!["controllers"]!.AsArray();
        Assert.Contains(controllers, c => c!["kind"]!.GetValue<string>() == "movehitreset");
        Start(doc);
        foreach (var attack in Attacks(doc))
            attack!["contactSegment"] = attack["contactGroup"]!.GetValue<int>();
        Reject(doc);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NeitherProjectilePayloadNorMeleeSharingAProjectileMoveMayOptIn(bool payload)
    {
        var doc = Document();
        var projectile = JsonNode.Parse("""
            {"projectileTypeId":"TestShot","speedX":{"numerator":1,"denominator":1},
             "speedY":{"numerator":0,"denominator":1},"lifetimeFrames":10,"maxAlive":1,"spawnAtActiveFrame":0}
            """)!;
        projectile["hit"] = Attacks(doc)[0]!.DeepClone();
        doc["moves"]![0]!["projectiles"]!.AsArray().Add(projectile);
        Start(doc);
        if (payload) projectile["hit"]!["contactSegment"] = 1;
        else foreach (var attack in Attacks(doc)) attack!["contactSegment"] = 1;
        Reject(doc);
    }
}
