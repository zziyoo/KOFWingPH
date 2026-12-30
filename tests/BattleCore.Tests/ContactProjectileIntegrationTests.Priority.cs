using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using Xunit;
using static NewKOF.BattleCore.Tests.ContactGroupContractTests;

namespace NewKOF.BattleCore.Tests;

public sealed partial class ContactProjectileIntegrationTests
{
    private static JsonNode Priority(int points, bool legacy = false, bool together = false)
    {
        var doc = together ? Together(legacy) : Fighter(legacy);
        var shot = Shots(doc)[0]!;
        shot["sourcePriorityPoints"] = points;
        Span(shot)["clashHitbox"] = shot["interaction"]!["clashHitbox"]!.DeepClone();
        return doc;
    }

    private static JsonNode ReflectingCaster()
    {
        var caster = Priority(3);
        var shot = Shots(caster)[0]!;
        // Keep the orb near the caster, with only the trade box reaching the
        // reflector. Its high damage box leaves the return alive for the recast.
        shot["speedX"]!["numerator"] = 0;
        shot["hit"]!["offsetForward"]!["numerator"] = 10;
        var box = shot["interaction"]!["clashHitbox"]!;
        box["maxX"]!["numerator"] = 34;
        Span(shot)["clashHitbox"] = box.DeepClone();
        var hurt = Span(shot)["localHitbox"]!;
        hurt["minY"]!["numerator"] = 80;
        hurt["maxY"]!["numerator"] = 90;
        return caster;
    }

    internal static (JsonNode Caster, JsonNode Rival) RollbackFixtures(string scenario) => scenario switch
    {
        "retry" => (Retry(1, 60), Retry(1, 60)),
        "reflect" => (ReflectingCaster(), Priority(1, legacy: true)),
        "guard" => (Priority(3, together: true), Priority(1, legacy: true)),
        _ => throw new ArgumentOutOfRangeException(nameof(scenario))
    };

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void BirthClashConsumesBothShotsButBothControllersReallyFired(int seat)
    {
        // The two 22-unit fronts meet exactly at the centre on F1.
        var duel = new Duel(Priority(1), seat, both: true, block: true, opponent: Priority(1, legacy: true));
        var step = duel.Steps[1];
        Assert.Equal(BattleEventType.ProjectileClash, Assert.Single(step.Events).Type);
        var anchor = Assert.Single(step.EventAnchors);
        Assert.Equal(1, anchor.ProjectileId);
        Assert.Equal(2, anchor.OtherProjectileId);
        Assert.Equal(3, step.State.NextProjectileId);
        Assert.Empty(step.State.Projectiles);
        foreach (var cell in new[] { duel.Cell(1), duel.Other(1) })
        {
            Assert.Equal(MeterPhase.Active, cell.Phase);
            Assert.False(cell.Has(MeterMark.Projectile | MeterMark.Contact));
        }
        Assert.Equal(StrikeStatus.SegmentSpent, duel.Cell(10).Strike.Status);
        Assert.Equal(StrikeStatus.HitLocked, duel.Cell(19).Strike.Status);
        Assert.Equal(981, duel.Target(39).Health);
        duel.Replay(0, 1, 10);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LateReflectTransfersASpentShotAndChangesWhichControllerCanFire(int seat)
    {
        var caster = ReflectingCaster();
        Duel Play(bool reflect) => new(caster, seat, block: true, reflect: reflect, recast: true,
            both: true, opponent: Priority(1, legacy: true));

        var prediction = Play(false);
        var confirmed = Play(true);
        var first = Assert.Single(confirmed.Steps[1].State.Projectiles);
        Assert.Equal(2, first.RemainingClashHits);
        Assert.Contains(confirmed.Steps[5].Events, e => e.Type == BattleEventType.ProjectileReflected);
        for (int f = 5; f < 35; f++)
        {
            var orb = Assert.Single(confirmed.Steps[f].State.Projectiles);
            Assert.Equal(first.ProjectileId, orb.ProjectileId);
            Assert.Equal((seat, 1 - seat, 1), (orb.DefinitionOwner, orb.OwnerFighterId, orb.ReflectionCount));
            Assert.Equal(1500000, orb.ReflectionDamageUnits);
            Assert.Equal(2, orb.RemainingClashHits);
            Assert.Equal(61 - f, orb.RemainingLifetime);
            Assert.False(confirmed.Cell(f).Has(MeterMark.Projectile));
            Assert.True(confirmed.Other(f).Has(MeterMark.Projectile));
        }
        Assert.Equal(1u, confirmed.Target(10).SettledContactSegments);
        Assert.Equal(3u, confirmed.Target(19).SettledContactSegments);
        Assert.Equal(0x80000000u, confirmed.Target(28).LastHitContactGroups);
        Assert.Equal(981, confirmed.Target(39).Health);

        // With no return the opponent re-fires and loses against the 2-point
        // original. With a return the original caster launches a fresh 3 vs 2.
        var oldWinner = Assert.Single(prediction.Steps[35].State.Projectiles);
        Assert.Equal(first.ProjectileId, oldWinner.ProjectileId);
        Assert.Equal(1, oldWinner.RemainingClashHits);
        Assert.Equal(MeterPhase.Active, prediction.Other(35).Phase);
        Assert.NotEqual(MeterPhase.Active, prediction.Cell(35).Phase);
        var step = confirmed.Steps[35];
        Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileClash);
        Assert.Equal(4, step.State.NextProjectileId);
        var fresh = Assert.Single(step.State.Projectiles);
        Assert.Equal((3, seat, 60), (fresh.ProjectileId, fresh.OwnerFighterId, fresh.RemainingLifetime));
        Assert.Equal(2, fresh.RemainingClashHits);
        Assert.Equal(MeterPhase.Active, confirmed.Cell(35).Phase);
        Assert.NotEqual(MeterPhase.Active, confirmed.Other(35).Phase);
        confirmed.CorrectPrediction(prediction, 3, 36);
        confirmed.Replay(1, 5, 10, 19, 34, 35);
        confirmed.Playback();
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void SurvivingWaveAndStrikeCanBothBeCorrectedByLateGuard(int seat, bool doubleCast)
    {
        var caster = Priority(3, together: true);
        if (doubleCast)
        {
            var extra = Shots(caster)[0]!.DeepClone();
            extra["sourceProjectileId"] = 10;
            extra["projectileTypeId"] = "Extra";
            Span(extra)["hit"]!["damage"] = 41;
            Shots(caster).Add(extra);
        }
        Duel Play(bool block) => new(caster, seat, block: block, both: true, opponent: Priority(1, legacy: true));
        var predicted = Play(false);
        var guarded = Play(true);
        var clash = guarded.Steps[3];
        // The reference outer loop is seat 0. A weak outer shot at zero
        // hits can still process the other candidate on this same tick.
        bool twoPairs = doubleCast && seat == 1;
        Assert.Equal(twoPairs ? 2 : 1, clash.Events.Count(e => e.Type == BattleEventType.ProjectileClash));
        Assert.Equal(doubleCast ? 2 : 1, clash.State.Projectiles.Count);
        Assert.Equal(2, clash.State.Projectiles[0].RemainingClashHits);
        if (doubleCast)
            Assert.Equal(twoPairs ? 2 : (int?)null, clash.State.Projectiles[1].RemainingClashHits);
        Assert.All(clash.State.Projectiles, p => Assert.Equal(seat, p.OwnerFighterId));
        foreach (var duel in new[] { predicted, guarded })
        {
            var boxes = duel.Steps[10].ContactBoxes;
            Assert.Equal(2, boxes.Count);
            Assert.Null(boxes[0].ProjectileId);
            Assert.Equal(clash.State.Projectiles[0].ProjectileId, boxes[1].ProjectileId);
            Assert.All(boxes, b => Assert.Equal(duel == guarded, b.Blocked));
            if (doubleCast)
                Assert.Equal(clash.State.Projectiles[1].ProjectileId, Assert.Single(duel.Steps[11].ContactBoxes).ProjectileId);
            Assert.Equal(1u, duel.Target(11).SettledContactSegments);
        }
        Assert.Equal(StrikeStatus.HitLocked, predicted.Cell(10).Strike.Status);
        Assert.Equal(StrikeStatus.SegmentSpent, guarded.Cell(10).Strike.Status);
        Assert.Equal(StrikeStatus.HitLocked, guarded.Cell(19).Strike.Status);
        Assert.Equal(3u, guarded.Target(19).SettledContactSegments);
        Assert.Equal(0x80000000u, guarded.Target(19).LastHitContactGroups);
        Assert.Equal(doubleCast ? 918 : 959, predicted.Target(39).Health);
        Assert.Equal(doubleCast ? 975 : 978, guarded.Target(39).Health);
        guarded.CorrectPrediction(predicted, 9, 10);
        guarded.CorrectPrediction(predicted, 9, 28);
        guarded.Replay(1, 3, 10, 19);
        guarded.Playback();
    }

    private static JsonNode Retry(int points, int life)
    {
        var doc = Priority(points);
        var shot = Shots(doc)[0]!;
        shot["lifetimeFrames"] = life;
        shot["timeline"]!["movementFrames"] = life;
        Span(shot)["lastFrame"] = life - 1;
        shot["spawnWhenEmpty"] = "SameIdUntilExit";
        doc["moves"]![2]!["recoveryFrames"] = 5;
        return doc;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SameIdCountsFrameStartOccupancyWhileClashesSpendTheRemainingBalance(int seat)
    {
        var duel = new Duel(Retry(3, 60), seat, block: true, both: true, opponent: Retry(1, 60));
        for (int f = 1; f <= 6; f++)
        {
            // Only the weaker seat fires again while the winner is still present.
            Assert.Single(duel.Steps[f].Events, e => e.Type == BattleEventType.ProjectileClash);
            Assert.Equal(MeterPhase.Active, duel.Other(f).Phase);
            Assert.False(duel.Other(f).Has(MeterMark.Contact | MeterMark.Projectile));
            Assert.Equal(f is 1 or 4 ? MeterPhase.Active : MeterPhase.Recovery, duel.Cell(f).Phase);
            if (f % 3 == 0)
            {
                Assert.Empty(duel.Steps[f].State.Projectiles);
                continue;
            }
            var live = Assert.Single(duel.Steps[f].State.Projectiles);
            Assert.Equal(3 - f % 3, live.RemainingClashHits);
            Assert.Equal(f < 4 ? 1 + seat : 5 + seat, live.ProjectileId);
            Assert.Equal(seat, live.OwnerFighterId);
        }
        Assert.Equal(9, duel.Steps[39].State.NextProjectileId);
        Assert.Equal(981, duel.Target(39).Health);
        duel.Replay(0, 1, 2, 3, 6);
        duel.Playback();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ExpiringWinnerBlocksTheSameIdUntilNextTickAndOnlyFreshShotsRegainFullPoints(int seat)
    {
        var duel = new Duel(Retry(3, 2), seat, block: true, both: true, opponent: Priority(1));
        var last = Assert.Single(duel.Steps[2].State.Projectiles);
        Assert.Equal(1, last.RemainingLifetime);
        Assert.Equal(2, last.RemainingClashHits);
        Assert.Empty(duel.Steps[3].State.Projectiles);
        Assert.Equal(3, duel.Steps[3].State.NextProjectileId);
        Assert.Equal(MeterPhase.Recovery, duel.Cell(3).Phase);
        var fresh = Assert.Single(duel.Steps[4].State.Projectiles);
        Assert.Equal(3, fresh.ProjectileId);
        Assert.Null(fresh.RemainingClashHits);
        Assert.Equal(2, fresh.RemainingLifetime);
        Assert.Equal(MeterPhase.Active, duel.Cell(4).Phase);
        Assert.Empty(duel.Steps[6].State.Projectiles);
        Assert.Equal(4, duel.Steps[39].State.NextProjectileId);
        Assert.Equal(981, duel.Target(39).Health);
        duel.Replay(1, 2, 3, 4);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void PriorityPaymentNeverChangesTheRepeatedMeleeGroupPolicy(int seat, bool legacy)
    {
        var doc = Priority(3, legacy, together: true);
        var attacks = doc["moves"]![0]!["attacks"]!.AsArray();
        for (int i = 0; i < 3; i++) attacks[i]!["contactGroup"] = i == 1 ? 7 : 4;
        var authored = FighterAuthoring.Load(doc.ToJsonString());
        Assert.True(authored.Ok, authored.Diagnostic?.Reason);
        var moves = authored.View!.Moves;
        Assert.Equal(legacy ? null : "HitOnly", moves[0].ContactLock);
        Assert.Equal(new[] { 4, 7, 4 }, moves[0].Attacks.Select(a => a.ContactGroup));
        var shot = Assert.Single(moves[2].Projectiles);
        Assert.Equal(3, shot.SourcePriorityPoints);
        Assert.Equal("SameId", shot.SpawnWhenEmpty);
        Assert.Equal(9, shot.SourceProjectileId);

        var duel = new Duel(doc, seat, block: true, both: true, opponent: Priority(1, !legacy));
        Assert.Equal(2, Assert.Single(duel.Steps[3].State.Projectiles).RemainingClashHits);
        Assert.Equal(995, duel.Target(10).Health);
        Assert.Equal(legacy ? StrikeStatus.ContactLocked : StrikeStatus.SegmentSpent, duel.Cell(10).Strike.Status);
        Assert.Equal(legacy ? 8u : 0u, duel.Target(10).LastHitContactGroups);
        Assert.Equal(legacy ? 72u : 64u, duel.Target(19).LastHitContactGroups);
        Assert.Equal(72u, duel.Target(28).LastHitContactGroups);
        Assert.Equal(legacy ? null : (uint?)7, duel.Target(28).SettledContactSegments);
        Assert.Equal(legacy ? 978 : 955, duel.Target(39).Health);
        Assert.Equal(legacy ? new[] { 10, 19 } : new[] { 10, 19, 28 }, Settled(duel.Steps).Select(e => e.Frame));
        duel.Replay(2, 10, 19);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SupplyingBoxesAndCountGatesAloneDoesNotSelectBirthTickTrading(bool legacy)
    {
        var doc = Priority(1, legacy);
        var shot = Shots(doc)[0]!;
        shot.AsObject().Remove("sourcePriorityPoints");
        var view = FighterAuthoring.Load(doc.ToJsonString()).View!;
        var authored = Assert.Single(view.Moves[2].Projectiles);
        Assert.Null(authored.SourcePriorityPoints);
        Assert.DoesNotContain("sourcePriorityPoints", JsonSerializer.Serialize(authored), StringComparison.OrdinalIgnoreCase);
        var fixedRules = new Duel(doc, 0, both: true);
        Assert.Equal(2, fixedRules.Steps[1].State.Projectiles.Count);
        Assert.Empty(fixedRules.Steps[1].EventAnchors);
        Assert.Equal(BattleEventType.ProjectileClash, Assert.Single(fixedRules.Steps[2].Events).Type);
        Assert.Equal(MeterPhase.Recovery, fixedRules.Cell(2).Phase);
        Assert.Equal(MeterPhase.Recovery, fixedRules.Other(2).Phase);
        fixedRules.Replay(0, 1);

        // Neither entry point may let a priority field authorize segmented projectile hits.
        shot["sourcePriorityPoints"] = 1;
        Span(shot)["hit"]!["contactSegment"] = 1;
        string invalid = doc.ToJsonString();
        Assert.False(FighterAuthoring.Load(invalid).Ok);
        Assert.Throws<FighterDataException>(() => FighterDataLoader.LoadDocument(invalid, "segment"));
    }
}
