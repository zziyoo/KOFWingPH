using System.Diagnostics;
using System.Runtime.InteropServices;
using Godot;
using NewKOF.BattleCore;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Simulation;
using NewKOF.Game;

namespace NewKOF.Netplay;

public sealed partial class FriendRoom : Node
{
    private enum Phase { Setup, Connecting, Hello, Checking, Lobby, Opening, Playing, Sealing, Complete, Failed }
    private Phase _phase;
    private FriendLink? _link;
    private DuelPacket _local;
    private byte[] _manifest = [];
    private bool _localReady, _peerReady;
    private int _round, _matchNumber = 1, _matches = 1;
    private DuelTransport _transport;
    private bool _witness;
    private readonly List<RemoteSample> _pending = new(32);
    private BattleScene _scene = null!;
    private GameHud _hud = null!;
    private GameAudio _audio = null!;
    private RollbackSession _session = null!;
    private InputBuffer _input = null!;
    private KeyboardInputMap? _keys;
    private double _ticks, _startAt, _deadline, _quitAt, _readyAt;
    private bool _captureHeld;
    private int _lastVerified = -1;
    private static double Now => Time.GetTicksUsec() / 1_000_000d;
    private int Seat => _local.Seat;
    private MatchState Match => _scene.CurrentMatchState;
    private readonly string[] _args = OS.GetCmdlineUserArgs();
    private string? Arg(string name) => _args.FirstOrDefault(a => a.StartsWith(name + "=", StringComparison.Ordinal))?[(name.Length + 1)..];
    private bool Demo { get; set; }
    private string? Fault { get; set; }

    private sealed record MenuEntry(int Delay, int Window, DuelTransport Transport, bool Probe);
    private static MenuEntry? _pendingMenu;
    private static bool? _pendingReturn;
    private MenuEntry? _menuEntry;
    internal static bool CanOpenFromMenu
    {
        get
        {
            if (ResourcePolicy.Tournament) return false;
            string[] args = OS.GetCmdlineUserArgs();
            if (args.All(a => a == "--no-mods")) return true;
            // A precise headless scene-transition probe has no socket permission.
            return DisplayServer.GetName() == "headless" && args.Contains("--ui-net-menu-probe") &&
                args.All(a => a is "--ui-net-menu-probe" or "--ui-flow-audit" or "--ui-menu-audit" or "--no-mods" ||
                    a.StartsWith("--ui-key=", StringComparison.Ordinal) || a.StartsWith("--ui-quit-frame=", StringComparison.Ordinal));
        }
    }
    internal static bool OpenFromMenu(SceneTree tree, int delay, int window, bool redundant)
    {
        if (!CanOpenFromMenu || _pendingMenu is not null || delay is < 0 or > 8 || window is < 1 or > 24)
            return false;
        _pendingMenu = new(delay, window, redundant ? DuelTransport.Redundant : DuelTransport.Reliable,
            OS.GetCmdlineUserArgs().Contains("--ui-net-menu-probe"));
        if (tree.ChangeSceneToFile("res://scenes/FriendRoom.tscn") == Error.Ok) return true;
        _pendingMenu = null;
        return false;
    }
    internal static bool? TakeReturn()
    {
        bool? result = _pendingReturn;
        _pendingReturn = null;
        return result;
    }

    public override void _Ready()
    {
        // Direct scene launches must not bypass the official-only event entry.
        if (ResourcePolicy.Tournament)
        {
            GD.PrintErr("[Resources] tournament: friend rooms are disabled; refusing startup");
            ProcessMode = ProcessModeEnum.Disabled;
            GetTree().Quit(2);
            return;
        }
        GD.Print("[LAN] official duel roster only; external packs are not mounted");
        _menuEntry = _pendingMenu;
        _pendingMenu = null;
        Demo = _menuEntry is null && _args.Contains("--net-auto");
        BuildRoom();
        try
        {
            if (_menuEntry is not null)
            {
                if (!CanOpenFromMenu) throw new ArgumentException("Unsupported menu launch.");
                LoadSettings();
                _delay.Value = _menuEntry.Delay;
                _window.Value = _menuEntry.Window;
                _transport = _menuEntry.Transport;
                SetupStatus();
                GD.Print($"[NetMenu] entered delay={_delay.Value:0} window={_window.Value:0} transport={_transport}");
                if (_menuEntry.Probe) CallDeferred(nameof(Leave));
                return;
            }
            if (_args.Any(a => a != "--netplay" && !a.StartsWith("--net-", StringComparison.Ordinal)))
                throw new ArgumentException("Offline and research overrides are disabled in friend rooms.");
            LoadSettings();
            SetupStatus();
            if (Arg("--net-role") is { } role)
                ConnectRoom(role switch { "host" => 0, "join" => 1, _ => throw new ArgumentException("Invalid role.") });
        }
        catch (Exception ex) { Fail(ex); }
    }

    private void ConnectRoom(int seat)
    {
        if (_phase != Phase.Setup || _menuEntry?.Probe == true) return;
        try
        {
            _local = DuelPacket.Hello(seat, _form.Selected, _arena.Selected, (int)_delay.Value, (int)_window.Value, _transport);
            Fault = Demo && seat == 1 ? Arg("--net-fault") : null;
            _link = new FriendLink(seat == 0, _ip.Text.Trim(), (int)_port.Value, _transport);
            _phase = Phase.Connecting;
            _deadline = Seat == 0 && !Demo ? double.PositiveInfinity : Now + 60;
            GetWindow().Title = $"NewKOF   /   LAN   /   P{seat + 1}";
            _options.Visible = false;
            _status.Text = seat == 0 ? $"房间已创建    {_ip.Text}   ·   {_port.Value}    等待好友加入" : "正在连接房主…";
            GD.Print($"[LAN] bound seat={seat} address={_ip.Text} port={_port.Value}");
            BeginReport();
        }
        catch (Exception ex)
        {
            if (_link == null && !Demo) _status.Text = ex.Message;
            else Fail(ex);
        }
    }

    public override void _Input(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode == Key.Escape) { Leave(); return; }
            if (key.Keycode == Key.Enter && _phase == Phase.Lobby) { ReadyUp(); return; }
            if (key.Keycode == Key.R && _phase is Phase.Failed or Phase.Complete)
            {
                _pendingMenu = _menuEntry;
                if (GetTree().ReloadCurrentScene() != Error.Ok) _pendingMenu = null;
                return;
            }
        }
        if (_phase == Phase.Playing && Now >= _startAt) HandleRoomInput(input);
    }

    public override void _Notification(int what)
    {
        if (!_keyProbe && what == NotificationApplicationFocusOut) _keys?.ReleaseAll();
    }

    public override void _Process(double delta)
    {
        if (_phase is Phase.Failed or Phase.Complete)
        {
            // Last tick must remain subscribed through its own FramePostDraw.
            // Final file serialization is post-match, never inside Poll/Seal.
            if (_phase == Phase.Complete && _batches != null)
            {
                try { FinishReport(); }
                catch (Exception ex) { Fail(ex); return; }
            }
            // Keep servicing ENet while the result is visible so a lost final Seal can be resent.
            if (_phase == Phase.Complete && _link != null)
            {
                try { _link.Poll(() => { }, _ => true); _link.Flush(); }
                catch (IOException) { _link.Dispose(); _link = null; }
                catch (InvalidDataException) { _link.Dispose(); _link = null; }
            }
            CaptureMovie();
            if (Demo && Now >= _quitAt) GetTree().Quit(_phase == Phase.Failed ? 2 : 0);
            return;
        }
        if (_link == null) return;
        try
        {
            long updateStart = Stopwatch.GetTimestamp();
            bool live = _phase == Phase.Sealing || (_phase == Phase.Playing && Now >= _startAt);
            BeginTick(updateStart);
            _link.Poll(() =>
            {
                if (_phase != Phase.Connecting) throw new InvalidDataException("Room is already occupied.");
                _phase = Phase.Hello;
                _deadline = Now + 15;
                _link.Send(Fault == "version" ? _local with { Frame = 0 } : _local);
                _link.Flush(); // put Hello on the wire before either side starts loading and warming up
            }, packet =>
            {
                Receive(packet);
                // Finish the result before processing a possible same-poll disconnect.
                return _phase != Phase.Complete;
            });
            FlushInputs();
            if (_phase == Phase.Lobby && Demo && Now >= _readyAt) ReadyUp();
            if (_phase == Phase.Failed) return;
            // The scheduled start can fall inside Poll. Include the first advance
            // even in that case, without tracing the entire ready countdown.
            // Use one clock read for tracing and simulation so F0 cannot escape the trace.
            bool canPlay = _phase == Phase.Playing && Now >= _startAt;
            if (_trace != null && _tick == null && canPlay)
                BeginTick(updateStart, crossingStart: true);
            _tick?.Polled();
            if (canPlay) UpdateFight(delta);
            if (_link == null) return;
            _tick?.BeforeFlush();
            _link.Flush();
            EndTick();
            if (_out != null && (live || _tick != null || (_phase == Phase.Playing && Now >= _startAt)))
                _updates.Add(Elapsed(updateStart));
            if (_phase == Phase.Complete) return;
            if (Now > _deadline) throw new TimeoutException("Peer timeout. Ended without resuming stale input.");
            UpdateReport();
            CaptureMovie();
        }
        catch (Exception ex) { Fail(ex); }
    }

    private void Receive(DuelPacket packet)
    {
        if (packet.Op is not (DuelOp.Input or DuelOp.Hash)) FlushInputs();
        if (packet.Op == DuelOp.Leave) throw new IOException("Peer left the room.");
        if (packet.Round != 0 && packet.Round != _round) throw new InvalidDataException("Wrong round.");
        switch (packet.Op)
        {
            case DuelOp.Hello when _phase == Phase.Hello:
                if (packet.Seat == Seat || packet.Delay != _local.Delay || packet.Window != _local.Window ||
                    packet.Transport != _transport)
                    throw new InvalidDataException("Incompatible seat, delay, window or transport.");
                PrepareMatch(Seat == 0 ? _local : packet, Seat == 0 ? packet : _local);
                _phase = Phase.Checking;
                // Local loading and JIT warm-up are outside the peer's response budget.
                _deadline = Now + 30;
                _link!.Send(new(DuelOp.Manifest, Digest: Fault == "manifest" ? new byte[32] : _manifest));
                break;
            case DuelOp.Manifest when _phase == Phase.Checking:
                CheckDigest(packet, _manifest);
                _phase = Phase.Lobby;
                _deadline = Now + 120;
                _ready.Visible = true;
                _readyAt = Now + 0.65;
                LobbyStatus();
                CaptureRoom("ready");
                break;
            case DuelOp.Ready when _phase == Phase.Lobby && !_peerReady:
                _peerReady = true;
                LobbyStatus();
                if (_localReady) OpenRound();
                break;
            case DuelOp.Open when _phase == Phase.Opening:
                CheckDigest(packet, Barrier());
                _phase = Phase.Playing;
                _startAt = Now + 0.85;
                _deadline = Now + 10;
                _hud.ShowBanner($"ROUND  {Match.RoundNumber}");
                _audio.Round();
                break;
            case DuelOp.Input when _phase is Phase.Playing or Phase.Sealing:
                _pending.Add(new RemoteSample(packet.Frame, (InputBits)packet.Value));
                break;
            case DuelOp.Hash when _phase == Phase.Playing:
                if (!_session.ReceiveHash(packet.Frame, packet.Value)) throw SyncError();
                TrySeal();
                break;
            case DuelOp.Seal when _phase == Phase.Sealing:
                long sealStart = Stopwatch.GetTimestamp();
                CheckDigest(packet, Barrier());
                _tick?.CheckBarrier(Elapsed(sealStart));
                if (_out != null) RecordRound();
                long transition = Stopwatch.GetTimestamp();
                if (Match.Phase == MatchPhase.MatchFinished && _matchNumber < _matches)
                {
                    _matchNumber++;
                    _scene.RestartManagedMatch();
                    OpenRound();
                }
                else if (Match.Phase == MatchPhase.MatchFinished)
                {
                    _phase = Phase.Complete;
                    _quitAt = Now + 2;
                    _hud.ShowBanner(Match.P1Wins == Match.P2Wins ? "DRAW" : Match.P1Wins > Match.P2Wins ? "P1  WINS" : "P2  WINS",
                        $"{Match.P1Wins}    –    {Match.P2Wins}      ·      R  新房间      ESC  退出");
                    ShowNetwork("全帧校验通过");
                }
                else
                {
                    _scene.StartNextManagedRound();
                    OpenRound();
                }
                _tick?.Transition(Elapsed(transition));
                break;
            default: throw new InvalidDataException($"Unexpected {packet.Op} during {_phase}.");
        }
    }

    private void PrepareMatch(DuelPacket host, DuelPacket guest)
    {
        var db = RosterDatabase.Load();
        var p1 = RoomManifest.Select(db, host.Form);
        var p2 = RoomManifest.Select(db, guest.Form);
        var stage = StageRuntime.Load(RoomManifest.StagePath(host.Arena));
        BattleScene.InjectedCatalog = db.Catalog;
        _scene = GD.Load<PackedScene>("res://scenes/Battle.tscn").Instantiate<BattleScene>();
        AddChild(_scene);
        _scene.SetProcess(false);
        _scene.SetProcessInput(false);
        _scene.StartManagedDuel(p1.FighterId, p2.FighterId, stage, false, MatchRules.CreateDefault());
        _scene.SetSeatTint(1, new Color(0.74f, 0.92f, 1));
        _manifest = RoomManifest.Create(_scene, p1, p2, host.Arena, host.Delay, host.Window, _transport, _matches);
        WarmUp();
        _audio = new GameAudio();
        AddChild(_audio);
        _audio.Initialize();
        _scene.EffectSound = _audio.Sfx;
        _hud = new GameHud(db, _font, _bold, _bold) { Visible = false };
        _layer.AddChild(_hud);
        _hud.BindFighters(p1, p2);
        _selection.Text = $"P1    {p1.LocalSubtitle}      /      P2    {p2.LocalSubtitle}\n{stage.DisplayName}   ·   99 秒    先胜两局   ·   延迟 {host.Delay} 帧   ·   回滚上限 {host.Window} 帧";
        GD.Print($"[LAN] manifest={Convert.ToHexString(_manifest)} p1={p1.Mode} p2={p2.Mode} stage={stage.StageId}");
    }

    private void ReadyUp()
    {
        if (_phase != Phase.Lobby || _localReady) return;
        try
        {
            _localReady = true;
            _ready.Visible = false;
            _link!.Send(new(DuelOp.Ready));
            LobbyStatus();
            if (_peerReady) OpenRound();
        }
        catch (Exception ex) { Fail(ex); }
    }

    private byte[] Barrier() => RoomManifest.Barrier(_manifest, Match, _scene.CurrentBattleState!);

    private static void CheckDigest(DuelPacket packet, byte[] expected)
    {
        if (!expected.AsSpan().SequenceEqual(packet.Digest))
            throw new InvalidDataException($"{packet.Op} mismatch. Check builds, data, rules and settings.");
    }

    private void OpenRound()
    {
        _round++; // monotonic across automated rematches, never reuse the previous match's input
        _phase = Phase.Opening;
        _deadline = Now + 12;
        _lobby.Visible = false;
        _panel.Visible = _hud.Visible = true;
        _ticks = 0;
        _captureHeld = true;
        _lastVerified = -1;
        _input = new InputBuffer();
        _keys = new KeyboardInputMap(_input);
        _session = _scene.StartNetworkRound(Seat, _local.Delay, _local.Window, _witness);
        BeginFeedback();
        _session.Confirmed += Commit;
        if (_trace != null) _session.ConfirmationMeasured += _trace.Commit;
        if (_out != null)
        {
            _session.Replayed += RecordReplay;
            _session.ReplayedBatch += RecordBatch;
            _session.HashMeasured += _hashMs.Add;
            if (_trace != null) _session.HashMeasured += _trace.Hash;
        }
        _hud.UpdateDuel(Match, _scene.CurrentBattleState);
        _scene.CenterNetworkCamera();
        _link!.OpenRound(new(DuelOp.Open, _round, Digest: Barrier()), _session);
        ShowNetwork("等待对方");
    }

    private void FlushInputs()
    {
        if (_pending.Count == 0) return;
        var before = _session.CurrentState;
        int count = _session.RollbackCount;
        long start = Stopwatch.GetTimestamp();
        if (!_session.ReceiveInputs(CollectionsMarshal.AsSpan(_pending))) throw SyncError();
        _pending.Clear();
        if (_out != null && count != _session.RollbackCount)
            RecordCorrection(before, _session.CurrentState, Elapsed(start));
        TrySeal();
    }

    private void UpdateFight(double delta)
    {
        if (_captureHeld)
        {
            _captureHeld = false;
            if (!Demo) _keys!.CaptureHeldDevices();
            _hud.HideBanner();
        }
        ProbeKeyboard(_session.NextFrame);
        TrackWait(_session.IsWaiting);
        if (!_session.CanAdvance)
            _ticks = 0; // paused wall clock. Never skip a simulation frame or consume a pending edge.
        else
            _ticks += delta * BattleCoreInfo.LogicFrameRate;
        for (int n = 0; _ticks >= 1 && n < 6 && _session.CanAdvance; n++)
        {
            int frame = _session.NextFrame;
            if (frame % 30 == 0) _keys!.RefreshDevices();
            int target = frame + _local.Delay;
            ProbeKeyboard(frame);
            long sampleStart = _trace == null ? 0 : Stopwatch.GetTimestamp();
            FrameInput captured = _input.Prepare(frame);
            InputBits bits = Demo && !_keyProbe ? TerryDemo.Input(target, Seat) : captured.Player1;
            ValidateProbeBits(frame, bits);
            SampleFeedback(frame, target, bits);
            long advanceStart = _trace == null ? 0 : Stopwatch.GetTimestamp();
            if (!_session.TryAdvance(bits)) throw SyncError();
            _trace?.Advanced(_round, frame, sampleStart, advanceStart);
            _input.Commit(captured);
            _ticks--;
            var outgoing = new DuelPacket(DuelOp.Input, _round, target, (ushort)bits);
            if (Fault == "bounds" && frame == 35) _link!.SendProbe(outgoing with { Frame = 999999 });
            _link!.Send(outgoing);
            if (Fault == "duplicate") _link.Send(outgoing);
            if (Fault == "kill" && frame == 65)
            {
                GD.Print("[LAN] ready for process termination");
                if (_out != null) File.WriteAllText(Path.Combine(_out, "kill-ready"), "65");
            }
            if (Fault == "leave" && frame == 65) { Leave(); return; }
        }
        if (_session.VerifiedFrame > _lastVerified)
        {
            _deadline = Now + 8;
            _lastVerified = _session.VerifiedFrame;
        }
        long start = Stopwatch.GetTimestamp();
        _scene.DrawNetworkMovement(_session, delta);
        DrawFeedback();
        _hud.UpdateDuel(Match, _scene.CurrentBattleState);
        ShowNetwork(_session.IsWaiting ? "等待输入" : "已连接");
        if (_out != null)
        {
            double ms = Elapsed(start);
            _drawMs.Add(ms);
            _tick?.Scene(ms);
        }
        CaptureFight();
        TrySeal();
    }

    private void Commit(RollbackConfirmation confirmation)
    {
        long start = Stopwatch.GetTimestamp();
        double witnessMs = _scene.CommitNetworkFrame(confirmation, _witness);
        if (_out != null)
        {
            double ms = Elapsed(start) - witnessMs;
            _publishMs.Add(ms);
            _tick?.Published(ms, witnessMs);
            if (_witness) _witnessMs.Add(witnessMs);
            long recordStart = _trace == null ? 0 : Stopwatch.GetTimestamp();
            RecordFrame(confirmation);
            _trace?.Recorded(_round, confirmation.Frame, start, recordStart, _frames!.BaseStream.Position);
        }
        foreach (var e in confirmation.Step.Events)
        {
            switch (e.Type)
            {
                case BattleEventType.Hit or BattleEventType.ProjectileHit or BattleEventType.ThrowDamage:
                    _audio.Hit(); break;
                case BattleEventType.Blocked or BattleEventType.ProjectileBlocked:
                    _audio.Guard(); break;
                case BattleEventType.Knockout or BattleEventType.DoubleKnockout:
                    _audio.Ko(); break;
            }
        }
        ulong hash = confirmation.Hash;
        if (Fault == "hash" && confirmation.Frame == 48) hash ^= 1;
        _trace?.BeforeHashSend();
        _link!.Send(new(DuelOp.Hash, _round, confirmation.Frame, hash));
        _trace?.AfterHashSend();
    }

    private void TrySeal()
    {
        if (_phase != Phase.Playing || !_session.ConfirmedState.Round.IsFinished ||
            _session.ConfirmedFrame != _session.VerifiedFrame ||
            _link!.ReliableHashFrame != _session.ConfirmedFrame) return;
        TrackWait(false);
        _phase = Phase.Sealing;
        _deadline = Now + 8;
        _hud.UpdateDuel(Match, _scene.CurrentBattleState);
        _hud.ShowBanner($"{Match.P1Wins}    –    {Match.P2Wins}");
        _link!.Send(new(DuelOp.Seal, _round, Digest: Barrier()));
    }

    private Exception SyncError() => new InvalidDataException($"R{_round}  {_session.Error}");

    private void Fail(Exception error)
    {
        _phase = Phase.Failed;
        GD.PrintErr("[LAN] stopped " + error.Message);
        _quitAt = Now + 1;
        _lobby.Visible = true;
        _panel.Visible = _options.Visible = _ready.Visible = false;
        if (_hud != null) _hud.Visible = false;
        _selection.Text = "联机已停止    ·    R  新建房间    /    ESC  退出";
        _status.Text = error.Message;
        _status.AddThemeColorOverride("font_color", new Color("#FF907D"));
        GD.Print($"[LAN] stopped {error}");
        _link?.Dispose();
        _audio?.Shutdown();
    }

    private void Leave()
    {
        GD.Print("[LAN] local leave");
        _link?.Dispose();
        _link = null;
        _audio?.Shutdown();
        if (_menuEntry is { } menu)
        {
            _pendingReturn = menu.Probe;
            if (GetTree().ChangeSceneToFile("res://scenes/Game.tscn") != Error.Ok)
            {
                _pendingReturn = null;
                GetTree().Quit(2);
            }
            return;
        }
        GetTree().Quit();
    }

    public override void _ExitTree()
    {
        _link?.Dispose();
        _audio?.Shutdown();
        BattleScene.InjectedCatalog = null;
        CloseReport();
        _process.Dispose();
    }
}
