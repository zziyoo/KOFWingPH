using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class SourceProjectilePriorityTests
{
    private static async Task<string> Compile(int? priority, bool group = false)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
        string fixture = Path.Combine(root, "tests/fixtures/generic-import/interactions");
        string air = Path.Combine(fixture, "sample.air");
        string script = File.ReadAllText(Path.Combine(fixture, "sample.cns")).ReplaceLineEndings("\n");
        var policy = JsonNode.Parse(File.ReadAllText(Path.Combine(fixture, "policy.json")))!;
        if (priority is int points)
        {
            script = script.Replace("projhits = 1", $"projhits = 1\nprojpriority = {points}");
            var review = policy["projectileInteractions"]!;
            var entry = review["projectiles"]![0]!;
            entry["prioritySource"] = "ikemenSingleHit";
            entry["interaction"]!.AsObject().Remove("priority");
            if (group)
            {
                int start = script.IndexOf("[State 200, wave]", StringComparison.Ordinal);
                int end = script.IndexOf("[State 200, finish]", StringComparison.Ordinal);
                string shot = script[start..end];
                foreach (int id in new[] { 10, 11 })
                {
                    // Descending source ID makes ties ordered by instance ID observable.
                    script = script.Insert(start, shot.Replace("projid = 9", $"projid = {id}"));
                    var copy = entry.DeepClone();
                    copy["projId"] = id;
                    review["projectiles"]!.AsArray().Insert(0, copy);
                }
            }
            var bytes = JsonSerializer.SerializeToUtf8Bytes(new[] { script, File.ReadAllText(air).ReplaceLineEndings("\n") },
                new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            review["reviewedSourceSha256"] = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        }

        var temp = Directory.CreateTempSubdirectory("projectile-priority-");
        try
        {
            string source = Path.Combine(temp.FullName, "sample.cns");
            string config = Path.Combine(temp.FullName, "policy.json");
            File.WriteAllText(source, script);
            File.WriteAllText(config, policy.ToJsonString());
            var (json, _) = await ProjectileImportContractTests.RunCompiler(root, source, air, config,
                Path.Combine(temp.FullName, "generated"));
            return json;
        }
        finally { temp.Delete(recursive: true); }
    }

    internal static async Task<FighterDefinition> Import(int? priority)
    {
        string json = await Compile(priority);
        var row = JsonNode.Parse(json)!["moves"]![0]!["projectiles"]![0]!;
        Assert.Equal(priority, (int?)row["sourcePriorityPoints"]);
        var fighter = FighterDataLoader.Load(json);
        var shot = Assert.Single(fighter.Moves.SelectMany(m => m.Projectiles));
        Assert.Equal(priority, shot.SourcePriorityPoints);
        if (priority.HasValue) Assert.Equal(9, shot.SourceProjectileId);
        Assert.Equal(1, shot.Interaction!.ClashHits);
        return fighter;
    }

    private static readonly Lazy<Task<FighterDefinition>> Strong = new(() => Import(3));
    private static readonly Lazy<Task<FighterDefinition>> Weak = new(() => Import(1));

    private static async Task<BattleSimulation> Duel(int side)
    {
        var strong = await Strong.Value;
        var weak = await Weak.Value;
        return new BattleSimulation(side == 0 ? new(strong, weak) : new(weak, strong));
    }

    private static BattleState LaunchBoth(BattleSimulation sim)
    {
        var state = new BattleState(0, [FighterState.Create(0, 1000, -120, Facing.Right),
            FighterState.Create(1, 1000, 120, Facing.Left)], BattleState.CurrentStateVersion);
        state = sim.Step(state, new FrameInput(0, LightKick, LightKick)).State;
        while (state.Frame < 6) state = Advance(sim, state).State;
        Assert.Equal(2, state.Projectiles.Count);
        Assert.All(state.Projectiles, p => Assert.Null(p.RemainingClashHits));
        return state;
    }

    private static BattleStepResult Advance(BattleSimulation sim, BattleState state) =>
        sim.Step(state, FrameInput.Empty(state.Frame));

    private static BattleState Replace(BattleState state, params ProjectileState[] shots) =>
        new(state.Frame, state.Fighters, state.StateVersion, state.Round, shots,
            Math.Max(state.NextProjectileId, shots.Max(p => p.ProjectileId) + 1));

    private static BattleState FirstWin(BattleSimulation sim, BattleState state, int side)
    {
        // At age 10 the second Clsn2 becomes live. Clsn1 still has a gap.
        while (state.Frame < 15) state = Advance(sim, state).State;
        var step = Advance(sim, state);
        Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileClash);
        var winner = Assert.Single(step.State.Projectiles);
        Assert.Equal((side, 80, 2), (winner.OwnerFighterId, winner.RemainingLifetime, winner.RemainingClashHits));
        return step.State;
    }

    private static void CheckReplay(FightRoster roster, byte[] bytes, params BattleStepResult[] suffix)
    {
        var replay = new BattleSimulation(roster);
        var state = BattleCheckpoint.Read(bytes);
        foreach (var expected in suffix)
        {
            var actual = replay.Step(state, expected.Input);
            Assert.Equal(expected.Events, actual.Events);
            Assert.Equal(expected.EventAnchors, actual.EventAnchors);
            Assert.Equal(expected.ContactBoxes, actual.ContactBoxes);
            Assert.Equal(BattleCheckpoint.Write(expected.State), BattleCheckpoint.Write(actual.State));
            state = actual.State;
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task SingleHitWinsSpendOnePointUntilAnEqualTrade(int side)
    {
        var sim = await Duel(side);
        var launch = LaunchBoth(sim);
        var weak = Assert.Single(launch.Projectiles, p => p.OwnerFighterId != side);
        var state = FirstWin(sim, launch, side);
        foreach (int remaining in new[] { 1, 0 })
        {
            var strong = Assert.Single(state.Projectiles);
            // Reuse a real opposing launch with a new entity ID. Both centers meet next tick.
            var incoming = weak with { ProjectileId = state.NextProjectileId,
                PositionX = strong.PositionX + strong.VelocityX - weak.VelocityX };
            var before = Replace(state, strong, incoming);
            var step = Advance(sim, before);
            Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileClash);
            Assert.Empty(step.ContactBoxes);
            Assert.All(step.State.Fighters, f => Assert.Equal((1000, 20, 0), (f.Health, f.Power, f.Combo.Count)));
            if (remaining == 0)
                Assert.Empty(step.State.Projectiles);
            else
            {
                var survivor = Assert.Single(step.State.Projectiles);
                Assert.Equal(strong.ProjectileId, survivor.ProjectileId);
                Assert.Equal(remaining, survivor.RemainingClashHits);
                Assert.Equal(strong.RemainingLifetime - 1, survivor.RemainingLifetime);
            }
            CheckReplay(sim.Roster, BattleCheckpoint.Write(before), step);
            CheckReplay(sim.Roster, BattleCheckpoint.WriteHistorical(before), step);
            state = step.State;
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task PauseAndLateReflectPreserveSpentPointsAndLife(int side)
    {
        var sim = await Duel(side);
        var won = FirstWin(sim, LaunchBoth(sim), side);
        var start = new BattleState(won.Frame, won.Fighters, won.StateVersion, won.Round, won.Projectiles,
            won.NextProjectileId, superPause: new SuperPauseState(side, 2, 0));
        var prediction = BattleCheckpoint.Read(BattleCheckpoint.Write(start));
        var state = start;
        var live = new List<BattleStepResult>();
        while (state.Frame < 55)
        {
            prediction = Advance(sim, prediction).State;
            var response = state.Frame == 20 ? HeavyPunch : None;
            var step = sim.Step(state, side == 0 ? new(state.Frame, None, response) : new(state.Frame, response, None));
            live.Add(step);
            state = step.State;
            if (state.Frame <= start.Frame + 2) Assert.Equal(start.Projectiles, state.Projectiles);
            foreach (var shot in state.Projectiles)
            {
                Assert.Equal(2, shot.RemainingClashHits);
                Assert.Equal(80 - Math.Max(0, state.Frame - start.Frame - 2), shot.RemainingLifetime);
            }
        }
        var reflected = Assert.Single(live, s => s.Events.Any(e => e.Type == BattleEventType.ProjectileReflected));
        var returned = Assert.Single(reflected.State.Projectiles);
        Assert.Equal((1 - side, side, 1), (returned.OwnerFighterId, returned.DefinitionOwner, returned.ReflectionCount));
        // Away from the reversal window, the return and a spent original-owner
        // projectile must trade at 2:2. Recharging or changing definition would diverge.
        var high = returned with { PositionY = 150 };
        var rival = high with { ProjectileId = reflected.State.NextProjectileId, OwnerFighterId = side,
            DefinitionOwnerFighterId = null, ReflectionCount = 0, ReflectionDamageUnits = null,
            SpawnFacing = side == 0 ? Facing.Right : Facing.Left, VelocityX = -high.VelocityX,
            PositionX = high.PositionX + high.VelocityX + high.VelocityX };
        var pair = Replace(reflected.State, high, rival);
        var trade = Advance(sim, pair);
        Assert.Empty(trade.State.Projectiles);
        Assert.Single(trade.Events, e => e.Type == BattleEventType.ProjectileClash);
        CheckReplay(sim.Roster, BattleCheckpoint.Write(pair), trade);
        Assert.Equal(60, Assert.Single(live.SelectMany(s => s.Events), e => e.Type == BattleEventType.ProjectileHit).Amount);
        Assert.Equal((1000, 960), (prediction.Fighter(side).Health, prediction.Fighter(1 - side).Health));
        Assert.Equal((940, 1000), (state.Fighter(side).Health, state.Fighter(1 - side).Health));
        Assert.Equal((32, 50), (state.Fighter(side).Power, state.Fighter(1 - side).Power));
        foreach (var cut in new[] { start, reflected.State })
        {
            var suffix = live.Skip(cut.Frame - start.Frame).ToArray();
            CheckReplay(sim.Roster, BattleCheckpoint.Write(cut), suffix);
            CheckReplay(sim.Roster, BattleCheckpoint.WriteHistorical(cut), suffix);
        }
    }

    [Fact]
    public async Task LastTickAfterEntityHitstopExpiresWithoutRefreshingPoints()
    {
        var sim = await Duel(0);
        var won = FirstWin(sim, LaunchBoth(sim), 0);
        var last = Assert.Single(won.Projectiles) with { RemainingLifetime = 1, EntityHitstopRemainingFrames = 2 };
        var state = Replace(won, last);
        for (int remaining = 1; remaining >= 0; remaining--)
        {
            state = Advance(sim, state).State;
            Assert.Equal(last with { EntityHitstopRemainingFrames = remaining }, Assert.Single(state.Projectiles));
        }
        Assert.Empty(Advance(sim, state).State.Projectiles);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Clsn2CountsTouchingEdgesButDoesNotSweepBetweenEndpoints(bool crossing)
    {
        var sim = await Duel(0);
        var live = Advance(sim, LaunchBoth(sim)).State;
        var pair = live.Projectiles.Select(p =>
        {
            int sign = p.OwnerFighterId == 0 ? 1 : -1;
            return p with { PositionX = -22 * sign, VelocityX = (crossing ? 40 : 6) * sign };
        }).ToArray();
        var step = Advance(sim, Replace(live, pair));
        Assert.Equal(crossing ? 2 : 1, step.State.Projectiles.Count);
        Assert.Equal(crossing ? 0 : 1, step.Events.Count(e => e.Type == BattleEventType.ProjectileClash));
    }

    [Fact]
    public async Task RejectsFullOrExcessPointsInACheckpointAndMixedClashModes()
    {
        var sim = await Duel(0);
        var won = FirstWin(sim, LaunchBoth(sim), 0);
        foreach (int points in new[] { 3, 4 })
        {
            var bad = Replace(won, Assert.Single(won.Projectiles) with { RemainingClashHits = points });
            var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(bad));
            Assert.Throws<InvalidOperationException>(() => Advance(sim, restored));
        }
        var legacy = await Import(null);
        var strong = await Strong.Value;
        Assert.Throws<NotSupportedException>(() => new BattleSimulation(new(strong, legacy)));
        Assert.Throws<NotSupportedException>(() => new BattleSimulation(new(legacy, strong)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task BirthTickTradeComesBeforeFighterContact(int strongSeat)
    {
        var sim = await Duel(strongSeat);
        var state = new BattleState(0, [FighterState.Create(0, 1000, -55, Facing.Right),
            FighterState.Create(1, 1000, 55, Facing.Left)], BattleState.CurrentStateVersion);
        state = sim.Step(state, new FrameInput(0, LightKick, LightKick)).State;
        while (state.Frame < 5) state = Advance(sim, state).State;
        Assert.Empty(state.Projectiles);
        var step = Advance(sim, state);
        Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileClash);
        var live = Assert.Single(step.State.Projectiles);
        Assert.Equal((strongSeat, 2, 90), (live.OwnerFighterId, live.RemainingClashHits, live.RemainingLifetime));
        Assert.All(step.State.Fighters, f => Assert.Equal((1000, 20), (f.Health, f.Power)));
        CheckReplay(sim.Roster, BattleCheckpoint.Write(state), step);
    }

    [Theory]
    [InlineData(0, 1, 2)]
    [InlineData(1, 1, 1)]
    [InlineData(0, 3, 3)]
    [InlineData(1, 3, 3)]
    public async Task SamePassUsesDistanceThenSourceIdAndThePinnedZeroHitContinuation(
        int oneSeat, int points, int trades)
    {
        var one = await Import(points);
        var group = FighterDataLoader.Load(await Compile(1, group: true));
        var sim = new BattleSimulation(oneSeat == 0 ? new(one, group) : new(group, one));
        var state = new BattleState(0, [FighterState.Create(0, 1000, -120, Facing.Right),
            FighterState.Create(1, 1000, 120, Facing.Left)], BattleState.CurrentStateVersion);
        state = sim.Step(state, new FrameInput(0, LightKick, LightKick)).State;
        while (state.Frame < 6) state = Advance(sim, state).State;
        Assert.Equal(4, state.Projectiles.Count);

        // Force a single simultaneous cluster. ID 9 is nearest, 10 and 11 tie.
        // Reverse the checkpoint array to make the simulation recover creation order.
        var cluster = state.Projectiles.Reverse().Select(p =>
        {
            int x = p.OwnerFighterId == oneSeat ? 0 : p.TypeId.EndsWith("9", StringComparison.Ordinal) ? 4 : 12;
            return p with { PositionX = FixedPoint.FromInt(oneSeat == 0 ? x : -x) - p.VelocityX };
        }).ToArray();
        var before = Replace(state, cluster);
        var step = Advance(sim, before);
        Assert.Equal(trades, step.Events.Count(e => e.Type == BattleEventType.ProjectileClash));
        Assert.All(step.State.Fighters, f => Assert.Equal((1000, 20), (f.Health, f.Power)));
        if (points == 3)
            Assert.Empty(step.State.Projectiles);
        else if (oneSeat == 0)
            Assert.Equal("WaveProbeProjectile11", Assert.Single(step.State.Projectiles).TypeId);
        else
            Assert.Equal(new[] { "WaveProbeProjectile10", "WaveProbeProjectile9" },
                step.State.Projectiles.Select(p => p.TypeId));
        CheckReplay(sim.Roster, BattleCheckpoint.Write(before), step);
        CheckReplay(sim.Roster, BattleCheckpoint.WriteHistorical(before), step);
    }

    [Fact]
    public async Task LoaderRejectsAmbiguousOrUnrepresentablePointProfiles()
    {
        var mixed = JsonNode.Parse(await Compile(2, group: true))!;
        var slots = mixed["moves"]![0]!["projectiles"]!;
        slots[0]!["spawnWhenEmpty"] = "Owner";
        slots[1]!.AsObject().Remove("sourcePriorityPoints");
        slots[1]!["interaction"]!["clashesWithProjectiles"] = false;
        Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(mixed.ToJsonString()));
        string json = await Compile(64);
        var view = FighterAuthoring.FromDefinition(FighterDataLoader.Load(json));
        Assert.Equal(64, Assert.Single(view.Moves.SelectMany(m => m.Projectiles)).SourcePriorityPoints);
        foreach (var alter in new Action<JsonNode>[] {
            p => p["sourcePriorityPoints"] = 0, p => p["sourcePriorityPoints"] = 65,
            p => p["sourcePriorityPoints"] = "3", p => p["sourceProjectileId"] = null,
            p => p["interaction"]!["priority"] = 3, p => p["interaction"]!["clashHits"] = 2,
            p => p["interaction"]!["clashesWithProjectiles"] = false, p => p["interaction"]!["clashHitbox"] = null,
            p => p["timeline"]!["removeAfterFirstContact"] = false,
            p => p["timeline"]!["hitSpans"]![1]!["clashHitbox"] = null
        })
        {
            var document = JsonNode.Parse(json)!;
            alter(document["moves"]![0]!["projectiles"]![0]!);
            Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(document.ToJsonString()));
        }
    }
}
