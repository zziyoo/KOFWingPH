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

public sealed class ProjectileCountTests
{
    private const string Once = "trigger1=Time=7 && !NumProjID(9)";
    private const string Retry = "triggerall=NumProjID(9)=0\ntrigger1=AnimElem=3,>=1";

    private static async Task<string> Document(string gate, bool? otherFirst = null, bool destroy = false)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
        string fixture = Path.Combine(root, "tests/fixtures/generic-import/interactions");
        var policy = JsonNode.Parse(File.ReadAllText(Path.Combine(fixture, "policy.json")))!;
        policy["projectileMaxAlive"] = 2;
        var review = policy["projectileInteractions"]!;
        review["projectiles"]![0]!["countSource"] = "ownerAtFrameStart";
        if (destroy)
        {
            var response = review["responses"]![0]!.AsObject();
            response["projectileResponse"] = "Destroy";
            response.Remove("reflectionDamageMultiplier");
        }
        string air = Path.Combine(fixture, "sample.air");
        string script = File.ReadAllText(Path.Combine(fixture, "sample.cns")).ReplaceLineEndings("\n");
        int start = script.IndexOf("[State 200, wave]", StringComparison.Ordinal);
        int end = script.IndexOf("[State 200, finish]", StringComparison.Ordinal);
        string wave = script[start..end].Replace("39,-60", "39,-150");
        const string trigger = "trigger1 = animelem = 2";
        string selected = wave.Replace(trigger, gate);
        string other = wave.Replace(trigger, "trigger1=Time=7").Replace("projid = 9", "projid = 10");
        script = script[..start] + (otherFirst switch
        {
            true => other + selected, false => selected + other, null => selected
        }) + script[end..];
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new[] { script, File.ReadAllText(air).ReplaceLineEndings("\n") },
            new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        review["reviewedSourceSha256"] = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var temp = Directory.CreateTempSubdirectory("projectile-count-");
        try
        {
            string source = Path.Combine(temp.FullName, "source.cmd");
            string config = Path.Combine(temp.FullName, "policy.json");
            File.WriteAllText(source, script);
            File.WriteAllText(config, policy.ToJsonString());
            return (await ProjectileImportContractTests.RunCompiler(root, source, air, config,
                Path.Combine(temp.FullName, "generated"))).Fighter;
        }
        finally { temp.Delete(recursive: true); }
    }

    private static BattleState BeforeLaunch(BattleSimulation sim, int side, bool respond = false)
    {
        var state = new BattleState(0, [FighterState.Create(0, 1000, -100, Facing.Right),
            FighterState.Create(1, 1000, 100, Facing.Left)], BattleState.CurrentStateVersion);
        for (int t = 0; t < 7; t++)
        {
            var kick = t == 0 ? LightKick : None;
            var response = t == 6 && respond ? HeavyPunch : None;
            state = sim.Step(state, side == 0 ? new(t, kick, response) : new(t, response, kick)).State;
        }
        Assert.Empty(state.Projectiles);
        Assert.Equal(20, state.Fighter(side).Power);
        return state;
    }

    private static ProjectileState Existing(int owner, int id, int x, int y = 150, int life = 90) =>
        new(id, owner, "WaveProbeProjectile9", "WaveProbeState200", x, y, owner == 0 ? 6 : -6, 0,
            life, owner == 0 ? Facing.Right : Facing.Left);

    private static BattleState WithWaves(BattleState before, params ProjectileState[] shots) =>
        new(before.Frame, before.Fighters, before.StateVersion, before.Round, shots, 100);

    private static BattleStepResult Advance(BattleSimulation sim, BattleState s) =>
        sim.Step(s, FrameInput.Empty(s.Frame));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task SourceOrderSeesEarlierActualSpawnsAndDistinguishesOtherIds(int side)
    {
        foreach (var (condition, otherFirst, expected) in new[]
        {
            ("trigger1=Time=7 && NumProj=0", true, new[] { 10 }),
            ("trigger1=Time=7 && NumProj=0", false, new[] { 9, 10 }),
            (Once, true, new[] { 10, 9 }),
        })
        {
            var fighter = FighterDataLoader.Load(await Document(condition, otherFirst));
            var sim = new BattleSimulation(new FightRoster(fighter, fighter));
            var after = Advance(sim, BeforeLaunch(sim, side)).State;
            Assert.Equal(expected.Select(id => "WaveProbeProjectile" + id), after.Projectiles.Select(p => p.TypeId));
            Assert.Equal(3, after.Fighter(side).ProjectileSpawnMask);
            Assert.Equal(1 + expected.Length, after.NextProjectileId);
            Assert.All(after.Projectiles, p => Assert.Equal(side, p.OwnerFighterId));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task ExactGateUsesCommittedOwnerAndOriginalIdAndNeverRetries(int side)
    {
        string json = await Document(Once);
        var fighter = FighterDataLoader.Load(json);
        foreach (int? foreignId in new int?[] { 9, 10, null })
        {
            var other = JsonNode.Parse(json.Replace("WaveProbe", "ForeignProbe"))!;
            var row = other["moves"]![0]!["projectiles"]![0]!.AsObject();
            row.Remove("spawnWhenEmpty");
            row["sourceProjectileId"] = foreignId;
            var opponent = FighterDataLoader.Load(other.ToJsonString());
            var sim = new BattleSimulation(side == 0 ? new(fighter, opponent) : new(opponent, fighter));
            var before = BeforeLaunch(sim, side);
            var reflected = Existing(side, 71, 0, life: 1) with
            {
                DefinitionOwnerFighterId = 1 - side, ReflectionCount = 1,
                TypeId = "ForeignProbeProjectile9", SourceMoveId = "ForeignProbeState200"
            };
            var after = Advance(sim, WithWaves(before, reflected)).State;
            // The incoming object disappears this very tick. Unknown ID cannot prove absence.
            int next = foreignId == 10 ? 101 : 100;
            Assert.Equal(next, after.NextProjectileId);
            Assert.Equal(1, after.Fighter(side).ProjectileSpawnMask);
            for (int i = 0; i < 11; i++) after = Advance(sim, after).State;
            Assert.Equal(next, after.NextProjectileId);
            Assert.Equal(0, after.Fighter(side).ProjectileSpawnMask);

            // Same original ID, but still owned by the other seat.
            var enemy = reflected with { OwnerFighterId = 1 - side, ReflectionCount = 0, DefinitionOwnerFighterId = null };
            Assert.Equal(101, Advance(sim, WithWaves(before, enemy)).State.NextProjectileId);
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public async Task RepeatReleasesOnTickAfterActualReflectionOrDestruction(int side, bool destroy)
    {
        var fighter = FighterDataLoader.Load(await Document(Retry, destroy: destroy));
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var before = BeforeLaunch(sim, side, respond: true);
        var old = Existing(side, 43, side == 0 ? 65 : -65, 60);
        var changed = Advance(sim, WithWaves(before, old));
        Assert.Contains(changed.Events, e => e.Type ==
            (destroy ? BattleEventType.ProjectileDestroyed : BattleEventType.ProjectileReflected));
        Assert.Equal(100, changed.State.NextProjectileId);
        if (destroy) Assert.Empty(changed.State.Projectiles);
        else
        {
            var returned = Assert.Single(changed.State.Projectiles);
            Assert.Equal((1 - side, side, 43), (returned.OwnerFighterId, returned.DefinitionOwner, returned.ProjectileId));
        }
        var next = Advance(sim, changed.State).State;
        var fresh = Assert.Single(next.Projectiles, p => p.ProjectileId == 100);
        Assert.Equal(side, fresh.OwnerFighterId);
        Assert.Equal(20, next.Fighter(side).Power);
        var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(changed.State));
        Assert.Equal(BattleCheckpoint.Write(next), BattleCheckpoint.Write(Advance(sim, restored).State));
    }

    [Fact]
    public async Task ContactIsCountedThroughRemovalAndClashUntilNextTick()
    {
        var fighter = FighterDataLoader.Load(await Document(Retry));
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var before = BeforeLaunch(sim, 0);
        var hit = Advance(sim, WithWaves(before, Existing(0, 42, 90, 60)));
        Assert.Contains(hit.Events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.True(Assert.Single(hit.State.Projectiles).HasContact);
        var retired = Advance(sim, hit.State).State;
        Assert.Empty(retired.Projectiles);
        Assert.Equal(100, retired.NextProjectileId);
        var next = Advance(sim, retired).State;
        Assert.Equal(100, Assert.Single(next.Projectiles).ProjectileId);
        Assert.Equal((50, 12), (next.Fighter(0).Power, next.Fighter(1).Power));

        var clash = Advance(sim, WithWaves(before, Existing(1, 43, 8), Existing(0, 42, -8)));
        Assert.Contains(clash.Events, e => e.Type == BattleEventType.ProjectileClash);
        Assert.Empty(clash.State.Projectiles);
        Assert.Equal(100, clash.State.NextProjectileId);
        Assert.Equal(100, Assert.Single(Advance(sim, clash.State).State.Projectiles).ProjectileId);
    }

    [Fact]
    public async Task CountMetadataIsValidatedAndVisibleToAuthoring()
    {
        var json = await Document(Retry);
        var view = FighterAuthoring.FromDefinition(FighterDataLoader.Load(json));
        var p = Assert.Single(view.Moves.SelectMany(m => m.Projectiles));
        Assert.Equal((9, "SameIdUntilExit"), (p.SourceProjectileId, p.SpawnWhenEmpty));
        foreach (string invalid in new[] { "sameid", "1", "SameId, Owner", "Unknown" })
            Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(json.Replace("SameIdUntilExit", invalid)));
        foreach (int? id in new int?[] { 0, -1, null })
        {
            var doc = JsonNode.Parse(json)!;
            doc["moves"]![0]!["projectiles"]![0]!["sourceProjectileId"] = id;
            Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(doc.ToJsonString()));
        }
    }
}
