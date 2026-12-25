// Run from the project root:
// dotnet build NewKOF.csproj -p:NewKofDebugBoxAcceptance=true
// godot --headless --path . res://tests/GodotHudAcceptance/DebugBoxToggleProbe.tscn
// The Draw signal adds a visible command while enabled, then detects the
// real Godot redraw notification that replaces the cached commands on off.
using Godot;
using NewKOF;

public partial class DebugBoxToggleProbe : Node
{
    private int _draws;
    private bool _lastEnabled;
    private async Task Frames()
    {
        for (int i = 0; i < 4; ++i)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        var drawer = new DebugBoxDrawer();
        drawer.Draw += () =>
        {
            _draws++;
            _lastEnabled = drawer.Enabled;
            // A real queued CanvasItem draw command, to exercise cached draw invalidation.
            if (drawer.Enabled)
                drawer.DrawRect(new Rect2(10, 10, 50, 50), Colors.Green);
        };
        AddChild(drawer);
        await Frames();
        if (_draws == 0) { GD.PrintErr("FAIL: Godot did not issue initial Draw."); GetTree().Quit(2); return; }
        int initial = _draws;
        drawer.Enabled = false;
        drawer.Refresh();
        await Frames();
        if (_draws != initial + 1 || _lastEnabled)
        { GD.PrintErr($"FAIL: disabling did not invalidate old draw: initial={initial} after={_draws} enabledAtDraw={_lastEnabled}"); GetTree().Quit(1); return; }
        int cleared = _draws;
        drawer.Refresh();
        await Frames();
        if (_draws != cleared) { GD.PrintErr("FAIL: unnecessary redraw while disabled."); GetTree().Quit(1); return; }
        drawer.Enabled = true;
        drawer.Refresh();
        await Frames();
        if (_draws != cleared + 1 || !_lastEnabled) { GD.PrintErr("FAIL: reenable did not redraw."); GetTree().Quit(1); return; }
        // BattleScene can also assign Enabled directly (opening/transition paths).
        int beforePauseToggle = _draws;
        GetTree().Paused = true;
        drawer.Enabled = false;
        await Frames();
        if (_draws != beforePauseToggle + 1 || _lastEnabled)
        { GD.PrintErr("FAIL: direct disabled assignment did not clear while paused."); GetTree().Quit(1); return; }
        int afterPauseToggle = _draws;
        drawer.Enabled = false;
        await Frames();
        if (_draws != afterPauseToggle) { GD.PrintErr("FAIL: same-value off assignment redrew."); GetTree().Quit(1); return; }
        GetTree().Paused = false;
        drawer.Enabled = true;
        await Frames();
        if (_draws != afterPauseToggle + 1 || !_lastEnabled)
        { GD.PrintErr("FAIL: direct enable did not redraw."); GetTree().Quit(1); return; }
        GD.Print("PASS: enable, disable invalidation, no off-state redraw, reenable, paused direct toggle, same value, direct reenable");
        GetTree().Quit();
    }
}
