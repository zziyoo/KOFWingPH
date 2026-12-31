using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class ProjectileWindowTests
{
    private static JsonNode Box(int minX, int maxX, int minY = -4, int maxY = 4)
    {
        object N(int v) => new { numerator = v, denominator = 1 };
        return JsonSerializer.SerializeToNode(new { minX = N(minX), maxX = N(maxX), minY = N(minY), maxY = N(maxY) })!;
    }

    private static JsonObject Span(int first, int last, params JsonNode[] boxes) =>
        new() { ["firstFrame"] = first, ["lastFrame"] = last, ["boxes"] = new JsonArray(boxes) };

    private static JsonNode Example()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "data", "r17", "R17EditorExample.fighter.json");
        return JsonNode.Parse(File.ReadAllText(file))!;
    }

    private static JsonNode Move(JsonNode doc, string id) =>
        doc["moves"]!.AsArray().Single(m => m!["moveId"]!.GetValue<string>() == id)!;

    private static JsonNode Shot(JsonNode doc) => Move(doc, "Fireball")["projectiles"]![0]!;
    private static JsonNode Window(JsonNode doc) => Move(doc, "Reflect")["reversals"]![0]!;
    private static JsonNode Policy(JsonNode doc) => Shot(doc)["interaction"]!;
    private static FighterDefinition Load(JsonNode doc) => FighterDataLoader.Load(doc.ToJsonString());
    private static FighterState Actor(int seat, int x, bool turn = false)
    {
        var f = FighterState.Create(seat, 1000, x, seat == 0 ? Facing.Right : Facing.Left);
        return !turn ? f : f with { LogicState = FighterLogicState.Active, MoveId = "Reflect",
            MoveStartedFrame = 0, MoveElapsedFrames = 1, PhaseRemainingFrames = 8 };
    }

    private static ProjectileState ShotAt(int id, int seat, int x, int life = 90) =>
        new(id, seat, "Fireball", "Fireball", x, 60, seat == 0 ? 6 : -6, 0, life, seat == 0 ? Facing.Right : Facing.Left);

    private static BattleState Duel(ProjectileState[] shots, bool reflect0 = false, bool reflect1 = false, int distance = 100) =>
        new(2, [Actor(0, -distance, reflect0), Actor(1, distance, reflect1)], BattleState.CurrentStateVersion,
            projectiles: shots, nextProjectileId: shots.Length == 0 ? 1 : shots.Max(p => p.ProjectileId) + 1);

    // Use a fresh simulation and actual serialized snapshot at every step, including gaps, stops and retirement.
    private static BattleStepResult Replay(BattleSimulation sim, BattleState state,
        InputBits a = InputBits.None, InputBits b = InputBits.None, bool historicalWriter = false)
    {
        var input = new FrameInput(state.Frame, a, b);
        var bytes = BattleCheckpoint.Write(state);
        var step = sim.Step(state, input);
        Assert.Equal(bytes, BattleCheckpoint.Write(state));
        var wire = historicalWriter ? BattleCheckpoint.WriteHistorical(state) : bytes;
        var restored = new BattleSimulation(sim.Roster, sim.Stage).Step(BattleCheckpoint.Read(wire), input);
        Assert.Equal(step.Input, restored.Input);
        Assert.Equal(step.Events, restored.Events);
        Assert.Equal(step.EventAnchors, restored.EventAnchors);
        Assert.Equal(step.Contacts, restored.Contacts);
        Assert.Equal(step.ContactBoxes, restored.ContactBoxes);
        Assert.Equal(BattleCheckpoint.Write(step.State), BattleCheckpoint.Write(restored.State));
        return step;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void DisjointReflectionAndClashWindowsDoNotEnlargeBodyAttack(int seat)
    {
        var doc = Example();
        Policy(doc)["clashSpans"] = new JsonArray(Span(1, 1, Box(-4, 4)));
        Policy(doc)["reflectionSpans"] = new JsonArray(Span(2, 2, Box(45, 60)));
        Window(doc)["reflectionFixedDamage"] = 73;
        var fighter = Load(doc);
        var sim = new BattleSimulation(new(fighter, fighter));
        var start = Duel([ShotAt(1, seat, seat == 0 ? -6 : 6)], seat == 1, seat == 0);
        var first = Replay(sim, start);
        Assert.Empty(first.Events);
        var turn = Replay(sim, first.State);
        var shot = Assert.Single(turn.State.Projectiles);
        Assert.Equal((1, 1-seat, seat, 88), (shot.ReflectionCount, shot.OwnerFighterId, shot.DefinitionOwner, shot.RemainingLifetime));
        Assert.Equal(seat == 0 ? Facing.Left : Facing.Right, shot.SpawnFacing);
        Assert.Single(turn.Events, e => e.Type == BattleEventType.ProjectileReflected);
        Assert.Empty(turn.ContactBoxes);
        var current = turn;
        for (int i = 0; i < 24 && current.State.Projectiles.Count > 0; ++i) current = Replay(sim, current.State);
        var paid = Assert.Single(current.Events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal((1-seat, seat, 73), (paid.SourceFighterId, paid.TargetFighterId, paid.Amount));
        Assert.Equal(927, current.State.Fighter(seat).Health);
        Assert.Equal(1, Assert.Single(current.ContactBoxes).ProjectileId);
    }

    [Fact]
    public void NoncontiguousBoxesHaveNoBoundingRectAndOnePaymentPerEntityPair()
    {
        var first = Example();
        Policy(first)["clashSpans"] = new JsonArray(Span(1, 1, Box(-24, -10), Box(10, 24)),
            Span(3, 3, Box(-6, 6), Box(-10, 9)));
        var other = Example();
        Policy(other)["clashSpans"] = new JsonArray(Span(1, 3, Box(-3, 3), Box(-4, 4)));
        var sim = new BattleSimulation(new(Load(first), Load(other)));
        var p = ShotAt(1, 0, 0) with { VelocityX = FixedPoint.Zero };
        var q = ShotAt(2, 1, 0) with { VelocityX = FixedPoint.Zero };
        var step = Replay(sim, Duel([q, p]));
        Assert.Empty(step.EventAnchors);
        step = Replay(sim, step.State);
        Assert.Empty(step.EventAnchors);
        step = Replay(sim, step.State);
        var receipt = Assert.Single(step.EventAnchors);
        Assert.Equal((1, 2), (receipt.ProjectileId, receipt.OtherProjectileId));
        Assert.All(step.State.Projectiles, entity => Assert.Equal(2, entity.RemainingClashHits));
    }

    [Fact]
    public void SimultaneousBirthsCanCancelBeforeContactAndRepeatedSlotsEmitDistinctIds()
    {
        var doc = Example();
        var cast = Move(doc, "Fireball");
        cast["activeFrames"] = 5;
        Shot(doc)["additionalSpawnFrames"] = new JsonArray(1, 3);
        Shot(doc)["maxAlive"] = 3;
        Policy(doc)["clashHits"] = 1;
        Policy(doc)["clashSpans"] = new JsonArray(Span(0, 5, Box(-10, 10)));
        var fighter = Load(doc);
        var sim = new BattleSimulation(new(fighter, fighter));
        var state = new BattleState(0, [Actor(0,-50), Actor(1,50)], BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        for (int i = 0; i <= 10; i++)
        {
            var key = i == 0 ? InputBits.LightKick : InputBits.None;
            var step = Replay(sim, state, key, key);
            events.AddRange(step.Events);
            Assert.Empty(step.State.Projectiles);
            if (step.EventAnchors.Count > 0)
            {
                var pair = Assert.Single(step.EventAnchors);
                Assert.Equal((state.NextProjectileId, state.NextProjectileId + 1), (pair.ProjectileId, pair.OtherProjectileId));
            }
            state = step.State;
        }
        Assert.Equal(new[] { 5, 6, 8 }, events.Where(e => e.Type == BattleEventType.ProjectileClash).Select(e => e.Frame));
        Assert.Equal(7, state.NextProjectileId);
        Assert.All(state.Fighters, f => Assert.Equal(1000, f.Health));
    }

    [Fact]
    public void MissingLegacySpanDoesNotCreateAOnePixelClash()
    {
        var doc = Example();
        var shot = Shot(doc);
        shot.AsObject().Remove("interaction");
        shot["timeline"] = new JsonObject { ["movementFrames"] = 90, ["projectileClash"] = true,
            ["hitSpans"] = new JsonArray(new JsonObject { ["firstFrame"] = 3, ["lastFrame"] = 5,
                ["localHitbox"] = Box(-8,8), ["hit"] = shot["hit"]!.DeepClone() }) };
        var fighter = Load(doc);
        var result = Replay(new BattleSimulation(new(fighter, fighter)),
            Duel([ShotAt(1, 0, -6), ShotAt(2, 1, 6)]));
        Assert.Empty(result.EventAnchors);
        Assert.Equal(2, result.State.Projectiles.Count);
    }

    [Fact]
    public void EveryLegalDurablePairHasItsOwnReceiptAcrossTwoTicks()
    {
        var doc = Example();
        Shot(doc)["maxAlive"] = 8;
        Policy(doc)["clashHits"] = 16;
        Policy(doc)["clashHitbox"] = Box(-20,20);
        var fighter = Load(doc);
        var sim = new BattleSimulation(new(fighter, fighter));
        var shots = Enumerable.Range(1,16).Reverse().Select(id => ShotAt(id,id % 2,0)).ToArray();
        var first = Replay(sim, Duel(shots));
        var second = Replay(sim,first.State);
        Assert.All(first.State.Projectiles, p => Assert.Equal(8,p.RemainingClashHits));
        Assert.Empty(second.State.Projectiles);
        Assert.All(new[] { first,second }, step => {
            Assert.Equal(64,step.Events.Count(e => e.Type == BattleEventType.ProjectileClash));
            Assert.Equal(64,step.EventAnchors.Select(e => (e.ProjectileId,e.OtherProjectileId)).Distinct().Count());
        });
        var ids = first.Events.Concat(second.Events).Select(e=>e.EventId).ToArray();
        Assert.Equal(128,ids.Distinct().Count());
        Assert.Equal(ids.Order(),ids);
    }
}
