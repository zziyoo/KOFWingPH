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

public sealed class SourceProjectileP1Tests
{
    private static async Task<FighterDefinition> Import(string variant)
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
        var temp = Directory.CreateTempSubdirectory("p1-flight-");
        try
        {
            var folder = Path.Combine(root, "tests/fixtures/generic-import");
            var output = Path.Combine(temp.FullName, "out");
            string Fixture(string file) => Path.Combine(folder, "p1", file);
            string air = Fixture("shot.air");
            var script = File.ReadAllText(Fixture("shot.cns")).ReplaceLineEndings("\n");
            var policy = JsonNode.Parse(File.ReadAllText(Fixture("policy.json")))!;
            var review = policy["projectileInteractions"]!;
            switch (variant)
            {
                case "weak": script = script.Replace("projpriority = 2", "projpriority = 1"); break;
                case "gap": script = script.Replace("16,-60", "15,-60"); break;
                case "expires": script = script.Replace("projremovetime = 90", "projremovetime = 4"); break;
                case "last": script = script.Replace("projremovetime = 90", "projremovetime = 5"); break;
                case "default":
                case "paired":
                    script = script.Replace("16,-60", "16,-120");
                    if (variant == "paired")
                    {
                        script = script.Replace("postype = P1", "postype = P1\nprojedgebound=24\nprojstagebound=24");
                        review["projectiles"]![0]!["edgeBoundSource"] = "matchedFixedBounds";
                    }
                    break;
            }
            var bytes = JsonSerializer.SerializeToUtf8Bytes(new[] { script, File.ReadAllText(air).ReplaceLineEndings("\n") },
                new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            review["reviewedSourceSha256"] = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            string source = Path.Combine(temp.FullName, "shot.cns");
            string config = Path.Combine(temp.FullName, "policy.json");
            File.WriteAllText(source, script);
            File.WriteAllText(config, policy.ToJsonString());
            var (fighter, _) = await ProjectileImportContractTests.RunCompiler(root, source, air, config, output);
            Assert.True(FighterAuthoring.Load(fighter, "WaveProbe").Ok);
            var definition = FighterDataLoader.Load(fighter);
            var shot = Assert.Single(Assert.Single(definition.Moves).Projectiles);
            Assert.Equal(FixedPoint.FromInt(variant == "paired" ? 24 : 40), shot.EdgeBound);
            Assert.True(Assert.Single(shot.Timeline!.HitSpans).ContactOnEdge);
            Assert.False(shot.Interaction!.Reflectable);
            return definition;
        }
        finally { temp.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("touch", 9, 10)]
    [InlineData("gap", 10, 11)]
    [InlineData("expires", -1, 9)]
    [InlineData("last", 9, 10)]
    [InlineData("equal", -1, 5)]
    [InlineData("wins", 9, 10)]
    [InlineData("default", -1, 34)]
    [InlineData("paired", -1, 32)]
    [InlineData("protected", 9, 10)]
    public async Task FixedScreenBothSeatsAndCheckpoint(string variant, int contact, int absent)
    {
        var caster = await Import(variant);
        var opponent = variant switch
        {
            "wins" => await Import("weak"),
            "protected" => await SourceProjectilePriorityTests.Import(2),
            _ => caster
        };
        var stage = new StageDefinition(-160, 160, 0, 20);
        for (int side = 0; side <= 1; side++)
        {
            int sign = 1 - 2 * side;
            var roster = side == 0 ? new FightRoster(caster, opponent) : new FightRoster(opponent, caster);
            var sim = new BattleSimulation(roster, stage);
            var state = new BattleState(0, [FighterState.Create(0, 1000, -40, Facing.Right),
                FighterState.Create(1, 1000, 40, Facing.Left)], BattleState.CurrentStateVersion);
            var live = new List<BattleStepResult>();
            bool trade = variant is "equal" or "wins";
            bool high = variant is "default" or "paired";
            var initial = BattleCheckpoint.Write(state);
            // Tick zero is the input. The reference runs five intro ticks before pressing A.
            for (int tick = 0; tick <= 37; tick++)
            {
                var fire = tick == 0 ? LightKick : None;
                var other = trade ? fire : variant == "protected" && tick == 4 ? HeavyPunch : None;
                var step = sim.Step(state, side == 0 ? new(tick, fire, other) : new(tick, other, fire));
                live.Add(step);
                state = step.State;
                if (variant == "protected" && tick == 4)
                    Assert.Contains(step.Events, e => e.Type == BattleEventType.MoveStarted &&
                        e.SourceFighterId == 1 - side && e.MoveId?.EndsWith("State210", StringComparison.Ordinal) == true);
                Assert.Equal(trade && tick == 5 ? 1 : 0, step.Events.Count(e => e.Type == BattleEventType.ProjectileClash));
                Assert.DoesNotContain(step.Events, e => e.Type == BattleEventType.ProjectileReflected);
                Assert.Equal(tick == contact ? 1 : 0, step.Events.Count(e => e.Type == BattleEventType.ProjectileHit));
                Assert.Equal(contact >= 0 && tick >= contact ? 960 : 1000, state.Fighter(1 - side).Health);
                if (tick < 5 || tick >= absent)
                {
                    Assert.Empty(state.Projectiles);
                    continue;
                }
                var p = Assert.Single(state.Projectiles);
                int age = tick - 5;
                Assert.Equal((side, tick == contact, 0), (p.OwnerFighterId, p.HasContact, p.ReflectionCount));
                Assert.Equal(side == 0 ? Facing.Right : Facing.Left, p.SpawnFacing);
                int startX = variant == "gap" ? -17 : -16;
                Assert.Equal(FixedPoint.FromInt(sign * (startX + age * 8)), p.PositionX);
                Assert.Equal(FixedPoint.FromInt(sign * 8), p.VelocityX);
                Assert.Equal(FixedPoint.FromInt(high ? 120 : 60), p.PositionY);
                Assert.Equal(FixedPoint.Zero, p.VelocityY);
                int ttl = variant switch { "expires" => 4, "last" => 5, _ => 90 };
                Assert.Equal(ttl - age, p.RemainingLifetime);
                Assert.Equal(variant == "wins" ? 1 : (int?)null, p.RemainingClashHits);
            }
            // A delayed opposing press replaces a single-shot prediction.
            if (trade)
            {
                var predicted = BattleCheckpoint.Read(initial);
                for (int tick = 0; tick <= 9; tick++)
                {
                    var fire = tick == 0 ? LightKick : None;
                    predicted = sim.Step(predicted, side == 0 ? new(tick, fire, None) : new(tick, None, fire)).State;
                }
                Assert.Equal(960, predicted.Fighter(1 - side).Health);
                Assert.Equal(2, predicted.NextProjectileId);
                Assert.Equal(3, live[9].State.NextProjectileId);
            }
            foreach (int checkpoint in new[] { -1, 4, Math.Max(5, absent - 1) })
            {
                var replay = new BattleSimulation(roster, stage);
                var bytes = checkpoint < 0 ? initial : BattleCheckpoint.Write(live[checkpoint].State);
                var restored = BattleCheckpoint.Read(bytes);
                foreach (var expected in live.Skip(checkpoint + 1))
                {
                    var actual = replay.Step(restored, expected.Input);
                    Assert.Equal(expected.Events, actual.Events);
                    Assert.Equal(expected.EventAnchors, actual.EventAnchors);
                    Assert.Equal(expected.ContactBoxes, actual.ContactBoxes);
                    Assert.Equal(BattleCheckpoint.Write(expected.State), BattleCheckpoint.Write(actual.State));
                    restored = actual.State;
                }
            }
        }
    }
}
