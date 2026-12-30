using System.Security.Cryptography;
using System.Text;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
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

/// <summary>Two local clients driven by a controlled 60 Hz packet clock. No socket or player data.</summary>
public sealed partial class RollbackContactTests(ITestOutputHelper output)
{
    private const int Delay = 2, Window = 8;
    private const string Example = "docs/examples/SegmentedStrike.fighter.json";
    private static readonly string Json = File.ReadAllText(Path.GetFullPath("../../../../../" + Example,
        AppContext.BaseDirectory));
    // Test header only. No network match is ever attached to the user's local recording library.
    private static readonly LocalMatchHeader Header = new("SegmentedStrike", "SegmentedStrike", "synthetic",
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Json))), 1337, 2, 3, 99, null);

    [Fact]
    public void ProtocolTwoSeparatesMasksAndSeatsWithoutChangingTheLegacyVector()
    {
        Assert.Equal(3, DuelPacket.WireVersion);
        Assert.Equal(2, RollbackCheckpoint.ProtocolVersion);
        Assert.Equal(60, BattleCoreInfo.LogicFrameRate);
        var opening = BattleState.CreateDefault();
        Assert.Equal(0x591389C2EA126CB7UL, RollbackCheckpoint.ComputeHash(opening));
        ulong Hash(uint? a, uint? b)
        {
            FighterState Spent(int seat, uint? mask) => opening.Fighter(seat) with
                { LastHitAttackStartFrame = 0, SettledContactSegments = mask };
            var state = new BattleState(1, [Spent(0, a), Spent(1, b)], BattleState.CurrentStateVersion);
            var hash = RollbackCheckpoint.ComputeHash(state);
            var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            Assert.Equal(hash, new RollbackCheckpoint(restored).ComputeHash());
            return hash;
        }
        ulong[] hashes = [Hash(null, null), Hash(1, null), Hash(null, 1), Hash(1, 1), Hash(1, 3),
            Hash(3, 1), Hash(null, 1u << 30), Hash(1u << 30, null), Hash(int.MaxValue, null)];
        Assert.Equal(hashes.Length, hashes.Distinct().Count());
        Assert.Equal(new ulong[] { 0xECD813D426D1A68D, 0xD9698F60C28E54B4, 0x70A06F91DF9A6861,
            0xF76DAE5732874C9F, 0x6876E3C918B09827, 0x5AD0DB5A06330D62, 0x5079DC4CFBDEC76B,
            0x311294EB4D9286D0, 0xEA81241EC3735FFD }, hashes);
        output.WriteLine(string.Join(" ", hashes.Select(h => $"{h:X16}")));
    }

    [Fact]
    public void AChangedSegmentAloneStopsConfirmationBeforePublishingTheFrame()
    {
        var simulation = new BattleSimulation(Roster(), playRoundEndOutro: true);
        var state = Initial(new MatchRules(2, 3, 99));
        var session = new RollbackSession(simulation, state, 0, Delay, Window, requirePeerHashes: true);
        var published = new List<int>();
        session.Confirmed += c => published.Add(c.Frame);
        for (int f = 0; f <= 8; f++)
        {
            var expected = simulation.Step(state, Input(f, 0));
            state = expected.State;
            Assert.True(session.ReceiveInput(f, Input(f, 0).Player2));
            if (f == 8)
            {
                Assert.Equal(1u, state.Fighter(1).SettledContactSegments);
                var altered = System.Text.Json.Nodes.JsonNode.Parse(BattleCheckpoint.Write(state))!;
                altered["Fighters"]![1]!["State"]!["SettledContactSegments"] = 2u;
                state = BattleCheckpoint.Read(Encoding.UTF8.GetBytes(altered.ToJsonString()));
            }
            Assert.True(session.ReceiveHash(f, RollbackCheckpoint.ComputeHash(state)));
            Assert.Equal(f != 8, session.TryAdvance(Input(f + Delay, 0).Player1));
        }
        Assert.Contains("Desync at frame 8", session.Error);
        Assert.Equal(Enumerable.Range(0, 8), published);
        Assert.False(session.CanAdvance);
    }

    private static BattleState Initial(MatchRules rules) => new(0,
        [FighterState.Create(0, 35, -20, Facing.Right), FighterState.Create(1, 35, 20, Facing.Left)],
        BattleState.CurrentStateVersion, roundTimerRemainingFrames: rules.RoundTimerFrames);

    private static FightRoster Roster()
    {
        var actor = FighterDataLoader.LoadDocument(Json, Example).Definition;
        return new FightRoster(actor, actor, usePlayerRecoveryRules: true);
    }

    private static FrameInput Input(int frame, int attacker)
    {
        var forward = attacker == 0 ? Right : Left;
        var strike = frame >= 129 ? HeavyPunch : (frame % 40) switch
        {
            2 or 3 => Down,
            4 => forward,
            5 => forward | LightPunch,
            _ => None
        };
        var guard = frame is 8 or 17 or 26 or 48 or 88 or 97 or 106 ? forward : None;
        return attacker == 0 ? new(frame, strike, guard) : new(frame, guard, strike);
    }

    private static readonly MatchRules Rules = new(Header.Wins, Header.MaxRounds, Header.Seconds);

    private static MatchSession Match(Action<PresentationFrame> present) =>
        new(Rules, (_, _) => Roster(), Initial,
            framePresented: present, roundEndOutro: true);

    private sealed record Entry(FrameInput Submitted, BattleStepResult Step, MatchState Score, ulong Hash);

    private static List<Entry> ReferenceRound(MatchSession reference, int attacker)
    {
        var rows = new List<Entry>();
        while (reference.State.IsRoundLive)
        {
            int index = rows.Count;
            Assert.InRange(index, 0, 599);
            var input = Input(index, attacker);
            reference.StepExact(1, _ => input);
            var step = reference.CurrentRound!.LastCommittedStep!;
            rows.Add(new(input, step, reference.State, RollbackCheckpoint.ComputeHash(step.State)));
        }
        var target = 1 - attacker;
        var events = rows.SelectMany(row => row.Step.Events).ToArray();
        Assert.Equal(new[] { 8, 17, 26, 48, 88, 97, 106 },
            events.Where(e => e.Type == BattleEventType.Blocked).Select(e => e.Frame));
        Assert.Equal(new[] { 57, 128 }, events.Where(e => e.Type == BattleEventType.Hit).Select(e => e.Frame));
        Assert.Single(events, e => e.Type == BattleEventType.Knockout);
        Assert.Single(events, e => e.Type == BattleEventType.RoundEnded);
        Assert.Equal(7u, rows[26].Step.State.Fighter(target).SettledContactSegments);
        Assert.Equal(0x80000000u, rows[66].Step.State.Fighter(target).LastHitContactGroups);
        Assert.Equal(10, rows[87].Step.State.Fighter(target).Health);
        Assert.Equal(8, rows[88].Step.State.Fighter(target).Health);
        Assert.Equal(0, rows[128].Step.State.Fighter(target).Health);
        Assert.True(rows[128].Step.State.RoundOutro.IsActive);
        Assert.Equal(150, rows.Count);
        Assert.True(rows[^1].Step.State.Round.IsFinished);
        Assert.True(rows.Any(r => r.Submitted != r.Step.Input), "Hold a button during the KO outro.");
        return rows;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void DelayedGuardRevokesPredictedKoAndOnlyConfirmedCommitsReachTheRecording(int attacker)
    {
        var cable = new Cable();
        var reference = Match(_ => { });
        var published = new[] { new List<PresentationFrame>(), new List<PresentationFrame>() };
        var clients = published.Select(stream => Match(stream.Add)).ToArray();
        var recordings = new[] { new LocalMatchTimeline(Header), new LocalMatchTimeline(Header) };
        var seen = new[] { new HashSet<(int, int)>(), new HashSet<(int, int)>() };
        var expected = new List<Entry>();
        for (int round = 1; round <= 2; round++)
        {
            foreach (var match in clients.Append(reference))
                if (round == 1) match.StartMatch(); else match.StartNextRound();
            foreach (var timeline in recordings) timeline.BeginRound(round, []);
            var rows = ReferenceRound(reference, attacker);
            RunRound(cable, round, attacker, rows, clients, recordings, published, seen);
            expected.AddRange(rows);
            Assert.All(clients, match => Assert.Equal(reference.State, match.State));
            Assert.All(recordings, timeline => Assert.Equal(expected.Count, timeline.Total));
        }
        Assert.Equal(MatchPhase.MatchFinished, reference.State.Phase);
        Assert.Equal(attacker == 0 ? (2, 0) : (0, 2), (reference.State.P1Wins, reference.State.P2Wins));
        Assert.True(seen[0].SetEquals(seen[1]));
        var left = PersistAndReplay(recordings[0], expected, Header, Match);
        var right = PersistAndReplay(recordings[1], expected, Header, Match);
        Assert.Equal(left, right);
        output.WriteLine($"NKMR v1 frames={expected.Count} events={seen[0].Count} sha256={Convert.ToHexString(SHA256.HashData(left))}");
    }

    private static byte[] PersistAndReplay(LocalMatchTimeline recording, List<Entry> expected,
        LocalMatchHeader header, Func<Action<PresentationFrame>, MatchSession> create,
        Action<PresentationFrame>? observePlayback = null)
    {
        var directory = Directory.CreateTempSubdirectory("contact-l8-");
        try
        {
            Assert.IsType<LocalMatchFile>(recording.Completed).Save(directory.FullName);
            var name = Assert.Single(LocalMatchFile.List(directory.FullName));
            var file = LocalMatchFile.Load(directory.FullName, name);
            Assert.Equal(header, file.Header);
            var replay = new LocalMatchTimeline(header, file);
            MatchSession player = null!;
            player = create(frame =>
            {
                var row = expected[replay.Total];
                var step = player.CurrentRound!.LastCommittedStep!;
                Assert.Equal(row.Submitted, replay.LastInput);
                Assert.Equal(row.Step.Input, step.Input);
                Assert.Equal(row.Step.Events, frame.Events);
                Assert.Equal(row.Step.ProjectileRemovals, frame.ProjectileRemovals);
                Assert.Equal(row.Score, player.State);
                Assert.Equal(row.Hash, RollbackCheckpoint.ComputeHash(frame.StateAfter));
                replay.Observe(frame, replay.LastInput!.Value, player.State, step.Input);
                observePlayback?.Invoke(frame);
            });
            player.StartMatch();
            for (int number = 1; number <= 2; number++)
            {
                if (number > 1) player.StartNextRound();
                var round = file.Rounds[number - 1];
                Assert.Empty(round.Opening);
                replay.BeginRound(number, round.Opening);
                player.StepExact(round.Frames.Length, replay);
                Assert.Equal(0, replay.RemainingInRound);
            }
            Assert.Equal(expected.Count, replay.Total);
            Assert.Equal(MatchPhase.MatchFinished, player.State.Phase);
            return File.ReadAllBytes(Path.Combine(directory.FullName, name));
        }
        finally { directory.Delete(recursive: true); }
    }

    // Only input and verification traffic is transported here. Room handshake,
    // barriers and actual Seal ordering are checked in the Godot loopback gate.
    private sealed class Cable
    {
        private readonly PriorityQueue<(int To, int Channel, DuelPacket Packet), (int Due, int Order)> _wire = new();
        private int _tick, _order, _terminal, _attacker;
        public int Requests, Copies;
        public readonly DuelChannels[] Links;
        public long Now => _tick * 1000L / BattleCoreInfo.LogicFrameRate;

        private readonly Func<int, int, int>? _release;
        public Cable(Func<int, int, int>? release = null)
        {
            _release = release;
            Links = [new(DuelTransport.Redundant, (c, p) => Queue(0, c, p)),
                     new(DuelTransport.Redundant, (c, p) => Queue(1, c, p))];
            for (int seat = 0; seat < 2; seat++)
                Links[seat].Send(DuelPacket.Hello(seat, 0, 0, Delay, Window, DuelTransport.Redundant), 0);
        }

        public void Open(int round, int attacker, int terminal, RollbackSession[] sessions)
        {
            Assert.Empty(_wire.UnorderedItems);
            (_tick, _attacker, _terminal, Requests, Copies) = (0, attacker, terminal, 0, 0);
            var opening = new DuelPacket(DuelOp.Open, round, Digest: new byte[32]);
            for (int i = 0; i < 2; i++)
            {
                Links[i].OpenRound(opening, sessions[i]);
                Links[i].Receive(DuelChannels.Control, opening, _ => true);
            }
        }

        private void Queue(int from, int channel, DuelPacket packet)
        {
            var decoded = DuelPacket.Decode(packet.Encode());
            if (packet.Op is DuelOp.Hello or DuelOp.Open or DuelOp.Seal) return;
            int due = _tick + 1;
            // Hold every path carrying the chosen input, including repairs
            // and older samples repeated in the four-frame bundle.
            if (packet.Op is DuelOp.Input or DuelOp.InputBundle)
            {
                int count = packet.Op == DuelOp.Input ? 1 : DuelPacket.BundleSize;
                for (int age = 0; age < count && packet.Frame - age >= Delay; age++)
                {
                    int frame = packet.Frame - age;
                    int release = _release?.Invoke(from, frame) ??
                        (from != _attacker && frame == Guard ? Guard + Window : 0);
                    due = Math.Max(due, release);
                }
            }
            // Keep channel 0 ordered. Allow recovery on the locked hit and the terminal suffix.
            if (channel == DuelChannels.Control)
            {
                if (_release == null && _tick >= 57) due = Math.Max(due, 83);
                if (_release != null && _tick >= 3) due = Math.Max(due, 29);
                if (_tick >= _terminal - 15) due = Math.Max(due, _terminal + 22);
            }
            if (packet.Op == DuelOp.HashRequest) Requests++;
            if (packet.Op == DuelOp.HashCopy) Copies++;
            _wire.Enqueue((1 - from, channel, decoded), (due, _order++));
            if ((packet.Op == DuelOp.InputBundle && packet.Frame % 11 == 0) || packet.Op == DuelOp.HashCopy)
                _wire.Enqueue((1 - from, channel, decoded), (due + 1, _order++));
        }

        private readonly List<RemoteSample>[] _pending = [[], []];

        public void Poll(int tick, RollbackSession[] sessions)
        {
            _tick = tick;
            while (_wire.TryPeek(out var transit, out var time) && time.Due <= tick)
            {
                _wire.Dequeue();
                var s = sessions[transit.To];
                Assert.True(Links[transit.To].Receive(transit.Channel, transit.Packet, packet => packet.Op switch
                {
                    DuelOp.Hash => s.ReceiveHash(packet.Frame, packet.Value),
                    DuelOp.Input => QueueInput(transit.To, packet),
                    _ => throw new InvalidDataException("Unexpected duel message.")
                }), s.Error);
            }
            // Like FriendRoom, flush all samples from one Poll before deciding
            // which speculative suffix needs correction. Copies can overlap.
            for (int seat = 0; seat < sessions.Length; seat++)
            {
                if (_pending[seat].Count == 0) continue;
                Assert.True(sessions[seat].ReceiveInputs(_pending[seat].ToArray()), sessions[seat].Error);
                _pending[seat].Clear();
            }
        }

        private bool QueueInput(int seat, DuelPacket packet)
        {
            _pending[seat].Add(new RemoteSample(packet.Frame, (InputBits)packet.Value));
            return true;
        }
    }

    private const int Guard = 88;

    private void RunRound(Cable cable, int round, int attacker, List<Entry> rows, MatchSession[] clients,
        LocalMatchTimeline[] recordings, List<PresentationFrame>[] published, HashSet<(int, int)>[] seen,
        Action<int, RollbackSession[], bool>? inspect = null, int? reliableBeforeSeal = null)
    {
        int terminal = rows.Count - 1;
        int offset = published[0].Count;
        var links = cable.Links;
        var sessions = clients.Select((client, seat) => client.CurrentRound!.StartRollback(seat, Delay, Window)).ToArray();
        cable.Open(round, attacker, terminal, sessions);
        for (int index = 0; index < 2; index++)
        {
            int seat = index;
            var client = clients[seat];
            sessions[seat].Confirmed += c =>
            {
                // StartRollback has already published exactly this step through
                // BattleSession and MatchSession. Never consume a speculative step here.
                var row = rows[c.Frame];
                Assert.Equal(offset + c.Frame + 1, published[seat].Count);
                var presentation = published[seat][^1];
                Assert.Equal(round, presentation.Scope);
                Assert.Equal(c.Frame, presentation.LogicFrame);
                Assert.Same(c.Step.State, presentation.StateAfter);
                Assert.Same(c.Step.State, client.CurrentBattleState);
                Assert.Equal(row.Score, client.State);
                Assert.Equal(row.Submitted, c.Input);
                Assert.Equal(row.Step.Input, c.Step.Input);
                Assert.Equal(row.Step.Events, c.Step.Events);
                Assert.Equal(row.Step.Events, presentation.Events);
                Assert.Equal(row.Step.ProjectileRemovals, c.Step.ProjectileRemovals);
                Assert.Equal(row.Step.ProjectileRemovals, presentation.ProjectileRemovals);
                Assert.Equal(row.Step.ContactBoxes, c.Step.ContactBoxes);
                Assert.Equal(row.Step.EventAnchors, c.Step.EventAnchors);
                Assert.Equal(row.Hash, c.Hash);
                Assert.Equal(BattleCheckpoint.Write(row.Step.State), BattleCheckpoint.Write(c.Step.State));
                foreach (var e in c.Step.Events) Assert.True(seen[seat].Add((round, e.EventId)));
                recordings[seat].Observe(presentation, c.Input, client.State, c.Step.Input);
                links[seat].Send(new(DuelOp.Hash, round, c.Frame, c.Hash), cable.Now);
            };
        }

        for (int tick = 0; tick <= terminal + 24; tick++)
        {
            var p = sessions[attacker];
            inspect?.Invoke(tick, sessions, false);
            if (inspect == null && tick == Guard + Window)
            {
                Assert.Equal(Guard - 1, p.ConfirmedFrame);
                Assert.Equal(Guard + Window, p.NextFrame);
                Assert.False(p.CanAdvance);
                Assert.True(p.CurrentState.RoundOutro.IsActive);
                Assert.Equal(0, p.CurrentState.Fighter(1 - attacker).Health);
                Assert.Equal(10, clients[attacker].CurrentBattleState!.Fighter(1 - attacker).Health);
                Assert.Equal(offset + Guard, published[attacker].Count);
                Assert.Equal(offset + Guard, recordings[attacker].Total);
                Assert.True(clients[attacker].State.IsRoundLive);
            }
            cable.Poll(tick, sessions);
            inspect?.Invoke(tick, sessions, true);
            if (inspect == null && tick == Guard + Window)
            {
                Assert.Equal(Window, p.LastRollbackLength);
                Assert.False(p.CurrentState.RoundOutro.IsActive);
                Assert.Equal(8, p.ConfirmedState.Fighter(1 - attacker).Health);
                Assert.True(clients[attacker].State.IsRoundLive);
            }
            if ((inspect == null && tick == 82) || tick == terminal + 15)
                Assert.All(links, link =>
                {
                    bool atEnd = tick == terminal + 15;
                    int reliable = atEnd ? reliableBeforeSeal ?? terminal - 16 : 56;
                    Assert.Equal(reliable, link.ReliableHashFrame);
                    // A live gap still needs a full batch. A confirmed end
                    // can recover its short suffix while originals are held.
                    Assert.Equal(atEnd ? terminal : reliable + 16, link.VerifiedHashFrame);
                });

            for (int seat = 0; seat < 2; seat++)
            {
                var s = sessions[seat];
                if (s.CanAdvance)
                {
                    int frame = s.NextFrame + Delay;
                    var bits = frame < rows.Count ? rows[frame].Submitted.ForPlayer(seat) :
                            seat == attacker ? HeavyPunch : None;
                    Assert.True(s.TryAdvance(bits), s.Error);
                    links[seat].Send(new(DuelOp.Input, round, frame, (ushort)bits), cable.Now);
                }
                links[seat].Repair(cable.Now, 10);
                Assert.Null(s.Error);
            }
        }
        Assert.Equal(Window, sessions[attacker].MaxRollbackLength);
        Assert.True(cable.Requests > 0 && cable.Copies > 0);
        Assert.All(sessions, s =>
        {
            Assert.True(s.ConfirmedState.Round.IsFinished);
            Assert.Equal(terminal, s.ConfirmedFrame);
            Assert.Equal(terminal, s.VerifiedFrame);
        });
        Assert.All(links, link =>
        {
            Assert.Equal(terminal, link.ReliableHashFrame);
            link.Send(new(DuelOp.Seal, round, Digest: new byte[32]), cable.Now);
        });
        // A final refresh may still be in flight. Deliver it to the sealed
        // channel before opening the next round, without advancing the simulation.
        cable.Poll(terminal + 26, sessions);
        Assert.All(published, frames => Assert.Equal(offset + rows.Count, frames.Count));
        Assert.All(clients, c => Assert.True(c.IsFrameSyncIntact));
        output.WriteLine($"R{round} P{attacker + 1} last={terminal} hash={rows[^1].Hash:X16} " +
            $"rollbacks={sessions.Sum(s => s.RollbackCount)} replayed={sessions.Sum(s => s.ReplayedFrames)} " +
            $"requests={cable.Requests} copies={cable.Copies}");
    }
}
