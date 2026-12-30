using System.Security.Cryptography;
using System.Text.Json;
using Godot;
using NewKOF.BattleCore;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Netplay;

namespace NewKOF.Game;

// Disposable headless project only. Use the two test actors directly instead
// of changing RoomManifest's official roster. Only local inputs are sampled
// from NKMR. Peer inputs and hash copies must arrive through FriendLink.
public partial class ProjectilePeers : Node
{
    private const int Delay = 2, Window = 8;
    private FriendLink _link = null!;
    private LocalMatchFile _movie = null!;
    private LocalMatchTimeline _record = null!, _check = null!;
    private MatchSession _match = null!;
    private RollbackSession _session = null!;
    private PresentationFrame _latest;
    private readonly ProjectileRemovalTimeline _clock = new();
    private readonly List<object> _rounds = [];
    private readonly List<RemoteSample> _pending = [];
    private byte[] _manifest = [];
    private int _seat, _round, _last, _events, _removals, _pictures;
    private int _sequence, _requested, _copied, _verified, _original, _sentSeal, _receivedSeal;
    private bool _playing, _done;
    private ulong _due;
    private readonly IncrementalHash _states = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private readonly IncrementalHash _eventBytes = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

    private static void Require(bool valid, string why)
    {
        if (!valid) throw new InvalidDataException(why);
    }

    public override void _Ready()
    {
        try
        {
            Run(OS.GetCmdlineUserArgs());
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError("PROJECTILE_PAIR_FAIL " + ex);
            GetTree().Quit(2);
        }
        finally
        {
            _link?.Dispose();
            _states.Dispose();
            _eventBytes.Dispose();
        }
    }

    private void Run(string[] args)
    {
        _seat = int.Parse(args[0]);
        int port = int.Parse(args[1]);
        string folder = args[2], stem = args[3], output = args[4];
        Require(_seat is 0 or 1 && stem is "mixed-p1" or "mixed-p2", "Bad test selection");
        Require(DuelPacket.WireVersion == 3 && RollbackCheckpoint.ProtocolVersion == 2 &&
            BattleCoreInfo.LogicFrameRate == 60, "Unexpected protocol");
        _movie = LocalMatchFile.Load(folder, stem + ".nkmr", out var expected);
        string Source(int index) => File.ReadAllText(Path.Combine(folder, $"{stem}.{index}.json"));
        string a = Source(0), b = Source(1);
        var roster = new FightRoster(FighterDataLoader.Load(a), FighterDataLoader.Load(b));
        var stage = new StageDefinition(-160, 160, 0, 20);
        static string Digest(string text) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));
        var header = new LocalMatchHeader(roster.Player1.FighterId, roster.Player2.FighterId, "compat-arena",
            "", 1337, 2, 5, 99, null).Bind(Digest(a), Digest(b), roster, 30, stage);
        Require(header == _movie.Header && _movie.Rounds.Length == 2 &&
            _movie.Rounds.All(r => r.Opening.Length == 0), "Different joint fixture");
        _manifest = Convert.FromHexString(header.Configuration);
        _record = new LocalMatchTimeline(header);
        _check = new LocalMatchTimeline(header, _movie);
        _match = new MatchSession(new MatchRules(header.Wins, header.MaxRounds, header.Seconds), (_, _) => roster,
            rules => new(0, [FighterState.Create(0, 35, -30, Facing.Right), FighterState.Create(1, 35, 30, Facing.Left)],
                BattleState.CurrentStateVersion, roundTimerRemainingFrames: rules.RoundTimerFrames),
            framePresented: frame => _latest = frame, stageFactory: _ => stage, roundEndOutro: true);
        _link = new FriendLink(_seat == 0, "127.0.0.1", port, DuelTransport.Redundant) { Trace = Trace };
        var hello = DuelPacket.Hello(_seat, 0, 0, Delay, Window, DuelTransport.Redundant);
        ulong start = Time.GetTicksMsec();
        while (!_done)
        {
            Require(Time.GetTicksMsec() - start < 45000, "Peer deadline");
            _link.Poll(() => _link.Send(hello), Receive);
            if (_pending.Count > 0)
            {
                Require(_session.ReceiveInputs(_pending.ToArray()), _session.Error ?? "Invalid input");
                _pending.Clear();
                TrySeal();
            }
            ulong now = Time.GetTicksUsec();
            if (_playing && _session.CanAdvance && now >= _due)
            {
                int target = _session.NextFrame + Delay;
                var input = target > _last ? InputBits.None :
                    _movie.Rounds[_round-1].Frames[target].Input.ForPlayer(_seat);
                Require(_session.TryAdvance(input), _session.Error ?? "Cannot advance");
                _link.Send(new(DuelOp.Input, _round, target, (ushort)input));
                _due = Math.Max(now, _due + 1_000_000 / BattleCoreInfo.LogicFrameRate);
                TrySeal();
            }
            _link.Flush();
            OS.DelayMsec(1);
        }
        Require(_rounds.Count == 2 && _record.Completed != null && _check.RemainingInRound == 0,
            "Incomplete replay");
        _record.Completed!.Save(output);
        LocalMatchFile.Load(output, LocalMatchFile.List(output).Single(), out var actual);
        Require(actual == expected, "Recorded file differs");
        GD.Print("PROJECTILE_PAIR " + JsonSerializer.Serialize(new
        {
            seat = _seat, frames = _record.Total, events = _events, removals = _removals, pictures = _pictures,
            nkmr = actual, states = Convert.ToHexString(_states.GetHashAndReset()),
            eventDigest = Convert.ToHexString(_eventBytes.GetHashAndReset()), rounds = _rounds
        }));
        OS.DelayMsec(250);
    }

    private byte[] Barrier() => RoomManifest.Barrier(_manifest, _match.State, _session.ConfirmedState);

    private void Open()
    {
        _round++;
        if (_round == 1) _match.StartMatch(); else _match.StartNextRound();
        _last = _movie.Rounds[_round-1].Frames.Length-1;
        _sequence = _requested = _copied = _verified = _original = _sentSeal = _receivedSeal = 0;
        _record.BeginRound(_round, []);
        _check.BeginRound(_round, []);
        _session = _match.CurrentRound!.StartRollback(_seat, Delay, Window);
        _session.Confirmed += Commit;
        _link.OpenRound(new(DuelOp.Open, _round, Digest: Barrier()), _session);
    }

    private void Commit(RollbackConfirmation c)
    {
        Require(ReferenceEquals(c.Step.State, _latest.StateAfter) && _match.IsFrameSyncIntact, "Publication mismatch");
        _check.Observe(_latest, c.Input, _match.State, c.Step.Input);
        _record.Observe(_latest, c.Input, _match.State, c.Step.Input);
        _states.AppendData(BattleCheckpoint.Write(c.Step.State));
        _eventBytes.AppendData(JsonSerializer.SerializeToUtf8Bytes(c.Step.Events));
        _clock.Observe(_latest);
        _events += c.Step.Events.Count;
        _removals += c.Step.ProjectileRemovals?.Count ?? 0;
        _pictures += _clock.Poses.Count;
        Require(_clock.Poses.All(p => !c.Step.State.Projectiles.Any(q => p.Cue.ProjectileId == q.ProjectileId)),
            "Retired entity returned");
        _link.Send(new(DuelOp.Hash, _round, c.Frame, c.Hash));
    }

    private void TrySeal()
    {
        if (!_playing || !_session.ConfirmedState.Round.IsFinished ||
            _session.VerifiedFrame != _session.ConfirmedFrame || _link.ReliableHashFrame != _session.ConfirmedFrame)
            return;
        Require(_session.ConfirmedFrame == _last && _check.RemainingInRound == 0 && _original != 0, "Early Seal");
        _playing = false;
        _link.Send(new(DuelOp.Seal, _round, Digest: Barrier()));
    }

    private bool Receive(DuelPacket p)
    {
        switch (p.Op)
        {
            case DuelOp.Hello when _round == 0:
                Require(p == DuelPacket.Hello(1-_seat, 0, 0, Delay, Window, DuelTransport.Redundant), "Peer settings");
                _link.Send(new(DuelOp.Manifest, Digest: _manifest));
                break;
            case DuelOp.Manifest when _round == 0:
                Require(_manifest.AsSpan().SequenceEqual(p.Digest), "Fixture mismatch");
                Open();
                break;
            case DuelOp.Open when p.Round == _round:
                Require(Barrier().AsSpan().SequenceEqual(p.Digest), "Opening mismatch");
                _due = Time.GetTicksUsec() + 200_000;
                _playing = true;
                break;
            case DuelOp.Input when p.Round == _round:
                _pending.Add(new(p.Frame, (InputBits)p.Value));
                break;
            case DuelOp.Hash when p.Round == _round && _playing:
                Require(_session.ReceiveHash(p.Frame, p.Value), _session.Error ?? "Hash mismatch");
                if (_session.VerifiedFrame == _last && _link.ReliableHashFrame < _last && _verified == 0)
                    _verified = ++_sequence;
                TrySeal();
                break;
            case DuelOp.Seal when p.Round == _round && _sentSeal != 0:
                Require(Barrier().AsSpan().SequenceEqual(p.Digest), "Seal mismatch");
                _rounds.Add(new { last = _last, hash = RollbackCheckpoint.ComputeHash(_session.ConfirmedState).ToString("X16"),
                    request = _requested, copy = _copied, verified = _verified, original = _original,
                    sent = _sentSeal, received = _receivedSeal, replayed = _session.ReplayedFrames });
                _pending.Clear();
                if (_round == 2) _done = true; else Open();
                break;
            default: throw new InvalidDataException($"Unexpected {p.Op} in R{_round}");
        }
        return !_done;
    }

    private void Trace(bool outgoing, int channel, DuelPacket p)
    {
        int n = ++_sequence;
        if (_round == 0 || p.Round != _round) return;
        if (p.Op == DuelOp.Seal)
        {
            Require(channel == DuelChannels.Control, "Seal channel");
            if (outgoing) _sentSeal = n; else _receivedSeal = n;
        }
        if (p.Frame != _last) return;
        if (p.Op is DuelOp.HashRequest or DuelOp.HashCopy)
            Require(channel == DuelChannels.Inputs, "Recovery channel");
        if (outgoing && p.Op == DuelOp.HashRequest && _requested == 0) _requested = n;
        if (!outgoing && p.Op == DuelOp.HashCopy && _copied == 0) _copied = n;
        if (!outgoing && p.Op == DuelOp.Hash && channel == DuelChannels.Control) _original = n;
    }
}
