using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using NewKOF.O2;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed partial class RollbackContactTests
{
    private static readonly ProjectileState Wave = new(1, 0, "wave", "move", 10, 0, 2, 0, 60);
    private static readonly ProjectileState Return = Wave with
    {
        OwnerFighterId = 1, DefinitionOwnerFighterId = 0, ReflectionCount = 1, SpawnFacing = Facing.Left,
        RemainingClashHits = 2, DynamicDamagePayload = 17
    };

    private static BattleState Snapshot(params ProjectileState[] shots) =>
        new(1, BattleState.CreateDefault().Fighters, BattleState.CurrentStateVersion, projectiles: shots,
            nextProjectileId: shots.Length + 1);

    [Fact]
    public void ProtocolTwoKeepsDefaultProjectileWords()
    {
        // Captured from the original 2fcb8e90 Core, including its nullable balance.
        void Check(ProjectileState shot, ulong hash, string checkpoint)
        {
            var state = Snapshot(shot);
            var bytes = BattleCheckpoint.Write(state);
            Assert.Equal(checkpoint, Convert.ToHexString(SHA256.HashData(bytes)));
            Assert.Equal(hash, RollbackCheckpoint.ComputeHash(state));
            Assert.Equal(hash, RollbackCheckpoint.ComputeHash(BattleCheckpoint.Read(bytes)));
        }
        Check(Wave, 0x11DA396A7B3D7C67, "007AA63E43AEF5BEECB3CA85E7C2C7D255797B1D1802229775C767DE7EC97580");
        Check(Wave with { RemainingClashHits = 1 }, 0xBED6176EDF33AA8C, "07E1705920F19642D77C6C4505585603D2581EF3CCDC776018AA14A0C6F2B573");
        Check(Return, 0xF54B0FDB7FDDE413, "63C29A50BA8BBF5A9CBADAF4468391A9AF911918F21300A754B618621D801A46");
        Check(Return with { RemainingClashHits = 1 }, 0xB77B495DCC544885, "C4389C3F6B755C7365F7CD185ACD9AA916A0609E70CEF074776598DE15FDFFEF");
    }

    [Fact]
    public void ReflectionMetadataIsBoundToTheSpecificProjectile()
    {
        var second = Return with { ProjectileId = 2 };
        var scaled = Return with { ReflectionDamageUnits = 1_500_000 };
        var raw = Return with { IsUnscaledEntitySample = true };
        var variants = new[]
        {
            Snapshot(Return, second), Snapshot(scaled, second), Snapshot(raw, second),
            Snapshot(raw with { ReflectionDamageUnits = 1_500_000 }, second),
            Snapshot(Return, second with { ReflectionDamageUnits = 1_500_000 }),
            Snapshot(Return, second with { IsUnscaledEntitySample = true }),
            Snapshot(scaled, second with { IsUnscaledEntitySample = true }),
            Snapshot(raw, second with { ReflectionDamageUnits = 1_500_000 }),
            Snapshot(scaled with { ReflectionDamageUnits = 1_500_001 }, second)
        };
        var hashes = variants.Select(RollbackCheckpoint.ComputeHash).ToArray();
        Assert.Equal(hashes.Length, hashes.Distinct().Count());
        Assert.Equal(new ulong[] { 0x0123C46787A5ABA6, 0x6D162896ACE832D7, 0x5ED62582BBDEB863,
            0x5EF4E25E1B53FA3F, 0x1FC507C12D6C47D7, 0x42A649449F0058C7, 0x244AC4E7FB3BDE7B,
            0xE335D9C7BCDF1F55, 0x77114E397976CAC1 }, hashes);
        foreach (var state in variants)
        {
            foreach (var bytes in new[] { BattleCheckpoint.Write(state), BattleCheckpoint.WriteHistorical(state) })
            {
                var copy = BattleCheckpoint.Read(bytes);
                Assert.Equal(state.Projectiles, copy.Projectiles);
                Assert.Equal(RollbackCheckpoint.ComputeHash(state), RollbackCheckpoint.ComputeHash(copy));
            }
            if (state == variants[0]) continue;
            foreach (var mode in new[] { ReplayV29.Trace, ReplayV29.Fields })
                Assert.Throws<NotSupportedException>(() => JsonSerializer.SerializeToUtf8Bytes(state, mode));
        }
        output.WriteLine(string.Join(" ", hashes.Select(h => $"{h:X16}")));
    }

    [Theory]
    [InlineData(3, "RemainingClashHits", 1)]
    [InlineData(7, "ReflectionDamageUnits", 1_500_001)]
    public void AChangedProjectileStopsBeforeCommit(int frame, string field, int value)
    {
        var (caster, rival) = ContactProjectileIntegrationTests.RollbackFixtures("reflect");
        var roster = new FightRoster(FighterDataLoader.LoadDocument(caster.ToJsonString(), "A").Definition,
            FighterDataLoader.LoadDocument(rival.ToJsonString(), "B").Definition);
        var sim = new BattleSimulation(roster, playRoundEndOutro: true);
        var state = ProjectileStart(Rules);
        var duel = new RollbackSession(sim, state, 0, Delay, Window, requirePeerHashes: true);
        var commits = new List<int>();
        duel.Confirmed += c => commits.Add(c.Frame);
        for (int f = 0; f <= frame; f++)
        {
            var input = ProjectileInput(f, 0, "reflect");
            state = sim.Step(state, input).State;
            Assert.True(duel.ReceiveInput(f, input.Player2));
            if (f == frame)
            {
                var node = JsonNode.Parse(BattleCheckpoint.Write(state))!;
                var shot = node["Projectiles"]![0]!;
                Assert.Equal(frame == 3 ? 2 : 1_500_000, shot[field]!.GetValue<int>());
                shot[field] = value;
                state = BattleCheckpoint.Read(Encoding.UTF8.GetBytes(node.ToJsonString()));
            }
            Assert.True(duel.ReceiveHash(f, RollbackCheckpoint.ComputeHash(state)));
            Assert.Equal(f != frame, duel.TryAdvance(ProjectileInput(f + Delay, 0, "reflect").Player1));
        }
        Assert.Contains($"Desync at frame {frame}", duel.Error);
        Assert.Equal(Enumerable.Range(0, frame), commits);
        Assert.False(duel.CanAdvance);
    }

    private static BattleState ProjectileStart(MatchRules rules) =>
        new(0, [FighterState.Create(0, 35, -30, Facing.Right), FighterState.Create(1, 35, 30, Facing.Left)],
            BattleState.CurrentStateVersion, roundTimerRemainingFrames: rules.RoundTimerFrames);

    // Shift the public integration fixtures by D2. Two consecutive matches
    // with opposite casters exercise both transport directions.
    private static FrameInput ProjectileInput(int f, int caster, string scenario)
    {
        var forward = caster == 0 ? Right : Left;
        var a = f switch
        {
            2 => HeavyPunch,
            6 or 7 when scenario != "retry" => Down,
            8 when scenario != "retry" => forward,
            9 when scenario != "retry" => forward | LightPunch,
            36 when scenario == "reflect" => HeavyPunch,
            >= 46 => ((f - 46) % 40) switch
            {
                0 or 1 => Down, 2 => forward, 3 => forward | LightPunch, _ => None
            },
            _ => None
        };
        var b = f switch
        {
            2 => HeavyPunch,
            6 when scenario == "reflect" => HeavyKick,
            12 when scenario != "retry" => forward,
            36 when scenario == "reflect" => HeavyPunch,
            _ => None
        };
        return caster == 0 ? new(f, a, b) : new(f, b, a);
    }

    [Theory]
    [InlineData("retry", 0)]
    [InlineData("retry", 1)]
    [InlineData("reflect", 0)]
    [InlineData("reflect", 1)]
    [InlineData("guard", 0)]
    [InlineData("guard", 1)]
    public void ProjectileCorrectionsOnlyRecordConfirmedFrames(string scenario, int caster)
    {
        var (strong, weak) = ContactProjectileIntegrationTests.RollbackFixtures(scenario);
        var docs = caster == 0 ? new[] { strong, weak } : new[] { weak, strong };
        var actors = docs.Select(d => FighterDataLoader.LoadDocument(d.ToJsonString(), "synthetic").Definition).ToArray();
        var roster = new FightRoster(actors[0], actors[1]);
        var header = Header with
        {
            Player1 = actors[0].FighterId, Player2 = actors[1].FighterId,
            Configuration = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(docs)))
        };
        MatchSession Create(Action<PresentationFrame> present) => new(Rules, (_, _) => roster,
            ProjectileStart, framePresented: present, roundEndOutro: true);

        var reference = Create(_ => { });
        var published = new[] { new List<PresentationFrame>(), new List<PresentationFrame>() };
        var clients = published.Select(stream => Create(stream.Add)).ToArray();
        var recordings = new[] { new LocalMatchTimeline(header), new LocalMatchTimeline(header) };
        var seen = new[] { new HashSet<(int, int)>(), new HashSet<(int, int)>() };
        var expected = new List<Entry>();
        var cable = new Cable((seat, frame) => frame switch
        {
            2 => scenario == "retry" ? 10 : 6, // each predicts that only its own shot exists
            6 when scenario == "reflect" && seat != caster => 12,
            12 when scenario != "retry" && seat != caster => 20,
            36 when scenario == "reflect" && seat == caster => 44,
            _ => 0
        });
        int target = 1 - caster;
        for (int round = 1; round <= 2; round++)
        {
            foreach (var match in clients.Append(reference))
                if (round == 1) match.StartMatch(); else match.StartNextRound();
            foreach (var timeline in recordings) timeline.BeginRound(round, []);
            var rows = new List<Entry>();
            while (reference.State.IsRoundLive)
            {
                Assert.InRange(rows.Count, 0, 399);
                var input = ProjectileInput(rows.Count, caster, scenario);
                reference.StepExact(1, _ => input);
                var step = reference.CurrentRound!.LastCommittedStep!;
                rows.Add(new(input, step, reference.State, RollbackCheckpoint.ComputeHash(step.State)));
            }
            CheckProjectileRound(rows, scenario, caster);
            void Probe(int tick, RollbackSession[] sessions, bool delivered)
            {
                if (tick == (scenario == "retry" ? 10 : 6))
                {
                    foreach (var session in sessions)
                    {
                        if (!delivered)
                        {
                            Assert.Equal(1, session.ConfirmedFrame);
                            var projected = session.SpeculativeStep(3);
                            Assert.Equal(session.LocalSeat, Assert.Single(projected.State.Projectiles).OwnerFighterId);
                            Assert.DoesNotContain(projected.Events, e => e.Type == BattleEventType.ProjectileClash);
                            Assert.Equal(expected.Count + 2, recordings[session.LocalSeat].Total);
                        }
                        else Assert.Equal(tick - 2, session.LastRollbackLength);
                    }
                }
                var attack = sessions[caster];
                if (scenario == "reflect" && tick == 12)
                {
                    var orb = Assert.Single(attack.CurrentState.Projectiles);
                    Assert.Equal(delivered ? target : caster, orb.OwnerFighterId);
                    Assert.Equal(caster, orb.DefinitionOwner);
                    Assert.Equal(2, orb.RemainingClashHits);
                    Assert.Equal(delivered ? 1_500_000 : (int?)null, orb.ReflectionDamageUnits);
                }
                if (scenario != "retry" && tick == 20)
                {
                    if (!delivered)
                    {
                        Assert.Equal(11, attack.ConfirmedFrame);
                        Assert.False(attack.CanAdvance);
                        Assert.Equal(35, clients[caster].CurrentBattleState!.Fighter(target).Health);
                        Assert.Equal(expected.Count + 12, recordings[caster].Total);
                        Assert.Equal(expected.Count + 12, published[caster].Count);
                        var projected = attack.SpeculativeStep(12);
                        Assert.Contains(projected.Events, e => e.Type == BattleEventType.Hit);
                        if (scenario == "guard")
                        {
                            Assert.Contains(projected.Events, e => e.Type == BattleEventType.ProjectileHit);
                            // Zero health starts the reversible outro. Knockout
                            // itself is emitted only when the outro finishes.
                            Assert.Equal(0, projected.State.Fighter(target).Health);
                            Assert.DoesNotContain(projected.Events, e => e.Type == BattleEventType.Knockout);
                            Assert.True(attack.CurrentState.RoundOutro.IsActive);
                        }
                    }
                    else
                    {
                        Assert.Equal(Window, attack.LastRollbackLength);
                        Assert.False(attack.CurrentState.RoundOutro.IsActive);
                        Assert.Equal(scenario == "guard" ? 30 : 33, attack.ConfirmedState.Fighter(target).Health);
                    }
                }
                if (scenario == "reflect" && tick == 44)
                {
                    var rival = sessions[target];
                    var orb = Assert.Single(rival.CurrentState.Projectiles);
                    Assert.Equal(delivered ? caster : target, orb.OwnerFighterId);
                    Assert.Equal(delivered ? 3 : 1 + caster, orb.ProjectileId);
                    Assert.Equal(2, orb.RemainingClashHits);
                    if (delivered) Assert.Equal(Window, rival.LastRollbackLength);
                }
            }
            RunRound(cable, round, caster, rows, clients, recordings, published, seen, Probe);
            expected.AddRange(rows);
            Assert.All(clients, c => Assert.Equal(reference.State, c.State));
            Assert.All(recordings, t => Assert.Equal(expected.Count, t.Total));
        }
        Assert.Equal(caster == 0 ? (2, 0) : (0, 2), (reference.State.P1Wins, reference.State.P2Wins));
        Assert.True(seen[0].SetEquals(seen[1]));
        var left = PersistAndReplay(recordings[0], expected, header, Create);
        var right = PersistAndReplay(recordings[1], expected, header, Create);
        Assert.Equal(left, right);
        output.WriteLine($"{scenario} P{caster + 1} frames={expected.Count} events={seen[0].Count} " +
            $"sha256={Convert.ToHexString(SHA256.HashData(left))}");
    }

    private static void CheckProjectileRound(List<Entry> rows, string scenario, int caster)
    {
        var events = rows.SelectMany(row => row.Step.Events).ToArray();
        Assert.Single(events, e => e.Type == BattleEventType.Knockout);
        Assert.Single(events, e => e.Type == BattleEventType.RoundEnded);
        if (scenario == "retry")
        {
            for (int f = 3; f <= 8; f++)
            {
                Assert.Equal(BattleEventType.ProjectileClash, Assert.Single(rows[f].Step.Events).Type);
                Assert.Empty(rows[f].Step.State.Projectiles);
                Assert.Equal(3 + 2 * (f - 3), rows[f].Step.State.NextProjectileId);
            }
            Assert.Equal(13, rows[9].Step.State.NextProjectileId);
            return;
        }
        var target = 1 - caster;
        Assert.Single(rows[12].Step.Events, e => e.Type == BattleEventType.Blocked);
        Assert.Equal(1u, rows[12].Step.State.Fighter(target).SettledContactSegments);
        Assert.Equal(0u, rows[12].Step.State.Fighter(target).LastHitContactGroups);
        Assert.Single(rows[21].Step.Events, e => e.Type == BattleEventType.Hit);
        Assert.Equal(3u, rows[21].Step.State.Fighter(target).SettledContactSegments);
        Assert.Equal(0x80000000u, rows[30].Step.State.Fighter(target).LastHitContactGroups);
        Assert.DoesNotContain(rows[30].Step.Events, e => e.Type == BattleEventType.Hit);
        if (scenario == "guard")
        {
            Assert.Single(rows[12].Step.Events, e => e.Type == BattleEventType.ProjectileBlocked);
            return;
        }
        Assert.Equal(7, Assert.Single(events, e => e.Type == BattleEventType.ProjectileReflected).Frame);
        var returned = rows[21].Step.State;
        var orb = Assert.Single(returned.Projectiles);
        Assert.Equal((caster, target, 2, 1_500_000),
            (orb.DefinitionOwner, orb.OwnerFighterId, orb.RemainingClashHits, orb.ReflectionDamageUnits));
        foreach (var bytes in new[] { BattleCheckpoint.Write(returned), BattleCheckpoint.WriteHistorical(returned) })
            Assert.Equal(rows[21].Hash, RollbackCheckpoint.ComputeHash(BattleCheckpoint.Read(bytes)));
        Assert.Single(rows[37].Step.Events, e => e.Type == BattleEventType.ProjectileClash);
        var fresh = Assert.Single(rows[37].Step.State.Projectiles);
        Assert.Equal((3, caster, 2), (fresh.ProjectileId, fresh.OwnerFighterId, fresh.RemainingClashHits));
    }
}
