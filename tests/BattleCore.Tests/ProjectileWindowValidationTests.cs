using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.O2;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class ProjectileWindowTests
{
    [Theory]
    [InlineData("clashSpans", "[]")]
    [InlineData("reflectionSpans", "[null]")]
    [InlineData("clashSpans", "[{}]")]
    [InlineData("clashSpans", "null")]
    [InlineData("reflectionSpans", "[{\"firstFrame\":0,\"lastFrame\":1,\"boxes\":[]}]")]
    [InlineData("additionalSpawnFrames", "[]")]
    [InlineData("additionalSpawnFrames", "[0]")]
    [InlineData("additionalSpawnFrames", "[-1]")]
    [InlineData("additionalSpawnFrames", "[1,1]")]
    [InlineData("additionalSpawnFrames", "[2]")]
    [InlineData("additionalSpawnFrames", "null")]
    [InlineData("reflectionFixedDamage", "-1")]
    [InlineData("reflectionFixedDamage", "1.5")]
    [InlineData("reflectionFixedDamage", "null")]
    [InlineData("reflectionDirection", "null")]
    [InlineData("reflectionDirection", "\"right\"")]
    [InlineData("reflectionDirection", "\"1\"")]
    public void RejectInvalidValuesAtTheDataBoundary(string field, string raw)
    {
        var doc = Example();
        var node = field == "additionalSpawnFrames" ? Shot(doc) : field.EndsWith("Spans") ? Policy(doc) : Window(doc);
        node[field] = JsonNode.Parse(raw);
        Assert.Throws<FighterDataException>(() => Load(doc));
        Assert.False(FighterAuthoring.Load(doc.ToJsonString()).Ok);
    }

    [Theory]
    [InlineData("overlap")]
    [InlineData("reversed")]
    [InlineData("outside")]
    [InlineData("negative")]
    [InlineData("degenerate")]
    [InlineData("noClash")]
    [InlineData("noReflect")]
    [InlineData("staticAndTrack")]
    [InlineData("doubleReflectionGeometry")]
    [InlineData("noStaticReflect")]
    [InlineData("fixedAndMultiplier")]
    [InlineData("legacyDirection")]
    [InlineData("destroyFixed")]
    [InlineData("slotsOverflow")]
    public void RejectAmbiguousOrInapplicableWindows(string fault)
    {
        var doc = Example();
        var policy = Policy(doc);
        var track = new JsonArray(Span(1, 3, Box(-3, 3)));
        policy["clashSpans"] = track;
        switch (fault)
        {
            case "overlap": track.Add(Span(3, 5, Box(-1, 1))); break;
            case "reversed": track.Add(Span(6, 5, Box(-1, 1))); break;
            case "outside": track.Add(Span(4, 90, Box(-1, 1))); break;
            case "negative": track[0]!["firstFrame"] = -1; break;
            case "degenerate": track.Add(Span(5, 7, Box(1, 1))); break;
            case "noClash": policy["destructibleByStrikes"] = false; policy["clashesWithProjectiles"] = false; break;
            case "noReflect": policy["reflectable"] = false; policy["reflectionSpans"] = track.DeepClone(); break;
            case "doubleReflectionGeometry":
                policy["reflectionSpans"] = track.DeepClone();
                policy["reflectionHitbox"] = Box(1, 3);
                break;
            case "noStaticReflect":
                policy["reflectable"] = false;
                policy["reflectionHitbox"] = Box(1, 3);
                break;
            case "staticAndTrack": policy["clashHitbox"] = Box(-2, 2); break;
            case "fixedAndMultiplier":
                Window(doc)["reflectionDamageMultiplier"] = 1;
                Window(doc)["reflectionFixedDamage"] = 0;
                break;
            case "legacyDirection":
                Window(doc)["projectileResponse"] = "LegacyReversal";
                Window(doc)["reflectionDirection"] = "ReverseHorizontal";
                break;
            case "destroyFixed":
                Window(doc)["projectileResponse"] = "Destroy";
                Window(doc)["reflectionFixedDamage"] = 5;
                break;
            case "slotsOverflow":
                Move(doc, "Fireball")["activeFrames"] = 32;
                Shot(doc)["additionalSpawnFrames"] = JsonSerializer.SerializeToNode(Enumerable.Range(1, 31));
                break;
            default: throw new ArgumentException(fault);
        }
        Assert.Throws<FighterDataException>(() => Load(doc));
    }

    [Theory]
    [InlineData("reflectionFixedDamage", "77")]
    [InlineData("reflectionDamageMultiplier", "1.5")]
    [InlineData("reflectionDirection", "\"ReverseHorizontal\"")]
    [InlineData("maxReflections", "1")]
    [InlineData("additionalSpawnFrames", "[1]")]
    public void RejectDuplicatePolicyKeys(string field, string value)
    {
        var doc = Example();
        var node = field == "additionalSpawnFrames" ? Shot(doc) : field == "maxReflections" ? Policy(doc) : Window(doc);
        node[field] = JsonNode.Parse(value);
        string entry = $"\"{field}\":{value}";
        string text = doc.ToJsonString();
        Assert.Contains(entry, text);
        Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(text.Replace(entry, entry + "," + entry)));
    }

    [Fact]
    public void EditorShowsWindowAgeAndDamageAndDefinitionsOwnTheirArrays()
    {
        var doc = Example();
        Policy(doc)["clashSpans"] = new JsonArray(Span(0, 3, Box(-3, 3), Box(5, 9)));
        Policy(doc)["reflectionSpans"] = new JsonArray(Span(4, 89, Box(-2, 3)));
        Window(doc)["reflectionFixedDamage"] = 0;
        Window(doc)["reflectionDirection"] = "ResponderFacing";
        Shot(doc)["additionalSpawnFrames"] = new JsonArray(1);
        var fighter = Load(doc);
        var view = JsonNode.Parse(FighterAuthoring.FromDefinition(fighter).ToJson())!;
        Assert.Equal(0, (int)Window(view)["reflectionFixedDamage"]!);
        Assert.Equal("ResponderFacing", (string)Window(view)["reflectionDirection"]!);
        Assert.Equal(1, (int)Shot(view)["additionalSpawnFrames"]![0]!);
        Assert.Equal(2, Policy(view)["clashSpans"]![0]!["boxes"]!.AsArray().Count);
        Assert.Equal(4, (int)Policy(view)["reflectionSpans"]![0]!["firstFrame"]!);
        var boxes = new[] { new FixedRect(-3, 4, -7, 4) };
        var spans = new[] { new ProjectileBoxSpan(1, 4, boxes) };
        var profile = new ProjectileInteractionProfile(clashSpans: spans);
        boxes[0] = new FixedRect(10, 20, 30, 40);
        spans[0] = new ProjectileBoxSpan(6, 9, boxes);
        Assert.Equal(new FixedRect(-3, 4, -7, 4), profile.ClashSpans![0].Boxes[0]);
        Assert.Equal(1, profile.ClashSpans[0].FirstFrame);
    }

    [Fact]
    public void CheckpointAndRosterBothVerifyTheLatestWindow()
    {
        var doc = Example();
        Window(doc)["reflectionFixedDamage"] = 73;
        Policy(doc)["maxReflections"] = 1;
        var fighter = Load(doc);
        var sim = new BattleSimulation(new(fighter, fighter));
        var state = Replay(sim, Duel([ShotAt(1, 0, 47)], reflect1: true)).State;
        var shot = Assert.Single(state.Projectiles);
        Assert.Equal(73, shot.ReflectionFixedDamage);
        Assert.Equal("Reflect", shot.ReflectedBy!.Value.MoveId);
        Assert.Equal(BattleCheckpoint.Write(state), BattleCheckpoint.Write(BattleCheckpoint.Read(BattleCheckpoint.WriteHistorical(state))));
        foreach (var codec in new[] { ReplayV29.Trace, ReplayV29.Fields })
            Assert.Throws<NotSupportedException>(() => JsonSerializer.SerializeToUtf8Bytes(state, codec));
        Assert.Throws<ArgumentException>(() => new BattleState(state.Frame, state.Fighters, 29,
            projectiles: [shot], nextProjectileId: 2));
        Assert.Throws<ArgumentException>(() => new BattleState(state.Frame, state.Fighters, BattleState.StrikeSequenceVersion,
            projectiles: [shot], nextProjectileId: 2));
        foreach (var invalid in new[] {
            shot with { ReflectedBy = null }, shot with { ReflectionFixedDamage = -1 },
            shot with { OwnerFighterId = 0 }, shot with { ReflectionDamageUnits = 1_500_000 },
            shot with { VelocityX = FixedPoint.One }, shot with { SpawnFacing = null } })
            Assert.Throws<InvalidOperationException>(() => invalid.Validate());
        foreach (var invalid in new[] {
            shot with { ReflectionFixedDamage = 999 },
            shot with { RemainingClashHits = 4 },
            shot with { ReflectionCount = 3 },
            shot with { RemainingLifetime = 91 },
            shot with { HasContact = true },
            shot with { Reversed = true },
            shot with { DynamicDamagePayload = 777 },
            shot with { ReflectedBy = shot.ReflectedBy.Value with { IncomingFacing = Facing.Left } },
            shot with { ReflectedBy = shot.ReflectedBy.Value with { MoveId = "StandLightPunch" } } })
        {
            var bad = new BattleState(state.Frame, state.Fighters, state.StateVersion,
                projectiles: [invalid], nextProjectileId: 2);
            Assert.Throws<InvalidOperationException>(() => sim.Step(bad, FrameInput.Empty(bad.Frame)));
        }
        Window(doc)["reflectionFixedDamage"] = 64;
        var different = new BattleSimulation(new(fighter, Load(doc)));
        Assert.Throws<InvalidOperationException>(() => different.Step(state, FrameInput.Empty(state.Frame)));
        var tree = JsonNode.Parse(BattleCheckpoint.Write(state))!;
        Assert.True(tree["Projectiles"]![0]!["ReflectedBy"]!.AsObject().Remove("FirstFrame"));
        Assert.Throws<JsonException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)));
    }
}
