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
    // Read the selectable roster, never a generated or hidden fighter with a similar ID.
    private static FighterDefinition Terry(string mode, Action<JsonNode>? edit = null)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
        var entries = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "data/roster.json")))!["characters"]!.AsArray();
        string path = $"data/characters/terry98-mvp-d-{mode}/{mode}.fighter.json";
        var entry = Assert.Single(entries, item => (string?)item!["fighterPath"] == "res://" + path)!;
        Assert.False((bool)entry["hidden"]!);
        string json = File.ReadAllText(Path.Combine(root, path));
        if (edit != null)
        {
            var copy = JsonNode.Parse(json)!;
            edit(copy);
            json = copy.ToJsonString();
        }
        var definition = FighterDataLoader.Load(json, path);
        Assert.Equal((string)entry["fighterId"]!, definition.FighterId);
        return definition;
    }

    private static BattleState TerryStart(int seat, int sign, int distance = 156)
    {
        var caster = FighterState.Create(seat, 1000, sign * (78 - distance), sign > 0 ? Facing.Right : Facing.Left);
        var target = FighterState.Create(1 - seat, 1000, sign * 78, sign > 0 ? Facing.Left : Facing.Right)
            with { Power = 2000 };
        return new BattleState(0, seat == 0 ? [caster, target] : [target, caster], BattleState.CurrentStateVersion);
    }

    private static InputBits WaveInput(int frame, int sign, bool strong = false)
    {
        var forward = sign > 0 ? InputBits.Right : InputBits.Left;
        return frame switch
        {
            0 => InputBits.Down,
            1 => InputBits.Down | forward,
            2 => forward | (strong ? InputBits.HeavyPunch : InputBits.LightPunch),
            _ => InputBits.None
        };
    }

    private static BattleStepResult ReplaySide(BattleSimulation sim, BattleState s, int seat, InputBits cast,
        InputBits response = InputBits.None) => seat == 0 ? Replay(sim, s, cast, response) : Replay(sim, s, response, cast);

    [Theory]
    [InlineData("default", false, 17, 26, 92, 92)]
    [InlineData("default", true, 21, 26, 107, 123)]
    [InlineData("mode1", false, 16, 31, 84, 0)]
    [InlineData("mode1", true, 19, 27, 99, 0)]
    [InlineData("mode2", false, 16, 31, 84, 0)]
    [InlineData("mode2", true, 19, 27, 99, 0)]
    public void UnmodifiedSelectableWavesRetainMainTimingDamageAndClash(string mode, bool strong,
        int birth, int far, int damage, int trade)
    {
        // Measured on 2899adfc. At point blank 1020 waits one tick, 1070 contacts on birth.
        var fighter = Terry(mode);
        var target = Terry("default");
        foreach (var (seat, sign, distance, mirror) in new[] { (0, 1, 156, false), (1, -1, 36, false), (1, 1, 156, true) })
        {
            var peer = mirror ? fighter : target;
            var sim = new BattleSimulation(new(seat == 0 ? fighter : peer, seat == 0 ? peer : fighter,
                usePlayerRecoveryRules: true));
            Assert.Equal(BattleEvent.MaxEventsPerFrame, sim.EventIdStride);
            var state = TerryStart(seat, sign, distance);
            var events = new List<BattleEvent>();
            for (int t = 0; t <= 36; t++)
            {
                var step = ReplaySide(sim, state, seat, WaveInput(t, sign, strong),
                    mirror ? WaveInput(t, -sign, strong) : InputBits.None);
                if (t == birth)
                {
                    var wave = Assert.Single(step.State.Projectiles, p => p.OwnerFighterId == seat);
                    var original = Assert.Single(fighter.FindMoveById(wave.SourceMoveId)!.Projectiles);
                    Assert.Null(original.Interaction);
                    Assert.EndsWith(mode == "default" ? "1020" : "1070", wave.TypeId);
                    Assert.Equal(original.LifetimeFrames, wave.RemainingLifetime);
                    Assert.Equal(mode != "default", wave.DynamicDamagePayload.HasValue);
                    Assert.Equal(mode != "default" && distance == 36, wave.HasContact);
                }
                events.AddRange(step.Events);
                state = step.State;
            }
            Assert.DoesNotContain(events, e => e.Type == BattleEventType.ProjectileReflected);
            var hits = events.Where(e => e.Type == BattleEventType.ProjectileHit).ToArray();
            if (!mirror)
            {
                var hit = Assert.Single(hits);
                Assert.Equal((seat, damage, distance == 36 ? birth + (mode == "default" ? 1 : 0) : far),
                    (hit.SourceFighterId, hit.Amount, hit.Frame));
                Assert.Equal(1000 - damage, state.Fighter(1 - seat).Health);
            }
            else if (trade > 0)
            {
                Assert.Equal(2, hits.Length);
                Assert.All(hits, e => Assert.Equal((22, trade), (e.Frame, e.Amount)));
                Assert.All(state.Fighters, f => Assert.Equal(1000 - trade, f.Health));
                Assert.DoesNotContain(events, e => e.Type == BattleEventType.ProjectileClash);
            }
            else
            {
                Assert.Empty(hits);
                Assert.Equal(birth + 1, Assert.Single(events, e => e.Type == BattleEventType.ProjectileClash).Frame);
                Assert.All(state.Fighters, f => Assert.Equal(1000, f.Health));
                Assert.Empty(state.Projectiles);
            }
        }
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, -1)]
    [InlineData(1, 1)]
    [InlineData(1, -1)]
    public void AlignedRealJabAndPowerWaveKeepTwoPaymentsAndOneCounter(int seat, int sign)
    {
        // Align an actual 236A in flight with a separate 5A vs 5C exchange.
        // Only the alignment is synthetic. Both definitions and damage scripts are unedited.
        var caster = Terry("mode2");
        var peer = Terry("default");
        var sim = new BattleSimulation(new(seat == 0 ? caster : peer, seat == 0 ? peer : caster,
            usePlayerRecoveryRules: true));
        var flight = TerryStart(seat, sign);
        var jab = TerryStart(seat, sign, 36);
        for (int t = 0; t < 31; t++)
        {
            flight = ReplaySide(sim, flight, seat, WaveInput(t, sign)).State;
            jab = ReplaySide(sim, jab, seat, t == 26 ? InputBits.LightPunch : 0, t == 27 ? InputBits.HeavyPunch : 0).State;
        }
        var wave = Assert.Single(flight.Projectiles);
        Assert.False(wave.HasContact);
        var aligned = new BattleState(jab.Frame, jab.Fighters, jab.StateVersion,
            projectiles: [wave], nextProjectileId: flight.NextProjectileId);
        var result = Replay(sim, aligned);
        var melee = Assert.Single(result.Events, e => e.Type == BattleEventType.Hit);
        var shot = Assert.Single(result.Events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal((31, 46, 31, 81), (melee.Frame, melee.Amount, shot.Frame, shot.Amount));
        Assert.Equal(melee, Assert.Single(result.Events, e => e.CounterHit));
        Assert.Equal(wave.ProjectileId, Assert.Single(result.ContactBoxes, c => c.ProjectileId.HasValue).ProjectileId);
        Assert.Equal(2, result.State.Fighter(1 - seat).Combo.Count);
        for (int i = 0; i < 20; i++)
        {
            result = Replay(sim, result.State);
            Assert.DoesNotContain(result.Events, e => e.Type is BattleEventType.ProjectileHit or BattleEventType.Hit);
        }
        Assert.Equal(873, result.State.Fighter(1 - seat).Health);
        Assert.Equal((155, 2030), (result.State.Fighter(seat).Power, result.State.Fighter(1 - seat).Power));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, -1)]
    [InlineData(1, 1)]
    [InlineData(1, -1)]
    public void TemporaryRealWaveAndReflectorUseNativeInputsAndDistinctOwners(int seat, int sign)
    {
        var caster = Terry("mode2", doc =>
        {
            var shot = Move(doc, "TerryPowerWave1050")["projectiles"]![0]!;
            shot["interaction"] = new JsonObject
            {
                ["reflectable"] = true,
                ["reflectionSpans"] = new JsonArray(Span(6, 6, Box(20, 30, 4, 32)))
            };
        });
        var peer = Terry("default", doc =>
        {
            foreach (string move in new[] { "TerryStandLightPunch200", "TerryStandLightPunch205" })
                Move(doc, move)["reversals"] = new JsonArray(new JsonObject
                {
                    ["firstFrame"] = 0, ["lastFrame"] = 11, ["sourceHitstop"] = 0, ["targetHitstop"] = 0,
                    ["projectileResponse"] = "Reflect", ["reflectionFixedDamage"] = 73,
                    ["boxes"] = new JsonArray(Box(0, 50, 0, 50))
                });
        });
        Assert.Null(peer.FindMoveById("TerryPowerWave1050"));
        var sim = new BattleSimulation(new(seat == 0 ? caster : peer, seat == 0 ? peer : caster,
            usePlayerRecoveryRules: true));
        var state = TerryStart(seat, sign);
        var events = new List<BattleEvent>();
        for (int t = 0; t < 65; t++)
        {
            var step = ReplaySide(sim, state, seat, WaveInput(t, sign), t == 17 ? InputBits.LightPunch : 0);
            events.AddRange(step.Events);
            if (t == 22)
            {
                var incoming = Assert.Single(state.Projectiles);
                var reflected = Assert.Single(step.State.Projectiles);
                Assert.Equal((incoming.ProjectileId, seat, 1 - seat, 73),
                    (reflected.ProjectileId, reflected.DefinitionOwner, reflected.OwnerFighterId, reflected.ReflectionFixedDamage));
                Assert.Equal(-incoming.VelocityX, reflected.VelocityX);
                Assert.Equal(incoming.DynamicDamagePayload, reflected.DynamicDamagePayload);
                Assert.True(step.State.Fighter(1 - seat).IsInMove);
            }
            state = step.State;
        }
        Assert.Equal(22, Assert.Single(events, e => e.Type == BattleEventType.ProjectileReflected).Frame);
        var hit = Assert.Single(events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal((1 - seat, seat, 73), (hit.SourceFighterId, hit.TargetFighterId, hit.Amount));
        Assert.Equal((927, 1000), (state.Fighter(seat).Health, state.Fighter(1 - seat).Health));
        Assert.Empty(state.Projectiles);
    }

    [Fact]
    public void CommittedTerryGeyserKeepsThirdBirthDuringKnockoutOutroWithoutNewDamage()
    {
        // Reduced from the Rugal2002 / mode2 player-rules tape on main, frame 1160.
        var terry = Terry("mode2");
        var move = terry.FindMoveById("TerryMaxPowerGeyser3050Weak")!;
        var loser = FighterState.Create(0, 1000, -25, Facing.Left) with
        {
            LogicState = FighterLogicState.AirHitstun, Health = 0, PositionY = 87, VelocityX = 2, VelocityY = -3,
            LandingKnockdownFrames = 20, LandingWakeupFrames = 25, HitLaunchGravity = FixedPoint.FromFraction(1, 2)
        };
        var winner = FighterState.Create(1, 1000, -171, Facing.Right) with
        {
            LogicState = FighterLogicState.Active, MoveId = move.MoveId, MoveStartedFrame = 1066,
            MoveElapsedFrames = 93, PhaseRemainingFrames = 56, ProjectileSpawnMask = 3
        };
        var state = new BattleState(1160, [loser, winner], BattleState.CurrentStateVersion, nextProjectileId: 3,
            roundOutro: RoundOutroState.Start(1119, RoundOutcome.P2Win, 240));
        var roster = new FightRoster(Terry("default"), terry, usePlayerRecoveryRules: true);
        BattleStepResult Step(BattleState current) => new BattleSimulation(roster, playRoundEndOutro: true)
            .Step(current, FrameInput.Empty(current.Frame));
        var result = Step(state);
        var third = Assert.Single(result.State.Projectiles);
        Assert.Equal((3, "TerryMaxGeyser3001", 24), (third.ProjectileId, third.TypeId, third.RemainingLifetime));
        Assert.Equal((4, 7), (result.State.NextProjectileId, result.State.Fighter(1).ProjectileSpawnMask));
        Assert.Empty(result.ContactBoxes);
        Assert.Equal(BattleCheckpoint.Write(result.State), BattleCheckpoint.Write(Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state))).State));
        for (int i = 0; i < 60 && !result.State.Round.IsFinished; ++i)
        {
            result = Step(result.State);
            Assert.Empty(result.ContactBoxes);
        }
        Assert.Equal((0, 1000), (result.State.Fighter(0).Health, result.State.Fighter(1).Health));
    }
}
