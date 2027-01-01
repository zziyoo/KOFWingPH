using Godot;
using NewKOF.BattleCore.Authoring;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    private static readonly MoveListPage[] MoveListCategories = Enum.GetValues<MoveListPage>();

    private void OpenMoveList(bool fromTraining, int seat = 0)
    {
        if (_battle?.CurrentActiveRoster is null) return;
        _moveListFromTraining = fromTraining;
        _trainingMoveList = true;
        _trainingMenu = false;
        _moveListSeat = seat;
        foreach (var side in _moveSides) side.Reset();
        _moveListCategory[0] = _moveListCategory[1] = 0;
        _moveListScroll[0] = _moveListScroll[1] = 0;
        _hud.ShowPause(false);
        _hud.Visible = false;
        _ui.Visible = true;
        ClearUi();
        BuildMoveList();
        GD.Print(fromTraining ? "[MvpTraining] move-list" : "[MvpPause] move-list");
        _audio.Confirm();
    }

    private void CloseMoveList()
    {
        _trainingMoveList = false;
        _moveLines.Clear();
        foreach (var side in _moveSides) side.Reset();
        ClearUi();
        if (_moveListFromTraining)
        {
            _trainingMenu = true;
            BuildTrainingMenu();
        }
        else
        {
            _ui.Visible = false;
            _hud.Visible = true;
            _hud.SetPauseItems(PauseItems(), _pauseIndex);
            _hud.ShowPause(true);
        }
        // The pause owns both locks. Only ClosePause may resume gameplay.
        _audio.Back();
    }

    private IReadOnlyList<MoveListRow> MoveListFor(int seat) =>
        _battle?.CurrentActiveRoster is { } roster
            ? MoveListBuilder.BuildRows(roster, seat, L10n.Lookup)
            : Array.Empty<MoveListRow>();

    // Keep the selection, open rows and pixel position independent for the two fighters.
    private sealed class MoveSide
    {
        public IReadOnlyList<MoveListRow>? Moves;
        public readonly HashSet<int> Closed = new();
        public readonly HashSet<string> Expanded = new();
        public int Offset;
        public void Reset()
        {
            Moves = null;
            Closed.Clear();
            Expanded.Clear();
            Offset = 0;
        }
    }

    private sealed record MoveLine(int Group, int Index, MoveListRow? Row, ColorRect Bar, Label Indicator)
    {
        public Label? Fold { get; init; }
        public Control? Detail;
        public int Top => (int)Bar.Position.Y;
        public int Bottom => Top + (int)Bar.Size.Y + (Detail?.Visible == true ? (int)Detail.Size.Y : 0);
    }

    private const int ListWidth = 1204;
    private const int ListHeight = 526;
    private readonly MoveSide[] _moveSides = { new(), new() };
    private MoveSide Side => _moveSides[_moveListSeat];
    private readonly List<MoveLine> _moveLines = new();
    private Control _moveBody = null!;
    private VScrollBar _moveBar = null!;
    private Label _movePage = null!;
    private Label _moveCount = null!;
    private MoveLine? _selectedMove;
    private bool _positioningList;

    private static string CategoryName(int group) =>
        L10n.T("move.category." + MoveListCategories[group].ToString().ToLowerInvariant());

    // Keep Space, Enter and the normal attack buttons on the existing seat-switch action.
    private bool HandleMoveShortcut(InputEventKey key)
    {
        if (key.Keycode is Key.Key1 or Key.Key2)
        {
            if (_bindings.IsBound(key.Keycode)) return false;
            if (key.Pressed && !key.Echo && _moveListSeat != (key.Keycode == Key.Key1 ? 0 : 1))
                SwitchMoveListSeat();
            return true;
        }
        if (key.Keycode is not (Key.Tab or Key.F2 or Key.Pageup or Key.Pagedown)) return false;
        if (!key.Pressed || key.Echo) return true;
        if (key.Keycode == Key.F2) ToggleGroup(_moveListCategory[_moveListSeat]);
        else if (key.Keycode == Key.Tab && _selectedMove is { } line) ToggleMove(line);
        else if (key.Keycode is Key.Pageup or Key.Pagedown)
            _moveBar.Value += (key.Keycode == Key.Pageup ? -1 : 1) * (ListHeight - 48);
        return true;
    }

    private void BuildMoveList()
    {
        if (_battle?.CurrentActiveRoster is not { } roster) return;
        _backdrop.Dimmed = true;
        _moveLines.Clear();
        _selectedMove = null;
        Side.Moves ??= MoveListFor(_moveListSeat);
        var screen = new ColorRect { Color = new Color("090e19f5"), Size = new Vector2(1280, 720) };
        _ui.AddChild(screen);
        screen.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true } mouse) return;
            if (mouse.ButtonIndex == MouseButton.Right) CloseMoveList();
            else if (mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                _moveBar.Value += (mouse.ButtonIndex == MouseButton.WheelUp ? -1 : 1) * 84 * mouse.Factor;
        };
        AddLabel(screen, L10n.T("move.title"), new(30, 9), new(209, 56), 34, _extra, GameUi.Gold);
        _movePage = MoveCell(screen, "", 261, 8, 218, 58, 19, GameUi.Text);
        _moveCount = MoveCell(screen, "", 528, 8, 92, 58, 18, GameUi.Muted);
        var left = MoveCell(screen, "◀", 218, 8, 42, 58, 19, GameUi.Gold);
        var right = MoveCell(screen, "▶", 480, 8, 42, 58, 19, GameUi.Gold);
        OnMoveClick(left, () => ChangeMoveListCategory(-1));
        OnMoveClick(right, () => ChangeMoveListCategory(1));
        OnMoveClick(_movePage, () => ToggleGroup(_moveListCategory[_moveListSeat]));

        for (int seat = 0; seat < 2; seat++)
        {
            bool active = seat == _moveListSeat;
            RosterEntry entry = _roster.Get(roster.Fighter(seat).FighterId);
            string side = seat == 0 ? "P1" : _mode switch
            {
                MatchMode.Training => L10n.T("versus.dummy"),
                MatchMode.Cpu => L10n.T("versus.cpu"),
                _ => "P2",
            };
            int x = 645 + seat * 310;
            var tab = MoveRect(screen, x, 12, 300, 48, active ? "332d20" : "181f30");
            MoveRect(tab, 0, 45, 300, 3, active ? "f4c542" : "36435b");
            MoveCell(tab, $"{side}  {entry.LocalName}  ·  {L10n.ModeName(entry.Mode)}",
                6, 0, 288, 45, 20, active ? GameUi.Gold : GameUi.Text);
            if (!active) OnMoveClick(tab, SwitchMoveListSeat);
        }

        // The heading and footer are siblings of the clipping region, never scroll children.
        var heading = MoveRect(screen, 27, 73, 1226, 42, "202b40");
        MoveCell(heading, L10n.T("move.col.input"), 48, 0, 183, 42, 18, GameUi.Text, false);
        MoveCell(heading, L10n.T("move.col.name"), 237, 0, 246, 42, 18, GameUi.Text, false);
        for (int i = 0; i < TimingColumns.Length; i++)
        {
            var col = TimingColumns[i];
            MoveCell(heading, L10n.T("move.col." + col.Key), col.X, 0, col.Width, 42, 18, GameUi.Text);
        }

        var clip = MoveRect(screen, 27, 115, ListWidth, ListHeight, "101522");
        clip.ClipContents = true;
        _moveBody = GameUi.Group("MoveRows", Vector2.Zero, new(ListWidth, ListHeight));
        clip.AddChild(_moveBody);
        _moveBar = new VScrollBar
        {
            Position = new(1238, 115), Size = new(15, ListHeight), FocusMode = FocusModeEnum.None,
            Step = 1, CustomStep = 42, Page = ListHeight, MaxValue = ListHeight
        };
        _moveBar.AddThemeStyleboxOverride("scroll", GameUi.PanelStyle(new Color("1a2435"), null, 5, 0, 5));
        foreach (var key in new[] { "grabber", "grabber_highlight", "grabber_pressed" })
            _moveBar.AddThemeStyleboxOverride(key, GameUi.PanelStyle(
                key == "grabber" ? new Color("8997af") : GameUi.Gold, null, 5, 0, 6));
        screen.AddChild(_moveBar);
        _moveBar.ValueChanged += OnMoveScrolled;

        for (int group = 0; group < MoveListCategories.Length; group++)
        {
            var page = Side.Moves.Where(r => r.Page == MoveListCategories[group]).ToArray();
            // Keep children immediately after their initiating move, including nested follow-ups.
            var rows = InCommandOrder(page).ToArray();
            _groupCounts[group] = rows.Length;
            AddMoveGroup(group, rows.Length);
            for (int index = 0; index < rows.Length; index++) AddMoveRow(group, index, rows[index]);
        }
        MoveCell(screen, L10n.T("move.subtitle"), 30, 643, 1220, 30, 16, new Color("afbdd3"));
        MoveCell(screen, L10n.T("move.help"), 24, 673, 1232, 40, 19, GameUi.Text);
        LayoutMoves();
        var current = _moveLines.First(l => l.Group == _moveListCategory[_moveListSeat] &&
            l.Index == _moveListScroll[_moveListSeat] && IsMoveStop(l));
        SelectMove(current);
        SetMoveOffset(Side.Offset);
    }

    private static IEnumerable<MoveListRow> InCommandOrder(MoveListRow[] page)
    {
        var children = page.ToLookup(r => r.Entry.ParentMoveId);
        var seen = new HashSet<string>();
        IEnumerable<MoveListRow> Visit(MoveListRow row)
        {
            if (!seen.Add(row.Move.MoveId)) yield break;
            yield return row;
            foreach (var child in children[row.Move.MoveId])
                foreach (var descendant in Visit(child)) yield return descendant;
        }
        // Orphaned or cyclic references must not make rows disappear.
        return page.OrderBy(r => r.Entry.IsFollowUp).SelectMany(Visit);
    }

    private bool IsMoveStop(MoveLine line) => line.Bar.Visible &&
        (line.Row is not null || Side.Closed.Contains(line.Group) || _groupCounts[line.Group] == 0);

    private readonly int[] _groupCounts = new int[MoveListCategories.Length];

    private void LayoutMoves()
    {
        int y = 0;
        foreach (var line in _moveLines)
        {
            bool closed = Side.Closed.Contains(line.Group);
            if (line.Fold is { } fold)
            {
                line.Indicator.Text = (closed ? "▶   " : "▼   ") + CategoryName(line.Group);
                fold.Text = L10n.T(_groupCounts[line.Group] == 0 ? "move.empty" : closed ? "move.expandGroup" : "move.collapseGroup");
            }
            line.Bar.Visible = !closed || line.Row is null;
            line.Bar.Position = new(0, y);
            if (line.Bar.Visible) y += (int)line.Bar.Size.Y;
            if (line.Row is null) continue;
            bool open = Side.Expanded.Contains(line.Row.Move.MoveId);
            line.Indicator.Text = open ? "−" : "+";
            line.Bar.TooltipText = L10n.T(open ? "move.hideDetails" : "move.showDetails");
            if (open && !closed) line.Detail ??= AddMoveDetail(line.Row);
            if (line.Detail is null) continue;
            line.Detail.Visible = open && !closed;
            line.Detail.Position = new(0, y);
            if (line.Detail.Visible) y += (int)line.Detail.Size.Y;
        }
        _moveBody.Size = new(ListWidth, y);
        _positioningList = true;
        _moveBar.MaxValue = Math.Max(y, ListHeight);
        _moveBar.Page = ListHeight;
        _moveBar.Visible = y > ListHeight;
        _positioningList = false;
    }

    private void SetMoveOffset(int offset)
    {
        _positioningList = true;
        _moveBar.Value = offset;
        _positioningList = false;
        Side.Offset = (int)_moveBar.Value;
        _moveBody.Position = new(0, -Side.Offset);
    }

    private void OnMoveScrolled(double value)
    {
        if (_positioningList) return;
        int previous = Side.Offset;
        Side.Offset = (int)value;
        _moveBody.Position = new(0, -Side.Offset);
        // A wheel step or a thumb drag should never leave the keyboard cursor off screen.
        if (_selectedMove is { } row && row.Bottom > Side.Offset + 12 &&
            row.Top < Side.Offset + ListHeight - 12) return;
        var visible = _moveLines.Where(l => IsMoveStop(l) && l.Bottom > Side.Offset + 12 &&
            l.Top < Side.Offset + ListHeight - 12);
        var target = previous < Side.Offset ? visible.FirstOrDefault() : visible.LastOrDefault();
        if (target is not null) SelectMove(target);
    }

    private void SelectMove(MoveLine line)
    {
        if (_selectedMove is { } old)
        {
            old.Bar.Color = MoveBarColor(old);
            old.Indicator.AddThemeColorOverride("font_color", old.Row is null ? GameUi.Text : GameUi.Muted);
        }
        _selectedMove = line;
        line.Bar.Color = new Color("3b3120");
        line.Indicator.AddThemeColorOverride("font_color", GameUi.Gold);
        _moveListCategory[_moveListSeat] = line.Group;
        _moveListScroll[_moveListSeat] = line.Index;
        _movePage.Text = CategoryName(line.Group);
        _moveCount.Text = $"{(line.Row is null ? 0 : line.Index + 1)} / {_groupCounts[line.Group]}";
    }

    private void ToggleMove(MoveLine line)
    {
        if (line.Row is null)
        {
            ToggleGroup(line.Group);
            return;
        }
        SelectMove(line);
        string id = line.Row.Move.MoveId;
        bool open = Side.Expanded.Add(id);
        if (!open) Side.Expanded.Remove(id);
        LayoutMoves();
        RevealMove(line, 1);
        _audio.Move();
    }

    private void ToggleGroup(int group)
    {
        if (_groupCounts[group] == 0) return;
        if (!Side.Closed.Add(group)) Side.Closed.Remove(group);
        LayoutMoves();
        JumpToMoveGroup(group);
        _audio.Move();
    }

    private void JumpToMoveGroup(int group)
    {
        SelectMove(_moveLines.First(l => l.Group == group && IsMoveStop(l)));
        SetMoveOffset(_moveLines.First(l => l.Group == group).Top);
    }

    private void SwitchMoveListSeat()
    {
        _moveListSeat = 1 - _moveListSeat;
        GD.Print($"[MvpTraining] move-list seat={_moveListSeat}");
        _audio.Move();
        ClearUi();
        BuildMoveList();
    }

    private void ChangeMoveListCategory(int delta)
    {
        int count = MoveListCategories.Length;
        int group = (_moveListCategory[_moveListSeat] + delta + count) % count;
        JumpToMoveGroup(group);
        GD.Print($"[MvpTraining] move-list seat={_moveListSeat} category={MoveListCategories[group]}");
        _audio.Move();
    }

    private void RevealMove(MoveLine line, int direction)
    {
        int start = line.Top;
        int end = line.Bottom - ListHeight;
        if (end > start) SetMoveOffset(direction > 0 ? start : end);
        else SetMoveOffset(Math.Clamp(Side.Offset, end, start));
    }

    private void ScrollMoveList(int delta)
    {
        if (_selectedMove is not { } current) return;
        // Read long move details in overlapping pages before leaving that row.
        int top = Side.Offset, bottom = top + ListHeight;
        if (delta > 0 && current.Bottom > bottom || delta < 0 && current.Top < top)
        {
            SetMoveOffset(delta > 0 ? Math.Min(current.Bottom - ListHeight, top + ListHeight - 48)
                : Math.Max(current.Top, top - ListHeight + 48));
            return;
        }
        for (int i = _moveLines.IndexOf(current) + delta; i >= 0 && i < _moveLines.Count; i += delta)
        {
            MoveLine next = _moveLines[i];
            if (!IsMoveStop(next)) continue;
            SelectMove(next);
            RevealMove(next, delta);
            GD.Print($"[MvpTraining] move-list scroll seat={_moveListSeat} offset={next.Index} max={Math.Max(0, _groupCounts[next.Group] - 1)}");
            _audio.Move();
            return;
        }
        if (delta < 0) SetMoveOffset(0);
    }
}
