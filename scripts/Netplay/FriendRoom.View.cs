using Godot;
using NewKOF.BattleCore.Netplay;
using NewKOF.Game;

namespace NewKOF.Netplay;

public sealed partial class FriendRoom
{
    private Font _font = null!, _bold = null!;
    private CanvasLayer _layer = null!;
    private Control _lobby = null!, _options = null!, _panel = null!;
    private Label _status = null!, _selection = null!, _stats = null!;
    private LineEdit _ip = null!;
    private SpinBox _port = null!, _delay = null!, _window = null!;
    private OptionButton _arena = null!, _form = null!;
    private Button _ready = null!;

    private static string RoomText(string zh, string en) => L10n.Chinese ? zh : en;

    private void BuildRoom()
    {
        var family = GD.Load<Font>("res://data/ui/fonts/NotoSansSC-VF.ttf");
        _font = new FontVariation { BaseFont = family, VariationEmbolden = 0.25f,
            VariationOpentype = new Godot.Collections.Dictionary { ["wght"] = 460f } };
        _bold = new FontVariation { BaseFont = family, VariationEmbolden = 0.55f,
            VariationOpentype = new Godot.Collections.Dictionary { ["wght"] = 720f } };
        _layer = new CanvasLayer { Layer = 12 };
        AddChild(_layer);
        _lobby = new Control { Size = new(1280, 720), Theme = new Theme { DefaultFont = _font, DefaultFontSize = 21 } };
        _layer.AddChild(_lobby);
        _lobby.AddChild(new ColorRect { Size = _lobby.Size, Color = GameUi.Ink });
        var portrait = GameUi.Image("res://data/ui/terry-full.png", new Rect2(742, 38, 528, 662), true);
        portrait.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        _lobby.AddChild(portrait);
        _lobby.AddChild(new ColorRect { Position = new(62, 65), Size = new(7, 86), Color = GameUi.Gold });
        Text(_lobby, "NEWKOF    /    FRIEND MATCH", 87, 54, 20, GameUi.Cyan);
        Text(_lobby, RoomText("好友对战", "Friend room"), 84, 88, 44, Colors.White);
        _options = new Control { Position = new(64, 183), Size = new(692, 360) };
        _lobby.AddChild(_options);

        Text(_options, RoomText("本机或房主 IPv4", "Local or host IPv4"), 0, 0);
        Text(_options, RoomText("端口", "Port"), 373, 0);
        _ip = Put(_options, new LineEdit { Text = "127.0.0.1", MaxLength = 15 }, 0, 43, 344);
        _port = Number(373, 43, 1024, 65535, 27863);
        Text(_options, RoomText("我的角色", "My fighter"), 0, 108);
        Text(_options, RoomText("场地  ·  房主选择", "Stage · host chooses"), 373, 108);
        _form = Choice(0, RoomText("特瑞   /   默认", "Terry / Default"), RoomText("特瑞   /   模式 2", "Terry / Mode 2"), RoomText("特瑞   /   RB2", "Terry / RB2"));
        _arena = Choice(373, RoomText("星空擂台", "Galaxy"), RoomText("齿轮工厂", "Gears"));
        Text(_options, RoomText("输入延迟  ·  帧", "Input delay · frames"), 0, 218);
        Text(_options, RoomText("回滚上限  ·  帧", "Rollback limit · frames"), 373, 218);
        _delay = Number(0, 261, 0, 8, 2);
        _window = Number(373, 261, 1, 24, 8);
        var host = Put(_options, new Button { Text = RoomText("创建房间   /   P1", "Host / P1") }, 0, 331, 344);
        var join = Put(_options, new Button { Text = RoomText("加入房间   /   P2", "Join / P2") }, 373, 331, 311);
        host.Pressed += () => ConnectRoom(0);
        join.Pressed += () => ConnectRoom(1);
        _selection = Text(_lobby, "", 65, 229, 23, Colors.White);
        _ready = Put(_lobby, new Button { Text = RoomText("准备   /   ENTER", "Ready / Enter"), Visible = false }, 64, 377, 345);
        _ready.Pressed += ReadyUp;
        foreach (var action in new[] { host, join, _ready })
        {
            action.AddThemeStyleboxOverride("normal", GameUi.PanelStyle(new Color("#192337"),
                action == join ? GameUi.Cyan : GameUi.Gold, 5, 1, 6));
            action.AddThemeStyleboxOverride("hover", GameUi.PanelStyle(new Color("#283857"), GameUi.Text, 5, 2, 6));
        }
        _status = Text(_lobby, RoomText("仅限回环与同一局域网。双方的延迟与回滚上限须一致。", "Loopback or same LAN only. Both peers must use matching settings."), 64, 594, 21, GameUi.Gold);
        _status.Size = new(1145, 64);
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Text(_lobby, RoomText("两端各用本机 P1 键位    ·    WASD 移动    J K 拳    U I 脚    /    ESC 退出", "Each peer uses local P1 bindings · ESC to leave"), 64, 654, 18);
        _panel = new ColorRect { Position = new(0, 675), Size = new(1280, 45), Color = new Color("#080E1EEC"), Visible = false };
        _layer.AddChild(_panel);
        _stats = Text(_panel, "", 0, 0, 19, GameUi.Cyan);
        _stats.Size = new(1280, 45);
        _stats.HorizontalAlignment = HorizontalAlignment.Center;

        OptionButton Choice(float x, params string[] names)
        {
            var button = Put(_options, new OptionButton(), x, 151, x == 0 ? 344 : 311);
            foreach (string name in names) button.AddItem(name);
            button.Selected = 0;
            return button;
        }

        SpinBox Number(float x, float y, int min, int max, int value) =>
            Put(_options, new SpinBox { MinValue = min, MaxValue = max, Value = value, Step = 1 }, x, y, x == 0 ? 344 : 311);
    }

    private Label Text(Control parent, string text, float x, float y, int size = 20, Color? color = null)
    {
        var label = GameUi.Label(text, size, size >= 24 ? _bold : _font, color ?? GameUi.Muted);
        label.Position = new(x, y);
        parent.AddChild(label);
        return label;
    }

    private static T Put<T>(Control parent, T child, float x, float y, float width) where T : Control
    {
        child.Position = new(x, y);
        child.Size = new(width, 51);
        parent.AddChild(child);
        return child;
    }

    private void LoadSettings()
    {
        _transport = Arg("--net-transport") switch
        {
            "reliable" => DuelTransport.Reliable,
            null or "redundant" => DuelTransport.Redundant,
            _ => throw new ArgumentException("Invalid transport.")
        };
        _witness = _args.Contains("--net-witness");
        _matches = Demo ? Read("matches", 1, 1, 50) : 1;
        _ip.Text = Arg("--net-ip") ?? "127.0.0.1";
        _port.Value = Read("port", 27863, 1024, 65535);
        _delay.Value = Read("delay", 2, 0, 8);
        _window.Value = Read("window", 8, 1, 24);
        _form.Selected = Read("form", 0, 0, 2);
        _arena.Selected = Read("arena", 0, 0, 1);
        int Read(string key, int fallback, int min, int max)
        {
            if (Arg("--net-" + key) is not { } value) return fallback;
            if (int.TryParse(value, out int number) && number >= min && number <= max) return number;
            throw new ArgumentException("Invalid " + key);
        }
    }

    private void SetupStatus()
    {
        string transport = _transport == DuelTransport.Redundant ? RoomText("冗余", "Redundant") : RoomText("可靠", "Reliable");
        _status.Text = RoomText($"同一局域网或回环 · 传输：{transport} · 双方设置须一致",
            $"Same LAN or loopback · Transport: {transport} · Both peers must match settings");
    }

    private void LobbyStatus() =>
        _status.Text = $"P{Seat + 1}    {(_localReady ? "已准备" : "等待准备")}     /     对方    {(_peerReady ? "已准备" : "等待准备")}     ·     版本与数据一致";

    private void ShowNetwork(string status)
    {
        _stats.Text = $"P{Seat + 1}   ·   {status}      RTT  {_link!.Rtt:0} ms      延迟  {_local.Delay}F      " +
            $"回滚  {_session.RollbackCount} 次   最近 {_session.LastRollbackLength}F   最长 {_session.MaxRollbackLength}F" +
            $"      核对帧  {_session.VerifiedFrame}      /      ESC 退出";
    }
}
