using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class CloneZeroStage6Tests
{
    private static FixedPoint F(int n, int d = 1) => FixedPoint.FromFraction(n, d);

    // ── helpers ─────────────────────────────────────────────────────────

    private static LaunchReactionProfile DiveProfile() => new(
        impactFrames: 2, bounceHorizontalRetention: F(1, 2),
        bounceVerticalVelocity: F(5), bounceGravity: F(1),
        lieDownFrames: 8, wakeupFrames: 4, riseFrames: 1, lieImpactFrames: 2,
        transitionGravitySteps: 1, startInFall: true,
        diveSlam: new LaunchDiveSlam(F(1)));

    private static LaunchReactionProfile SlideProfile() => new(
        impactFrames: 2, bounceHorizontalRetention: F(1, 2),
        bounceVerticalVelocity: F(5), bounceGravity: F(1),
        lieDownFrames: 8, wakeupFrames: 4, riseFrames: 1, lieImpactFrames: 2,
        transitionGravitySteps: 1, startInFall: true,
        slide: new LaunchSlide(F(2), F(1, 2), 1, 4));

    private static LaunchReactionProfile RegularProfile() => new(
        impactFrames: 2, bounceHorizontalRetention: F(3, 4),
        bounceVerticalVelocity: F(7, 2), bounceGravity: F(1, 2),
        lieDownFrames: 13, wakeupFrames: 25, riseFrames: 8, lieImpactFrames: 3,
        transitionGravitySteps: 2);

    private static AttackDefinition LaunchHit(LaunchReactionProfile reaction,
        bool airborneOnly, int launchY = 20, FixedPoint? bonus = null, FixedPoint? gravity = null,
        bool forceKnockdown = false) =>
        new(offsetForward: 0, offsetUp: 45, halfWidth: 10, halfHeight: 50,
            firstActiveFrame: 0, lastActiveFrame: 0, height: AttackHeight.Mid,
            damage: 5, hitstunFrames: 18, blockstunFrames: 17, hitstopFrames: 0,
            groundKnockback: FixedPoint.Zero, groundKnockbackFriction: FixedPoint.Zero,
            launchVelocityX: F(3), launchVelocityY: FixedPoint.FromInt(launchY),
            knockdownFrames: 30, wakeupFrames: 27,
            launchGravity: gravity ?? F(11, 20),
            launchReaction: reaction, launchOnAirborneOnly: airborneOnly,
            forceKnockdown: forceKnockdown,
            maxModeImpactSpeedBonus: bonus ?? FixedPoint.Zero);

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
        FighterDefinition fighter, int attackerSeat = 0, bool mirror = false,
        bool targetAirborne = false, bool maxMode = false)
    {
        var sim = new BattleSimulation(new FightRoster(fighter, fighter),
            new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000),
                FixedPoint.Zero, FixedPoint.FromInt(30)));
        int attackerX = mirror ? 60 : -60, targetX = mirror ? 30 : -30;
        Facing attackerFacing = mirror ? Facing.Left : Facing.Right;
        FighterState attacker = FighterState.Create(attackerSeat, 1000, attackerX, attackerFacing);
        if (maxMode)
            attacker = attacker with { MaxModeRemainingFrames = 600 };
        FighterState target = FighterState.Create(1 - attackerSeat, 1000, targetX,
            mirror ? Facing.Right : Facing.Left);
        if (targetAirborne)
            target = target with
            {
                LogicState = FighterLogicState.Airborne,
                PositionY = FixedPoint.FromInt(60),
                VelocityY = FixedPoint.FromInt(10),
                JumpKind = JumpKind.HighJump,
            };
        var fighters = attackerSeat == 0 ? new[] { attacker, target } : new[] { target, attacker };
        var state = new BattleState(0, fighters, BattleState.CurrentStateVersion);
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

    private static (BattleSimulation Sim, BattleState State, List<BattleEvent> Events) CastProjectile(
        ProjectileDefinition projectile, bool targetAirborne, bool maxMode = false,
        bool mirror = false, int attackerSeat = 0)
    {
        var castFighter = ProjectileFighter("CastProbe", projectile, startup: 1, active: 2, recovery: 35);
        var (sim, state, events) = Duel(castFighter, attackerSeat, mirror, targetAirborne, maxMode);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.ProjectileHit) && guard++ < 160)
        {
            InputBits p1 = attackerSeat == 0 && state.Frame == 0 ? InputBits.LightKick : InputBits.None;
            InputBits p2 = attackerSeat == 1 && state.Frame == 0 ? InputBits.LightKick : InputBits.None;
            Step(sim, ref state, events, p1, p2);
        }
        Assert.Contains(events, e => e.Type == BattleEventType.ProjectileHit);
        return (sim, state, events);
    }

    private static (BattleSimulation Sim, BattleState State, List<BattleEvent> Events) HitWithMelee(
        AttackDefinition attack, bool targetAirborne, bool maxMode = false)
    {
        var move = new MoveDefinition("Cast", "5C", 1, 4, 4, attacks: [attack]);
        var melee = new FighterDefinition("MeleeProbe",
            [new CommandDefinition("5C", Array.Empty<CommandDirection>(), InputBits.LightKick)],
            [move]);
        var (sim, state, events) = Duel(melee, targetAirborne: targetAirborne, maxMode: maxMode);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 60)
            Step(sim, ref state, events, state.Frame == 0 ? InputBits.LightKick : InputBits.None);
        var hit = Assert.Single(events, e => e.Type == BattleEventType.Hit);
        Assert.Equal("Cast", hit.MoveId);
        return (sim, state, events);
    }

    private static FighterDefinition Zero() => FighterDataLoader.Load(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17", "CloneZero2000.json")),
        "CloneZero2000");

    // ── Part 1.1: DiveSlam projectile sign, MAX exception, landing ───────

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    public void ProjectileDiveSlamEntersDownwardFlightLandsAndPreservesLegacyMaxException(
        bool mirror, int attackerSeat)
    {
        AttackDefinition hit = LaunchHit(DiveProfile(), airborneOnly: true, bonus: F(1, 2));
        var projectile = new ProjectileDefinition("Orb", hit, FixedPoint.Zero, lifetimeFrames: 30);
        var (sim, state, events) = CastProjectile(projectile, targetAirborne: true, maxMode: true,
            mirror: mirror, attackerSeat: attackerSeat);
        int targetSeat = 1 - attackerSeat;
        FighterState target = state.Fighter(targetSeat);
        int direction = mirror ? -1 : 1;
        Assert.Equal(-20, target.VelocityY.ToDouble(), 3);
        Assert.NotEqual(20, target.VelocityY.ToDouble(), 3);
        Assert.Equal(3 * direction, target.VelocityX.ToDouble(), 3);
        Assert.NotNull(target.LaunchReaction?.Profile.DiveSlam);
        Assert.Equal(LaunchReactionPhase.Shake, target.LaunchReaction!.Value.Phase);
        // Legacy DiveSlam MAX exception: no MAX bonus on launch velocities.
        Assert.NotEqual(-20.5, target.VelocityY.ToDouble(), 3);
        Assert.NotEqual(3.5 * direction, target.VelocityX.ToDouble(), 3);

        bool crossed = false, bounced = false, landed = false;
        for (int frame = 0; frame < 240; frame++)
        {
            Step(sim, ref state, events, InputBits.None);
            target = state.Fighter(targetSeat);
            target.Validate();
            if (target.LaunchReaction is { } reaction)
            {
                if (reaction.GroundCrossed) crossed = true;
                if (reaction.Phase == LaunchReactionPhase.Bounce) bounced = true;
                if (reaction.Phase is LaunchReactionPhase.Shake or LaunchReactionPhase.Lift
                        or LaunchReactionPhase.Rise or LaunchReactionPhase.Fall &&
                    target.VelocityY >= FixedPoint.Zero)
                    Assert.Fail($"DiveSlam lost downward velocity in phase {reaction.Phase}: {target.VelocityY}");
            }
            if (target.LogicState == FighterLogicState.Standing && target.LaunchReaction is null)
            {
                landed = true;
                break;
            }
        }
        Assert.True(crossed, "DiveSlam never crossed the ground");
        Assert.True(bounced, "DiveSlam never bounced");
        Assert.True(landed, "DiveSlam target never recovered; it likely never landed");
        Assert.Equal(995, target.Health);
        Assert.Equal(FixedPoint.Zero, target.PositionY);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SpanAndAirLaunchReactionDiveSlamUseDownwardSignAndLand(bool useAirReaction)
    {
        AttackDefinition hit = LaunchHit(RegularProfile(), airborneOnly: true, bonus: F(1, 2));
        LaunchReactionProfile? spanLaunch = useAirReaction ? RegularProfile() : DiveProfile();
        LaunchReactionProfile? spanAir = useAirReaction ? DiveProfile() : null;
        var span = new ProjectileHitSpan(
            firstFrame: 1, lastFrame: 5,
            localHitbox: new FixedRect(-20, 200, -50, 100),
            hit: hit,
            guardDamage: 0, dynamicDamage: null, contactOnEdge: false,
            launchGravity: F(11, 20),
            launchReaction: spanLaunch, clashHitbox: null,
            requiresTargetAheadOfOwner: false,
            airLaunchReaction: spanAir);
        var timeline = new ProjectileTimeline(movementFrames: 5, hitSpans: [span]);
        var projectile = new ProjectileDefinition("Wave", new AttackDefinition(0, 45, 10, 50),
            FixedPoint.FromInt(6), lifetimeFrames: 30, timeline: timeline);
        var (sim, state, events) = CastProjectile(projectile, targetAirborne: true, maxMode: true);
        FighterState target = state.Fighter(1);
        Assert.Equal(-20, target.VelocityY.ToDouble(), 3);
        Assert.NotEqual(20, target.VelocityY.ToDouble(), 3);
        Assert.Equal(3, target.VelocityX.ToDouble(), 3);
        Assert.NotNull(target.LaunchReaction?.Profile.DiveSlam);
        // DiveSlam legacy MAX exception on launch velocities.
        Assert.NotEqual(-20.5, target.VelocityY.ToDouble(), 3);
        bool landed = false;
        for (int frame = 0; frame < 240; frame++)
        {
            Step(sim, ref state, events, InputBits.None);
            target = state.Fighter(1);
            target.Validate();
            if (target.LogicState == FighterLogicState.Standing && target.LaunchReaction is null)
            {
                landed = true;
                break;
            }
        }
        Assert.True(landed, "span/airLaunchReaction DiveSlam target never landed");
    }

    [Fact]
    public void MeleeDiveSlamAndSlidePreserveLegacyMaxExceptions()
    {
        var (_, diveState, _) = HitWithMelee(
            LaunchHit(DiveProfile(), airborneOnly: true, bonus: F(1, 2)), targetAirborne: true, maxMode: true);
        Assert.Equal(-20, diveState.Fighter(1).VelocityY.ToDouble(), 3);
        Assert.Equal(3, diveState.Fighter(1).VelocityX.ToDouble(), 3);

        AttackDefinition slide = LaunchHit(SlideProfile(), airborneOnly: false, launchY: 10, bonus: F(1, 2));
        var (_, slideState, _) = HitWithMelee(slide, targetAirborne: false, maxMode: true);
        Assert.Equal(10, slideState.Fighter(1).VelocityY.ToDouble(), 3);
        Assert.Equal(3, slideState.Fighter(1).VelocityX.ToDouble(), 3);
        Assert.NotNull(slideState.Fighter(1).LaunchReaction?.Profile.Slide);
    }

    private static JsonObject FractionJson(int n, int d = 1) => new() { ["numerator"] = n, ["denominator"] = d };

    private static JsonObject DiveReactionJson() => new()
    {
        ["impactFrames"] = 2,
        ["bounceHorizontalRetention"] = FractionJson(1, 2),
        ["bounceVerticalVelocity"] = FractionJson(5),
        ["bounceGravity"] = FractionJson(1),
        ["lieDownFrames"] = 8,
        ["wakeupFrames"] = 4,
        ["riseFrames"] = 1,
        ["lieImpactFrames"] = 2,
        ["transitionGravitySteps"] = 1,
        ["startInFall"] = true,
        ["diveSlamBounceSpeedX"] = FractionJson(1),
    };

    private static string KaiWithDiveSlamSpan(string paramName)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json");
        JsonNode root = JsonNode.Parse(File.ReadAllText(path))!;
        JsonArray moves = root["moves"]!.AsArray();
        JsonObject fireball = moves.Select(node => node!.AsObject())
            .Single(move => move["moveId"]!.GetValue<string>() == "Fireball");
        JsonObject projectile = fireball["projectiles"]![0]!.AsObject();
        JsonObject hit = projectile["hit"]!.AsObject();
        hit["launchOnAirborneOnly"] = false;
        hit["launchVelocityY"] = FractionJson(20);
        hit["launchVelocityX"] = FractionJson(3);
        hit["knockdownFrames"] = 30;
        hit["wakeupFrames"] = 27;
        hit["launchGravity"] = FractionJson(11, 20);
        hit["forceKnockdown"] = false;
        var span = new JsonObject
        {
            ["firstFrame"] = 1,
            ["lastFrame"] = 2,
            ["localHitbox"] = new JsonObject
            {
                ["minX"] = FractionJson(-12), ["maxX"] = FractionJson(30),
                ["minY"] = FractionJson(0), ["maxY"] = FractionJson(80),
            },
            ["hit"] = JsonNode.Parse(hit.ToJsonString())!,
            ["guardDamage"] = 0,
            ["contactOnEdge"] = false,
            ["launchGravity"] = FractionJson(11, 20),
            [paramName] = DiveReactionJson(),
        };
        projectile["timeline"] = new JsonObject
        {
            ["movementFrames"] = 4,
            ["hitSpans"] = new JsonArray(span),
        };
        return root.ToJsonString();
    }

    [Theory]
    [InlineData("launchReaction")]
    [InlineData("airLaunchReaction")]
    public void LoaderRejectsDiveSlamSpanReactionForGroundedTargets(string paramName)
    {
        string json = KaiWithDiveSlamSpan(paramName);
        FighterDataException error = Assert.Throws<FighterDataException>(
            () => FighterDataLoader.Load(json, "stage6-kai.json"));
        Assert.EndsWith(".projectiles[0].timeline.hitSpans[0]", error.FieldPath);
        Assert.Contains("launchOnAirborneOnly", error.Reason, StringComparison.OrdinalIgnoreCase);
    }

    // ── Part 1.2: GroundSlam bounce constraints and state bounds ─────────

    private static LaunchReactionProfile SlamProfile(int startDepth = 20, int endDepth = 12,
        int bounceVelocity = 9, int bounceVelocityDen = 2, int bounceGravity = 2, int bounceGravityDen = 5) => new(
        impactFrames: 4, bounceHorizontalRetention: FixedPoint.Zero,
        bounceVerticalVelocity: F(bounceVelocity, bounceVelocityDen),
        bounceGravity: F(bounceGravity, bounceGravityDen),
        lieDownFrames: 30, wakeupFrames: 27, riseFrames: 15, lieImpactFrames: 3,
        transitionGravitySteps: 2,
        groundSlam: new LaunchGroundSlam(F(startDepth), F(endDepth), F(3, 4), F(17, 20)));

    [Theory]
    [InlineData(2, 1)]    // bounce reaches y=+1.7 above the floor
    [InlineData(20, 19)]  // landing tick overshoots below -BounceStartDepth
    [InlineData(19, 12)]  // apex touches y=0 exactly
    [InlineData(20, 12, 9, 1, 1, 1)] // reaches y=+8 above the floor
    public void GroundSlamProfileRejectsImpossibleBounceTrajectories(
        int startDepth, int endDepth, int v = 9, int vd = 2, int g = 2, int gd = 5)
    {
        Assert.ThrowsAny<ArgumentException>(() => SlamProfile(startDepth, endDepth, v, vd, g, gd));
    }

    [Fact]
    public void LoaderRejectsUnsupportedGroundSlamBounceConfiguration()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17", "CloneZero2000.json");
        JsonNode root = JsonNode.Parse(File.ReadAllText(path))!;
        JsonObject move = root["moves"]!.AsArray().Select(m => m!.AsObject())
            .Single(m => m["moveId"]!.GetValue<string>() == "CloneZero2000Special260");
        JsonObject reaction = move["attacks"]![0]!["launchReaction"]!.AsObject();
        reaction["groundSlamBounceStartDepth"] = FractionJson(2);
        reaction["groundSlamBounceEndDepth"] = FractionJson(1);
        FighterDataException error = Assert.Throws<FighterDataException>(
            () => FighterDataLoader.Load(root.ToJsonString(), "stage6-clonezero.json"));
        Assert.EndsWith(".launchReaction", error.FieldPath);
        Assert.Contains("bounce", error.Reason, StringComparison.OrdinalIgnoreCase);
    }

    private static (BattleSimulation Sim, BattleState State, List<BattleEvent> Events) SlamMelee(
        LaunchReactionProfile profile)
    {
        AttackDefinition attack = LaunchHit(profile, airborneOnly: false, forceKnockdown: true);
        return HitWithMelee(attack, targetAirborne: false);
    }

    [Fact]
    public void LegalGroundSlamProfileAdvancesToRecoveryWithoutValidateFailure()
    {
        // Legal edge trajectory: apex -1, landing crossing stays inside (-20, 0).
        foreach (var profile in new[] { SlamProfile(), SlamProfile(endDepth: 1), SlamProfile(endDepth: 18) })
        {
            var (sim, state, events) = SlamMelee(profile);
            bool sawLying = false;
            for (int frame = 0; frame < 260; frame++)
            {
                Step(sim, ref state, events, InputBits.None);
                FighterState target = state.Fighter(1);
                target.Validate();
                if (target.LaunchReaction is { Phase: LaunchReactionPhase.LyingImpact or LaunchReactionPhase.Lying })
                    sawLying = true;
                if (target.LogicState == FighterLogicState.Standing && target.LaunchReaction is null)
                {
                    Assert.True(sawLying, "slam skipped lying phases");
                    return;
                }
            }
            Assert.Fail("legal GroundSlam did not reach recovery");
        }
    }

    private static FighterState FirstRealSlamState(Func<FighterState, bool> predicate)
    {
        FighterDefinition zero = Zero();
        var sim = new BattleSimulation(new FightRoster(zero, zero));
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, -70, Facing.Right),
            FighterState.Create(1, 1000, -30, Facing.Left),
        ], BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        Step(sim, ref state, events, InputBits.Right | InputBits.LightPunch);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 80)
            Step(sim, ref state, events, InputBits.None);
        Assert.Contains(events, e => e.Type == BattleEventType.Hit);
        for (int offset = 0; offset <= 120; offset++)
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
    public void GroundSlamSnapshotRejectsInvalidPhaseTicksAndGroundCrossedCombinations()
    {
        var lift = FirstRealSlamState(s => s.LaunchReaction?.Phase == LaunchReactionPhase.Lift);
        var impact = FirstRealSlamState(s => s.LaunchReaction?.Phase == LaunchReactionPhase.Impact);
        var lyingImpact = FirstRealSlamState(s => s.LaunchReaction?.Phase == LaunchReactionPhase.LyingImpact);
        var lying = FirstRealSlamState(s => s.LaunchReaction is { Phase: LaunchReactionPhase.Lying, Ticks: 1 });
        var wakeup = FirstRealSlamState(s => s.LaunchReaction?.Phase == LaunchReactionPhase.Wakeup);
        var bounce = FirstRealSlamState(s => s.LaunchReaction is { Phase: LaunchReactionPhase.Bounce, Ticks: 1 });
        var bounceEnd = FirstRealSlamState(s => s.LaunchReaction is { Phase: LaunchReactionPhase.Bounce, GroundCrossed: true });

        Assert.Throws<InvalidOperationException>(() =>
            (lift with { LaunchReaction = lift.LaunchReaction!.Value with { Ticks = 2 } }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (impact with { LaunchReaction = impact.LaunchReaction!.Value with { Ticks = 5 } }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (lyingImpact with { LaunchReaction = lyingImpact.LaunchReaction!.Value with { Ticks = 4 } }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (lying with { LaunchReaction = lying.LaunchReaction!.Value with { Ticks = 28 } }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (wakeup with { LaunchReaction = wakeup.LaunchReaction!.Value with { Ticks = 28 } }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (bounce with { LaunchReaction = bounce.LaunchReaction!.Value with { Ticks = 20 } }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (bounce with
            {
                LaunchReaction = bounce.LaunchReaction!.Value with { Ticks = 10, GroundCrossed = true },
                PositionY = F(-146, 10),
            }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (bounceEnd with { LaunchReaction = bounceEnd.LaunchReaction!.Value with { Ticks = 18 } }).Validate());
        // Boundary snapshots at valid tick limits remain legal.
        impact.Validate();
        lyingImpact.Validate();
        bounce.Validate();
        bounceEnd.Validate();
    }

    // ── Part 1.4: projectile flags, round end, reflection, stationary ───

    private static BattleState ProjectileStateWith(ProjectileState entity, bool timelineDefinition)
    {
        AttackDefinition hit = new(0, 45, 20, 50, damage: 5, hitstunFrames: 10, blockstunFrames: 10);
        ProjectileDefinition ordinary = new("Orb", hit, FixedPoint.Zero, lifetimeFrames: 30);
        ProjectileDefinition definition = timelineDefinition
            ? new ProjectileDefinition("Orb", new AttackDefinition(0, 45, 10, 50), FixedPoint.Zero, lifetimeFrames: 30,
                timeline: new ProjectileTimeline(2,
                    [new ProjectileHitSpan(1, 1, new FixedRect(-10, 30, 0, 80), hit)]))
            : ordinary;
        FighterDefinition fighter = ProjectileFighter("SnapProbe", definition);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, -70, Facing.Right),
            FighterState.Create(1, 1000, 200, Facing.Left),
        ], BattleState.CurrentStateVersion, projectiles: [entity], nextProjectileId: 2);
        state = sim.Step(state, new FrameInput(0, InputBits.None, InputBits.None)).State;
        return state;
    }

    [Theory]
    [InlineData("reversed")]
    [InlineData("hasContact")]
    [InlineData("dynamicPayload")]
    [InlineData("dynamicCounter")]
    public void OrdinaryProjectileRejectsTimelineOnlySnapshotFlags(string flag)
    {
        var baseEntity = new ProjectileState(1, 0, "Orb", "Cast",
            FixedPoint.FromInt(10), FixedPoint.FromInt(45), FixedPoint.Zero, FixedPoint.Zero,
            30, SpawnFacing: Facing.Right);
        ProjectileState bad = flag switch
        {
            "reversed" => baseEntity with { Reversed = true },
            "hasContact" => baseEntity with { HasContact = true },
            "dynamicPayload" => baseEntity with { DynamicDamagePayload = 5 },
            "dynamicCounter" => baseEntity with { DynamicDamagePayload = 5, DynamicCounterHit = true },
            _ => throw new ArgumentOutOfRangeException(nameof(flag)),
        };
        Assert.Throws<InvalidOperationException>(() => ProjectileStateWith(bad, timelineDefinition: false));
    }

    [Fact]
    public void TimelineEntityStillAcceptsReversedAndContactSnapshotFlags()
    {
        var entity = new ProjectileState(1, 0, "Orb", "Cast",
            FixedPoint.FromInt(10), FixedPoint.FromInt(45), FixedPoint.Zero, FixedPoint.Zero,
            30, SpawnFacing: Facing.Right, HasContact: false, Reversed: true);
        Assert.NotNull(ProjectileStateWith(entity, timelineDefinition: true));
        var contacted = entity with { Reversed = false, HasContact = true };
        Assert.NotNull(ProjectileStateWith(contacted, timelineDefinition: true));
    }

    [Fact]
    public void LegacyOrdinarySnapshotWithoutSpawnFacingStillMovesAndHits()
    {
        AttackDefinition hit = new(0, 45, 20, 50, damage: 5, hitstunFrames: 10, blockstunFrames: 10);
        ProjectileDefinition definition = new("Orb", hit, FixedPoint.FromInt(2), lifetimeFrames: 60);
        FighterDefinition fighter = ProjectileFighter("LegacyProbe", definition);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var entity = new ProjectileState(1, 0, "Orb", "Cast",
            FixedPoint.FromInt(0), FixedPoint.FromInt(45), FixedPoint.FromInt(2), FixedPoint.Zero,
            30, SpawnFacing: null);
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, -70, Facing.Right),
            FighterState.Create(1, 1000, -30, Facing.Left),
        ], BattleState.CurrentStateVersion, projectiles: [entity], nextProjectileId: 2);
        bool hitSeen = false;
        for (int frame = 0; frame < 40 && !hitSeen; frame++)
        {
            var result = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));
            state = result.State;
            hitSeen = result.Events.Any(e => e.Type == BattleEventType.ProjectileHit);
        }
        Assert.True(hitSeen, "legacy ordinary snapshot did not move/hit");
        Assert.Equal(995, state.Fighter(1).Health);
    }

    [Fact]
    public void RoundFinishKeepsOrdinaryProjectilesAndDropsTimelineEntities()
    {
        AttackDefinition hit = new(0, 45, 20, 50, damage: 5, hitstunFrames: 10, blockstunFrames: 10);
        var ordinary = new ProjectileDefinition("Orb", hit, FixedPoint.Zero, lifetimeFrames: 30);
        var timeline = new ProjectileDefinition("Wave", new AttackDefinition(0, 45, 10, 50),
            FixedPoint.Zero, lifetimeFrames: 30,
            timeline: new ProjectileTimeline(4,
                [new ProjectileHitSpan(1, 4, new FixedRect(-10, 30, -60, 80),
                    new AttackDefinition(0, 45, 10, 50, damage: 25, hitstunFrames: 10, blockstunFrames: 10))]));
        var move = new MoveDefinition("MultiCast", "5C", 1, 2, 2, projectiles: [ordinary, timeline]);
        FighterDefinition fighter = new("MultiProbe",
            [new CommandDefinition("5C", Array.Empty<CommandDirection>(), InputBits.LightKick)],
            [move]);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var pending = new ProjectileState(1, 0, "Orb", "MultiCast",
            FixedPoint.FromInt(-500), FixedPoint.FromInt(45), FixedPoint.Zero, FixedPoint.Zero,
            30, SpawnFacing: Facing.Right);
        var killer = new ProjectileState(2, 0, "Wave", "MultiCast",
            FixedPoint.FromInt(-30), FixedPoint.FromInt(45), FixedPoint.Zero, FixedPoint.Zero,
            29, SpawnFacing: Facing.Right);
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, -70, Facing.Right),
            FighterState.Create(1, 25, -30, Facing.Left),
        ], BattleState.CurrentStateVersion, projectiles: [pending, killer], nextProjectileId: 3);
        var result = sim.Step(state, new FrameInput(0, InputBits.None, InputBits.None));
        Assert.True(result.State.Round.IsFinished, "timeline projectile did not finish the round");
        ProjectileState survivor = Assert.Single(result.State.Projectiles);
        Assert.Equal("Orb", survivor.TypeId);
        Assert.Equal(1, survivor.ProjectileId);
    }

    [Fact]
    public void OrdinaryInteractionReflectionRemainsValidAndDoesNotSetReversed()
    {
        AttackDefinition hit = new(0, 45, 12, 12, damage: 31, hitstunFrames: 10, blockstunFrames: 5);
        var ordinary = new ProjectileDefinition("Orb", hit, FixedPoint.FromInt(2), lifetimeFrames: 120,
            interaction: new ProjectileInteractionProfile(reflectable: true));
        var move = new MoveDefinition("Cast", "5C", 1, 2, 2, projectiles: [ordinary]);
        var responseMove = new MoveDefinition("Respond", "5D", 1, 8, 1,
            reversals: [new MoveReversal(0, 9, [new FixedRect(-50, 50, 0, 100)], 0, 0, ProjectileResponse.Reflect)]);
        FighterDefinition fighter = new("ReflectProbe",
            [new CommandDefinition("5C", Array.Empty<CommandDirection>(), InputBits.LightKick),
             new CommandDefinition("5D", Array.Empty<CommandDirection>(), InputBits.HeavyKick)],
            [move, responseMove]);
        // Use different fighters by seat so only seat 1 has the reflect response move.
        FighterDefinition attacker = ProjectileFighter("Attacker", ordinary);
        var sim = new BattleSimulation(new FightRoster(attacker, fighter));
        var entity = new ProjectileState(1, 0, "Orb", "Cast",
            FixedPoint.FromInt(45), FixedPoint.FromInt(50), FixedPoint.FromInt(2), FixedPoint.Zero,
            120, SpawnFacing: Facing.Right);
        var state = new BattleState(2, [
            FighterState.Create(0, 1000, -150, Facing.Right),
            FighterState.Create(1, 1000, 50, Facing.Left) with
            {
                LogicState = FighterLogicState.Active, MoveId = "Respond",
                MoveStartedFrame = 0, MoveElapsedFrames = 1, PhaseRemainingFrames = 7,
            },
        ], BattleState.CurrentStateVersion, projectiles: [entity], nextProjectileId: 2);
        var result = sim.Step(state, new FrameInput(2, InputBits.None, InputBits.None));
        Assert.Contains(result.Events, e => e.Type == BattleEventType.ProjectileReflected);
        ProjectileState reflected = Assert.Single(result.State.Projectiles);
        Assert.False(reflected.Reversed);
        Assert.Equal(1, reflected.ReflectionCount);
        Assert.Equal(0, reflected.DefinitionOwner);
        Assert.Equal(FixedPoint.FromInt(-2), reflected.VelocityX);
        // Next tick must still accept the reflected ordinary entity.
        var next = sim.Step(result.State, new FrameInput(result.State.Frame, InputBits.None, InputBits.None));
        Assert.Single(next.State.Projectiles);
    }

    private static AttackDefinition BlockOrbHit() => new(
        offsetForward: 0, offsetUp: 45, halfWidth: 20, halfHeight: 50,
        firstActiveFrame: 0, lastActiveFrame: 0, height: AttackHeight.Mid,
        damage: 5, hitstunFrames: 10, blockstunFrames: 10, hitstopFrames: 0,
        groundKnockback: FixedPoint.Zero, groundKnockbackFriction: F(1, 2),
        blockKnockback: FixedPoint.FromInt(4));

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    public void StationaryProjectileBlockDirectionFollowsSpawnFacingAcrossSeatsAndMirrors(
        int ownerSeat, bool mirror)
    {
        ProjectileDefinition definition = new("Orb", BlockOrbHit(), FixedPoint.Zero, lifetimeFrames: 30);
        FighterDefinition fighter = ProjectileFighter("BlockProbe", definition);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        int sign = mirror ? -1 : 1;
        int ownerX = 60 * sign, targetX = -30 * sign, orbX = -10 * sign;
        Facing facing = mirror ? Facing.Left : Facing.Right;
        InputBits guard = mirror ? InputBits.Right : InputBits.Left;
        var owner = FighterState.Create(ownerSeat, 1000, ownerX, facing);
        var target = FighterState.Create(1 - ownerSeat, 1000, targetX, facing);
        FighterState[] fighters = ownerSeat == 0 ? [owner, target] : [target, owner];
        var entity = new ProjectileState(1, ownerSeat, "Orb", "Cast",
            FixedPoint.FromInt(orbX), FixedPoint.FromInt(45), FixedPoint.Zero, FixedPoint.Zero,
            30, SpawnFacing: facing);
        var state = new BattleState(0, fighters, BattleState.CurrentStateVersion,
            projectiles: [entity], nextProjectileId: 2);
        bool blocked = false;
        for (int frame = 0; frame < 6 && !blocked; frame++)
        {
            InputBits p1 = ownerSeat == 0 ? InputBits.None : guard;
            InputBits p2 = ownerSeat == 1 ? InputBits.None : guard;
            var result = sim.Step(state, new FrameInput(state.Frame, p1, p2));
            state = result.State;
            blocked = result.Events.Any(e => e.Type == BattleEventType.ProjectileBlocked);
        }
        Assert.True(blocked, "stationary projectile was not blocked");
        FighterState defender = state.Fighter(1 - ownerSeat);
        Assert.Equal(FighterLogicState.Blockstun, defender.LogicState);
        Assert.Equal(4 * sign, defender.VelocityX.ToDouble(), 3);
        Assert.Equal(1000, defender.Health);
    }

    // ── Part 1.3: high-altitude GroundSlam source trajectory ────────────

    private static LaunchReactionProfile CloneZeroSlamProfile()
    {
        FighterDefinition zero = Zero();
        return zero.FindMoveById("CloneZero2000Special260")!.Attacks[0].LaunchReaction!;
    }

    [Theory]
    [InlineData(160, 7, 1)]
    [InlineData(500, 15, 5)]
    public void HighAltitudeGroundSlamContinuesFallingThroughRiseAndFall(
        int startY, int expectedRiseRows, int expectedFallRows)
    {
        LaunchReactionProfile profile = CloneZeroSlamProfile();
        Assert.Equal(15, profile.RiseFrames);
        FighterDefinition zero = Zero();
        var sim = new BattleSimulation(new FightRoster(zero, zero));
        FighterState target = FighterState.Create(1, 1000, -30, Facing.Left) with
        {
            LogicState = FighterLogicState.AirHitstun,
            PositionY = FixedPoint.FromInt(startY),
            VelocityY = FixedPoint.FromInt(-20),
            HitLaunchGravity = FixedPoint.FromFraction(11, 20),
            LaunchReaction = new LaunchReactionState(profile, LaunchReactionPhase.Shake, 0),
        };
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, -120, Facing.Right), target,
        ], BattleState.CurrentStateVersion);
        var frames = new List<FighterState>();
        for (int frame = 0; frame < 140; frame++)
        {
            state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
            FighterState p2 = state.Fighter(1);
            p2.Validate();
            if (p2.LogicState == FighterLogicState.Standing && p2.LaunchReaction is null)
            {
                Assert.Equal(FixedPoint.Zero, p2.PositionY);
                break;
            }
            frames.Add(p2);
        }
        var lift = Assert.Single(frames, f => f.LaunchReaction?.Phase == LaunchReactionPhase.Lift);
        Assert.Equal(startY - 20, lift.PositionY.ToDouble(), 3);
        Assert.Equal(-20, lift.VelocityY.ToDouble(), 3);
        var rise = frames.Where(f => f.LaunchReaction?.Phase == LaunchReactionPhase.Rise).ToList();
        var fall = frames.Where(f => f.LaunchReaction?.Phase == LaunchReactionPhase.Fall).ToList();
        Assert.Equal(expectedRiseRows, rise.Count);
        Assert.Equal(expectedFallRows, fall.Count);
        for (int i = 0; i < rise.Count; i++)
        {
            Assert.Equal(i + 1, rise[i].LaunchReaction!.Value.Ticks);
            Assert.True(rise[i].VelocityY < FixedPoint.Zero);
        }
        for (int i = 0; i < fall.Count; i++)
        {
            Assert.Equal(i + 1, fall[i].LaunchReaction!.Value.Ticks);
            Assert.True(fall[i].VelocityY < FixedPoint.Zero);
        }
        if (startY == 160)
        {
            double[] expectedRiseY = [118.9, 97.25, 75.05, 52.30, 29.00, 5.15, -19.25];
            double[] expectedRiseVy = [-21.1, -21.65, -22.2, -22.75, -23.3, -23.85, -24.4];
            for (int i = 0; i < expectedRiseY.Length; i++)
            {
                Assert.Equal(expectedRiseY[i], rise[i].PositionY.ToDouble(), 2);
                Assert.Equal(expectedRiseVy[i], rise[i].VelocityY.ToDouble(), 2);
            }
            Assert.Equal(-44.75, fall[0].PositionY.ToDouble(), 2);
            Assert.Equal(-25.5, fall[0].VelocityY.ToDouble(), 2);
        }
        else
        {
            double[] expectedFallY = [75.85, 45.40, 14.40, -17.15, -49.25];
            double[] expectedFallVy = [-29.9, -30.45, -31.0, -31.55, -32.1];
            for (int i = 0; i < expectedFallY.Length; i++)
            {
                Assert.Equal(expectedFallY[i], fall[i].PositionY.ToDouble(), 2);
                Assert.Equal(expectedFallVy[i], fall[i].VelocityY.ToDouble(), 2);
            }
        }
        int impactRows = frames.Count(f => f.LaunchReaction?.Phase == LaunchReactionPhase.Impact);
        int bounceRows = frames.Count(f => f.LaunchReaction?.Phase == LaunchReactionPhase.Bounce);
        int lyingRows = frames.Count(f => f.LaunchReaction?.Phase == LaunchReactionPhase.Lying);
        int wakeupRows = frames.Count(f => f.LaunchReaction?.Phase == LaunchReactionPhase.Wakeup);
        Assert.Equal(4, impactRows);
        Assert.Equal(19, bounceRows);
        Assert.Equal(3, frames.Count(f => f.LaunchReaction?.Phase == LaunchReactionPhase.LyingImpact));
        Assert.Equal(27, lyingRows);
        Assert.Equal(27, wakeupRows);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(1).LogicState);
    }

    [Fact]
    public void HighAltitudeRiseAcceptsAnimTimeoutBeforeLanding()
    {
        LaunchReactionProfile profile = CloneZeroSlamProfile();
        FighterState target = FighterState.Create(1, 1000, -30, Facing.Left) with
        {
            LogicState = FighterLogicState.AirHitstun,
            PositionY = FixedPoint.FromInt(500),
            VelocityY = FixedPoint.FromInt(-20),
            HitLaunchGravity = FixedPoint.FromFraction(11, 20),
            LaunchReaction = new LaunchReactionState(profile, LaunchReactionPhase.Rise, 15),
        };
        // Rise snapshot at the animation limit remains valid and advances to Fall.
        target.Validate();
        LaunchReactionState atLimit = target.LaunchReaction!.Value with { Ticks = 16 };
        Assert.Throws<InvalidOperationException>(() =>
            (target with { LaunchReaction = atLimit }).Validate());
        Assert.Equal(15, profile.RiseFrames);
    }


    // ── Part 1.3: corner contact, KO, recovery-input rejection ─────────

    private static (BattleSimulation Sim, BattleState State, List<BattleEvent> Events) RealSixA(
        int p1X = -70, int p2X = -30, bool wide = false, int p2Health = 1000, bool outro = false)
    {
        FighterDefinition zero = Zero();
        var stage = wide
            ? new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000), FixedPoint.Zero,
                FixedPoint.FromInt(30))
            : null;
        var sim = new BattleSimulation(new FightRoster(zero, zero), stage, playRoundEndOutro: outro);
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, p1X, Facing.Right),
            FighterState.Create(1, p2Health, p2X, Facing.Left),
        ], BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        Step(sim, ref state, events, InputBits.Right | InputBits.LightPunch);
        Assert.Equal("CloneZero2000Special260", state.Fighter(0).MoveId);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 60)
            Step(sim, ref state, events, InputBits.None);
        return (sim, state, events);
    }

    [Fact]
    public void CornerContactGroundSlamClampsAtStageBoundAndKeepsReaction()
    {
        var (sim, state, events) = RealSixA(p1X: 930, p2X: 985, wide: true);
        Assert.Contains(events, e => e.Type == BattleEventType.Hit && e.MoveId == "CloneZero2000Special260");
        double maxX = state.Fighter(1).PositionX.ToDouble();
        bool sawWall = false, sawLying = false, recovered = false;
        for (int frame = 0; frame < 140; frame++)
        {
            FighterState p2 = state.Fighter(1);
            p2.Validate();
            maxX = Math.Max(maxX, p2.PositionX.ToDouble());
            if (p2.PositionX.ToDouble() >= 1000.0 - 1e-4) sawWall = true;
            Assert.True(p2.PositionX.ToDouble() <= 1000.0 + 1e-4, $"P2 exceeded stage bound: {p2.PositionX}");
            if (p2.LaunchReaction is { Phase: LaunchReactionPhase.Lying or LaunchReactionPhase.Wakeup })
                sawLying = true;
            if (p2.LogicState == FighterLogicState.Standing && p2.LaunchReaction is null)
            {
                recovered = true;
                break;
            }
            Step(sim, ref state, events, InputBits.None);
        }
        Assert.True(sawWall, $"P2 never reached the wall bound (maxX={maxX})");
        Assert.True(sawLying, "corner reaction skipped lying/wakeup");
        Assert.True(recovered, "corner slam did not recover");
        Assert.Equal(875, state.Fighter(1).Health);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GroundSlamKoFinishesRoundWithoutValidateFailure(bool outro)
    {
        var (sim, state, events) = RealSixA(p2X: -30, p2Health: 100, outro: outro);
        bool finished = state.Round.IsFinished;
        int frames = 0;
        while (!finished && frames++ < 260)
        {
            Step(sim, ref state, events, InputBits.None);
            state.Fighter(0).Validate();
            state.Fighter(1).Validate();
            finished = state.Round.IsFinished;
        }
        Assert.True(finished, "KO round never finished");
        Assert.Equal(0, state.Fighter(1).Health);
        Assert.Equal(RoundOutcome.P1Win, state.Round.Outcome);
        Assert.True(frames < 260);
    }

    [Fact]
    public void GroundSlamIgnoresRecoveryInputsAndNeverEntersTech()
    {
        FighterDefinition zero = Zero();
        var sim = new BattleSimulation(new FightRoster(zero, zero));
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, -70, Facing.Right),
            FighterState.Create(1, 1000, -30, Facing.Left),
        ], BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        Step(sim, ref state, events, InputBits.Right | InputBits.LightPunch);
        int guard = 0;
        while (!events.Any(e => e.Type == BattleEventType.Hit) && guard++ < 60)
            Step(sim, ref state, events, InputBits.None);
        Assert.Contains(events, e => e.Type == BattleEventType.Hit);
        InputBits mash = InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch | InputBits.HeavyKick;
        bool recovered = false;
        for (int frame = 0; frame < 120; frame++)
        {
            Step(sim, ref state, events, InputBits.None, mash);
            FighterState p2 = state.Fighter(1);
            p2.Validate();
            if (p2.LaunchReaction is { Phase: LaunchReactionPhase.Tech or LaunchReactionPhase.AirTech })
                Assert.Fail("GroundSlam target entered a tech phase");
            if (p2.LogicState == FighterLogicState.Standing && p2.LaunchReaction is null)
            {
                recovered = true;
                break;
            }
        }
        Assert.True(recovered, "GroundSlam with mashed buttons did not recover");
        Assert.Equal(875, state.Fighter(1).Health);
    }


}
