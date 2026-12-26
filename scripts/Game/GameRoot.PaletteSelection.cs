using Godot;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    // A fighter can occupy all six rows. Forms can share art but have independent saves.
    private readonly Dictionary<(int Seat, int Member, string FighterId), PaletteChoice> _palettePicks = new();

    private RosterEntry PaletteEntry(int seat, int member) => _mode == MatchMode.Team
        ? Selectable[(seat == 0 ? _p1Team : _p2Team)[member]]
        : seat == 0 ? P1Entry : P2Entry;

    private PaletteChoice? PalettePick(int seat, int member) =>
        _palettePicks.GetValueOrDefault((seat, member, PaletteEntry(seat, member).FighterId));

    private PaletteChoice?[] PaletteLineup(int seat) =>
        _mode == MatchMode.Team
            ? new[] { PalettePick(seat, 0), PalettePick(seat, 1), PalettePick(seat, 2) }
            : new[] { PalettePick(seat, 0) };

    private void CyclePalette(int seat, int delta)
    {
        if (_mode == MatchMode.Cpu && seat == 1) return;
        int member = _mode != MatchMode.Team ? 0 : seat == 0 ? _p1TeamCursor : _p2TeamCursor;
        RosterEntry entry = PaletteEntry(seat, member);
        var choices = PaletteLibrary.Slots(entry);
        if (choices.Count == 0) return;

        // Original is item zero. Saved slots may be sparse (for instance 2 and 8).
        var key = (seat, member, entry.FighterId);
        int index = 0;
        if (_palettePicks.TryGetValue(key, out var current))
            for (int i = 0; i < choices.Count; i++)
                if (choices[i].Slot == current.Slot) index = i + 1;
        index = Wrap(index + delta, choices.Count + 1);
        if (index == 0) _palettePicks.Remove(key);
        else _palettePicks[key] = choices[index - 1];
        if (seat == 0) _p1Ready = false;
        else _p2Ready = false;
        GD.Print($"[PaletteSelect] seat={seat} member={member} fighter={entry.FighterId} slot={PalettePick(seat, member)?.Slot ?? 0}");
        _audio.Move();
        Rebuild();
    }

    private string PaletteHint(int seat, RosterEntry entry)
    {
        if (_mode == MatchMode.Cpu && seat == 1) return "";
        if (PaletteLibrary.Slots(entry).Count == 0) return L10n.T("select.colorEmpty");
        if (_mode == MatchMode.Training && seat == 1 && _p1Ready) seat = 0;
        string Shortcut(FightAction action)
        {
            if (_bindings.PadIndex(seat) >= 0 && _bindings.PadButtons(seat, action) is [var first, ..])
                return first switch
                {
                    JoyButton.LeftShoulder => "LB",
                    JoyButton.RightShoulder => "RB",
                    _ => first.ToString(),
                };
            return KeyList(_bindings.Keys(seat, action));
        }
        return $"{Shortcut(FightAction.Avoid)} / {Shortcut(FightAction.Blowback)}   " + L10n.T("select.colorChange");
    }

    private void AddPaletteLabel(Control parent, int seat, int member, Vector2 position, float width)
    {
        var choice = PalettePick(seat, member);
        var swatch = new Panel { Position = position + new Vector2(0, 4), Size = new Vector2(18, 18) };
        swatch.AddThemeStyleboxOverride("panel", GameUi.PanelStyle(
            choice?.Swatch ?? (seat == 0 ? Colors.White : new Color(0.74f, 0.84f, 1f)),
            new Color(1, 1, 1, 0.6f), 3, 1, 0));
        parent.AddChild(swatch);
        string text = choice is null ? L10n.T(seat == 0 ? "select.colorOriginal" : "select.colorMirror")
            : $"{choice.Slot:00}  {choice.Name}";
        var name = AddLabel(parent, text, position + new Vector2(26, 0), new Vector2(width - 26, 26),
            16, _bold, choice is null ? GameUi.Text : GameUi.Cyan);
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
    }

    // Full-body illustrations have no verified palette. For a custom pick display
    // the actual idle frame with its own material instead of tinting the illustration.
    private void AddSelectionArt(Control parent, int seat, Rect2 area)
    {
        var entry = PaletteEntry(seat, 0);
        var choice = PalettePick(seat, 0);
        if (choice is not null)
        {
            var root = new Node2D();
            if (seat == 1 && !choice.HasBodyChanges) root.Modulate = new Color(0.74f, 0.84f, 1f);
            parent.AddChild(root);
            var sprite = MugenSpriteVisual.TryLoad(root, entry.VisualId);
            if (sprite is not null)
            {
                sprite.SetPalette(choice.CreatePalette());
                if (sprite.Apply("idle", 0, 0, false, seat == 1) && sprite.VisibleWorldRect is Rect2 bounds)
                {
                    Rect2 local = root.GlobalTransform.AffineInverse() * bounds;
                    float scale = Mathf.Min(area.Size.X / local.Size.X, area.Size.Y / local.Size.Y);
                    if (scale >= 1) scale = Mathf.Floor(scale);
                    root.Scale = Vector2.One * scale;
                    root.Position = (area.GetCenter() - local.GetCenter() * scale).Round();
                    return;
                }
            }
            root.QueueFree();
        }
        var art = GameUi.Image(entry.FullBodyPath, area, flipH: seat == 1);
        if (seat == 1) art.Modulate = new Color(0.74f, 0.84f, 1f);
        parent.AddChild(art);
    }
}
