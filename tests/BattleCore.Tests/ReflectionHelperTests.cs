using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class ReflectionHelperTests
{
    internal static readonly JsonElement Cases = JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "state9001-native.json"))).GetProperty("cases");

    public static IEnumerable<object[]> Matrix() =>
        Cases.EnumerateObject().Select(e => new object[] { e.Name });

    private static ProjectileDefinition ReturnShot(int speed = 12, int damageBase = 16,
        int givePower = 20, int getPower = 0)
    {
        var hit = new AttackDefinition(55, 65, 16, 6, hitstunFrames: 17, hitstopFrames: 3,
            launchVelocityX: 7, launchVelocityY: 9, knockdownFrames: 1, launchGravity: FixedPoint.FromFraction(1, 2),
            getPowerHit: getPower, givePowerHit: givePower);
        var span = new ProjectileHitSpan(1, 59, new FixedRect(-22, 10, -6, 6), hit,
            dynamicDamage: new(damageBase, damageBase, false, false));
        return new ProjectileDefinition("9001", hit, speed, lifetimeFrames: 60,
            timeline: new(60, [span], removeAfterFirstContact: true, latchesDynamicDamageAtSpawn: true),
            edgeBound: 50, interaction: new(clashesWithProjectiles: false, freezeDuringSuperPause: true),
            reflectionHelper: new(new FixedRect(27, 82, 27, 107), 23, 3));
    }

    // Synthetic moves isolate entity timing. No fighter package or command route is installed.
    private static (FightRoster Roster, BattleState Start) Setup(string name, bool enabled, int health = 1000,
        ProjectileDefinition? replacement = null, ProjectileDefinition? inputShot = null)
    {
        CommandDefinition[] commands = [new("press", [], InputBits.LightPunch)];
        var shield = new MoveDefinition("shield", "press", 13, 30, 33, powerGainOnStart: 208,
            projectiles: enabled ? [replacement ?? ReturnShot()] : [],
            invulnerableFrames: 21, hurtboxTimeline: [new(76, [new FixedRect(-20, 36, 0, 100)])]);
        var zero = new FighterDefinition("deflector", commands, [shield], MovementDefinition.CreateDefault(),
            damageRules: new(new(1000, 145), DamageRatio.One, DamageRatio.One, DamageRatio.One, 0, 0) { CeilHitDef = true }) { ReflectionProbe = true };
        return WithOpponent(name, zero, health, inputShot);
    }

    internal static (FightRoster Roster, BattleState Start) WithOpponent(string name, FighterDefinition zero,
        int health = 1000, ProjectileDefinition? inputShot = null)
    {
        int seat = name.EndsWith("p1") ? 0 : 1;
        bool strike = name.StartsWith("strike");
        CommandDefinition[] commands = [new("press", [], InputBits.LightPunch)];
        // Ordinary entities do not advance on their creation step. Use the observed
        // first position (offset 15 + 10) at the before-command sampling boundary.
        ProjectileDefinition Shot(string id, int tick) => new(id,
            new AttackDefinition(25, 65, 5, 5, damage: 43, hitstopFrames: 2, hitstunFrames: 10),
            10, lifetimeFrames: 48, spawnAtActiveFrame: tick,
            interaction: new(reflectable: true, clashesWithProjectiles: false));
        // Keep the exact incoming trials here, outside both the importer and the
        // public fighter API. An externally supplied replacement has no admission.
        bool joint = name is "joint_p1" or "joint_p2";
        bool measured = inputShot == null && (joint || Cases.TryGetProperty(name, out _));
        if (inputShot == null && joint)
            inputShot = new ProjectileDefinition("8100",
                new AttackDefinition(-155,125,5,5,damage:43,hitstopFrames:2,hitstunFrames:10),
                10,lifetimeFrames:48,interaction:new(reflectable:true,clashesWithProjectiles:false));
        var move = strike
            ? new MoveDefinition("swing", "press", 1, 1, 2,
                attacks: [new AttackDefinition(185, 65, 45, 5, damage: 43, hitstunFrames: 10,
                    hitstopByOutcome: new(new(0, 2), new(0, 2)))])
            : new MoveDefinition("cast", "press", 1, 3, 60,
                hurtboxTimeline: [new(64, [new FixedRect(-13, 16, 0, 79)])],
                projectiles: name.StartsWith("repeat") ? [Shot("8100", 0), Shot("8102", 2)] : [inputShot ?? Shot("8100", 0)],
                invulnerabilityWindows: name.StartsWith("miss") ? [new(0, 63, HitImmunity.Projectile)] : null);
        var dummy = new FighterDefinition("fixture", commands, [move], MovementDefinition.CreateDefault())
            { SequenceProbeOpponent = measured };
        var roster = seat == 0 ? new FightRoster(zero, dummy) : new FightRoster(dummy, zero);
        return (roster, new BattleState(0, [FighterState.Create(0, seat == 0 ? 1500 : health, -110, Facing.Right),
            FighterState.Create(1, seat == 1 ? 1500 : health, 110, Facing.Left)], BattleState.CurrentStateVersion));
    }

    internal static BattleSimulation Sim(FightRoster roster, bool outro = false) =>
        new(roster, new StageDefinition(-160, 160, 0, 30), playRoundEndOutro: outro);

    internal static BattleState Copy(BattleState s, SuperPauseState? pause = null, int? timer = null) =>
        new(s.Frame, [s.Fighter(0) with { }, s.Fighter(1) with { }], s.StateVersion, s.Round,
            s.Projectiles.ToArray(), s.NextProjectileId, timer ?? s.RoundTimerRemainingFrames, s.PendingThrow,
            s.ScriptedPause, s.ThrowLock, pause ?? s.SuperPause, s.RoundOutro);

    internal static FrameInput Input(string name, int t)
    {
        int attack = name.StartsWith("strike_late") ? 36 : name.StartsWith("strike") ? 30 : 19;
        InputBits Press(int at) => t == at ? InputBits.LightPunch : InputBits.None;
        return name.EndsWith("p1") ? new(t, Press(12), Press(attack)) : new(t, Press(attack), Press(12));
    }

    internal static void CompareFrame(string name, int seat, BattleState state, JsonElement f, string moveId = "shield")
    {
        int t = state.Frame;
        var actor = state.Fighter(seat);
        var recipient = state.Fighter(1 - seat);
        var helper = actor.ReflectionHelper;
        // Exclude the unrelated intro helpers in the source.
        var native = f[6].EnumerateArray().Where(h => h[3].GetInt32() is 9000 or 9001).ToArray();
        Assert.Equal(native.Length, helper is null ? 0 : 1);
        if (helper is not null)
        {
            var h = Assert.Single(native);
            Assert.Equal(h[1].GetInt32() - 1, helper.Owner);
            Assert.Equal(f[4][0].GetInt32(), h[2].GetInt32());
            Assert.Equal(h[3].GetInt32() == 9001, helper.Returning);
            Assert.Equal(h[4].GetInt32(), helper.Time);
            Assert.Equal(h[5].GetInt32(), helper.X.ToIntTruncated());
            Assert.Equal(h[7].GetInt32(), helper.Facing == Facing.Right ? 1 : -1);
        }
        foreach (var p in f[9].EnumerateArray())
        {
            var entity = Assert.Single(state.Projectiles, e => e.TypeId == p[1].GetInt32().ToString());
            int side = p[2].GetInt32() - 1;
            Assert.Equal(side, entity.OwnerFighterId);
            Assert.Equal(side, entity.DefinitionOwner);
            Assert.Equal(f[side == seat ? 4 : 5][0].GetInt32(), p[0].GetInt32());
            int sign = p[3].GetInt32();
            Assert.Equal(sign == 1 ? Facing.Right : Facing.Left, entity.SpawnFacing);
            Assert.Equal(FixedPoint.FromInt(p[6].GetInt32() * sign), entity.VelocityX);
            Assert.Equal(FixedPoint.FromInt(-p[7].GetInt32()), entity.VelocityY);
            Assert.Equal(FixedPoint.FromInt(-p[5].GetInt32()), entity.PositionY);
            // ProjVar is camera-relative. The repeat case scrolls half a unit on recoil.
            double scroll = name.StartsWith("repeat") && t >= 42 ? sign * .5 : 0;
            Assert.Equal(p[4].GetDouble() - scroll, (double)entity.PositionX.ToIntTruncated());
            Assert.Equal(side == seat, entity.IsHelperReturn);
            if (entity.IsHelperReturn)
            {
                Assert.Equal(1, entity.ReflectionCount);
                Assert.Equal(p[8].GetInt32(), 61 - entity.RemainingLifetime);
                Assert.Equal(moveId, entity.SourceMoveId);
            }
        }
        // Legacy strikes and incoming shots debit on contact. Compare native net life
        // including its pending debit. The return itself must match both raw ticks.
        Assert.Equal(f[4][6].GetInt32() - f[4][10].GetInt32(), actor.Health);
        Assert.Equal(f[5][9].GetInt32(), recipient.HitstopRemainingFrames);
        Assert.Equal(f[5][10].GetInt32(), recipient.PendingReturn?.Damage ?? 0);
        if (recipient.PendingReturn is { } pending)
        {
            Assert.Equal(seat, pending.Owner);
            Assert.Equal(f[7][6].GetInt32(), f[4][0].GetInt32());
            Assert.Equal(FixedPoint.FromInt(f[5][11].GetInt32()), recipient.VelocityX);
            Assert.Equal(FixedPoint.FromInt(-f[5][12].GetInt32()), recipient.VelocityY);
        }
    }

    [Theory, MemberData(nameof(Matrix))]
    public void NativeDifferential(string name)
    {
        var (roster, state) = Setup(name, true);
        int seat = name.EndsWith("p1") ? 0 : 1;
        var sim = Sim(roster);
        int responses = 0;
        foreach (var f in Cases.GetProperty(name).GetProperty("frames").EnumerateArray())
        {
            int t = f[0].GetInt32();
            if (t == 34 && name.StartsWith("pause"))
                state = Copy(state, new SuperPauseState(1 - seat, 4, 4));
            Assert.Equal(t, state.Frame);
            Assert.Equal(f[3].GetInt32(), state.SuperPause.RemainingFrames);
            Assert.Equal(f[4][7].GetInt32(), state.Fighter(seat).Power);
            Assert.Equal(f[5][7].GetInt32(), state.Fighter(1 - seat).Power);
            Assert.Equal(f[5][6].GetInt32(), state.Fighter(1 - seat).Health);
            Assert.True(f[9].GetArrayLength() == state.Projectiles.Count,
                $"{name} rel{t}: native projectiles {f[9].GetArrayLength()}, core {state.Projectiles.Count}");
            CompareFrame(name, seat, state, f);
            var step = sim.Step(state, Input(name, t));
            var replay = Sim(roster).Step(Copy(state), Input(name, t));
            Assert.Equal(step.Events, replay.Events);
            Assert.Equal(step.State.Projectiles, replay.State.Projectiles);
            Assert.Equal(step.State.SuperPause, replay.State.SuperPause);
            Assert.Equal(step.State.NextProjectileId, replay.State.NextProjectileId);
            for (int i = 0; i < 2; i++)
            {
                var a = step.State.Fighter(i);
                var b = replay.State.Fighter(i);
                Assert.Equal((a.ReflectionHelper, a.PendingReturn, a.Health, a.Power, a.HitstopRemainingFrames),
                    (b.ReflectionHelper, b.PendingReturn, b.Health, b.Power, b.HitstopRemainingFrames));
            }
            responses += step.Events.Count(e => e.Type == BattleEventType.ProjectileReflected);
            state = step.State;
        }
        Assert.Equal(name.StartsWith("strike") ? 0 : 1, responses);
        Assert.Null(state.Fighter(seat).ReflectionHelper);
        Assert.Empty(state.Projectiles);
    }

    private static BattleState Until(FightRoster roster, BattleState state, int frame, string name = "hit_p1")
    {
        var sim = Sim(roster);
        while (state.Frame < frame)
            state = sim.Step(state, Input(name, state.Frame)).State;
        return state;
    }

    [Theory, MemberData(nameof(Matrix))]
    public void WithoutOptInTheNativeContactDoesNotReflect(string name)
    {
        var (roster, start) = Setup(name, false);
        var atContact = Until(roster, start, 32, name);
        Assert.All(atContact.Fighters, f => Assert.Null(f.ReflectionHelper));
        if (!name.StartsWith("strike"))
            Assert.Contains(atContact.Projectiles, p => p.TypeId == "8100");
        var end = Until(roster, atContact, 107, name);
        Assert.Equal(1000, end.Fighter(name.EndsWith("p1") ? 1 : 0).Health);
    }

    [Fact]
    public void FirstContactConsumesOneIdAndSpawnsOneNewIdFromTheSnapshot()
    {
        var (roster, start) = Setup("hit_p1", true);
        var before = Until(roster, start, 31);
        var first = Assert.Single(before.Projectiles);
        var simultaneous = new BattleState(before.Frame, before.Fighters, before.StateVersion,
            projectiles: [first with { ProjectileId = 2 }, first], nextProjectileId: 3);
        var sim = Sim(roster);
        var contact = sim.Step(simultaneous, Input("hit_p1", 31));
        Assert.Equal(1, Assert.Single(contact.Events, e => e.Type == BattleEventType.ProjectileReflected).ProjectileId);
        Assert.Equal(2, Assert.Single(contact.State.Projectiles).ProjectileId);
        Assert.Equal(1, contact.State.Fighter(0).ReflectionHelper!.ConsumedProjectileId);
        var paused = Copy(contact.State, new SuperPauseState(0, 4, 4));
        var frozen = Until(roster, paused, 36);
        Assert.Equal(contact.State.Fighter(0).ReflectionHelper, frozen.Fighter(0).ReflectionHelper);
        Assert.DoesNotContain(frozen.Projectiles, p => p.IsHelperReturn);
        var fired = Until(roster, Copy(frozen), 37);
        var result = Assert.Single(fired.Projectiles, p => p.IsHelperReturn);
        Assert.Equal(3, result.ProjectileId);
        Assert.Equal(4, Until(roster, fired, 70).NextProjectileId);
    }

    [Theory]
    [InlineData(27)]
    [InlineData(32)]
    [InlineData(34)]
    [InlineData(42)]
    [InlineData(44)]
    public void WorldFreezePreservesStateAndOldVersionsRejectNewData(int frame)
    {
        var (roster, start) = Setup("hit_p1", true);
        var s = Until(roster, start, frame);
        Assert.Throws<ArgumentException>(() => new BattleState(frame, s.Fighters, 31,
            projectiles: s.Projectiles, nextProjectileId: s.NextProjectileId));
        var pause = new BattleState(frame, s.Fighters, s.StateVersion,
            projectiles: s.Projectiles, nextProjectileId: s.NextProjectileId,
            scriptedPause: new ScriptedPauseState(1, 0, true));
        var after = Sim(roster).Step(pause, Input("hit_p1", frame)).State;
        Assert.Equal(s.Projectiles, after.Projectiles);
        Assert.Equal(s.Fighter(0).ReflectionHelper, after.Fighter(0).ReflectionHelper);
        Assert.Equal(s.Fighter(1).PendingReturn, after.Fighter(1).PendingReturn);
        Assert.Equal(s.Fighter(1).Power, after.Fighter(1).Power);
        Assert.Equal(889, Until(roster, after, 48).Fighter(1).Health);
    }

    [Fact]
    public void DifferentDefinitionControlsVelocityDamageAndPower()
    {
        var (roster, start) = Setup("hit_p1", true, replacement: ReturnShot(9, 10, 4, 7));
        var fired = Until(roster, start, 33);
        var shot = Assert.Single(fired.Projectiles);
        Assert.Equal(FixedPoint.FromInt(9), shot.VelocityX);
        Assert.Equal(69, shot.DynamicDamagePayload);
        var hit = Until(roster, fired, 60);
        Assert.Equal(931, hit.Fighter(1).Health);
        Assert.Equal(215, hit.Fighter(0).Power);
        Assert.Equal(4, hit.Fighter(1).Power);
    }

    [Theory]
    [InlineData("already-reflected")]
    [InlineData("non-reflectable")]
    [InlineData("vertical")]
    [InlineData("moving-away")]
    [InlineData("outside")]
    [InlineData("timeline")]
    public void UnsupportedIncomingCannotTrigger(string kind)
    {
        var hit = new AttackDefinition(25, 65, 5, 5, damage: 43);
        var input = new ProjectileDefinition("incoming", hit, 10, lifetimeFrames: 48,
            timeline: kind != "timeline" ? null : new ProjectileTimeline(48,
                [new ProjectileHitSpan(1, 47, new(-5, 5, -5, 5), hit)]),
            interaction: new(reflectable: kind != "non-reflectable"));
        var (roster, start) = Setup("hit_p1", true, inputShot: input);
        var s = Until(roster, start, 30);
        var p = Assert.Single(s.Projectiles) with { PositionX = -20 };
        p = kind switch
        {
            "already-reflected" => p with { ReflectionCount = 1, DefinitionOwnerFighterId = 1 },
            "vertical" => p with { VelocityY = 1 },
            "moving-away" => p with { PositionX = -45, VelocityX = 10, SpawnFacing = Facing.Right },
            "outside" => p with { PositionY = 5 },
            _ => p,
        };
        var modified = new BattleState(s.Frame, s.Fighters, s.StateVersion,
            projectiles: [p], nextProjectileId: s.NextProjectileId);
        var step = Sim(roster).Step(modified, Input("hit_p1", 30));
        Assert.False(step.State.Fighter(0).ReflectionHelper!.Returning);
        Assert.DoesNotContain(step.Events, e => e.Type == BattleEventType.ProjectileReflected);
        Assert.False(Assert.Single(step.State.Projectiles).IsHelperReturn);
    }

    [Theory]
    [InlineData(28)]
    [InlineData(31)]
    [InlineData(32)]
    [InlineData(34)]
    [InlineData(40)]
    [InlineData(43)]
    public void TimeOverClearsListeningQueuedFlyingAndPendingStates(int tick)
    {
        var (roster, start) = Setup("hit_p1", true);
        var s = Until(roster, Copy(start, timer: tick + 1), tick + 1);
        Assert.True(s.Round.IsFinished);
        AssertCleared(s);
        AssertCleared(Until(roster, Copy(s), tick + 4));
    }

    private static void AssertCleared(BattleState state)
    {
        Assert.DoesNotContain(state.Projectiles, p => p.IsHelperReturn);
        Assert.All(state.Fighters, f =>
        {
            Assert.Null(f.ReflectionHelper);
            Assert.Null(f.PendingReturn);
        });
    }

    [Theory]
    [InlineData("hit_p1")]
    [InlineData("hit_p2")]
    public void LethalReturnAndNextRound(string name)
    {
        var (roster, start) = Setup(name, true, health: 100);
        int target = name.EndsWith("p1") ? 1 : 0;
        var match = new MatchSession(new MatchRules(), (_, _) => roster, _ => Copy(start),
            stageFactory: _ => new StageDefinition(-160, 160, 0, 30));
        match.StartMatch();
        match.StepExact(44, t => Input(name, t));
        var contact = match.CurrentBattleState!;
        Assert.Equal(100, contact.Fighter(target).PendingReturn!.Damage);
        Assert.False(contact.Round.IsFinished);
        match.StepExact(1, t => Input(name, t));
        var ko = match.CurrentBattleState!;
        Assert.True(ko.Round.IsFinished);
        Assert.Equal(0, ko.Fighter(target).Health);
        Assert.Equal(20, ko.Fighter(target).Power);
        AssertCleared(ko);
        match.StartNextRound();
        var fresh = match.CurrentBattleState!;
        AssertCleared(fresh);
        Assert.Empty(fresh.Projectiles);
        Assert.Equal(1, fresh.NextProjectileId);
        Assert.Equal(0, fresh.Fighter(target).Power);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnotherShotCanKoTheParentBeforeItsReturnHits(bool outro)
    {
        var (roster, start) = Setup("repeat_p1", true);
        var state = new BattleState(0, [start.Fighter(0) with { Health = 40 }, start.Fighter(1)], start.StateVersion);
        var sim = Sim(roster, outro);
        for (int t = 0; t < 39; t++)
            state = sim.Step(state, Input("repeat_p1", t)).State;
        Assert.True(state.Round.IsFinished || state.RoundOutro.IsActive);
        AssertCleared(state);
        for (int t = 39; t < 100; t++)
            state = sim.Step(state, Input("repeat_p1", t)).State;
        Assert.Equal(1000, state.Fighter(1).Health);
        Assert.Equal(0, state.Fighter(1).Power);
    }

    [Fact]
    public void LoaderOptsInExplicitlyAndRejectsUnsupportedCombinations()
    {
        var json = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json")))!;
        var move = json["moves"]!.AsArray().First(m => m!["projectiles"] is JsonArray { Count: 1 })!;
        var p = move["projectiles"]![0]!;
        JsonObject Fraction(int x) => new() { ["numerator"] = x, ["denominator"] = 1 };
        JsonObject Box() => new() { ["minX"] = Fraction(2), ["maxX"] = Fraction(8),
            ["minY"] = Fraction(1), ["maxY"] = Fraction(12) };
        p["reflectionHelper"] = new JsonObject
        {
            ["sensor"] = Box(), ["listeningFrames"] = 5, ["returnFrames"] = 2,
        };
        p["interaction"] = new JsonObject { ["clashesWithProjectiles"] = false, ["freezeDuringSuperPause"] = true };
        int lifetime = p["lifetimeFrames"]!.GetValue<int>();
        p["timeline"] = new JsonObject
        {
            ["movementFrames"] = lifetime, ["removeAfterFirstContact"] = true,
            ["hitSpans"] = new JsonArray(new JsonObject
            {
                ["firstFrame"] = 1, ["lastFrame"] = lifetime - 1,
                ["localHitbox"] = Box(), ["hit"] = p["hit"]!.DeepClone(),
            }),
        };
        Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(json.ToJsonString(), "sensor.json"));
        FighterDefinition Load() => FighterDataLoader.LoadReflectionProbe(json.ToJsonString(), "sensor.json");
        var shot = Assert.Single(Load().Moves.SelectMany(m => m.Projectiles), x => x.ReflectionHelper is not null);
        Assert.Equal(5, shot.ReflectionHelper!.ListeningFrames);
        Assert.Equal(2, shot.ReflectionHelper.ReturnFrames);
        foreach (var (section, key) in new[]
        {
            ("interaction", "reflectable"), ("interaction", "clashesWithProjectiles"),
            ("interaction", "destructibleByStrikes"), ("timeline", "contactOnSpawnFrame"),
            ("timeline", "projectileClash"), ("timeline", "requestPauseOnHit"),
        })
        {
            p[section]![key] = true;
            Assert.Throws<FighterDataException>(() => Load());
            p[section]![key] = false;
        }
        p["reflectionHelper"]!["returnFrames"] = 0;
        Assert.Throws<FighterDataException>(() => Load());
        p["reflectionHelper"]!["returnFrames"] = 1;
        p["interaction"]!["freezeDuringSuperPause"] = false;
        Assert.Throws<FighterDataException>(() => Load());
    }

    [Fact]
    public void RejectsContradictoryOwnersAndAReusedIncomingId()
    {
        var (roster, start) = Setup("hit_p1", true);
        var state = Until(roster, start, 33);
        var shot = Assert.Single(state.Projectiles);
        var owner = state.Fighter(0);
        var helper = owner.ReflectionHelper!;
        foreach (var bad in new[] { helper with { Owner = 1 }, helper with { ConsumedProjectileId = shot.ProjectileId } })
            Assert.Throws<ArgumentException>(() => new BattleState(state.Frame,
                [owner with { ReflectionHelper = bad }, state.Fighter(1)], state.StateVersion,
                projectiles: state.Projectiles, nextProjectileId: state.NextProjectileId));
        foreach (var bad in new[] { shot with { OwnerFighterId = 1 }, shot with { ReflectionCount = 2 } })
            Assert.Throws<InvalidOperationException>(() => new BattleState(state.Frame, state.Fighters, state.StateVersion,
                projectiles: [bad], nextProjectileId: state.NextProjectileId));
    }
}
