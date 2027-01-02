using Godot;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    private enum NetworkRow { Load, Round, Delay, Window, Transport, Copy, Launch }
    private NetworkRow _networkRow;
    private NetworkProof? _proof;
    private int _proofRound;
    private string _proofStatus = "empty";
    private int _roomDelay = 2, _roomWindow = 8;
    private bool _roomRedundant = true, _networkPicking;
    private string _clipboardStatus = "";

    private static string NetText(string key) => L10n.T("network." + key);

    private void OpenNetwork()
    {
        _networkRow = NetworkRow.Load;
        _clipboardStatus = "";
        if (ArgString("--ui-net-report") is { } folder) ReadNetworkProof(folder);
        Go(Screen.Network);
    }

    private void ReadNetworkProof(string folder)
    {
        _proof = null;
        _proofRound = 0;
        try
        {
            _proof = NetworkProof.Read(folder);
            _proofStatus = _proof.Match switch { true => "match", false => "mismatch", null => "single" };
        }
        catch (FileNotFoundException) { _proofStatus = "missing"; }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException)
        {
            _proofStatus = "invalid";
        }
        GD.Print($"[NetReport] status={_proofStatus} rounds={_proof?.Count} p1={_proof?.P1?.Confirmed} p2={_proof?.P2?.Confirmed}");
    }

    private void PickNetworkProof()
    {
        var picker = new FileDialog
        {
            Title = NetText("folder"),
            Access = FileDialog.AccessEnum.Filesystem,
            FileMode = FileDialog.FileModeEnum.OpenDir,
            CurrentDir = ProjectSettings.GlobalizePath("user://"),
            Exclusive = true,
            FolderCreationEnabled = false,
        };
        _menu.ReleaseAll();
        AddChild(picker);
        picker.DirSelected += folder =>
        {
            ReadNetworkProof(folder);
            Rebuild();
        };
        picker.VisibilityChanged += () =>
        {
            if (picker.Visible) return;
            _networkPicking = false;
            _menu.ReleaseAll();
            _screenEpoch++;
            picker.QueueFree();
        };
        picker.PopupCentered(new Vector2I(880, 540));
    }

    private void HandleNetworkInput(MenuInput input)
    {
        if (_networkPicking) return;
        if (input.Command is MenuCommand.Back or MenuCommand.Pause)
        {
            _audio.Back();
            Go(Screen.MainMenu);
            return;
        }
        bool confirm = input.Command == MenuCommand.Confirm;
        int step = input.Command is MenuCommand.Up or MenuCommand.Left ? -1 : 1;
        _clipboardStatus = "";
        if (input.Command is MenuCommand.Up or MenuCommand.Down)
        {
            int count = (int)NetworkRow.Launch + 1;
            do _networkRow = (NetworkRow)(((int)_networkRow + step + count) % count);
            while (_networkRow == NetworkRow.Round && _proof is not { Count: > 1 } ||
                _networkRow == NetworkRow.Launch && !Netplay.FriendRoom.CanOpenFromMenu);
        }
        else if (confirm || input.Command is MenuCommand.Left or MenuCommand.Right)
        {
            switch (_networkRow)
            {
                case NetworkRow.Load when confirm:
                    _audio.Confirm();
                    _networkPicking = true;
                    // ReleaseAll clears the menu buffer being iterated by DispatchMenu.
                    Callable.From(PickNetworkProof).CallDeferred();
                    return;
                case NetworkRow.Round when _proof is not null:
                    _proofRound = (_proofRound + step + _proof.Count) % _proof.Count;
                    break;
                case NetworkRow.Delay: _roomDelay = (_roomDelay + step + 9) % 9; break;
                case NetworkRow.Window: _roomWindow = (_roomWindow + step + 23) % 24 + 1; break;
                case NetworkRow.Transport: _roomRedundant = !_roomRedundant; break;
                case NetworkRow.Launch when confirm:
                    if (!Netplay.FriendRoom.CanOpenFromMenu) return;
                    _audio.Confirm();
                    _networkPicking = true;
                    Callable.From(() =>
                    {
                        if (!Netplay.FriendRoom.OpenFromMenu(GetTree(), _roomDelay, _roomWindow, _roomRedundant))
                        {
                            _networkPicking = false;
                            _clipboardStatus = "launchFailed";
                            Rebuild();
                        }
                    }).CallDeferred();
                    return;
                case NetworkRow.Copy when confirm:
                    if (DisplayServer.HasFeature(DisplayServer.Feature.Clipboard))
                    {
                        DisplayServer.ClipboardSet(NetworkProof.RoomArguments(_roomDelay, _roomWindow, _roomRedundant));
                        _clipboardStatus = "copied";
                    }
                    else _clipboardStatus = "noClipboard";
                    break;
                default: return;
            }
        }
        else return;
        if (confirm) _audio.Confirm();
        else _audio.Move();
        Rebuild();
    }

    private void BuildNetwork()
    {
        _backdrop.Dimmed = true;
        _backdrop.Art = LoadTex("res://data/ui/wing/title-galaxy.png");
        _backdrop.ShowGrid = false;
        _backdrop.ArtOpacity = 0.45f;
        AddLabel(_ui, L10n.T("menu.network"), new(62, 30), new(600, 65), 43, _extra);
        AddLabel(_ui, NetText("offline"), new(590, 42), new(626, 44), 19, _bold,
            GameUi.Gold, HorizontalAlignment.Right);
        _ui.AddChild(new ColorRect { Position = new(66, 104), Size = new(1150, 3), Color = GameUi.Accent });

        Panel source = AddPanel(new(64, 132, 394, 192));
        AddLabel(source, NetText("source"), new(23, 9), new(350, 38), 18, _bold, GameUi.Cyan);
        Row(source, NetworkRow.Load, "load", 51, "›");
        Row(source, NetworkRow.Round, "round", 99, _proof is null ? "—" : $"{_proofRound + 1} / {_proof.Count}");
        AddLabel(source, "p1/report.json   ·   p2/report.json", new(24, 145), new(350, 34), 15, _regular, GameUi.Muted);

        Panel room = AddPanel(new(64, 340, 394, 292));
        AddLabel(room, NetText("room"), new(23, 10), new(350, 38), 18, _bold, GameUi.Cyan);
        Row(room, NetworkRow.Delay, "delay", 43, $"{_roomDelay} F");
        Row(room, NetworkRow.Window, "window", 85, $"{_roomWindow} F");
        Row(room, NetworkRow.Transport, "transport", 127, NetText(_roomRedundant ? "redundant" : "reliable"));
        Row(room, NetworkRow.Copy, "copy", 169, "›");
        Row(room, NetworkRow.Launch, "launch", 211, "›");
        AddLabel(room, NetText(_clipboardStatus == "" ? "roomHelp" : _clipboardStatus),
            new(23, 255), new(350, 34), 15, _regular, _clipboardStatus == "" ? GameUi.Muted : GameUi.Gold);

        Panel data = AddPanel(new(474, 132, 742, 500));
        AddLabel(data, NetText("history"), new(23, 10), new(310, 40), 22, _extra);
        bool warning = _proofStatus is "invalid" or "missing" or "mismatch";
        AddLabel(data, NetText(_proofStatus), new(294, 10), new(423, 40), 17, _bold,
            warning ? Color.FromHtml("#FF857A") : GameUi.Gold, HorizontalAlignment.Right);
        string[] metrics = { "protocol", "transport", "delayWindow", "rtt", "confirmed",
            "verified", "rollbacks", "max", "replayed", "hash" };
        for (int i = 0; i < metrics.Length; i++)
        {
            int y = 94 + i * 36;
            if (i % 2 == 0)
                data.AddChild(new ColorRect { Position = new(12, y), Size = new(718, 36),
                    Color = new Color(1, 1, 1, 0.045f) });
            AddLabel(data, NetText(metrics[i]), new(24, y), new(277, 36), 17, _regular, GameUi.Muted);
        }
        Column(0, _proof?.P1, GameUi.Cyan);
        Column(1, _proof?.P2, GameUi.Gold);
        AddLabel(data, NetText(_proof is null ? "folder" : "scope"), new(24, 457),
            new(696, 32), 15, _regular, GameUi.Muted);
        AddLabel(_ui, NetText("help"), new(65, 648), new(1150, 40), 17, _regular, GameUi.Text);

        void Row(Panel panel, NetworkRow row, string key, int y, string value)
        {
            bool selected = row == _networkRow;
            if (selected)
            {
                panel.AddChild(new ColorRect { Position = new(10, y), Size = new(374, 40),
                    Color = new Color(1, 0.78f, 0.24f, 0.11f) });
                panel.AddChild(new ColorRect { Position = new(10, y), Size = new(4, 40), Color = GameUi.Gold });
            }
            bool dim = row == NetworkRow.Round && _proof is not { Count: > 1 } ||
                row == NetworkRow.Launch && !Netplay.FriendRoom.CanOpenFromMenu;
            Color color = selected ? GameUi.Gold : dim ? GameUi.Muted : GameUi.Text;
            AddLabel(panel, NetText(key), new(24, y), new(220, 44), 19, _bold, color);
            bool adjust = row is not (NetworkRow.Load or NetworkRow.Copy or NetworkRow.Launch);
            if (adjust && !dim) value = $"‹  {value}  ›";
            AddLabel(panel, value, new(214, y), new(154, 44), 18, _bold, color, HorizontalAlignment.Right);
            if (dim) return;
            var target = MoveRect(panel, 10, y, 374, 40, "00000000");
            target.MouseFilter = MouseFilterEnum.Stop;
            target.MouseDefaultCursorShape = CursorShape.PointingHand;
            target.GuiInput += e =>
            {
                if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click) return;
                target.AcceptEvent();
                _networkRow = row;
                var command = !adjust ? MenuCommand.Confirm :
                    click.Position.X < 290 ? MenuCommand.Left : MenuCommand.Right;
                HandleNetworkInput(new MenuInput(command, -1));
            };
        }

        void Column(int seat, NetworkProof.Peer? peer, Color color)
        {
            int x = 289 + 218 * seat;
            AddLabel(data, $"P{seat + 1}", new(x, 53), new(210, 36), 21, _extra, color, HorizontalAlignment.Center);
            var round = peer?.Rounds.ElementAtOrDefault(_proofRound);
            string?[] values = {
                peer is null ? null : $"{peer.Wire?.ToString() ?? "—"}   /   {peer.Snapshot?.ToString() ?? "—"}",
                peer is null ? null : NetText(peer.Transport == "Redundant" ? "redundant" : "reliable"),
                peer is null ? null : $"{peer.Delay} F   /   {peer.Window} F",
                peer?.MeanRtt is null ? null : $"{peer.MeanRtt:0.0}   /   {peer.P95Rtt:0.0}",
                peer?.Confirmed.ToString(), round?.Verified.ToString(), round?.Rollbacks.ToString(),
                round is null ? null : $"{round.Longest} F", round?.Replayed.ToString(), round?.Hash,
            };
            for (int i = 0; i < values.Length; i++)
                AddLabel(data, values[i] ?? "—", new(x, 94 + i * 36), new(210, 36), i == 9 ? 15 : 17,
                    _bold, values[i] is null ? GameUi.Muted : GameUi.Text, HorizontalAlignment.Center);
        }
    }
}
