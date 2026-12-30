using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Training;
using NewKOF.Game;
using NewKOF.O2;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;
using static NewKOF.BattleCore.Tests.ContactGroupContractTests;

namespace NewKOF.BattleCore.Tests;

public sealed partial class ContactProjectileIntegrationTests
{
    // Two public fighters with the same strike windows. Append separate cast and
    // reflect moves to both, without changing either fighter on disk.
    private static JsonNode Fighter(bool legacy = false)
    {
        var doc = legacy ? Document() : Document("docs/examples/SegmentedStrike.fighter.json");
        var actions = Document("tests/fixtures/contact-projectile/actions.json");
        foreach (var key in new[] { "commands", "moves" })
            foreach (var node in actions[key]!.AsArray()) doc[key]!.AsArray().Add(node!.DeepClone());
        return doc;
    }

    private static JsonArray Shots(JsonNode doc) => doc["moves"]![2]!["projectiles"]!.AsArray();
    private static JsonNode Span(JsonNode shot) => shot["timeline"]!["hitSpans"]![0]!;

    // Start one unit behind the caster, then move three per tick. At ±30 the
    // leading edge reaches both a neutral and a retreating defender on F10.
    private static JsonNode Together(bool legacy = false)
    {
        var doc = Fighter(legacy);
        var shot = Shots(doc)[0]!;
        shot["hit"]!["offsetForward"]!["numerator"] = -1;
        shot["speedX"]!["numerator"] = 3;
        Span(shot)["hit"]!["retainsGroundGuardOnFollowup"] = true;
        return doc;
    }

    private sealed class Duel
    {
        public readonly BattleStepResult[] Steps = new BattleStepResult[40];
        public readonly List<MeterFrame> Frames = new();
        private readonly FightRoster _roster;
        private readonly MatchSession _match;
        private readonly int _seat;

        public Duel(JsonNode doc, int seat, bool block = false, bool hold = false, bool reflect = false,
            bool recast = false, bool both = false, JsonNode? opponent = null, bool counterCast = false)
        {
            _seat = seat;
            var fighter = FighterDataLoader.LoadDocument(doc.ToJsonString(), "contact-projectile").Definition;
            var other = opponent is null ? fighter
                : FighterDataLoader.LoadDocument(opponent.ToJsonString(), "opponent").Definition;
            _roster = seat == 0 ? new FightRoster(fighter, other) : new FightRoster(other, fighter);
            var meter = new TrainingMeterHistory();
            var match = new MatchSession(new MatchRules(enableTimeout: false), (_, _) => _roster,
                _ => new BattleState(0, [
                    FighterState.Create(0, 1000, -30, Facing.Right),
                    FighterState.Create(1, 1000, 30, Facing.Left)
                ], BattleState.CurrentStateVersion), framePresented: f =>
                {
                    meter.Observe(f, _roster);
                    Frames.Add(meter.Latest);
                });
            match.SelectFighters(_roster.Fighter(0).FighterId, _roster.Fighter(1).FighterId);
            match.StartMatch();
            _match = match;
            var forward = seat == 0 ? Right : Left;
            for (int i = 0; i < Steps.Length; i++)
            {
                var a = i switch
                {
                    0 => HeavyPunch,
                    4 or 5 => Down,
                    6 => forward,
                    7 => forward | LightPunch,
                    34 when recast => HeavyPunch,
                    _ => None
                };
                var b = i switch
                {
                    0 when both => HeavyPunch,
                    4 when reflect => HeavyKick,
                    34 when recast => HeavyPunch,
                    10 when block => forward,
                    15 when counterCast => HeavyPunch,
                    >= 10 when hold => forward,
                    _ => None
                };
                var input = seat == 0 ? new FrameInput(i, a, b) : new FrameInput(i, b, a);
                match.RoundInputBuffer.Sample(input.Player1, input.Player2);
                Assert.Equal(1, match.Advance(FixedStepScheduler.FixedStepSeconds));
                Steps[i] = match.CurrentRound!.LastCommittedStep!;
                Assert.Equal(input, Steps[i].Input);
            }
            Assert.Equal(Steps.Length, Frames.Count);
            Assert.True(match.IsFrameSyncIntact);
            Assert.Equal(0, match.CurrentRound!.Scheduler.DroppedStepCount);
        }

        public FighterState Target(int i) => Steps[i].State.Fighter(1 - _seat);
        public MeterCell Cell(int i) => Frames[i].Side(_seat);
        public MeterCell Other(int i) => Frames[i].Side(1 - _seat);

        public void Playback()
        {
            // Encode committed inputs with the facing at each step's start.
            var p1 = new DummyRecorder();
            var p2 = new DummyRecorder();
            p1.StartRecording(0);
            p2.StartRecording(0);
            _match.RestartMatch();
            var before = _match.CurrentBattleState!;
            foreach (var step in Steps)
            {
                p1.Record(step.Input.Player1, before.Fighter(0).Facing);
                p2.Record(step.Input.Player2, before.Fighter(1).Facing);
                before = step.State;
            }
            Assert.True(p1.StartPlayback(loop: false));
            Assert.True(p2.StartPlayback(loop: false));
            for (int f = 0; f < Steps.Length; f++)
            {
                before = _match.CurrentBattleState!;
                Assert.True(p1.TryNext(before.Fighter(0).Facing, out var left));
                Assert.True(p2.TryNext(before.Fighter(1).Facing, out var right));
                _match.RoundInputBuffer.Sample(left, right);
                Assert.Equal(1, _match.Advance(FixedStepScheduler.FixedStepSeconds));
                SameStep(Steps[f], _match.CurrentRound!.LastCommittedStep!);
                Assert.Equal(Frames[f], Frames[Steps.Length + f]);
            }
            Assert.False(p1.Playing || p2.Playing);
            Assert.True(_match.IsFrameSyncIntact);
        }

        private static void SameStep(BattleStepResult original, BattleStepResult replay)
        {
            Assert.Equal(original.Input, replay.Input);
            Assert.Equal(original.Events, replay.Events);
            Assert.Equal(original.EventAnchors, replay.EventAnchors);
            Assert.Equal(original.ContactBoxes, replay.ContactBoxes);
            Assert.Equal(BattleCheckpoint.Write(original.State), BattleCheckpoint.Write(replay.State));
        }

        public void Replay(params int[] cuts)
        {
            foreach (int cut in cuts) ReplayFrom(cut, new TrainingMeterHistory());
        }

        public void CorrectPrediction(Duel prediction, int cut, int lastPredicted)
        {
            Assert.Equal(BattleCheckpoint.Write(Steps[cut].State), BattleCheckpoint.Write(prediction.Steps[cut].State));
            var meter = new TrainingMeterHistory();
            for (int f = cut + 1; f <= lastPredicted; f++)
            {
                var step = prediction.Steps[f];
                meter.Observe(new PresentationFrame(1, f, prediction.Steps[f - 1].State, step.State, step.Events,
                    step.EventAnchors), _roster);
            }
            Assert.Equal(prediction.Cell(cut + 1).Strike, meter.FromEnd(lastPredicted - cut - 1).Side(_seat).Strike);
            ReplayFrom(cut, meter);
            Assert.Equal(Steps.Length - cut - 1, meter.Count);
        }

        private void ReplayFrom(int cut, TrainingMeterHistory meter)
        {
            var bytes = BattleCheckpoint.Write(Steps[cut].State);
            var before = BattleCheckpoint.Read(bytes);
            Assert.Equal(bytes, BattleCheckpoint.Write(before));
            var historical = BattleCheckpoint.WriteHistorical(Steps[cut].State);
            Assert.Equal(bytes, BattleCheckpoint.Write(BattleCheckpoint.Read(historical)));
            var simulation = new BattleSimulation(_roster);
            foreach (var original in Steps.Skip(cut + 1))
            {
                var replay = simulation.Step(before, original.Input);
                SameStep(original, replay);
                meter.Observe(new PresentationFrame(1, before.Frame, before, replay.State, replay.Events,
                    replay.EventAnchors), _roster);
                for (int side = 0; side < 2; side++)
                {
                    var old = Frames[before.Frame].Side(side);
                    var now = meter.Latest.Side(side);
                    // Run length restarts when the history is cut.
                    Assert.Equal((old.Strike, old.Marks, old.Phase), (now.Strike, now.Marks, now.Phase));
                }
                before = replay.State;
            }
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void OneMeleeAndOneOrbCanSettleOnTheSameTargetAndTick(int seat, bool block)
    {
        var duel = new Duel(Together(), seat, block);
        Assert.True(duel.Cell(1).Has(MeterMark.Projectile));
        Assert.Empty(duel.Steps[9].ContactBoxes);
        var step = duel.Steps[10];
        Assert.Equal(new int?[] { null, 1 }, step.ContactBoxes.Select(c => c.ProjectileId));
        Assert.All(step.ContactBoxes, c => Assert.Equal((seat, block), (c.AttackerSeat, c.Blocked)));
        var events = step.Events.Where(e => e.Type is BattleEventType.Blocked or BattleEventType.Hit
            or BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked);
        Assert.Equal(block ? new[] { BattleEventType.Blocked, BattleEventType.ProjectileBlocked }
            : new[] { BattleEventType.Hit, BattleEventType.ProjectileHit }, events.Select(e => e.Type));
        Assert.Equal(block ? 995 : 959, duel.Target(10).Health); // 2 + 3 chip, or 11 + 30 damage
        Assert.Equal(1u, duel.Target(10).SettledContactSegments);
        Assert.Equal(block ? 0u : 0x80000000u, duel.Target(10).LastHitContactGroups);
        Assert.True(duel.Cell(10).Has(MeterMark.Projectile));
        Assert.True(duel.Cell(10).Has(MeterMark.Contact));
        Assert.Equal(block ? StrikeStatus.SegmentSpent : StrikeStatus.HitLocked, duel.Cell(10).Strike.Status);
        Assert.True(duel.Cell(11).Frozen);
        Assert.Empty(duel.Steps[11].State.Projectiles);
        Assert.False(duel.Cell(11).Has(MeterMark.Projectile));
        Assert.Equal(MeterPhase.Recovery, duel.Cell(13).Phase);
        Assert.Equal(block ? MeterPhase.Active : MeterPhase.Recovery, duel.Cell(19).Phase);
        Assert.Equal(block ? 978 : 959, duel.Target(39).Health);
        Assert.Equal(block ? 3u : 1u, duel.Target(39).SettledContactSegments);
        int third = block ? 28 : 26;
        Assert.Single(duel.Steps[third].Contacts);
        Assert.Empty(duel.Steps[third].ContactBoxes);
        Assert.Equal(StrikeStatus.HitLocked, duel.Cell(third).Strike.Status);
        duel.Replay(1, 9, 10, 19);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AnOrbHitDoesNotSpendAWhiffedStrikeOrBlockItsNextSegment(int seat)
    {
        var doc = Together();
        doc["moves"]![0]!["attacks"]![0]!["offsetForward"]!["numerator"] = 150;
        var duel = new Duel(doc, seat);
        Assert.Empty(duel.Steps[10].Contacts);
        Assert.Equal(1, Assert.Single(duel.Steps[10].ContactBoxes).ProjectileId);
        Assert.Null(duel.Target(10).SettledContactSegments);
        Assert.Equal(-1, duel.Target(10).LastHitAttackStartFrame);
        Assert.Equal(StrikeStatus.HitOnlyReady, duel.Cell(10).Strike.Status);
        Assert.Equal(StrikeStatus.HitOnlyReady, duel.Cell(11).Strike.Status);
        Assert.Equal(2u, duel.Target(17).SettledContactSegments);
        Assert.Equal(StrikeStatus.HitLocked, duel.Cell(17).Strike.Status);
        Assert.Equal(953, duel.Target(39).Health);
        duel.Replay(9, 10, 17);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void TwoOrbsShareOneProjectileSlotPerTargetButNeverTheStrikeLock(int seat, bool block)
    {
        var doc = Together();
        var second = Shots(doc)[0]!.DeepClone();
        second["projectileTypeId"] = "SecondOrb";
        second["sourceProjectileId"] = 10;
        Span(second)["hit"]!["damage"] = 41;
        Shots(doc).Add(second);
        var duel = new Duel(doc, seat, block);
        var first = duel.Steps[10];
        Assert.Equal(new[] { 1, 2 }, first.State.Projectiles.Select(p => p.ProjectileId));
        Assert.Equal(new[] { true, false }, first.State.Projectiles.Select(p => p.HasContact));
        Assert.Equal(new int?[] { null, 1 }, first.ContactBoxes.Select(c => c.ProjectileId));
        Assert.Equal(2, Assert.Single(duel.Steps[11].ContactBoxes).ProjectileId);
        Assert.True(duel.Cell(11).Frozen);
        Assert.True(duel.Cell(11).Has(MeterMark.Contact));
        Assert.Equal(duel.Cell(10).Strike, duel.Cell(11).Strike);
        Assert.Equal(1u, duel.Target(11).SettledContactSegments);
        Assert.Equal(block ? 975 : 918, duel.Target(39).Health);
        duel.Replay(9, 10, 11);

        // Changing only the source ID makes the earlier controller occupy its slot.
        second["sourceProjectileId"] = 9;
        var gated = new Duel(doc, seat, block);
        Assert.Equal(3, gated.Steps[1].State.Fighter(seat).ProjectileSpawnMask);
        Assert.Equal(2, gated.Steps[1].State.NextProjectileId);
        Assert.Empty(gated.Steps[11].ContactBoxes);
        Assert.Equal(block ? 978 : 959, gated.Target(39).Health);
    }


    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ReflectedOrbAndSegmentHistoryShareACheckpointButNotAnOwner(int seat)
    {
        var doc = Fighter();
        // Keep the returned shot airborne through the strike. Only its damage box moves.
        var box = Span(Shots(doc)[0]!)["localHitbox"]!;
        box["minY"]!["numerator"] = 80;
        box["maxY"]!["numerator"] = 90;
        var duel = new Duel(doc, seat, block: true, reflect: true, recast: true, opponent: Fighter(legacy: true));
        Assert.Contains(duel.Steps[7].Events, e => e.Type == BattleEventType.ProjectileReflected);
        Assert.Empty(duel.Steps[7].ContactBoxes);
        Assert.False(duel.Cell(7).Has(MeterMark.Projectile));
        Assert.True(duel.Other(7).Has(MeterMark.Projectile));
        foreach (int f in new[] { 10, 19, 28 })
        {
            var orb = Assert.Single(duel.Steps[f].State.Projectiles);
            Assert.Equal((1, seat, 1 - seat, 1),
                (orb.ProjectileId, orb.DefinitionOwner, orb.OwnerFighterId, orb.ReflectionCount));
            Assert.Equal(1500000, orb.ReflectionDamageUnits);
            Assert.Equal(f == 10 ? StrikeStatus.SegmentSpent : StrikeStatus.HitLocked, duel.Cell(f).Strike.Status);
            Assert.Equal(f == 10 ? 1u : 3u, duel.Target(f).SettledContactSegments);
            Assert.Equal(f == 10 ? 0u : 0x80000000u, duel.Target(f).LastHitContactGroups);
            // The legacy JSON writer must refuse both extensions, including block-only history.
            Assert.Throws<NotSupportedException>(() => JsonSerializer.SerializeToUtf8Bytes(orb, ReplayV29.Fields));
            Assert.Throws<NotSupportedException>(() => JsonSerializer.SerializeToUtf8Bytes(duel.Target(f), ReplayV29.Fields));
        }
        var retry = duel.Steps[35].State;
        Assert.Equal(new[] { 1, 2 }, retry.Projectiles.Select(p => p.ProjectileId));
        Assert.Equal(new[] { 1 - seat, seat }, retry.Projectiles.Select(p => p.OwnerFighterId));
        Assert.Equal(3, retry.NextProjectileId);
        Assert.Equal(MeterPhase.Active, duel.Cell(35).Phase);
        Assert.NotEqual(MeterPhase.Active, duel.Other(35).Phase);
        Assert.True(duel.Other(35).Has(MeterMark.Projectile));
        Assert.Equal(981, duel.Target(39).Health);
        duel.Replay(6, 7, 10, 19, 34, 35);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AReturnCanInterruptTheOriginalCasterOnTheStrikeStartupTick(int seat)
    {
        var duel = new Duel(Fighter(), seat, reflect: true, opponent: Fighter(legacy: true));
        var step = duel.Steps[7];
        Assert.Contains(step.Events, e => e.Type == BattleEventType.ProjectileReflected);
        var hit = Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal((1 - seat, seat, 45), (hit.SourceFighterId, hit.TargetFighterId, hit.Amount));
        Assert.Equal(955, step.State.Fighter(seat).Health);
        Assert.Equal(MeterPhase.Hit, duel.Cell(7).Phase);
        Assert.True(duel.Other(7).Has(MeterMark.Contact));
        Assert.Empty(Settled(duel.Steps));
        duel.Replay(6, 7);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ContinuousGuardCanSpendThreeSegmentsAndOneOrbWithoutAHitLock(int seat)
    {
        var duel = new Duel(Together(), seat, hold: true);
        var guards = Settled(duel.Steps);
        Assert.Equal(new[] { 10, 19, 28 }, guards.Select(e => e.Frame));
        Assert.All(guards, e => Assert.Equal(BattleEventType.Blocked, e.Type));
        Assert.Equal(991, duel.Target(39).Health);
        Assert.Equal(7u, duel.Target(28).SettledContactSegments);
        Assert.Equal(0u, duel.Target(28).LastHitContactGroups);
        Assert.Equal(StrikeStatus.SegmentSpent, duel.Cell(28).Strike.Status);
        duel.Replay(10, 19, 28);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RealEmissionsDuringRecoveryUseTheClockUntilExitThenYieldToTheStrike(int seat)
    {
        var doc = Fighter();
        Shots(doc)[0]!["spawnWhenEmpty"] = "SameIdUntilExit";
        doc["moves"]![2]!["recoveryFrames"] = 5;
        var duel = new Duel(doc, seat, block: true, both: true);
        foreach (int f in new[] { 1, 3, 5 })
        {
            Assert.Equal(new[] { f, f + 1 }, duel.Steps[f].State.Projectiles.Select(p => p.ProjectileId));
            Assert.Equal(MeterPhase.Active, duel.Cell(f).Phase);
            Assert.Equal(MeterPhase.Active, duel.Other(f).Phase);
            Assert.Equal(BattleEventType.ProjectileClash, Assert.Single(duel.Steps[f + 1].Events).Type);
            Assert.Empty(duel.Steps[f + 1].State.Projectiles);
            Assert.Equal(MeterPhase.Recovery, duel.Cell(f + 1).Phase);
            Assert.False(duel.Cell(f + 1).Has(MeterMark.Projectile | MeterMark.Contact));
        }
        Assert.Equal(7, duel.Steps[39].State.NextProjectileId);
        Assert.Equal(StrikeStatus.SegmentSpent, duel.Cell(10).Strike.Status);
        Assert.Equal(StrikeStatus.HitLocked, duel.Cell(19).Strike.Status);
        Assert.Equal(981, duel.Target(39).Health);
        duel.Replay(0, 2, 3, 6);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AStrikeLockedAgainstAFighterCanStillDestroyAnOptedInOrb(int seat)
    {
        var opponent = Fighter(legacy: true);
        var policy = Shots(opponent)[0]!["interaction"]!;
        policy["destructibleByStrikes"] = true;
        var duel = new Duel(Fighter(), seat, opponent: opponent, counterCast: true);
        Assert.Equal(StrikeStatus.HitLocked, duel.Cell(10).Strike.Status);
        Assert.True(duel.Other(18).Has(MeterMark.Projectile));
        var step = duel.Steps[19];
        Assert.Contains(step.Events, e => e.Type == BattleEventType.ProjectileDestroyed && e.SourceFighterId == seat);
        Assert.Empty(step.State.Projectiles);
        Assert.Empty(step.ContactBoxes);
        Assert.False(duel.Cell(19).Has(MeterMark.Contact));
        Assert.Equal(StrikeStatus.HitLocked, duel.Cell(19).Strike.Status);
        Assert.Equal(MeterPhase.Recovery, duel.Cell(19).Phase);
        Assert.Equal(959, duel.Target(39).Health);
        Assert.Equal(1000, duel.Steps[39].State.Fighter(seat).Health);
        duel.Replay(10, 15, 18, 19);

        policy["destructibleByStrikes"] = false;
        var control = new Duel(Fighter(), seat, opponent: opponent, counterCast: true);
        Assert.True(control.Other(19).Has(MeterMark.Projectile));
        Assert.Equal(970, control.Steps[39].State.Fighter(seat).Health);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LateGuardCorrectsBothImpactsAndReopensTheNextWindowInTheSameMeter(int seat)
    {
        var predicted = new Duel(Together(), seat);
        var confirmed = new Duel(Together(), seat, block: true);
        Assert.Equal(StrikeStatus.HitLocked, predicted.Cell(10).Strike.Status);
        Assert.Equal(StrikeStatus.SegmentSpent, confirmed.Cell(10).Strike.Status);
        Assert.Equal(959, predicted.Target(10).Health);
        Assert.Equal(995, confirmed.Target(10).Health);
        Assert.Equal(978, confirmed.Target(19).Health);
        // Replace just the latest commit, then a longer predicted suffix.
        confirmed.CorrectPrediction(predicted, 9, 10);
        confirmed.CorrectPrediction(predicted, 9, 28);
    }

    // SHA-256 over the 40 consecutive post-step checkpoints. The v2 bytes
    // were recorded with 2899adfc and 7e2c0649, the v3 bytes with d2962702.
    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void LegacyAndSegmentedDocumentsKeepTheirOwnAuthoringDefaultsAndCheckpoints(bool legacy, bool options)
    {
        var doc = Together(legacy);
        if (!options)
        {
            var orb = Shots(doc)[0]!;
            orb.AsObject().Remove("sourceProjectileId");
            orb.AsObject().Remove("spawnWhenEmpty");
            orb["interaction"]!.AsObject().Remove("clashHitbox");
            orb["interaction"]!.AsObject().Remove("maxReflections");
            doc["moves"]![3]!["reversals"]![0]!.AsObject().Remove("reflectionDamageMultiplier");
        }
        var result = FighterAuthoring.Load(doc.ToJsonString());
        Assert.True(result.Ok, result.Diagnostic?.Reason);
        var moves = result.View!.Moves;
        Assert.Equal(legacy ? null : "HitOnly", moves[0].ContactLock);
        Assert.Equal(legacy ? 0 : 1, moves[0].Attacks[0].ContactSegment);
        Assert.Null(moves[2].ContactLock);
        var shot = Assert.Single(moves[2].Projectiles);
        Assert.Equal(options ? 9 : (int?)null, shot.SourceProjectileId);
        Assert.Equal(options ? "SameId" : null, shot.SpawnWhenEmpty);
        Assert.Equal(options, shot.Interaction!.ClashHitbox is not null);
        Assert.Equal(0, shot.Hit!.ContactSegment);

        var duel = new Duel(doc, 0, block: true);
        Assert.Equal(legacy ? StrikeStatus.ContactLocked : StrikeStatus.SegmentSpent, duel.Cell(10).Strike.Status);
        Assert.Equal(legacy ? 995 : 978, duel.Target(39).Health);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var step in duel.Steps) hash.AppendData(BattleCheckpoint.Write(step.State));
        Assert.Equal(legacy ? "4B4D5C964D4C8DDD030B7089CFC246A1444BF096EF18367997F4541336A8F61E"
            : "CF8DED74468E8A258054ABBC8403712F73B87BEEC4B5365C0F86D0D95D5E0101",
            Convert.ToHexString(hash.GetHashAndReset()));
        duel.Replay(9, 10, 19);
    }

    [Theory]
    [InlineData("mixed", "moves[0].contactLock")]
    [InlineData("base", "moves[2].projectiles[0]")]
    [InlineData("span", "moves[2].projectiles[0].timeline")]
    [InlineData("gate", "moves[2].projectiles[0].spawnWhenEmpty")]
    public void AuthoringAndRuntimeRefuseToConflateTheTwoDomains(string variant, string field)
    {
        var doc = Fighter();
        var orb = Shots(doc)[0]!;
        switch (variant)
        {
            case "mixed": doc["moves"]![0]!["projectiles"]!.AsArray().Add(orb.DeepClone()); break;
            case "base": orb["hit"]!["contactSegment"] = 1; break;
            case "span": Span(orb)["hit"]!["contactSegment"] = 1; break;
            case "gate": orb["spawnWhenEmpty"] = "HitOnly"; break;
            default: throw new ArgumentOutOfRangeException(nameof(variant));
        }
        string json = doc.ToJsonString();
        var error = Assert.Throws<FighterDataException>(() => FighterDataLoader.LoadDocument(json, "mixed"));
        var result = FighterAuthoring.Load(json, "mixed");
        Assert.False(result.Ok);
        Assert.Equal(error.FieldPath, result.Diagnostic!.FieldPath);
        Assert.Contains(field, error.FieldPath);
    }
}
