using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.O2;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class ProjectileReflectClashTests
{
    private static JsonNode Example() => JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
        "data", "r17", "R17EditorExample.fighter.json")))!;

    private static JsonNode Shot(JsonNode j) => j["moves"]![4]!["projectiles"]![0]!;
    private static JsonNode Window(JsonNode j) => j["moves"]![5]!["reversals"]![0]!;
    private static JsonNode Box(int left, int right, int bottom = -5, int top = 5)
    {
        object N(int value) => new { numerator = value, denominator = 1 };
        return JsonSerializer.SerializeToNode(new { minX = N(left), maxX = N(right), minY = N(bottom), maxY = N(top) })!;
    }

    private static FighterDefinition Fighter(JsonNode? box = null, decimal? multiplier = null,
        int? limit = null, int hits = 1, int priority = 1, int freeze = 0,
        decimal outgoing = 1, decimal incoming = 1, int damage = 40)
    {
        var j = Example();
        var policy = Shot(j)["interaction"]!;
        if (box != null) policy["clashHitbox"] = box;
        if (limit.HasValue) policy["maxReflections"] = limit;
        policy["clashHits"] = hits;
        policy["priority"] = priority;
        if (multiplier.HasValue) Window(j)["reflectionDamageMultiplier"] = multiplier;
        Window(j)["targetHitstop"] = freeze;
        j["outgoingDamageMultiplier"] = outgoing;
        j["incomingDamageMultiplier"] = incoming;
        Shot(j)["hit"]!["damage"] = damage;
        Shot(j)["hit"]!["getPowerHit"] = 17;
        Shot(j)["hit"]!["givePowerHit"] = 9;
        return FighterDataLoader.Load(j.ToJsonString());
    }

    private static ProjectileState Wave(int id, int side, int x, int y = 60, int speed = 6) =>
        new(id, side, "Fireball", "Fireball", x, y, side == 0 ? speed : -speed, 0, 90);

    private static FighterState Player(int seat, int x, bool reflect = false)
    {
        var f = FighterState.Create(seat, 1000, x, seat == 0 ? Facing.Right : Facing.Left);
        return !reflect ? f : f with { LogicState = FighterLogicState.Active, MoveId = "Reflect",
            MoveStartedFrame = 0, MoveElapsedFrames = 1, PhaseRemainingFrames = 7 };
    }

    private static BattleState Duel(ProjectileState[] waves, bool first = false, bool second = false, int shift = 0) =>
        new(2, [Player(0, shift - 100, first), Player(1, shift + 100, second)], BattleState.CurrentStateVersion,
            projectiles: waves, nextProjectileId: waves.Max(p => p.ProjectileId) + 1);

    private static BattleStepResult Step(BattleSimulation sim, BattleState state) =>
        sim.Step(state, FrameInput.Empty(state.Frame));

    [Fact]
    public void EditorExposesIndependentBoxReflectionLimitAndMoveScale()
    {
        var fighter = Fighter(Box(10, 26), 1.25m, 3);
        var view = JsonNode.Parse(FighterAuthoring.FromDefinition(fighter).ToJson())!;
        Assert.NotNull(Shot(view)["interaction"]!["clashHitbox"]);
        Assert.Equal(3, (int)Shot(view)["interaction"]!["maxReflections"]!);
        Assert.Equal(1.25m, (decimal)Window(view)["reflectionDamageMultiplier"]!);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("10.001")]
    [InlineData("1.0000001")]
    [InlineData("\"2\"")]
    [InlineData("null")]
    public void InvalidMultiplierIsNotSilentlyIgnored(string raw)
    {
        var j = Example();
        Window(j)["reflectionDamageMultiplier"] = JsonNode.Parse(raw);
        var result = FighterAuthoring.Load(j.ToJsonString());
        Assert.False(result.Ok);
        Assert.Contains("reflectionDamageMultiplier", result.Diagnostic!.FieldPath);
    }

    [Fact]
    public void InvalidBoxLimitAndNonReflectBonusAreRejected()
    {
        Assert.Throws<FighterDataException>(() => Fighter(Box(9, 9)));
        Assert.Throws<FighterDataException>(() => Fighter(limit: 0));
        Assert.Throws<FighterDataException>(() => Fighter(limit: 1201));
        var j = Example();
        Window(j)["projectileResponse"] = "Destroy";
        Window(j)["reflectionDamageMultiplier"] = 1.25m;
        Assert.False(FighterAuthoring.Load(j.ToJsonString()).Ok);
    }

    [Theory]
    [InlineData(20, 30, 31, true)]    // attack boxes miss, forward boxes meet
    [InlineData(-3, 3, 18, false)]    // attack boxes overlap, clash boxes miss
    [InlineData(0, 12, 18, false)]    // touching edges have no area
    public void OrdinaryWavesUseMirroredClashBoxesOnly(int left, int right, int start, bool clash)
    {
        var fighter = Fighter(Box(left, right));
        var sim = new BattleSimulation(new(fighter, fighter));
        var result = Step(sim, Duel([Wave(1, 0, -start), Wave(2, 1, start)]));
        Assert.Equal(clash ? 0 : 2, result.State.Projectiles.Count);
        Assert.Equal(clash ? 1 : 0, result.Events.Count(e => e.Type == BattleEventType.ProjectileClash));
        Assert.Empty(result.ContactBoxes);
        Assert.All(result.State.Fighters, f => Assert.Equal((1000, 0, 0), (f.Health, f.Power, f.Combo.Count)));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(8, false)]
    public void FastCrossingUsesCommonTimeAndPositiveArea(int height, bool clash)
    {
        var fighter = Fighter(Box(-2, 2, -2, 2));
        var sim = new BattleSimulation(new(fighter, fighter));
        var a = Wave(1, 0, -24, 40, 48) with { VelocityY = 40 };
        var b = Wave(2, 1, 24, 60 + height, 48);
        var result = Step(sim, Duel([a, b]));
        Assert.Equal(clash ? 0 : 2, result.State.Projectiles.Count);
        if (clash)
        {
            var anchor = Assert.Single(result.EventAnchors);
            Assert.Equal(FixedPoint.Zero, anchor.X);
            Assert.InRange(anchor.Y.RawValue, FixedPoint.FromInt(59).RawValue, FixedPoint.FromInt(61).RawValue);
        }
        var original = Fighter();
        Assert.Equal(2, Step(new BattleSimulation(new(original, original)), Duel([a, b])).State.Projectiles.Count);
    }

    [Fact]
    public void ClashGeometryCannotExtendBodyDamageOrEnableAReflectionOnAMiss()
    {
        var sim = new BattleSimulation(new(Fighter(Box(-100, -80)), Fighter(multiplier: 2)));
        var hit = Step(sim, Duel([Wave(1, 0, 90)], second: true));
        Assert.Equal(960, hit.State.Fighter(1).Health);
        Assert.DoesNotContain(hit.Events, e => e.Type == BattleEventType.ProjectileReflected);
        sim = new BattleSimulation(new(Fighter(Box(80, 100)), Fighter()));
        var miss = Step(sim, Duel([Wave(1, 0, -6)]));
        Assert.Empty(miss.ContactBoxes);
        Assert.Single(miss.State.Projectiles);
    }

    [Fact]
    public void FirstFlightMayStartOverlappingButSeparatingDoesNotSpendTwice()
    {
        var fighter = Fighter(Box(-2, 2), hits: 2);
        var sim = new BattleSimulation(new(fighter, fighter));
        var fresh = Step(sim, Duel([Wave(1, 0, -1), Wave(2, 1, 1)]));
        Assert.Single(fresh.EventAnchors);
        var contact = Step(sim, Duel([Wave(1, 0, -6), Wave(2, 1, 6)]));
        Assert.Single(contact.EventAnchors);
        var separated = Step(sim, BattleCheckpoint.Read(BattleCheckpoint.Write(contact.State)));
        Assert.Empty(separated.EventAnchors);
        Assert.Equal(2, separated.State.Projectiles.Count);
        Assert.All(separated.State.Projectiles, p => Assert.Equal(1, p.RemainingClashHits));
    }

    private static FighterDefinition TimelineCaster(ProjectileTimeline timeline, ProjectileInteractionProfile? policy = null,
        DynamicDamageRules? rules = null)
    {
        var shot = new ProjectileDefinition("Fireball", new AttackDefinition(0, 60, 3, 3), 6,
            lifetimeFrames: 90, timeline: timeline, interaction: policy);
        return new FighterDefinition("source", [new CommandDefinition("Cast", [], InputBits.LightKick)],
            [new MoveDefinition("Fireball", "Cast", 2, 2, 3, projectiles: [shot])],
            damageRules: rules ?? new(DamageRatio.One, DamageRatio.One, DamageRatio.One, DamageRatio.One, 0, 0));
    }

    [Theory]
    [InlineData(90, false, 0)] // inactive gap, no 1×1 placeholder contact
    [InlineData(89, true, 0)]  // spent
    [InlineData(88, false, 1)] // last frozen tick
    public void ExplicitBoxCannotClashAgainstAnInactiveLegacyTimeline(int life, bool spent, int pause)
    {
        var span = new ProjectileHitSpan(2, 8, new(-5, 5, -5, 5), new(0, 60, 3, 3));
        var sim = new BattleSimulation(new(Fighter(Box(-6, 6)), TimelineCaster(new(90, [span], projectileClash: true))));
        var other = Wave(2, 1, pause == 0 ? 6 : 0) with
            { SpawnFacing = Facing.Left, RemainingLifetime = life, HasContact = spent, EntityHitstopRemainingFrames = pause };
        var next = Step(sim, Duel([Wave(1, 0, -6), other]));
        Assert.Equal(2, next.State.Projectiles.Count);
        Assert.Empty(next.EventAnchors);
    }

    [Theory]
    [InlineData(false, 980, 1, 17, 9)]
    [InlineData(true, 993, 0, 4, 2)]
    public void SpanOverrideAndBoostLeaveChipAndPowerIndependent(bool guard, int hp, int combo, int get, int give)
    {
        var hit = new AttackDefinition(0, 60, 3, 3, damage: 10, hitstunFrames: 6, blockstunFrames: 3,
            getPowerHit: 17, givePowerHit: 9, getPowerGuard: 4, givePowerGuard: 2);
        var span = new ProjectileHitSpan(1, 89, new(-3, 3, -3, 3), hit, guardDamage: 7,
            clashHitbox: new(40, 50, -5, 5));
        var source = TimelineCaster(new(90, [span]), new(reflectable: true, clashHitbox: new(-1, 1, -1, 1)));
        var sim = new BattleSimulation(new(source, Fighter(multiplier: 2)));
        var step = Step(sim, Duel([Wave(1, 0, -6) with { SpawnFacing = Facing.Right }], second: true));
        Assert.Equal(Facing.Left, Assert.Single(step.State.Projectiles).SpawnFacing);
        for (int i = 0; i < 22 && step.ContactBoxes.Count == 0; i++)
            step = sim.Step(step.State, new(step.FrameAfter, guard ? InputBits.Left : InputBits.None, InputBits.None));
        Assert.Equal(guard, Assert.Single(step.ContactBoxes).Blocked);
        Assert.Equal((hp, combo, get, give), (step.State.Fighter(0).Health, step.State.Fighter(0).Combo.Count,
            step.State.Fighter(1).Power, step.State.Fighter(0).Power));
        var next = Step(sim, BattleCheckpoint.Read(BattleCheckpoint.Write(step.State)));
        Assert.Empty(next.ContactBoxes);
        Assert.True(Assert.Single(next.State.Projectiles).HasContact);
    }

    [Fact]
    public void BonusRequiresAValidTransferAndCurrentStateVersion()
    {
        var wave = Wave(1, 0, 50) with { ReflectionDamageUnits = 1500000 };
        Assert.Throws<InvalidOperationException>(() => Duel([wave]));
        wave = wave with { ReflectionCount = 1, DefinitionOwnerFighterId = 1 };
        Assert.Throws<InvalidOperationException>(() => Duel([wave with { ReflectionDamageUnits = 0 }]));
        Assert.Throws<InvalidOperationException>(() => Duel([wave with { ReflectionCount = 2 }]));
        var state = Duel([wave]);
        Assert.Throws<ArgumentException>(() => new BattleState(2, state.Fighters, 29,
            projectiles: [wave], nextProjectileId: 2));
    }

    [Fact]
    public void ReflectBeforeClashThenResolveByIdWithCurrentOwners()
    {
        var fighter = Fighter(Box(-5, 5), 1.5m, hits: 2);
        var sim = new BattleSimulation(new(fighter, fighter));
        var next = Step(sim, Duel([Wave(2, 1, 62), Wave(1, 0, 50)], second: true));
        Assert.Equal(new[] { 1, 2 }, next.State.Projectiles.Select(p => p.ProjectileId));
        Assert.All(next.State.Projectiles, p => Assert.Equal(1, p.OwnerFighterId));
        Assert.Single(next.Events, e => e.Type == BattleEventType.ProjectileReflected);
        Assert.DoesNotContain(next.Events, e => e.Type == BattleEventType.ProjectileClash);
        var many = Step(sim, Duel([Wave(3, 0, 50), Wave(1, 0, 50), Wave(2, 0, 50)], second: true));
        Assert.Equal(new int?[] { 1, 2, 3 }, many.Events.Where(e => e.Type == BattleEventType.ProjectileReflected)
            .Select(e => e.ProjectileId));
        Assert.All(many.State.Projectiles, p => Assert.Equal((1, 89, 1), (p.ReflectionCount, p.RemainingLifetime, p.OwnerFighterId)));
    }

    [Fact]
    public void HigherPriorityKeepsDurabilityWhileTwoEqualWavesSpendItInIdOrder()
    {
        var sim = new BattleSimulation(new(Fighter(Box(-6, 6), hits: 2), Fighter(Box(-6, 6))));
        var next = Step(sim, Duel([Wave(4, 1, 6), Wave(1, 0, -6), Wave(3, 1, 6), Wave(2, 1, 6)]));
        Assert.Equal(4, Assert.Single(next.State.Projectiles).ProjectileId);
        Assert.Equal(new int?[] { 2, 3 }, next.EventAnchors.Select(a => a.OtherProjectileId));
        sim = new BattleSimulation(new(Fighter(Box(-6, 6), hits: 2, priority: 2), Fighter()));
        next = Step(sim, Duel([Wave(1, 0, -6), Wave(2, 1, 6), Wave(3, 1, 6)]));
        Assert.Equal(2, Assert.Single(next.State.Projectiles).RemainingClashHits);
        Assert.Equal(2, next.EventAnchors.Count);
    }

    [Theory]
    [InlineData(1, 1.0, 1, 60)]
    [InlineData(2, 1.0, 2, 40)]
    [InlineData(2, 1.25, 2, 50)]
    public void SecondWindowReplacesRatherThanStacksOrLeaksTheFirstBonus(int limit, double multiplier, int count, int paid)
    {
        var sim = new BattleSimulation(new(Fighter(Box(40, 50), (decimal)multiplier, limit),
            Fighter(multiplier: 1.5m)));
        var state = Duel([Wave(1, 0, -6)], first: true, second: true);
        var first = Step(sim, state);
        var p = Assert.Single(first.State.Projectiles);
        Assert.Equal((1, 1, 0, 89), (p.ReflectionCount, p.OwnerFighterId, p.DefinitionOwner, p.RemainingLifetime));
        Assert.Equal(FixedPoint.FromInt(-6), p.VelocityX);
        Assert.All(first.State.Fighters, f => Assert.Equal(0, f.Power));
        var step = Step(sim, BattleCheckpoint.Read(BattleCheckpoint.Write(first.State)));
        Assert.Equal(count, Assert.Single(step.State.Projectiles).ReflectionCount);
        int owner = count % 2;
        for (int i = 0; i < 22 && step.State.Projectiles.Count != 0; i++) step = Step(sim, step.State);
        Assert.Empty(step.State.Projectiles);
        var hit = Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal((owner, paid), (hit.SourceFighterId, hit.Amount));
        var target = step.State.Fighter(1 - owner);
        Assert.Equal((1000 - paid, 1, owner, 9), (target.Health, target.Combo.Count, target.Combo.AttackerId, target.Power));
        Assert.Equal(17, step.State.Fighter(owner).Power);
        Assert.Equal(1, Assert.Single(step.ContactBoxes).ProjectileId);
    }

    [Theory]
    [InlineData(3, 1000, 5)] // 3 × 1.5 × 1.2 × 0.9 = 4.86, round once
    [InlineData(40, 9, 9)]
    [InlineData(0, 1000, 0)]
    public void FinalHitUsesNewOwnerAndOriginalHitDefOnce(int damage, int health, int paid)
    {
        var sim = new BattleSimulation(new(Fighter(outgoing: 5, incoming: 0.9m, damage: damage),
            Fighter(multiplier: 1.5m, outgoing: 1.2m, incoming: 3)));
        var s = Duel([Wave(1, 0, 50)], second: true);
        s = new BattleState(2, [s.Fighter(0) with { Health = health }, s.Fighter(1)], s.StateVersion,
            projectiles: s.Projectiles, nextProjectileId: 2);
        var next = Step(sim, s);
        for (int t = 0; t < 30 && next.State.Projectiles.Count > 0; t++) next = Step(sim, next.State);
        Assert.Equal(health - paid, next.State.Fighter(0).Health);
        Assert.Equal(paid, Assert.Single(next.Events, e => e.Type == BattleEventType.ProjectileHit).Amount);
    }

    [Theory]
    [InlineData(540)]
    [InlineData(-540)]
    public void CornerFreezeAndTtlNeverRearmOrRefreshAnEnhancedShot(int shift)
    {
        int owner = shift > 0 ? 0 : 1;
        var fighter = Fighter(Box(-5, 5), 1.5m, freeze: 2);
        var sim = new BattleSimulation(new(fighter, fighter));
        var wave = Wave(1, owner, shift > 0 ? 634 : -634) with { VelocityY = 1, RemainingLifetime = 2 };
        var step = Step(sim, Duel([wave], owner == 1, owner == 0, shift));
        var reflected = Assert.Single(step.State.Projectiles);
        Assert.Equal((1 - owner, 1, 2), (reflected.OwnerFighterId, reflected.RemainingLifetime, reflected.EntityHitstopRemainingFrames));
        Assert.Equal((FixedPoint.One, -wave.VelocityX), (reflected.VelocityY, reflected.VelocityX));
        for (int t = 1; t >= 0; t--)
        {
            step = Step(sim, BattleCheckpoint.Read(BattleCheckpoint.Write(step.State)));
            Assert.Equal(reflected with { EntityHitstopRemainingFrames = t }, Assert.Single(step.State.Projectiles));
        }
        var expiry = Step(sim, step.State);
        Assert.Empty(expiry.State.Projectiles);
        Assert.Empty(expiry.ContactBoxes);
        Assert.All(expiry.State.Fighters, f => Assert.Equal((0, 1000), (f.Power, f.Health)));
    }

    [Theory]
    [InlineData(1, 2, 2, 1, 1, 3)]
    [InlineData(1, 2, 2, 1, 2, 6)]
    [InlineData(1, 1, 1, 2, 1, 1)]
    public void ReflectionRetainsNativeEntityRoundingAfterRestore(int a, int b, int c, int d, int boost, int paid)
    {
        var span = new ProjectileHitSpan(1, 89, new(-3, 3, -3, 3), new(0, 60, 3, 3, hitstunFrames: 6, blockstunFrames: 3),
            dynamicDamage: new(3, 3, false, false));
        var source = TimelineCaster(new(90, [span]), new(reflectable: true),
            new(new(a, b), new(c, d), DamageRatio.One, DamageRatio.One, 0, 0));
        var sim = new BattleSimulation(new(source, Fighter(multiplier: boost)));
        var wave = Wave(1, 0, 50) with { SpawnFacing = Facing.Right };
        int Hit(BattleState state)
        {
            for (int i = 0; i < 32; i++)
            {
                var result = Step(sim, state);
                if (result.Events.Any(e => e.Type == BattleEventType.ProjectileHit))
                    return Assert.Single(result.Events, e => e.Type == BattleEventType.ProjectileHit).Amount;
                state = result.State;
            }
            throw new InvalidOperationException("No projectile hit.");
        }
        Assert.Equal(paid, Hit(Duel([wave])) * boost);
        var turn = Step(sim, Duel([wave], second: true)).State;
        var sampled = Assert.Single(turn.Projectiles);
        Assert.True(sampled.IsUnscaledEntitySample);
        Assert.Throws<InvalidOperationException>(() => (sampled with { DynamicDamagePayload = null }).Validate());
        Assert.Throws<ArgumentException>(() => new BattleState(turn.Frame, turn.Fighters, 29, projectiles: [sampled],
            nextProjectileId: 2));
        foreach (var codec in new[] { ReplayV29.Trace, ReplayV29.Fields })
            Assert.Throws<NotSupportedException>(() => JsonSerializer.SerializeToUtf8Bytes(turn, codec));
        Assert.Equal(paid, Hit(BattleCheckpoint.Read(BattleCheckpoint.Write(turn))));
        Assert.Equal(paid, Hit(BattleCheckpoint.Read(BattleCheckpoint.WriteHistorical(turn))));
        // A previously captured R17 payload already includes BaseScale.
        var old = wave with { SpawnFacing = Facing.Left, VelocityX = -6, OwnerFighterId = 1, RemainingLifetime = 89,
            DefinitionOwnerFighterId = 0, ReflectionCount = 1, DynamicDamagePayload = 1 };
        foreach (var codec in new[] { ReplayV29.Trace, ReplayV29.Fields })
            Assert.NotEmpty(JsonSerializer.SerializeToUtf8Bytes(Duel([old]), codec));
        Assert.Equal(c == 2 ? 2 : 1, Hit(Duel([old])));
    }

    [Theory]
    [InlineData(90, false, 11, 37)]
    [InlineData(89, false, 37, 37)]
    [InlineData(89, true, 19, 19)]
    public void DynamicReflectionRespectsActiveSpanAndPreservesSpawnLatch(int life, bool latched, int captured, int paid)
    {
        var hit = new AttackDefinition(0, 60, 3, 3, hitstunFrames: 6, blockstunFrames: 3);
        ProjectileHitSpan Span(int first, int last, int damage) => new(first, last, new(-3, 3, -3, 3), hit,
            dynamicDamage: new(damage, damage, false, false));
        var source = TimelineCaster(new(90, [Span(1, 1, 11), Span(2, 89, 37)], latchesDynamicDamageAtSpawn: latched),
            new(reflectable: true));
        var sim = new BattleSimulation(new(source, Fighter()));
        var wave = Wave(1, 0, 50) with { SpawnFacing = Facing.Right, RemainingLifetime = life,
            DynamicDamagePayload = latched ? 19 : null };
        var step = Step(sim, Duel([wave], second: true));
        Assert.Equal(captured, Assert.Single(step.State.Projectiles).DynamicDamagePayload);
        for (int t = 0; t < 30 && !step.State.Projectiles[0].HasContact; t++) step = Step(sim, step.State);
        Assert.Equal(paid, Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileHit).Amount);
        Assert.Empty(Step(sim, step.State).ContactBoxes);
    }
}
