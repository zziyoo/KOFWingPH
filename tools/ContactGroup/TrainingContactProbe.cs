using System.Text.Json.Nodes;
using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Training;

namespace NewKOF.Game;

// Run at 1280x720 with Probe.targets. Optional --training-shots=/absolute/path saves the meter crops.
public partial class TrainingContactProbe : Node
{
    private readonly TrainingStripLayout _layout = new(1);
    private readonly List<string> _errors = new();
    private TrainingFrameMeter _meter = null!;
    private string? _shots;

    public override async void _Ready()
    {
        try
        {
            _shots = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--training-shots="))?.Split('=', 2)[1];
            if (_shots != null) System.IO.Directory.CreateDirectory(_shots);
            foreach (var language in new[] { "en", "zh_CN" })
            {
                GameSettings.Current.Language = language;
                Font font = L10n.Chinese
                    ? GameRoot.Variation(GD.Load<Font>("res://data/ui/fonts/NotoSansSC-VF.ttf"), 650)
                    : GD.Load<Font>("res://data/ui/fonts/OpenSans-Bold.ttf");
                _meter = new TrainingFrameMeter(font);
                AddChild(_meter);
                await Check(2, 0, false);
                foreach (int group in new[] { 0, 7 })
                {
                    await Check(3, group, false);
                    await Check(3, group, true);
                }
                _meter.Free();
            }
            if (_errors.Count != 0) throw new InvalidOperationException(string.Join("\n", _errors));
            GD.Print($"TRAINING_CONTACT_PASS display={DisplayServer.GetName()} renderer={RenderingServer.GetCurrentRenderingMethod()}");
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PushError("TRAINING_CONTACT_FAIL " + e);
            GetTree().Quit(1);
        }
    }

    private async Task Check(int version, int group, bool miss)
    {
        string name = $"{L10n.Language}-v{version}-g{group}-{(miss ? "miss" : "hit")}";
        string file = version == 2 ? "ContactGroupExample" : "SegmentedStrike";
        var doc = JsonNode.Parse(Godot.FileAccess.GetFileAsString($"res://docs/examples/{file}.fighter.json"))!;
        var attacks = doc["moves"]![0]!["attacks"]!.AsArray();
        if (group != 0)
            foreach (var box in attacks) box!["contactGroup"] = group;
        if (miss) attacks[1]!["offsetForward"]!["numerator"] = 150;

        var fighter = FighterDataLoader.LoadDocument(doc.ToJsonString(), file).Definition;
        var roster = new FightRoster(fighter, fighter);
        _meter.Reset();
        var stats = new TrainingStatsTracker();
        var match = new MatchSession(new MatchRules(enableTimeout: false), (_, _) => roster,
            _ => new BattleState(0, [FighterState.Create(0, 1000, -20, Facing.Right),
                FighterState.Create(1, 1000, 20, Facing.Left)], BattleState.CurrentStateVersion),
            framePresented: frame =>
            {
                stats.Observe(frame);
                _meter.Observe(frame, roster);
            });
        match.SelectFighters(fighter.FighterId, fighter.FighterId);
        match.StartMatch();
        var events = new List<string>();
        for (int i = 0; i < 32; i++)
        {
            var p1 = i switch { 0 or 1 => InputBits.Down, 2 => InputBits.Right,
                3 => InputBits.Right | InputBits.LightPunch, _ => InputBits.None };
            match.RoundInputBuffer.Sample(p1, i == 6 ? InputBits.Right : InputBits.None);
            if (match.Advance(FixedStepScheduler.FixedStepSeconds) != 1) throw new InvalidOperationException(name);
            var step = match.CurrentRound!.LastCommittedStep!;
            foreach (var e in step.Events.Where(e => e.Type is BattleEventType.Blocked or BattleEventType.Hit))
                events.Add($"{e.Type}@{e.Frame}");
            if (miss && i == 15 && step.Contacts.Count != 0) _errors.Add($"{name} expected a whiff");
        }
        match.CurrentRound!.Scheduler.Pause();
        var history = _meter.History;
        string expected = version == 2 ? "Blocked@6" : miss ? "Blocked@6,Hit@22" : "Blocked@6,Hit@15";
        if (string.Join(",", events) != expected || history.Count != 32 || history.Latest.Frame != 31)
            throw new InvalidOperationException($"{name} events={string.Join(",", events)} count={history.Count}");

        // The HUD counts hits separately from chip. It must measure the final
        // actual contact, even when a later locked box still overlaps.
        int? advantage = version == 2 ? stats.BlockAdvantage[0] : stats.HitAdvantage[0];
        if (stats.LastOutcome[0] != (version == 2 ? TrainingMoveOutcome.Block : TrainingMoveOutcome.Hit) ||
            stats.TotalDamage[0] != (version == 2 ? 0 : miss ? 23 : 17) ||
            advantage is null || advantage != history.AdvantageP1)
            throw new InvalidOperationException($"{name} HUD and meter disagree at frame {stats.ProcessedFrame}");

        var samples = new[] { 6, 7, 9, 15, 24 };
        foreach (bool strips in new[] { false, true })
        {
            _meter.SetLayout(1, top: false, strips);
            foreach (int frame in samples)
            {
                if (frame == 24 && (version == 2 || miss)) continue;
                int age = 31 - frame;
                int x = _layout.CellX(age) + _layout.Pitch / 2;
                var point = _meter.GetGlobalTransformWithCanvas() * new Vector2(x, TrainingStripLayout.Top + 12);
                using var motion = new InputEventMouseMotion { Position = point };
                GetViewport().PushInput(motion, true);
                _meter.UpdateInspection(match.CurrentRound.Scheduler.IsPaused);
                if (_meter.InspectedFrame != (strips ? frame : (int?)null)) _errors.Add($"{name} F{frame} pointer");
                var cell = history.FromEnd(age).P1;
                var phase = frame <= 7 || frame == 15 && version == 3 ? MeterPhase.Active : MeterPhase.Recovery;
                string label = strips ? TrainingFrameMeter.SelectedMark(cell) : "";
                string context = $"{name} strips={strips} F{frame} phase={cell.Phase} status={cell.Strike.Status} label={label}";
                if (cell.Phase != phase || cell.Frozen != (frame == 7) ||
                    cell.Has(MeterMark.Contact) != (frame == 6 || frame == 15 && version == 3 && !miss))
                    _errors.Add($"{context} expected {phase}");
                if (strips && frame >= 9)
                {
                    var (status, zh, en) = version == 2 ? (StrikeStatus.ContactLocked, "接触锁组 0", "G0 contact lock")
                        : frame == 9 ? (StrikeStatus.SegmentSpent, "第1段已用", "S1 spent")
                        : miss ? (StrikeStatus.HitOnlyReady, "第2段可用", "S2 ready")
                        : (StrikeStatus.HitLocked, $"命中锁组 {group}", $"G{group} hit lock");
                    if (cell.Strike.Status != status || label != (L10n.Chinese ? zh : en)) _errors.Add($"{context} expected {status}");
                }
                if (strips && frame == 7 && label != L10n.T("meter.active")) _errors.Add($"{context} frozen");
                GD.Print("TRAINING_CONTACT " + context);
                if (DisplayServer.GetName() == "headless") continue;
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var screen = GetViewport().GetTexture().GetImage();
                using var crop = screen.GetRegion(new Rect2I((Vector2I)_meter.Position, (Vector2I)_meter.Size));
                int y = strips ? TrainingStripLayout.Top + 12 : 13;
                if (!cell.Frozen && !HasFill(crop, x, y, phase)) _errors.Add($"{context} wrong pixels");
                if (strips && frame >= 9)
                {
                    // Distinguish a drawn flag from the short dash or an empty right column.
                    int width = Enumerable.Range(TrainingStripLayout.Right + 6, 108)
                        .Count(col => Enumerable.Range(TrainingStripLayout.Top, TrainingStripLayout.RowHeight)
                            .Any(row => crop.GetPixel(col, row).R > .65f));
                    if (width < 24) _errors.Add($"{context} right column width={width}");
                }
                if (_shots != null && (strips || frame == 6))
                {
                    string suffix = strips ? $"F{frame}" : "classic";
                    if (crop.SavePng($"{_shots}/{name}-{suffix}.png") != Error.Ok) throw new IOException(name);
                }
            }
            _meter.UpdateInspection(false);
            if (_meter.InspectedFrame != null || history.Count != 32 || match.CurrentRound.CurrentState.Frame != 32)
                _errors.Add($"{name} inspection moved the timeline");
        }
    }

    private static bool HasFill(Image image, int x, int y, MeterPhase phase)
    {
        Color expected = new(phase == MeterPhase.Active ? "#FF635C" : "#B59CF7");
        int count = 0;
        for (int i = x - 4; i < x + 4; i++)
        for (int j = y - 4; j < y + 4; j++)
        {
            var pixel = image.GetPixel(i, j);
            if (Math.Abs(pixel.R - expected.R) < .04f && Math.Abs(pixel.G - expected.G) < .04f &&
                Math.Abs(pixel.B - expected.B) < .04f) count++;
        }
        return count >= 8;
    }
}
