using Godot;
using NewKOF.BattleCore.Authoring;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    // Coordinates relative to the same 1204 px content area for the header and rows.
    private static readonly (string Key, int X, int Width)[] TimingColumns =
    {
        ("startup", 484, 66), ("active", 550, 89), ("recovery", 639, 82),
        ("buffer", 721, 82), ("cancel", 803, 137), ("blockstun", 940, 129), ("hitstun", 1069, 135)
    };

    private static ColorRect MoveRect(Control parent, int x, int y, int width, int height, string fill)
    {
        var rect = new ColorRect
        {
            Position = new(x, y), Size = new(width, height), Color = new Color(fill),
            MouseFilter = MouseFilterEnum.Ignore
        };
        parent.AddChild(rect);
        return rect;
    }

    private static void OnMoveClick(Control control, Action action)
    {
        control.MouseFilter = MouseFilterEnum.Pass;
        control.MouseDefaultCursorShape = CursorShape.PointingHand;
        control.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            control.AcceptEvent();
            action();
        };
    }

    private Label MoveCell(Control parent, string text, int x, int y, int width, int height,
        int size, Color color, bool center = true, Font? font = null)
    {
        font ??= _bold;
        while (size > 16 && font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X > width - 2)
            size--;
        var label = AddLabel(parent, text, new(x, y), new(width, height), size, font, color,
            center ? HorizontalAlignment.Center : HorizontalAlignment.Left);
        label.AddThemeConstantOverride("shadow_offset_x", 0);
        label.AddThemeConstantOverride("shadow_offset_y", 1);
        return label;
    }

    // ClipText removes the Label minimum size, including wrapped lines. Measure with
    // the actual font, width and explicit spacing before positioning the following row.
    private static int WrappedMoveHeight(Label label)
    {
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.AddThemeConstantOverride("line_spacing", 0);
        var font = label.GetThemeFont("font");
        int size = label.GetThemeFontSize("font_size");
        float height = font.GetMultilineStringSize(label.Text, HorizontalAlignment.Left, label.Size.X,
            size, -1, TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound |
            TextServer.LineBreakFlag.Adaptive).Y;
        return (int)Math.Ceiling(height) + 6;
    }

    private static Color MoveBarColor(MoveLine line) =>
        new(line.Row is null ? "27334a" : line.Index % 2 == 0 ? "121927" : "161f30");

    private void AddMoveGroup(int group, int count)
    {
        var band = MoveRect(_moveBody, 0, 0, ListWidth, 42, "27334a");
        MoveRect(band, 0, 0, 4, 42, "f4c542");
        var title = MoveCell(band, "", 16, 0, 305, 42, 19, GameUi.Text, false);
        MoveCell(band, count.ToString("00"), 1010, 0, 52, 42, 18, GameUi.Gold);
        var fold = MoveCell(band, "", 1064, 0, 136, 42, 16, new Color("c6d1e5"));
        _moveLines.Add(new MoveLine(group, 0, null, band, title) { Fold = fold });
        OnMoveClick(band, () => ToggleGroup(group));
    }

    private void AddMoveRow(int group, int index, MoveListRow row)
    {
        var values = MoveSummary(row, _battle!.CurrentActiveRoster!.Fighter(_moveListSeat));
        var entry = row.Entry;
        const int height = 44;
        var bar = MoveRect(_moveBody, 0, 0, ListWidth, height, "121927");
        var sign = MoveCell(bar, "+", 2, 0, 38, height, 24, GameUi.Muted);
        var line = new MoveLine(group, index, row, bar, sign);
        _moveLines.Add(line);
        bar.Color = MoveBarColor(line);
        OnMoveClick(bar, () => ToggleMove(line));

        int indent = entry.IsFollowUp ? 22 : 0;
        if (entry.IsFollowUp)
        {
            MoveRect(bar, 49, 0, 2, 23, "71839f");
            MoveRect(bar, 49, 22, 13, 2, "71839f");
        }
        ColorRect? tag = null;
        int tagWidth = 0;
        if (values.Tag.Length > 0)
        {
            tagWidth = Math.Clamp((int)_bold.GetStringSize(values.Tag, HorizontalAlignment.Left, -1, 16).X + 16, 36, 86);
            tag = MoveRect(bar, 476 - tagWidth, 9, tagWidth, 26, "263950");
            MoveCell(tag, values.Tag, 2, 0, tagWidth - 4, 26, 16, new Color("bcd7ed"));
        }
        var name = MoveCell(bar, entry.Name, 237, 0, 235 - tagWidth, height, 23, GameUi.Text, false);
        int commandHeight = AddCommand(bar, entry.Notation, 48 + indent, 183 - indent);
        int actual = Math.Max(height, Math.Max(commandHeight, WrappedMoveHeight(name)));
        bar.Size = new(ListWidth, actual);
        name.Size = new(name.Size.X, actual);
        sign.Size = new(sign.Size.X, actual);
        if (tag is not null) tag.Position = new(tag.Position.X, (actual - 26) / 2);
        string[] cells = { row.StartupFrames.ToString(), values.Active, values.Recovery,
            row.ActionBufferFrames.ToString(), values.Cancel, values.Block, values.Hit };
        for (int i = 0; i < cells.Length; i++)
        {
            var col = TimingColumns[i];
            var tone = cells[i] == "—" ? GameUi.Muted : i is 3 or 4 ? GameUi.Cyan : GameUi.Text;
            MoveCell(bar, cells[i], col.X, 0, col.Width, actual, 25, tone);
        }
    }

    private Control AddMoveDetail(MoveListRow row)
    {
        var detail = MoveRect(_moveBody, 0, 0, ListWidth, 1, "0b1120");
        int y = 8;
        foreach (var (title, text) in MoveDetails(row, _battle!.CurrentActiveRoster!.Fighter(_moveListSeat)))
        {
            MoveCell(detail, title, 49, y, 134, 30, 17, GameUi.Cyan, false);
            var body = AddLabel(detail, text, new(188, y), new(ListWidth - 208, 30), 18, _bold,
                new Color("dce5f5"));
            body.VerticalAlignment = VerticalAlignment.Top;
            body.AddThemeConstantOverride("shadow_offset_x", 0);
            body.AddThemeConstantOverride("shadow_offset_y", 1);
            body.Size = new(body.Size.X, Math.Max(30, WrappedMoveHeight(body)));
            y += (int)Math.Ceiling(body.Size.Y) + 2;
        }
        detail.Size = new(ListWidth, y + 8);
        MoveRect(detail, 20, 0, 2, y + 8, "ab8a37");
        return detail;
    }

    private static readonly Color[] ButtonInks =
        { new("ff6b69"), new("67c0ff"), new("ffd166"), new("6ce1a7") };

    private int AddCommand(Control bar, string notation, int x, int width)
    {
        if (notation.Length == 0 || notation.Contains("START"))
        {
            MoveCell(bar, notation.Length == 0 ? L10n.T("move.autoDerived") : notation,
                x, 0, width, 44, 17, GameUi.Muted, false);
            return 44;
        }

        // Some manually authored follow-ups use numpad notation (e.g. 66B / 66D).
        string tokens = notation.Replace(" ", "").Replace("66", "→→");
        float Units(char token) => token is >= 'A' and <= 'D' ? 30 : token is '/' or '·' ? 12 : 22;
        float scale = Math.Max(0.7f, Math.Min(1, width / tokens.Sum(Units)));
        var glyphs = new List<(char Symbol, float Center, int Line)>();
        float pen = 0;
        int line = 0;
        foreach (char c in tokens)
        {
            float advance = Units(c) * scale;
            if (pen + advance > width + 0.1f)
            {
                pen = 0;
                line++;
            }
            glyphs.Add((c, pen + advance / 2, line));
            pen += advance;
        }
        int height = 44 + 30 * line;
        var command = GameUi.Group("Command", new(x, 0), new(width, height));
        bar.AddChild(command);
        command.Draw += () =>
        {
            foreach (var (symbol, center, row) in glyphs)
            {
                var p = new Vector2(center, 22 + row * 30 + (bar.Size.Y - height) / 2);
                int direction = "→↘↓↙←↖↑↗".IndexOf(symbol);
                if (direction >= 0)
                {
                    Vector2 axis = Vector2.Right.Rotated(direction * Mathf.Pi / 4) * scale;
                    Vector2 head = p + axis * 8;
                    command.DrawLine(p - axis * 8, head, GameUi.Text, 2.4f * scale, true);
                    foreach (int side in new[] { -1, 1 })
                        command.DrawLine(head + axis, head - axis * 6 + axis.Orthogonal() * side * 6,
                            GameUi.Text, 2.4f * scale, true);
                    continue;
                }

                bool button = symbol is >= 'A' and <= 'D';
                if (button)
                    command.DrawCircle(p, 12.6f * scale, ButtonInks[symbol - 'A'], true, -1, true);
                int size = (int)Math.Round(18 * scale);
                float w = _extra.GetStringSize(symbol.ToString(), HorizontalAlignment.Left, -1, size).X;
                command.DrawString(_extra, p + new Vector2(-w / 2, size * .36f), symbol.ToString(),
                    HorizontalAlignment.Left, -1, size, button ? GameUi.Ink : GameUi.Muted);
            }
        };
        return height;
    }
}
