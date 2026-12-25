using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class CloneZeroStage5Tests
{
    private static LaunchGroundSlam Slam() => new(
        FixedPoint.FromInt(20), FixedPoint.FromInt(12),
        FixedPoint.FromFraction(3, 4), FixedPoint.FromFraction(17, 20));

    private static LaunchReactionProfile SlamProfile() => new(
        impactFrames: 4, bounceHorizontalRetention: FixedPoint.Zero,
        bounceVerticalVelocity: FixedPoint.FromFraction(9, 2),
        bounceGravity: FixedPoint.FromFraction(2, 5),
        lieDownFrames: 30, wakeupFrames: 27, riseFrames: 1, lieImpactFrames: 3,
        transitionGravitySteps: 2, groundSlam: Slam());

    private static LaunchReactionProfile RegularProfile() => new(
        impactFrames: 4, bounceHorizontalRetention: FixedPoint.FromFraction(3, 4),
        bounceVerticalVelocity: FixedPoint.FromFraction(7, 2),
        bounceGravity: FixedPoint.FromFraction(1, 2),
        lieDownFrames: 13, wakeupFrames: 25, riseFrames: 8, lieImpactFrames: 3,
        transitionGravitySteps: 2);

    private static AttackDefinition SlamHit(
        FixedPoint launchX = default, FixedPoint? airX = null, FixedPoint launchY = default,
        FixedPoint? bonus = null, LaunchReactionProfile? reaction = null, FixedPoint? gravity = null,
        bool forceKnockdown = true, bool airborneOnly = false)
    {
        if (launchX == FixedPoint.Zero) launchX = FixedPoint.FromInt(3);
        if (airX is null) airX = FixedPoint.FromInt(-2);
        if (launchY == FixedPoint.Zero) launchY = FixedPoint.FromInt(20);
        return new AttackDefinition(
            offsetForward: 0, offsetUp: 45, halfWidth: 10, halfHeight: 50,
            firstActiveFrame: 0, lastActiveFrame: 0, height: AttackHeight.Mid,
            damage: 5, hitstunFrames: 18, blockstunFrames: 17, hitstopFrames: 0,
            groundKnockback: FixedPoint.Zero, groundKnockbackFriction: FixedPoint.Zero,
            launchVelocityX: launchX, airLaunchVelocityX: airX,
            launchVelocityY: launchY, knockdownFrames: 30, wakeupFrames: 27,
            launchGravity: gravity ?? FixedPoint.FromFraction(11, 20),
            launchReaction: reaction, forceKnockdown: forceKnockdown,
            launchOnAirborneOnly: airborneOnly,
            maxModeImpactSpeedBonus: bonus ?? FixedPoint.Zero);
    }

    private static FighterDefinition ProjectileFighter(string id, ProjectileDefinition projectile,
        int startup = 1, int active = 2, int recovery = 2)
    {
        var move = new MoveDefinition("Cast", "5C", startup, active, recovery,
            projectiles: [projectile]);
        return new FighterDefinition(id,
            [new CommandDefinition("5C", Array.Empty<CommandDirection>(), InputBits.LightKick)],
            [move]);
    }

    private static (BattleSimulation Sim, BattleState State, List<BattleEvent> Events) Duel(
        FighterDefinition fighter, int p1X = -60, int p2X = -30, bool p2Airborne = false,
        bool ownerFacingLeft = false, bool maxMode = false)
    {
        var sim = new BattleSimulation(new FightRoster(fighter, fighter),
            new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000),
                FixedPoint.Zero, FixedPoint.FromInt(30)));
        FighterState p1 = FighterState.Create(0, 1000, p1X,
            ownerFacingLeft ? Facing.Left : Facing.Right);
        if (maxMode)
            p1 = p1 with { MaxModeRemainingFrames = 600 };
        FighterState p2 = FighterState.Create(1, 1000, p2X,
            ownerFacingLeft ? Facing.Right : Facing.Left);
        if (p2Airborne)
            p2 = p2 with
            {
                LogicState = FighterLogicState.Airborne,
                PositionY = FixedPoint.FromInt(60),
                VelocityY = FixedPoint.FromInt(10),
                JumpKind = JumpKind.HighJump,
            };
        var state = new BattleState(0, [p1, p2], BattleState.CurrentStateVersion);
        return (sim, state, new List<BattleEvent>());
    }

    private static BattleState Step(BattleSimulation sim, ref BattleState state, List<BattleEvent> events,
        InputBits p1, InputBits p2 = InputBits.None)
    {
        var result = sim.Step(state, new FrameInput(state.Frame, p1, p2));
        state = result.State;
        events.AddRange(result.Events);
        return state;
    }

    private static BattleState HitWithProjectile(ProjectileDefinition projectile,
        bool p2Airborne, bool maxMode = false, bool ownerFacingLeft = false, int startup = 1)
    {
        var castFighter = ProjectileFighter("CastProbe", projectile, startup, 2, 35);
        var (sim, state, events) = Duel(castFighter, -60, -30, p2Airborne, ownerFacingLeft, maxMode);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.ProjectileHit) && guard++ < 160)
        {
            InputBits input = state.Frame == 0 ? InputBits.LightKick : InputBits.None;
            Step(sim, ref state, events, input);
        }
        Assert.Contains(events, e => e.Type == BattleEventType.ProjectileHit);
        return state;
    }

    private static BattleState HitWithMelee(AttackDefinition attack,
        bool p2Airborne, bool maxMode = false)
    {
        var move = new MoveDefinition("Cast", "5C", 1, 4, 4, attacks: [attack]);
        var melee = new FighterDefinition("MeleeProbe",
            [new CommandDefinition("5C", Array.Empty<CommandDirection>(), InputBits.LightKick)],
            [move]);
        var (sim, state, events) = Duel(melee, -30, -10, p2Airborne, maxMode: maxMode);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 60)
        {
            InputBits input = state.Frame == 0 ? InputBits.LightKick : InputBits.None;
            Step(sim, ref state, events, input);
        }
        var hit = Assert.Single(events, e => e.Type == BattleEventType.Hit);
        Assert.Equal("Cast", hit.MoveId);
        return state;
    }

    // ── MAX impact bonus direction semantics ─────────────────────────────

    [Fact]
    public void ApplyImpactBonusPreservesNegativeDirectionAndValidatesMagnitude()
    {
        var bonus = FixedPoint.FromFraction(1, 2);
        Assert.Equal(FixedPoint.FromFraction(-5, 2),
            AttackDefinition.ApplyImpactBonus(FixedPoint.FromInt(-2), bonus, maxModeActive: true));
        Assert.Equal(FixedPoint.FromFraction(5, 2),
            AttackDefinition.ApplyImpactBonus(FixedPoint.FromInt(2), bonus, maxModeActive: true));
        Assert.Equal(FixedPoint.Zero,
            AttackDefinition.ApplyImpactBonus(FixedPoint.Zero, bonus, maxModeActive: true));
        Assert.Equal(FixedPoint.FromInt(-2),
            AttackDefinition.ApplyImpactBonus(FixedPoint.FromInt(-2), bonus, maxModeActive: false));
        Assert.Equal(FixedPoint.FromInt(2),
            AttackDefinition.ApplyImpactBonus(FixedPoint.FromInt(2), FixedPoint.Zero, maxModeActive: true));

        // |airLaunchVelocityX| + bonus must stay within MaxLaunchUnits for both signs.
        Assert.Throws<ArgumentOutOfRangeException>(() => SlamHit(
            airX: FixedPoint.FromInt(-64), bonus: bonus));
        Assert.Throws<ArgumentOutOfRangeException>(() => SlamHit(
            airX: FixedPoint.FromInt(64), bonus: bonus));
        var edge = SlamHit(airX: FixedPoint.FromInt(-63), bonus: bonus);
        Assert.Equal(FixedPoint.FromInt(-63), edge.AirLaunchVelocityX);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MaxModeProjectileSlamPreservesSignAndGrowsMagnitude(bool targetAirborne)
    {
        var hit = SlamHit(bonus: FixedPoint.FromFraction(1, 2), reaction: SlamProfile());
        var projectile = new ProjectileDefinition("Orb", hit, FixedPoint.Zero, lifetimeFrames: 30);
        BattleState state = HitWithProjectile(projectile, targetAirborne, maxMode: true);
        FighterState target = state.Fighter(1);
        Assert.Equal(-20.5, target.VelocityY.ToDouble(), 3);
        Assert.Equal(targetAirborne ? -2.5 : 3.5, target.VelocityX.ToDouble(), 3);
        Assert.Equal(targetAirborne ? -2.5 : 3.5,
            target.VelocityX.ToDouble() * (state.Fighter(0).Facing == Facing.Right ? 1 : -1), 3);
        Assert.NotNull(target.LaunchReaction?.Profile.GroundSlam);
    }

    [Fact]
    public void MaxModeMeleeSlamPreservesNegativeAirVelocity()
    {
        var hit = SlamHit(bonus: FixedPoint.FromFraction(1, 2),
            reaction: SlamProfile(), gravity: FixedPoint.FromFraction(11, 20));
        BattleState state = HitWithMelee(hit, p2Airborne: true, maxMode: true);
        FighterState target = state.Fighter(1);
        Assert.Equal(-20.5, target.VelocityY.ToDouble(), 3);
        Assert.Equal(-2.5, target.VelocityX.ToDouble(), 3);
    }

    // ── Real projectile hits: ordinary / span LaunchReaction / span AirLaunchReaction ──

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrdinaryProjectileSlamUsesDownwardLaunchAndSignedAirVelocity(bool targetAirborne)
    {
        var hit = SlamHit(reaction: SlamProfile());
        var projectile = new ProjectileDefinition("Orb", hit, FixedPoint.Zero, lifetimeFrames: 30);
        BattleState state = HitWithProjectile(projectile, targetAirborne);
        FighterState target = state.Fighter(1);

        Assert.Equal(-20, target.VelocityY.ToDouble(), 3);
        Assert.NotEqual(20, target.VelocityY.ToDouble(), 3);
        Assert.Equal(targetAirborne ? -2 : 3, target.VelocityX.ToDouble(), 3);
        Assert.NotEqual(targetAirborne ? 2 : -3, target.VelocityX.ToDouble(), 3);
        Assert.NotEqual(targetAirborne ? 3 : -2, target.VelocityX.ToDouble(), 3);
        Assert.Equal(LaunchReactionPhase.Shake, target.LaunchReaction!.Value.Phase);
        Assert.NotNull(target.LaunchReaction!.Value.Profile.GroundSlam);
        Assert.Equal(0.55, target.HitLaunchGravity!.Value.ToDouble(), 4);
        target.Validate();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SpanLaunchReactionSelectsGroundSlamProfileForSelectedTarget(bool targetAirborne)
    {
        // The span (not hit.LaunchReaction) carries the GroundSlam profiles; hit carries only
        // a normal reaction. For an airborne target AirLaunchReaction wins over span.LaunchReaction.
        AttackDefinition hit = SlamHit(reaction: RegularProfile(),
            gravity: FixedPoint.FromFraction(2, 5));
        LaunchReactionProfile? spanLaunch = targetAirborne ? RegularProfile() : SlamProfile();
        LaunchReactionProfile? spanAir = targetAirborne ? SlamProfile() : null;
        var span = new ProjectileHitSpan(
            firstFrame: 1, lastFrame: 5,
            localHitbox: new FixedRect(-20, 200, -50, 100),
            hit: hit,
            guardDamage: 0, dynamicDamage: null, contactOnEdge: false,
            launchGravity: FixedPoint.FromFraction(11, 20),
            launchReaction: spanLaunch, clashHitbox: null,
            requiresTargetAheadOfOwner: false,
            airLaunchReaction: spanAir);
        var timeline = new ProjectileTimeline(movementFrames: 5, hitSpans: [span]);
        var projectile = new ProjectileDefinition("Wave", new AttackDefinition(0, 45, 10, 50),
            FixedPoint.FromInt(6), lifetimeFrames: 30, timeline: timeline);
        BattleState state = HitWithProjectile(projectile, targetAirborne);
        FighterState target = state.Fighter(1);

        Assert.Equal(-20, target.VelocityY.ToDouble(), 3);
        Assert.NotEqual(20, target.VelocityY.ToDouble(), 3);
        Assert.Equal(targetAirborne ? -2 : 3, target.VelocityX.ToDouble(), 3);
        Assert.NotEqual(targetAirborne ? 3 : -2, target.VelocityX.ToDouble(), 3);
        Assert.Equal(0.55, target.HitLaunchGravity!.Value.ToDouble(), 4);
        var reaction = target.LaunchReaction!.Value;
        Assert.Equal(LaunchReactionPhase.Shake, reaction.Phase);
        Assert.NotNull(reaction.Profile.GroundSlam);
        Assert.True(reaction.Profile.Equals(SlamProfile()));
        target.Validate();
    }

    [Fact]
    public void AirborneSpanReactionAcceptsAirLaunchReactionWhenLaunchReactionIsAbsent()
    {
        AttackDefinition hit = SlamHit(reaction: RegularProfile(),
            gravity: FixedPoint.FromFraction(2, 5));
        var span = new ProjectileHitSpan(
            firstFrame: 1, lastFrame: 5,
            localHitbox: new FixedRect(-20, 200, -50, 100),
            hit: hit,
            guardDamage: 0, dynamicDamage: null, contactOnEdge: false,
            launchGravity: FixedPoint.FromFraction(11, 20),
            launchReaction: null, clashHitbox: null,
            requiresTargetAheadOfOwner: false,
            airLaunchReaction: SlamProfile());
        var timeline = new ProjectileTimeline(movementFrames: 5, hitSpans: [span]);
        var projectile = new ProjectileDefinition("Wave", new AttackDefinition(0, 45, 10, 50),
            FixedPoint.FromInt(6), lifetimeFrames: 30, timeline: timeline);
        BattleState state = HitWithProjectile(projectile, p2Airborne: true);
        FighterState target = state.Fighter(1);
        Assert.Equal(-20, target.VelocityY.ToDouble(), 3);
        Assert.Equal(-2, target.VelocityX.ToDouble(), 3);
        Assert.NotNull(target.LaunchReaction?.Profile.GroundSlam);
    }

    // ── Unsupported span combinations are rejected at load/construction ──

    private static JsonObject Frac(int numerator, int denominator = 1) =>
        new() { ["numerator"] = numerator, ["denominator"] = denominator };

    private static JsonObject SlamReactionJson() => new()
    {
        ["impactFrames"] = 4,
        ["bounceHorizontalRetention"] = Frac(0),
        ["bounceVerticalVelocity"] = Frac(9, 2),
        ["bounceGravity"] = Frac(2, 5),
        ["lieDownFrames"] = 30,
        ["wakeupFrames"] = 27,
        ["riseFrames"] = 1,
        ["lieImpactFrames"] = 3,
        ["transitionGravitySteps"] = 2,
        ["startInFall"] = false,
        ["groundSlamBounceStartDepth"] = Frac(20),
        ["groundSlamBounceEndDepth"] = Frac(12),
        ["groundSlamImpactHorizontalRetention"] = Frac(3, 4),
        ["groundSlamLyingHorizontalRetention"] = Frac(17, 20),
    };

    private static string KaiWithGroundSlamSpan(string paramName = "launchReaction")
    {
        string path = Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json");
        JsonNode root = JsonNode.Parse(File.ReadAllText(path))!;
        JsonArray moves = root["moves"]!.AsArray();
        JsonObject fireball = moves.Select(node => node!.AsObject())
            .Single(move => move["moveId"]!.GetValue<string>() == "Fireball");
        JsonObject projectile = fireball["projectiles"]![0]!.AsObject();
        JsonObject hit = projectile["hit"]!.AsObject();
        hit["forceKnockdown"] = true;
        hit["launchOnAirborneOnly"] = false;
        hit["launchVelocityY"] = Frac(20);
        hit["launchVelocityX"] = Frac(3);
        hit["airLaunchVelocityX"] = Frac(-2);
        hit["knockdownFrames"] = 30;
        hit["wakeupFrames"] = 27;
        hit["launchGravity"] = Frac(11, 20);
        var span = new JsonObject
        {
            ["firstFrame"] = 1,
            ["lastFrame"] = 2,
            ["localHitbox"] = new JsonObject
            {
                ["minX"] = Frac(-12), ["maxX"] = Frac(30),
                ["minY"] = Frac(0), ["maxY"] = Frac(80),
            },
            ["hit"] = JsonNode.Parse(hit.ToJsonString())!,
            ["guardDamage"] = 0,
            ["contactOnEdge"] = false,
            ["launchGravity"] = Frac(11, 20),
            [paramName] = SlamReactionJson(),
        };
        projectile["timeline"] = new JsonObject
        {
            ["movementFrames"] = 4,
            ["hitSpans"] = new JsonArray(span),
        };
        return root.ToJsonString();
    }

    [Fact]
    public void LoaderRejectsUnsupportedGroundSlamSpanCombinations()
    {
        string validJson = KaiWithGroundSlamSpan();
        FighterDefinition loaded = FighterDataLoader.Load(validJson, "stage5-kai.json");
        MoveDefinition fireball = loaded.FindMoveById("Fireball")!;
        ProjectileHitSpan span = Assert.Single(fireball.Projectiles[0].Timeline!.HitSpans);
        Assert.NotNull(span.LaunchReaction!.GroundSlam);

        void ThrowsOn(string json, string fieldSuffix, string reasonContains)
        {
            FighterDataException error = Assert.Throws<FighterDataException>(
                () => FighterDataLoader.Load(json, "stage5-kai.json"));
            Assert.EndsWith(fieldSuffix, error.FieldPath);
            Assert.Contains(reasonContains, error.Reason, StringComparison.OrdinalIgnoreCase);
        }

        // forceKnockdown is required for GroundSlam.
        JsonNode noKnockdown = JsonNode.Parse(validJson)!;
        JsonObject fireballNode = noKnockdown["moves"]!.AsArray()
            .Select(node => node!.AsObject())
            .Single(move => move["moveId"]!.GetValue<string>() == "Fireball");
        fireballNode["projectiles"]![0]!["timeline"]!["hitSpans"]![0]!["hit"]!["forceKnockdown"] = false;
        ThrowsOn(noKnockdown.ToJsonString(),
            ".projectiles[0].timeline.hitSpans[0]", "forceKnockdown");

        // launchOnAirborneOnly conflicts with GroundSlam (both launchReaction and airLaunchReaction).
        JsonNode airOnly = JsonNode.Parse(validJson)!;
        JsonObject airOnlyFireball = airOnly["moves"]!.AsArray()
            .Select(node => node!.AsObject())
            .Single(move => move["moveId"]!.GetValue<string>() == "Fireball");
        JsonObject airSpan = airOnlyFireball["projectiles"]![0]!["timeline"]!["hitSpans"]![0]!.AsObject();
        airSpan["hit"]!["launchOnAirborneOnly"] = true;
        airSpan.Remove("launchReaction");
        airSpan["airLaunchReaction"] = SlamReactionJson();
        ThrowsOn(airOnly.ToJsonString(),
            ".projectiles[0].timeline.hitSpans[0]", "launchOnAirborneOnly");

        // A zero vertical magnitude cannot drive a ground slam downward launch.
        JsonNode zeroVertical = JsonNode.Parse(validJson)!;
        JsonObject zeroFireball = zeroVertical["moves"]!.AsArray()
            .Select(node => node!.AsObject())
            .Single(move => move["moveId"]!.GetValue<string>() == "Fireball");
        JsonObject zeroHit = zeroFireball["projectiles"]![0]!["timeline"]!["hitSpans"]![0]!["hit"]!.AsObject();
        zeroHit["launchVelocityY"] = Frac(0);
        zeroHit.Remove("launchGravity");
        ThrowsOn(zeroVertical.ToJsonString(),
            ".projectiles[0].timeline.hitSpans[0]", "requires a launch");

        // Span launch reactions also require a gravity value.
        JsonNode noGravity = JsonNode.Parse(validJson)!;
        JsonObject noGravityFireball = noGravity["moves"]!.AsArray()
            .Select(node => node!.AsObject())
            .Single(move => move["moveId"]!.GetValue<string>() == "Fireball");
        noGravityFireball["projectiles"]![0]!["timeline"]!["hitSpans"]![0]!.AsObject()
            .Remove("launchGravity");
        ThrowsOn(noGravity.ToJsonString(),
            ".projectiles[0].timeline.hitSpans[0]", "launch gravity");
    }

    // ── Projectile spawn facing latch and real side switch ──────────────

    private static AttackDefinition KnockbackHit() => new(
        offsetForward: 20, offsetUp: 45, halfWidth: 20, halfHeight: 50,
        firstActiveFrame: 0, lastActiveFrame: 0, height: AttackHeight.Mid,
        damage: 5, hitstunFrames: 10, blockstunFrames: 10, hitstopFrames: 0,
        groundKnockback: FixedPoint.FromInt(3), groundKnockbackFriction: FixedPoint.FromFraction(1, 2));

    private static FighterDefinition LatchFighter()
    {
        var projectile = new ProjectileDefinition("Orb", KnockbackHit(), FixedPoint.Zero, lifetimeFrames: 30);
        return ProjectileFighter("LatchProbe", projectile);
    }

    [Fact]
    public void OrdinaryProjectileLatchesSpawnFacingAtSpawn()
    {
        FighterDefinition fighter = LatchFighter();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter),
            new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000),
                FixedPoint.Zero, FixedPoint.FromInt(30)));
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, -60, Facing.Right),
            FighterState.Create(1, 1000, 120, Facing.Left),
        ], BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        for (int frame = 0; frame < 30 && state.Projectiles.Count == 0; frame++)
            Step(sim, ref state, events, frame == 0 ? InputBits.LightKick : InputBits.None);
        ProjectileState spawned = Assert.Single(state.Projectiles);
        Assert.Equal(Facing.Right, spawned.SpawnFacing);
        Assert.False(ProjectileVisuals.FacesLeft(spawned));
        spawned.Validate();
        Assert.Equal(FixedPoint.Zero, spawned.VelocityX);
    }

    [Fact]
    public void StationaryProjectileDirectionFollowsSpawnFacingNotCurrentOwnerFacing()
    {
        FighterDefinition fighter = LatchFighter();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter),
            new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000),
                FixedPoint.Zero, FixedPoint.FromInt(30)));
        var projectile = new ProjectileState(
            ProjectileId: 1, OwnerFighterId: 0, TypeId: "Orb", SourceMoveId: "Cast",
            PositionX: FixedPoint.FromInt(10), PositionY: FixedPoint.FromInt(45),
            VelocityX: FixedPoint.Zero, VelocityY: FixedPoint.Zero,
            RemainingLifetime: 30, SpawnFacing: Facing.Right);
        // P1 is right of P2 while facing Right at frame start; Phase 9 turns P1 left.
        // P2 walks right into the stationary projectile using real input.
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, 60, Facing.Right),
            FighterState.Create(1, 1000, -50, Facing.Right),
        ], BattleState.CurrentStateVersion, projectiles: [projectile], nextProjectileId: 2);
        var events = new List<BattleEvent>();
        Step(sim, ref state, events, InputBits.None, InputBits.Right);
        Assert.Equal(Facing.Left, state.Fighter(0).Facing);
        ProjectileState latched = Assert.Single(state.Projectiles);
        Assert.Equal(Facing.Right, latched.SpawnFacing);
        Assert.False(ProjectileVisuals.FacesLeft(latched));
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.ProjectileHit) && guard++ < 40)
            Step(sim, ref state, events, InputBits.None, InputBits.Right);
        var hit = Assert.Single(events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal("Orb", hit.MoveId);
        FighterState target = state.Fighter(1);
        Assert.Equal(FighterLogicState.Hitstun, target.LogicState);
        Assert.Equal(3, target.VelocityX.ToDouble(), 3);
        Assert.Equal(0.5, target.KnockbackFriction.ToDouble(), 3);
    }

    [Fact]
    public void RealCrossoverKeepsFacingFrozenInAirAndUpdatesOnLanding()
    {
        var fighter = new FighterDefinition("CrossProbe",
            Array.Empty<CommandDefinition>(), Array.Empty<MoveDefinition>(),
            new MovementDefinition(
                walkForwardSpeed: FixedPoint.FromInt(2),
                walkBackwardSpeed: FixedPoint.FromInt(2),
                preJumpFrames: FixedPoint.FromInt(1),
                shortHopInitialVelocity: FixedPoint.FromInt(4),
                highJumpInitialVelocity: FixedPoint.FromInt(14),
                jumpGravity: FixedPoint.FromFraction(1, 4),
                horizontalJumpSpeed: FixedPoint.FromInt(4)));
        var sim = new BattleSimulation(new FightRoster(fighter, fighter),
            new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000),
                FixedPoint.Zero, FixedPoint.FromInt(30)));
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, -30, Facing.Right),
            FighterState.Create(1, 1000, 0, Facing.Left),
        ], BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        bool crossedInAir = false;
        bool sawAirborneAfterCross = false;
        bool landed = false;
        for (int frame = 0; frame < 240; frame++)
        {
            InputBits input = frame < 20 ? InputBits.Up | InputBits.Right : InputBits.None;
            Step(sim, ref state, events, input);
            FighterState p1 = state.Fighter(0);
            if (p1.IsAirborne && p1.PositionX > state.Fighter(1).PositionX)
            {
                crossedInAir = true;
                Assert.Equal(Facing.Right, p1.Facing); // still heading right; no mid-air flip
                sawAirborneAfterCross = true;
            }
            else if (sawAirborneAfterCross && p1.IsAirborne)
            {
                Assert.Equal(Facing.Right, p1.Facing);
            }
            if (crossedInAir && p1.LogicState == FighterLogicState.Standing)
            {
                landed = true;
                Assert.Equal(Facing.Left, p1.Facing);
                break;
            }
        }
        Assert.True(crossedInAir, "real jump input did not cross the opponent");
        Assert.True(landed, "airborne fighter did not return to standing");
        Assert.Equal(Facing.Right, state.Fighter(1).Facing);
    }

    // ── GroundSlam state invariants ─────────────────────────────────────

    private static FighterState FirstSlamState(Func<FighterState, bool> predicate)
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "../../../../../data/fighters/r17/CloneZero2000.json"));
        FighterDefinition zero = FighterDataLoader.Load(File.ReadAllText(path), "CloneZero2000");
        var sim = new BattleSimulation(new FightRoster(zero, zero));
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, -70, Facing.Right),
            FighterState.Create(1, 1000, -30, Facing.Left),
        ], BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        Step(sim, ref state, events, InputBits.Right | InputBits.LightPunch);
        Assert.Equal("CloneZero2000Special260", state.Fighter(0).MoveId);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 80)
            Step(sim, ref state, events, InputBits.None);
        Assert.Contains(events, e => e.Type == BattleEventType.Hit);
        for (int offset = 0; offset <= 100; offset++)
        {
            FighterState p2 = state.Fighter(1);
            p2.Validate();
            if (predicate(p2))
                return p2;
            Step(sim, ref state, events, InputBits.None);
        }
        throw new InvalidOperationException("ground slam phase not reached");
    }

    [Fact]
    public void GroundSlamStateInvariantRejectsInvalidReactionSnapshots()
    {
        var shake = FirstSlamState(s => s.LaunchReaction?.Phase == LaunchReactionPhase.Shake);
        Assert.Equal(-20, shake.VelocityY.ToDouble(), 3);
        var lift = FirstSlamState(s => s.LaunchReaction?.Phase == LaunchReactionPhase.Lift);
        var fall = FirstSlamState(s => s.LaunchReaction?.Phase == LaunchReactionPhase.Fall);
        var bounceStart = FirstSlamState(s => s.LaunchReaction is { Phase: LaunchReactionPhase.Bounce, Ticks: 1 });
        var bounceEnd = FirstSlamState(s => s.LaunchReaction is { Phase: LaunchReactionPhase.Bounce, GroundCrossed: true });
        var impact = FirstSlamState(s => s.LaunchReaction?.Phase == LaunchReactionPhase.Impact);
        var lying = FirstSlamState(s => s.LaunchReaction?.Phase == LaunchReactionPhase.Wakeup);

        Assert.Throws<InvalidOperationException>(() =>
            (shake with { VelocityY = FixedPoint.FromInt(1) }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (lift with { VelocityY = FixedPoint.Zero }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (fall with { VelocityY = FixedPoint.One }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (bounceStart with { PositionY = FixedPoint.Zero }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (bounceStart with { HitLaunchGravity = FixedPoint.FromFraction(1, 2) }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (bounceStart with { PositionY = FixedPoint.FromInt(-21) }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (bounceEnd with { PositionY = FixedPoint.FromInt(-11) }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (lift with
            {
                LaunchReaction = lift.LaunchReaction!.Value with { Phase = LaunchReactionPhase.Tech },
            }).Validate());

        // Boundary states that must remain valid: impact/lying and exact bounce start/end.
        impact.Validate();
        lying.Validate();
        bounceStart.Validate();
        bounceEnd.Validate();
    }
}
