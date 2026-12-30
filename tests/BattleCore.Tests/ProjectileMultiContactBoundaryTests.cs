using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using Xunit;
using Xunit.Abstractions;
using static NewKOF.BattleCore.Input.InputBits;
using static NewKOF.BattleCore.Tests.ContactGroupContractTests;

namespace NewKOF.BattleCore.Tests;

public sealed class ProjectileMultiContactBoundaryTests(ITestOutputHelper output)
{
    // An authored control, not an import of a multi-hit Projectile. Use the
    // public Orb at rest so the second box still overlaps after stun ends.
    private static string Actor(bool twin, bool missEarly, bool launch, bool stagger = false)
    {
        var actor = Document();
        var actions = Document("tests/fixtures/contact-projectile/actions.json");
        foreach (string key in new[] { "commands", "moves" }) actor[key] = actions[key]!.DeepClone();
        var shots = actor["moves"]![0]!["projectiles"]!.AsArray();
        var orb = shots[0]!;
        orb.AsObject().Remove("spawnWhenEmpty");
        orb["hit"]!["offsetForward"]!["numerator"] = 60;
        orb["speedX"]!["numerator"] = 0;
        orb["lifetimeFrames"] = 12;
        var timeline = orb["timeline"]!;
        timeline["movementFrames"] = 12;
        timeline["removeAfterFirstContact"] = false;
        timeline["respectsAirFollowupRestriction"] = true;
        var spans = timeline["hitSpans"]!.AsArray();
        var first = spans[0]!;
        first["lastFrame"] = 1;
        var hit = first["hit"]!;
        hit["retainsGroundGuardOnFollowup"] = true;
        hit["getPowerHit"] = 30;
        hit["givePowerHit"] = 12;
        hit["getPowerGuard"] = 10;
        hit["givePowerGuard"] = 8;
        if (launch)
        {
            hit["launchVelocityY"]!["numerator"] = 3;
            hit["knockdownFrames"] = 10;
            first["launchGravity"] = JsonNode.Parse("""{"numerator":1,"denominator":1}""");
            first["launchReaction"] = JsonNode.Parse("""
                {"impactFrames":4,"bounceHorizontalRetention":{"numerator":3,"denominator":4},
                 "bounceVerticalVelocity":{"numerator":3,"denominator":1},"bounceGravity":{"numerator":1,"denominator":1},
                 "lieDownFrames":13,"wakeupFrames":25,"riseFrames":8,"lieImpactFrames":3,"transitionGravitySteps":2,
                 "startInFall":true,"suppressOwnerProjectilesDuringFall":true,"allowOwnerProjectilesOnCounter":true}
                """);
        }
        var late = first.DeepClone();
        late["firstFrame"] = 4;
        late["lastFrame"] = 11;
        late["hit"]!["damage"] = 45;
        spans.Add(late);
        if (missEarly)
        {
            first["localHitbox"]!["minX"]!["numerator"] = 200;
            first["localHitbox"]!["maxX"]!["numerator"] = 208;
        }
        if (twin)
        {
            var other = orb.DeepClone();
            other["projectileTypeId"] = "Twin";
            shots.Add(other); // same source ID 9, separate runtime entity
        }

        if (stagger)
        {
            actor["moves"]![0]!["activeFrames"] = 3;
            var third = orb.DeepClone();
            third["projectileTypeId"] = "Third";
            third["spawnAtActiveFrame"] = 2;
            shots.Add(third);
        }
        return actor.ToJsonString();
    }

    private static BattleStepResult[] Run(int owner, bool guard = false, bool twin = false,
        bool missEarly = false, bool launch = false, bool counter = false)
    {
        var fighter = FighterDataLoader.Load(Actor(twin, missEarly, launch));
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0, [FighterState.Create(0, 1000, -30, Facing.Right),
            FighterState.Create(1, 1000, 30, Facing.Left)], BattleState.CurrentStateVersion);
        var steps = new BattleStepResult[14];
        for (int f = 0; f < steps.Length; f++)
        {
            var a = f == 0 ? HeavyPunch : None;
            var b = f != 1 ? None : guard ? (owner == 0 ? Right : Left) : counter ? HeavyPunch : None;
            var input = owner == 0 ? new FrameInput(f, a, b) : new FrameInput(f, b, a);
            steps[f] = sim.Step(state, input);
            state = steps[f].State;
        }

        // Restore after contact, before the late span and across landing.
        foreach (int cut in new[] { 1, 4, 6 })
        {
            var replay = BattleCheckpoint.Read(BattleCheckpoint.Write(steps[cut].State));
            for (int i = cut + 1; i < steps.Length; i++)
            {
                var next = sim.Step(replay, steps[i].Input);
                Assert.Equal(steps[i].Events, next.Events);
                Assert.Equal(steps[i].ContactBoxes, next.ContactBoxes);
                Assert.Equal(RollbackCheckpoint.ComputeHash(steps[i].State), RollbackCheckpoint.ComputeHash(next.State));
                Assert.Equal(BattleCheckpoint.Write(steps[i].State), BattleCheckpoint.Write(next.State));
                replay = next.State;
            }
        }
        Assert.Empty(steps[13].State.Projectiles);
        return steps;
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void NewHitSpanDoesNotRearmAContactButAnIndependentOrbCanSettle(int owner, bool guard)
    {
        var single = Run(owner, guard);
        var pair = Run(owner, guard, twin: true);
        var control = Run(owner, guard, missEarly: true);
        var target = 1 - owner;
        Assert.Equal(new[] { true, false }, pair[1].State.Projectiles.Select(p => p.HasContact));
        Assert.Equal(guard ? FighterLogicState.Blockstun : FighterLogicState.Hitstun,
            pair[1].State.Fighter(target).LogicState);
        Assert.Equal(1, Assert.Single(pair[1].ContactBoxes).ProjectileId);
        Assert.Equal(2, Assert.Single(pair[2].ContactBoxes).ProjectileId);
        Assert.Equal(guard, Assert.Single(pair[2].ContactBoxes).Blocked);
        Assert.Single(single.SelectMany(s => s.ContactBoxes));
        Assert.Equal(2, pair.SelectMany(s => s.ContactBoxes).Count());
        Assert.Equal(1, Assert.Single(control[5].ContactBoxes).ProjectileId);
        Assert.Equal(955, control[13].State.Fighter(target).Health);
        foreach (var steps in new[] { single, pair })
        {
            int n = steps == single ? 1 : 2;
            foreach (var step in steps[4..13])
            {
                Assert.Equal(n, step.State.Projectiles.Count);
                Assert.All(step.State.Projectiles, shot => Assert.True(shot.HasContact));
                Assert.Empty(step.ContactBoxes);
                Assert.Equal(1000 - n * (guard ? 3 : 30), step.State.Fighter(target).Health);
                Assert.Equal(n * (guard ? 10 : 30), step.State.Fighter(owner).Power);
                Assert.Equal(n * (guard ? 8 : 12), step.State.Fighter(target).Power);
            }
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void SecondOrbReadsThePreviousLaunchOwnerIncludingCounterException(int owner, bool counter)
    {
        var steps = Run(owner, twin: true, launch: true, counter: counter);
        LaunchReactionState Reaction(int f) => steps[f].State.Fighter(1 - owner).LaunchReaction!.Value;
        Assert.Equal(LaunchReactionPhase.Shake, Reaction(1).Phase);
        Assert.Equal(counter ? -1 : owner, Reaction(1).LaunchOwner);
        Assert.Equal(!counter, Reaction(1).RestrictsAirFollowupFrom(owner));
        if (counter)
        {
            // F2 advances the first launch off the ground before the twin
            // hits. That hit starts its own launch with no counter exemption.
            Assert.True(steps[2].State.Fighter(1 - owner).PositionY > 0);
            Assert.Equal(LaunchReactionPhase.Shake, Reaction(2).Phase);
            Assert.Equal(owner, Reaction(2).LaunchOwner);
        }
        else
        {
            Assert.Equal(LaunchReactionPhase.Fall, Reaction(2).Phase);
            Assert.True(Reaction(6).GroundCrossed);
            Assert.Equal(LaunchReactionPhase.Impact, Reaction(7).Phase);
            Assert.False(Reaction(7).RestrictsAirFollowupFrom(owner));
            Assert.All(steps[2..8], s => Assert.Empty(s.ContactBoxes));
        }
        var again = steps[counter ? 2 : 8];
        Assert.Equal(2, Assert.Single(again.ContactBoxes).ProjectileId);
        Assert.Equal(counter ? 940 : 925, again.State.Fighter(1 - owner).Health);
        Assert.Equal(2, steps.SelectMany(s => s.ContactBoxes).Count());
    }

    [Theory]
    [InlineData(0, "guard")]
    [InlineData(1, "guard")]
    [InlineData(0, "release")]
    [InlineData(1, "release")]
    [InlineData(0, "counter")]
    [InlineData(1, "counter")]
    public void LateDefenseChangesWhichIndependentOrbsSettleOnBothRecordings(int owner, string path)
    {
        const int delay = 2, window = 8, length = 60;
        bool launch = path == "counter", guard = path == "guard";
        int target = 1 - owner;
        var back = owner == 0 ? Right : Left;
        FrameInput Plan(int f)
        {
            var a = f == 2 ? HeavyPunch : None;
            var b = f switch
            {
                2 when path == "release" => back, // predict held back on F3
                3 when guard => back,
                3 when launch => HeavyPunch,
                _ => None
            };
            return owner == 0 ? new(f, a, b) : new(f, b, a);
        }

        string source = Actor(twin: true, missEarly: false, launch: launch, stagger: true);
        var fighter = FighterDataLoader.Load(source);
        var roster = new FightRoster(fighter, fighter);
        var stage = new StageDefinition(-160, 160, 0, 20);
        var rules = new MatchRules(1, 1, 1);
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)));
        var header = new LocalMatchHeader(fighter.FighterId, fighter.FighterId, "synthetic",
            "", 1337, 1, 1, 1, null).Bind(digest, digest, roster, 30, stage);
        var expected = new List<BattleStepResult>();
        MatchSession Start(LocalMatchTimeline timeline, bool reference = false)
        {
            MatchSession match = null!;
            match = new MatchSession(rules, (_, _) => roster, r => new(0,
                [FighterState.Create(0, 1000, -30, Facing.Right), FighterState.Create(1, 1000, 30, Facing.Left)],
                BattleState.CurrentStateVersion, roundTimerRemainingFrames: r.RoundTimerFrames),
                framePresented: frame =>
                {
                    var step = match.CurrentRound!.LastCommittedStep!;
                    Assert.Equal(timeline.Total, frame.LogicFrame);
                    Assert.Equal(Plan(frame.LogicFrame), step.Input);
                    if (reference) expected.Add(step);
                    else
                    {
                        var direct = expected[frame.LogicFrame];
                        Assert.Equal(direct.Events, frame.Events);
                        Assert.Equal(direct.ContactBoxes, step.ContactBoxes);
                        Assert.Equal(BattleCheckpoint.Write(direct.State), BattleCheckpoint.Write(frame.StateAfter));
                    }
                    timeline.Observe(frame, step.Input, match.State, step.Input);
                }, stageFactory: _ => stage);
            match.StartMatch();
            timeline.BeginRound(1, []);
            return match;
        }
        var baseline = new LocalMatchTimeline(header);
        Start(baseline, reference: true).StepExact(length, Plan);
        Assert.Equal(new[] { true, false }, expected[3].State.Projectiles.Select(p => p.HasContact));
        Assert.Equal(new[] { 1, 2, 3 }, expected[5].State.Projectiles.Select(p => p.ProjectileId));
        var contacts = expected.SelectMany(s => s.ContactBoxes.Select(c => (s.FrameBefore, c.ProjectileId, c.Blocked)));
        Assert.Equal(new (int, int?, bool)[] { (3, 1, guard), (4, 2, guard), (launch ? 12 : 5, 3, guard) }, contacts);
        if (launch)
        {
            Assert.Equal(-1, expected[3].State.Fighter(target).LaunchReaction!.Value.LaunchOwner);
            Assert.Equal(owner, expected[4].State.Fighter(target).LaunchReaction!.Value.LaunchOwner);
            // The second launch starts two units above the floor. The third
            // orb is born on F5 but cannot settle during the new flight.
            Assert.True(expected[10].State.Fighter(target).LaunchReaction!.Value.GroundCrossed);
            Assert.False(expected[11].State.Projectiles[2].HasContact);
            Assert.Equal(LaunchReactionPhase.Impact, expected[11].State.Fighter(target).LaunchReaction!.Value.Phase);
        }
        var final = expected[^1].State;
        Assert.Equal(guard ? 991 : launch ? 895 : 910, final.Fighter(target).Health);
        Assert.Equal(guard ? (30, 24) : (90, 36), (final.Fighter(owner).Power, final.Fighter(target).Power));

        var tapes = new[] { new LocalMatchTimeline(header), new LocalMatchTimeline(header) };
        var peers = tapes.Select((t, i) => Start(t).CurrentRound!.StartRollback(i, delay, window)).ToArray();
        var hashes = new List<(int To, int Frame, ulong Value)>();
        foreach (var s in peers)
            s.Confirmed += c =>
            {
                Assert.Equal(Plan(c.Frame), c.Input);
                Assert.Equal(RollbackCheckpoint.ComputeHash(expected[c.Frame].State), c.Hash);
                hashes.Add((1 - s.LocalSeat, c.Frame, c.Hash));
            };
        for (int f = 0; f < length; f++)
        {
            foreach (var s in peers)
            {
                int seat = s.LocalSeat;
                int held = seat == owner ? 3 : 2;
                if (f == held + window)
                {
                    Assert.False(s.CanAdvance);
                    Assert.Equal(held, tapes[seat].Total);
                    if (seat == target)
                        Assert.Empty(s.SpeculativeStep(3).State.Projectiles);
                    else if (launch)
                    {
                        Assert.Equal(owner, s.SpeculativeStep(3).State.Fighter(target).LaunchReaction!.Value.LaunchOwner);
                        Assert.Empty(s.SpeculativeStep(4).ContactBoxes);
                        Assert.Equal(2, Assert.Single(s.SpeculativeStep(10).ContactBoxes).ProjectileId);
                    }
                    else
                        for (int tick = 3; tick <= 5; tick++)
                            Assert.Equal(!guard, Assert.Single(s.SpeculativeStep(tick).ContactBoxes).Blocked);
                    var bits = Plan(held).ForPlayer(1 - seat);
                    Assert.True(s.ReceiveInput(held, bits), s.Error);
                    Assert.True(s.ReceiveInput(held, bits), s.Error); // duplicate after correction
                    Assert.Equal(f, tapes[seat].Total);
                    Assert.Equal(window, s.LastRollbackLength);
                }
                if (f >= delay && f != held)
                    Assert.True(s.ReceiveInput(f, Plan(f).ForPlayer(1 - seat)), s.Error);
                Assert.True(s.TryAdvance(Plan(f + delay).ForPlayer(seat)), s.Error);
            }
            foreach (var (to, frame, hash) in hashes)
                Assert.True(peers[to].ReceiveHash(frame, hash), peers[to].Error);
            hashes.Clear();
        }
        Assert.All(peers, s => Assert.Equal((1, window, length - 1), (s.RollbackCount, s.ReplayedFrames, s.VerifiedFrame)));

        string SaveAndReplay(LocalMatchTimeline tape)
        {
            var folder = Directory.CreateTempSubdirectory("orb-tape-");
            try
            {
                Assert.IsType<LocalMatchFile>(tape.Completed).Save(folder.FullName);
                var name = Assert.Single(LocalMatchFile.List(folder.FullName));
                var movie = LocalMatchFile.Load(folder.FullName, name, out string sha);
                Assert.Equal(header, movie.Header);
                var playback = new LocalMatchTimeline(header, movie);
                var player = Start(playback);
                player.StepExact(length, playback);
                Assert.Equal(MatchPhase.MatchFinished, player.State.Phase);
                Assert.Equal(0, playback.RemainingInRound);
                return sha;
            }
            finally { folder.Delete(recursive: true); }
        }
        string pin = SaveAndReplay(baseline);
        Assert.All(tapes, t => Assert.Equal(pin, SaveAndReplay(t)));
        output.WriteLine($"P{owner + 1} {path} frames={length} replayed=16 sha256={pin}");
    }
}
