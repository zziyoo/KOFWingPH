using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.AiPolicies;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using Xunit;
using Xunit.Abstractions;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

// Pins from tools/GodotUiAcceptance/projectile_match_ui.py. No recording library or socket.
public sealed class PriorityRollbackTests(ITestOutputHelper output)
{
    private const int Delay = 2, Window = 8, Opening = 11, Last = 548;

    private static FrameInput Keys(int frame, int caster, bool reflect)
    {
        var forward = caster == 0 ? Right : Left;
        var a = frame switch
        {
            24 => HeavyPunch,
            58 when reflect => HeavyPunch,
            28 or 29 => Down,
            30 => forward,
            31 => forward | LightPunch,
            >= 79 and <= Last when (frame - 79) % 14 < 2 => LightKick,
            _ => None
        };
        var b = frame switch
        {
            24 => HeavyPunch,
            28 when reflect => HeavyKick,
            34 => forward,
            58 when reflect => HeavyPunch,
            _ => None
        };
        return caster == 0 ? new(frame, a, b) : new(frame, b, a);
    }

    private const string FirstSetup = "339AF3295A3FA53296F8999288B22FFF0782F88128CC3BAA27D5DB8157E28C7E";
    private const string FirstFile = "B0CCAB1E1462A69AFC38A654C0FA8E2EF36C9825288D65F77EAEBD1B4247C722";
    private const string SwappedSetup = "D342B564D848D80B2FCA401625D09696364E4A33AA317766365D8C14EE2C2B16";
    private const string SwappedFile = "7037358DC52474A06C4C5D9EBDD9B680413B9E9498BE28CFF17FA9B006727340";
    private const string EqualSetup = "563A5E6EB68CF306833A1E57094F60D7AE85FD65FA1B9C9CD8AC782675EC3BAD";
    private const string EqualFile = "4D0D9F1966819C187B275DF1BBE81F2B146596C214B22B3735D307DC64D9E13D";

    [Theory]
    [InlineData(0, FirstSetup, FirstFile)]
    [InlineData(1, SwappedSetup, SwappedFile)]
    public void OnlyCorrectedCommitsReproduceNativeRecordingAndDataset(int caster, string setup, string sha) =>
        CheckRecording(caster, setup, sha, reflect: true);

    [Fact]
    public void EqualBirthClashOnlyReachesTheRecordingAfterCorrection() =>
        CheckRecording(0, EqualSetup, EqualFile, reflect: false);

    [Theory]
    [InlineData(0, FirstSetup, FirstFile, true)]
    [InlineData(1, SwappedSetup, SwappedFile, true)]
    [InlineData(0, EqualSetup, EqualFile, false)]
    public void TerminalRetryPreservesConfirmedRecordingAndIndex(int caster, string setup, string sha, bool reflect) =>
        CheckRecording(caster, setup, sha, reflect, holdTerminal: true);

    private void CheckRecording(int caster, string setup, string sha, bool reflect, bool holdTerminal = false)
    {
        var header = new LocalMatchHeader("ContactGroupExampleA", "ContactGroupExampleB", "compat-arena",
            setup, 1337, 2, 5, 99, null);
        var profile = new RecordingProfile(header);
        Assert.Equal(header, profile.Header);
        var original = new LocalMatchTimeline(header);
        var recordings = new[] { new LocalMatchTimeline(header), new LocalMatchTimeline(header) };
        var seen = new[] { new HashSet<(int, int)>(), new HashSet<(int, int)>() };
        var cable = new Cable(reflect);
        var scores = new MatchState[Last + 1];
        var truth = new BattleStepResult[Last + 1];
        MatchSession match = null!;
        match = profile.Session(frame =>
        {
            int f = frame.LogicFrame;
            scores[f] = match.State;
            truth[f] = match.CurrentRound!.LastCommittedStep!;
            original.Observe(frame, Keys(f, caster, reflect), match.State, truth[f].Input);
        });
        var frames = new PresentationFrame[2];
        var clients = Enumerable.Range(0, 2).Select(i => profile.Session(frame => frames[i] = frame)).ToArray();
        for (int round = 1; round <= 2; round++)
        {
            if (round > 1)
                foreach (var m in clients.Append(match)) m.StartNextRound();
            var battle = match.CurrentRound!;
            var opening = Enumerable.Range(0, Opening).Select(FrameInput.Empty).ToArray();
            original.BeginRound(round, opening);
            battle.Scheduler.Pause();
            battle.PrimeOpeningInputs(opening, match.RoundInputBuffer);
            var primed = BattleCheckpoint.Write(battle.CurrentState);
            match.StepExact(Last + 1 - Opening, f => Keys(f, caster, reflect));
            Assert.True(match.IsFrameSyncIntact);
            Assert.True(battle.CurrentState.Round.IsFinished);
            Assert.Single(truth[25].Events, e => e.Type == BattleEventType.ProjectileClash);
            if (reflect)
            {
                Assert.Single(truth[29].Events, e => e.Type == BattleEventType.ProjectileReflected);
                Assert.Single(truth[59].Events, e => e.Type == BattleEventType.ProjectileClash);
            }
            else
            {
                Assert.Equal(3, truth[25].State.NextProjectileId);
                Assert.Empty(truth[25].State.Projectiles);
                Assert.DoesNotContain(truth.Skip(26).SelectMany(s => s.Events),
                    e => e.Type is BattleEventType.ProjectileClash or BattleEventType.ProjectileReflected);
            }
            Assert.Single(truth[Last].Events, e => e.Type == BattleEventType.RoundEnded);

            var peers = new RollbackSession[2];
            foreach (int seat in new[] { 0, 1 })
            {
                // L8 starts at F0. Its eleven neutral ticks advance the clock and materialize
                // MovementInput. NKMR primes recognition only. Offset the test clock and use
                // each client's own primed pre-state. Require byte equality after every
                // combat commit, including the very first one. This is fixture-specific.
                var client = clients[seat];
                var session = client.CurrentRound!;
                var initial = session.CurrentState;
                var start = new BattleState(0, initial.Fighters, initial.StateVersion,
                    roundTimerRemainingFrames: initial.RoundTimerRemainingFrames + Opening);
                var simulation = new BattleSimulation(profile.Roster, profile.Stage, playRoundEndOutro: true,
                    winnerRoundNumber: round, sourceMatch: client.CurrentSourceRound);
                peers[seat] = new RollbackSession(simulation, start, seat, Delay, Window, requirePeerHashes: true);
                int next = 0;
                var intro = new FrameInput[Opening];
                peers[seat].Confirmed += c =>
                {
                    Assert.Equal(next++, c.Frame);
                    Assert.Equal(Keys(c.Frame, caster, reflect), c.Input);
                    if (c.Frame < Opening)
                    {
                        Assert.Empty(c.Step.Events);
                        intro[c.Frame] = c.Input;
                        if (c.Frame + 1 == Opening)
                        {
                            recordings[seat].BeginRound(round, intro);
                            session.Scheduler.Pause();
                            session.PrimeOpeningInputs(intro, client.RoundInputBuffer);
                            Assert.Equal(primed, BattleCheckpoint.Write(session.CurrentState));
                        }
                        return;
                    }
                    var row = truth[c.Frame];
                    Assert.Equal(RollbackCheckpoint.ComputeHash(row.State), c.Hash);
                    CreditAudit.CheckShadow(row, c.Step);
                    client.StepExact(1, _ => c.Input);
                    CreditAudit.CheckShadow(c.Step, session.LastCommittedStep!);
                    Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(scores[c.Frame]),
                        JsonSerializer.SerializeToUtf8Bytes(client.State));
                    Assert.True(client.IsFrameSyncIntact);
                    foreach (var e in c.Step.Events) Assert.True(seen[seat].Add((round, e.EventId)));
                    recordings[seat].Observe(frames[seat], c.Input, client.State, c.Step.Input);
                };
            }
            cable.Run(round, caster, peers, recordings, holdTerminal);
            Assert.True(seen[0].SetEquals(seen[1]));
            Assert.All(recordings, r => Assert.Equal(original.Total, r.Total));
            output.WriteLine($"P{caster + 1} R{round} replayed={peers.Sum(p => p.ReplayedFrames)} " +
                $"lostBundles={cable.Lost} hashCopies={cable.Copies} droppedCopies={cable.DroppedCopies}");
            if (holdTerminal) output.WriteLine(cable.TerminalReport);
        }

        var dir = Directory.CreateTempSubdirectory("priority-bridge-");
        try
        {
            var files = new List<string>();
            foreach (var tape in recordings.Prepend(original))
            {
                Assert.Equal(1076, tape.Total);
                var child = dir.CreateSubdirectory(files.Count.ToString());
                Assert.IsType<LocalMatchFile>(tape.Completed).Save(child.FullName);
                string path = Assert.Single(child.GetFiles("*.nkmr")).FullName;
                byte[] bytes = File.ReadAllBytes(path);
                Assert.Equal(sha, Convert.ToHexString(SHA256.HashData(bytes)));
                if (files.Count > 0) Assert.Equal(File.ReadAllBytes(Path.Combine(dir.FullName, files[0])), bytes);
                string name = $"copy{files.Count}.nkmr";
                File.Move(path, Path.Combine(dir.FullName, name));
                files.Add(name);
            }
            RecordingDataset Index(IEnumerable<string> names, string? pin = null)
            {
                string manifest = Path.Combine(dir.FullName, "selection.json");
                var entries = names.Select(file => new { file, sha256 = sha, setupSha256 = setup, split = "test" });
                File.WriteAllBytes(manifest, JsonSerializer.SerializeToUtf8Bytes(new { version = 1, files = entries }));
                return RecordingDataset.Open(manifest, pin);
            }
            var expected = Index(files.Take(1));
            var actual = Index(files.Skip(1), expected.Index.IndexSha256);
            Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(expected.Index), JsonSerializer.SerializeToUtf8Bytes(actual.Index));
            var rows = actual.Samples(DatasetSplit.Test);
            Assert.Equal(2152, rows.Count);
            Assert.Equal(rows.Count, rows.DistinctBy(s => (s.Before.Round, s.Before.Frame, s.Seat)).Count());
            Assert.Equal(2, rows.Count(s => s.MatchEnded));
            CheckSeatRows(Assert.IsType<LocalMatchFile>(original.Completed), rows, sha, caster);
            Assert.Equal(reflect ? 304 : 294, seen[0].Count);
            Assert.Equal(reflect ? 10 : 4, rows.Sum(s => s.Priority.Count));
            foreach (int round in new[] { 1, 2 })
            {
                PriorityFact Fact(int frame, int seat)
                {
                    var row = Assert.Single(rows, r => (r.Before.Round, r.Before.Frame, r.Seat) == (round, frame, seat));
                    var fact = Assert.Single(row.Priority);
                    Assert.Equal((frame, seat), (fact.Frame, fact.Seat));
                    Assert.Contains((round, fact.EventId), seen[seat]);
                    return fact;
                }
                if (!reflect)
                {
                    var left = Fact(25, 0);
                    var right = Fact(25, 1);
                    Assert.Equal(BattleEventType.ProjectileClash, left.Type);
                    Assert.Equal((left.EventId, left.Type), (right.EventId, right.Type));
                    foreach (var fact in new[] { left, right })
                    {
                        Assert.Equal((fact.Seat + 1, 2 - fact.Seat, 1),
                            (fact.ProjectileId, fact.OtherProjectileId, fact.PointsBefore));
                        Assert.Null(fact.PointsAfter);
                    }
                    continue;
                }
                var turn = Fact(29, 1 - caster);
                Assert.Equal(BattleEventType.ProjectileReflected, turn.Type);
                Assert.Equal((caster + 1, caster, caster), (turn.ProjectileId, turn.DefinitionSeat, turn.PreviousOwner));
                Assert.Equal(2, turn.PointsBefore);
                Assert.Equal(2, turn.PointsAfter);
                foreach (int frame in new[] { 25, 59 })
                {
                    var win = Fact(frame, caster);
                    var loss = Fact(frame, 1 - caster);
                    Assert.Equal(BattleEventType.ProjectileClash, win.Type);
                    Assert.Equal((win.EventId, win.Type), (loss.EventId, loss.Type));
                    Assert.Equal(frame == 25 ? caster + 1 : 3, win.ProjectileId);
                    Assert.Equal(frame == 25 ? 2 - caster : turn.ProjectileId, loss.ProjectileId);
                    Assert.Equal(win.ProjectileId, loss.OtherProjectileId);
                    Assert.Equal(loss.ProjectileId, win.OtherProjectileId);
                    Assert.Equal(3, win.PointsBefore);
                    Assert.Equal(2, win.PointsAfter);
                    Assert.Equal(frame == 25 ? 1 : 2, loss.PointsBefore);
                    Assert.Null(loss.PointsAfter);
                }
            }
            Assert.Equal("unavailable", actual.Index.ConfirmationHistory);
            output.WriteLine($"sha256={sha} index={actual.Index.IndexSha256} events={seen[0].Count}");
        }
        finally { dir.Delete(true); }
    }

    private static void CheckSeatRows(LocalMatchFile direct, IReadOnlyList<RecordingSample> rows, string sha, int caster)
    {
        // Each seat must carry the original Godot-compatible witness and world input, including
        // the repaired interval. This fixture has no masked inputs or player action annotations.
        foreach (var row in rows)
        {
            int round = row.Before.Round, frame = row.Before.Frame, seat = row.Seat;
            var saved = direct.Rounds[round - 1].Frames[frame - Opening];
            Assert.Equal((sha, round, frame + 1), (row.FileSha256, row.After.Round, row.After.Frame));
            Assert.Equal(Convert.ToHexString(saved.Digest), row.WitnessSha256);
            Assert.Equal(saved.Input.ForPlayer(seat), row.Submitted);
            Assert.Equal(row.Submitted, row.Effective);
            Assert.Null(row.PlayerActionLabel);
            Assert.All(row.Facts, f => Assert.Equal((round, frame, seat), (f.Round, f.Frame, f.Seat)));
            int Units(RewardTerm term) => row.Facts.Where(f => f.Term == term).Sum(f => f.Units);
            Assert.Equal(0, Units(RewardTerm.ReturnDamage));
            Assert.Equal(row.Before.Self.Health - row.After.Self.Health, Units(RewardTerm.Taken));
            Assert.Equal(row.Before.Opponent.Health - row.After.Opponent.Health, Units(RewardTerm.OrdinaryDamage));
            if (frame is 34 or 43 or 52)
            {
                int damage = frame switch { 34 => 2, 43 => 17, _ => 0 };
                Assert.Equal(seat == caster ? damage : 0, Units(RewardTerm.OrdinaryDamage));
                Assert.Equal(seat == caster ? 0 : damage, Units(RewardTerm.Taken));
                Assert.Equal(seat != caster && frame == 34 ? 1 : 0, Units(RewardTerm.Guards));
                Assert.Equal(seat == caster && frame == 43 ? 1 : 0, Units(RewardTerm.HitContacts));
            }
        }
    }

    private sealed class Cable
    {
        private readonly PriorityQueue<(int To, int Channel, DuelPacket Packet), (int Due, int Order)> _wire = new();
        private readonly DuelChannels[] _links;
        private int _tick, _order;
        public int Lost, Copies, DroppedCopies;
        private long Now => _tick * 1000L / BattleCoreInfo.LogicFrameRate;

        private readonly bool _reflect;
        private const int ReleaseTick = Last + 40;
        private int _heldSender, _requests, _replies, _delivered;
        private ulong? _heldValue;
        private bool _senderSealed;
        public string TerminalReport => $"held=P{_heldSender + 1} F{Last} requests={_requests} " +
            $"replies={_replies} received={_delivered}";

        public Cable(bool reflect)
        {
            _reflect = reflect;
            _links = Enumerable.Range(0, 2).Select(i => new DuelChannels(DuelTransport.Redundant,
                (channel, packet) => Send(i, channel, packet))).ToArray();
            for (int i = 0; i < 2; i++)
                _links[i].Send(DuelPacket.Hello(i, 0, 0, Delay, Window, DuelTransport.Redundant), 0);
        }

        private void Send(int from, int channel, DuelPacket packet)
        {
            var p = DuelPacket.Decode(packet.Encode());
            if (p.Op == DuelOp.Hello) return;
            // Lose all four copies and every refresh of F24. Only the reliable repair gets through.
            if (p.Op == DuelOp.InputBundle && p.Frame is >= 24 and <= 27) { Lost++; return; }
            if (_heldSender >= 0 && p.Frame == Last)
            {
                if (from == _heldSender && p.Op == DuelOp.Hash)
                    _heldValue = p.Value;
                if (p.Op == DuelOp.HashRequest)
                {
                    Assert.True(_senderSealed);
                    Assert.NotEqual(_heldSender, from);
                    _requests++;
                }
                if (p.Op == DuelOp.HashCopy)
                {
                    Assert.True(_senderSealed);
                    Assert.Equal(_heldSender, from);
                    Assert.Equal(_heldValue, p.Value);
                    _replies++;
                }
            }
            if (p.Op == DuelOp.HashCopy)
            {
                Copies++;
                // Lose the original early probe and the first terminal reply.
                if (DroppedCopies == 0 || (p.Frame == Last && _replies == 1))
                {
                    DroppedCopies++;
                    return;
                }
            }
            int due = channel == DuelChannels.Control && _tick is >= 80 and < 112 ? 112 : _tick + 1;
            // Keep the sender's Seal ordered behind its held original.
            if (from == _heldSender && channel == DuelChannels.Control && _heldValue.HasValue)
                due = Math.Max(due, ReleaseTick + (p.Op == DuelOp.Seal ? 1 : 0));
            _wire.Enqueue((1 - from, channel, p), (due, _order++));
            if (p.Op == DuelOp.HashCopy || p.Op == DuelOp.InputBundle && p.Frame % 13 == 0)
                _wire.Enqueue((1 - from, channel, p), (due + 1, _order++));
        }

        public void Run(int round, int caster, RollbackSession[] peers, LocalMatchTimeline[] recordings, bool holdTerminal)
        {
            Lost = Copies = DroppedCopies = _tick = 0;
            _heldSender = holdTerminal ? round - 1 : -1;
            _heldValue = null;
            _senderSealed = false;
            _requests = _replies = _delivered = 0;
            int opened = 0, sealedCount = 0;
            foreach (var peer in peers)
            {
                var link = _links[peer.LocalSeat];
                link.OpenRound(new(DuelOp.Open, round, Digest: new byte[32]), peer);
                peer.Confirmed += c => link.Send(new(DuelOp.Hash, round, c.Frame, c.Hash), Now);
            }
            void Poll()
            {
                while (_wire.TryPeek(out var msg, out var when) && when.Due <= _tick)
                {
                    _wire.Dequeue();
                    var peer = peers[msg.To];
                    if (holdTerminal && msg.Packet.Op == DuelOp.HashCopy && msg.Packet.Frame == Last)
                        _delivered++;
                    Assert.True(_links[msg.To].Receive(msg.Channel, msg.Packet, p => p.Op switch
                    {
                        DuelOp.Open => ++opened <= 2 && p.Round == round,
                        DuelOp.Seal => ++sealedCount <= 2 && p.Round == round,
                        DuelOp.Hash => peer.ReceiveHash(p.Frame, p.Value),
                        DuelOp.Input => peer.ReceiveInput(p.Frame, (InputBits)p.Value),
                        _ => throw new InvalidDataException()
                    }), peer.Error);
                }
            }
            for (_tick = 1; _tick <= (holdTerminal ? ReleaseTick : Last + 6); _tick++)
            {
                Poll();
                Assert.Equal(2, opened);
                if (_tick == 31)
                {
                    foreach (var peer in peers)
                    {
                        var guess = peer.SpeculativeStep(25);
                        Assert.Equal(peer.LocalSeat, Assert.Single(guess.State.Projectiles).OwnerFighterId);
                        Assert.DoesNotContain(guess.Events, e => e.Type == BattleEventType.ProjectileClash);
                    }
                    Assert.All(recordings, r => Assert.Equal((round - 1) * 538 + 24 - Opening, r.Total));
                }
                if (_tick == 111) Assert.All(_links, l => Assert.True(l.VerifiedHashFrame > l.ReliableHashFrame));
                if (holdTerminal && _tick == Last + 5)
                {
                    var sender = _links[_heldSender];
                    Assert.Equal((Last, Last, Last),
                        (peers[_heldSender].ConfirmedFrame, sender.VerifiedHashFrame, sender.ReliableHashFrame));
                    Assert.True(peers[_heldSender].ConfirmedState.Round.IsFinished);
                    sender.Send(new(DuelOp.Seal, round, Digest: new byte[32]), Now);
                    _senderSealed = true;
                }
                if (holdTerminal && _tick == ReleaseTick - 1)
                {
                    var waiting = _links[1 - _heldSender];
                    Assert.Equal((2, 2, 2), (_requests, _replies, _delivered));
                    Assert.Equal((Last, Last, Last - 1),
                        (peers[1 - _heldSender].ConfirmedFrame, waiting.VerifiedHashFrame, waiting.ReliableHashFrame));
                    Assert.Equal(0, sealedCount);
                    Assert.All(recordings, r => Assert.Equal(round * (Last + 1 - Opening), r.Total));
                }
                foreach (var p in peers)
                {
                    var link = _links[p.LocalSeat];
                    if (p.CanAdvance)
                    {
                        int f = p.NextFrame + Delay;
                        var bits = Keys(f, caster, _reflect).ForPlayer(p.LocalSeat);
                        Assert.True(p.TryAdvance(bits), p.Error);
                        link.Send(new(DuelOp.Input, round, f, (ushort)bits), Now);
                    }
                    link.Repair(Now, 10);
                    Assert.Null(p.Error);
                }
            }
            Assert.True(Lost >= 8 && Copies > DroppedCopies);
            Assert.Equal(holdTerminal ? 2 : 1, DroppedCopies);
            foreach (var peer in peers)
            {
                var link = _links[peer.LocalSeat];
                Assert.Equal(Window, peer.MaxRollbackLength);
                Assert.True(link.Delivery.RepairFirst > 0 && link.Delivery.DuplicateInputs > 0);
                Assert.Equal((Last, Last, Last), (peer.ConfirmedFrame, peer.VerifiedFrame, link.ReliableHashFrame));
                if (peer.LocalSeat != _heldSender)
                    link.Send(new(DuelOp.Seal, round, Digest: new byte[32]), Now);
            }
            _tick += 3;
            Poll();
            Assert.Equal(2, sealedCount);
            Assert.Empty(_wire.UnorderedItems);
        }
    }
}
