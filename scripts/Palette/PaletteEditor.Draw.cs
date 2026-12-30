using Godot;

namespace NewKOF.Game;

internal sealed partial class PaletteEditor
{
    private static readonly Color Ink = new("f1f7ff"), Soft = new("a4b7ce"), Base = new("091224"),
        Surface = new("111e34"), Line = new("304560"), Cyan = new("5fe3ef"), Gold = new("ffd264");

    private void Text(string text, Rect2 area, int size, Color color, Font? font = null,
        HorizontalAlignment align = HorizontalAlignment.Left)
    {
        font ??= _bold;
        float y = area.GetCenter().Y + (font.GetAscent(size) - font.GetDescent(size)) / 2;
        DrawString(font, new(area.Position.X, Mathf.Round(y)), text, align, area.Size.X, size, color);
    }

    private void Button(Rect2 area, string label, Action press, bool active = false,
        bool enabled = true, bool primary = false, int font = 16)
    {
        bool hover = enabled && area.HasPoint(_mouse);
        Color accent = primary ? Gold : Cyan;
        var fill = active && enabled ? accent : hover ? new Color("304c69") : new Color("1b2d47");
        DrawRect(area, enabled ? fill : new Color("152136"));
        if (hover) DrawRect(area, Ink, false, 1);
        Text(label, area, font, !enabled ? new Color("74869d") : active ? Base : Ink, _bold,
            HorizontalAlignment.Center);
        if (enabled) _targets.Add((area, press));
    }

    private void Stripe(float x, float y, float w, float h, float skew, Color c) =>
        DrawColoredPolygon(new Vector2[] { new(x + skew, y), new(x + w + skew, y),
            new(x + w, y + h), new(x, y + h) }, c);

    public override void _Draw()
    {
        _targets.Clear();
        DrawRect(new(0, 0, 1280, 720), Base);
        for (int i = 0; i < 24; i++) Stripe(495 + 32*i, 0, 15, 72, 52, new Color("101e33"));
        for (int i = 0; i < 3; i++) Stripe(31 + 13*i, 22, 8, 33, 13, i == 0 ? Gold : Cyan);
        Text(T("title"), new(95, 8, 400, 58), 33, Ink, _extra);
        if (L10n.Chinese) Text("COLOR   EDIT", new(249, 16, 210, 50), 18, Cyan, _extra);
        Button(new(811, 19, 90, 38), T("undo"), () => History(false), enabled: _undo.Count > 0);
        Button(new(907, 19, 90, 38), T("redo"), () => History(true), enabled: _redo.Count > 0);
        Button(new(1003, 19, 128, 38), T("resetAll"), () => Reset(true), enabled: Editable);
        Button(new(1137, 19, 111, 38), T("back"), () => Navigate(_back));
        DrawRect(new(32, 73, 1216, 2), Line);
        DrawRect(new(32, 73, 202, 2), Cyan);
        DrawStage();
        DrawSlots();
        DrawRows();
        DrawMixer();
        DrawActions();
    }

    private void DrawStage()
    {
        DrawRect(new(32, 87, 456, 502), Surface);
        DrawRect(new(32, 87, 456, 502), Line, false, 1);
        void Form(int step) => Navigate(() =>
        {
            _form = (_form + step + _roster.Count) % _roster.Count;
            LoadForm();
        });
        Button(new(44, 97, 40, 34), "<", () => Form(-1), font: 21);
        Button(new(436, 97, 40, 34), ">", () => Form(1), font: 21);
        Text(Entry.LocalName + "    /    " + L10n.ModeName(Entry.Mode), new(87, 88, 346, 52), 21,
            Ink, _extra, HorizontalAlignment.Center);
        for (int i = 0; i < 97; ++i)
        {
            float t = MathF.Sin(i * Mathf.Pi / 97);
            DrawRect(new(33, 141 + i*4, 454, 4), new Color("0e2038").Lerp(new Color("24576b"), t));
        }
        for (int i = -6; i <= 6; i++)
            DrawLine(new(260 + 36*i, 141), new(260 + 36*i, 529), new Color("84dfff1c"));
        for (int i = 0; i < 11; ++i)
            DrawLine(new(33, 151 + 36*i), new(487, 151 + 36*i), new Color("84dfff1c"));
        for (int i = 0; i < 3; ++i)
            Stripe(56 + i*26, 141, 16, 388, 227, new Color("9cf3ff0b"));
        Text(Entry.DisplayName.ToUpperInvariant(), new(49, 157, 422, 119), 92, new Color("b8eeff18"),
            _extra, HorizontalAlignment.Center);
        DrawSetTransform(new(260, 499), 0, new(1, 0.15f));
        DrawCircle(Vector2.Zero, 176, new Color("071b32bd"));
        DrawArc(Vector2.Zero, 176, 0, Mathf.Tau, 100, new Color("75eaff72"), 3, true);
        DrawArc(Vector2.Zero, 162, 0, Mathf.Tau, 100, new Color("75eaff49"), 2, true);
        DrawSetTransform(Vector2.Zero);
        DrawRect(new(52, 161, 7, 7), _paused ? Gold : Cyan);
        Text(_compare ? T("original") : _paused ? "PAUSE" : "LIVE", new(66, 149, 118, 30), 14, Ink);
        Text($"{_form+1:00}  /  {_roster.Count:00}", new(360, 149, 106, 30), 14, Soft, _bold, HorizontalAlignment.Right);
        if (_effect && _rows.Length > 0)
            Text(LabelFor(Group), new(49, 541, 187, 36), 17, Cyan);
        else if (_poses.Count > 0)
        {
            void Pose(int delta) { _pose = (_pose + delta + _poses.Count) % _poses.Count; StartPose(); }
            Button(new(44, 541, 33, 36), "<", () => Pose(-1));
            Text(_poses[_pose].Label, new(77, 541, 86, 36), 16, Ink, _bold, HorizontalAlignment.Center);
            Button(new(163, 541, 33, 36), ">", () => Pose(1));
        }
        Button(new(212, 541, 105, 36), T(_paused ? "play" : "pause"), () => _paused = !_paused);
        Button(new(323, 541, 152, 36), T(_compare ? "resume" : "compare"),
            () => { _compare = !_compare; UpdatePreview(); }, _compare, _slot > 0);
    }

    private void DrawSlots()
    {
        Button(new(507, 87, 109, 45), T("original"), () => Navigate(() => LoadSlot(0)),
            _slot == 0, primary: true);
        for (int i = 1; i <= PaletteLibrary.Capacity; ++i)
        {
            int slot = i, x = 622 + 79 * (i - 1);
            bool unreadable = PaletteLibrary.Unreadable(Entry, slot);
            Button(new(x, 87, 73, 45), unreadable ? $"{slot:00} !" : $"{slot:00}", () =>
            {
                if (_slot != slot) Navigate(() => LoadSlot(slot));
            }, _slot == slot, _asset is not null && !unreadable, true, 18);
            if (Slots.FirstOrDefault(s => s.Slot == slot) is { } saved)
                DrawRect(new(x + 5, 125, 63, 4), saved.Swatch);
            if (_slot == slot && Dirty) DrawCircle(new(x + 61, 98), 3, Base);
        }
    }

    private static string LabelFor(PaletteGroup group) => L10n.Chinese ? group.LabelZh : group.Label;

    private void DrawRows()
    {
        DrawRect(new(507, 144, 741, 246), Surface);
        Button(new(507, 144, 125, 40), T("body"), () => Tab(false), !_effect);
        Button(new(635, 144, 125, 40), T("effects"), () => Tab(true), _effect);
        if (_rows.Length == 0)
        {
            Text(T("locked"), new(536, 222, 688, 91), 19, Soft);
            return;
        }
        int top = _row / 5 * 5;
        if (_rows.Length > 5)
        {
            Button(new(779, 148, 36, 32), "<", () => Choose((top + _rows.Length - 1) % _rows.Length, 0));
            Text($"{1+top/5} / {(_rows.Length+4)/5}", new(816, 148, 74, 32), 14, Ink, _bold, HorizontalAlignment.Center);
            Button(new(891, 148, 36, 32), ">", () => Choose(top+5 >= _rows.Length ? 0 : top+5, 0));
        }
        Text($"INDEX   {Selected.Index:000}", new(956, 144, 127, 40), 15, Soft);
        Button(new(1090, 148, 145, 32), T("reset"), () => Reset(false), enabled: Editable);
        for (int i = top; i < Math.Min(top + 5, _rows.Length); ++i)
        {
            int row = i, y = 191 + (i - top) * 39;
            var (bank, group) = _rows[i];
            if (i == _row)
            {
                DrawRect(new(507, y, 741, 36), new Color("203951"));
                DrawRect(new(507, y, 4, 36), Cyan);
            }
            Text(LabelFor(group), new(528, y, 181, 36), 16, i == _row ? Cyan : Ink);
            _targets.Add((new(507, y, 203, 36), () => Choose(row, -1)));
            int count = group.Indices.Length;
            int offset = i == _row ? _shade / 15 * 15 : 0;
            int step = Math.Min(62, 519 / Math.Min(15, count));
            if (count > 15)
            {
                step = 30;
                Button(new(1165, y+2, 32, 32), "<", () => Choose(row, offset == 0 ? count-1 : offset-1));
                Button(new(1201, y+2, 32, 32), ">", () => Choose(row, offset+15 >= count ? 0 : offset+15));
            }
            for (int j = offset; j < Math.Min(count, offset + 15); j++)
            {
                int shade = j;
                int index = group.Indices[j];
                var cell = new Rect2(712 + (j-offset)*step, y+5, step-7, 26);
                DrawRect(cell, Get(bank, index));
                if (_draft.Changes.ContainsKey(new(bank.Id, index)))
                    DrawRect(new(cell.Position + new Vector2(2, 2), new Vector2(5, 5)), Gold);
                if (i == _row && j == _shade || cell.HasPoint(_mouse))
                    DrawRect(cell.Grow(2), i == _row && j == _shade ? Gold : Soft, false, 2);
                _targets.Add((cell.Grow(3), () => Choose(row, shade)));
            }
        }
    }

    private void DrawMixer()
    {
        DrawRect(new(507, 401, 741, 188), Surface);
        if (_rows.Length == 0) return;
        Button(new(527, 413, 82, 32), "HSV", () => { _hsv = true; SyncInputs(); }, _hsv);
        Button(new(612, 413, 82, 32), "RGB", () => { _hsv = false; SyncInputs(); }, !_hsv);
        Button(new(799, 413, 114, 32), T("single"), () => _whole = false, !_whole, Editable);
        Button(new(916, 413, 114, 32), T("group"), () => _whole = true, _whole, Editable);
        Text("HEX", new(1062, 413, 159, 32), 16, Soft, _bold, HorizontalAlignment.Center);
        DrawRect(new(1062, 458, 79, 63), Unpack(Bank.Colors[Selected.Index]));
        DrawRect(new(1141, 458, 80, 63), Current);
        for (int i = 0; i < 3; ++i)
        {
            int channel = i, y = TrackY + 38*i;
            Text((_hsv ? "HSV" : "RGB")[i].ToString(), new(546, y - 16, 45, 32), 18, Ink, _extra);
            for (int p = 0; p < TrackWidth; p += 2)
                DrawRect(new(TrackX + p, y-7, 2, 14), Adjusted(Current, i, (float)p / (TrackWidth-2), true));
            float x = TrackX + Mathf.Round(TrackWidth * (float)Value(i) / Max(i));
            DrawRect(new(x-4, y-12, 8, 24), Base);
            DrawRect(new(x-3, y-11, 6, 22), Ink);
            if (Editable) _targets.Add((new(TrackX-6, y-15, TrackWidth+12, 30), () =>
            {
                _drag = channel;
                _start = _draft;
                _anchor = Current;
                Slide(_mouse.X);
            }));
        }
    }

    private void DrawActions()
    {
        DrawRect(new(32, 603, 1216, 70), Surface);
        Text(T("name"), new(49, 615, 68, 46), 17, Soft);
        Button(new(426, 619, 132, 38), T("copy"), Copy, enabled: _asset is not null);
        Button(new(565, 619, 119, 38), T("delete"), Delete, enabled: Slots.Any(s => s.Slot == _slot));
        Button(new(703, 619, 139, 38), T("import"), () => Exchange(false), enabled: _slot > 0);
        Button(new(849, 619, 139, 38), T("export"), () => Exchange(true), enabled: _asset is not null);
        Button(new(1006, 615, 227, 46), T("save") + "   Ctrl+S", Save, true, _slot > 0, true, 18);
        string hint = _slot == 0 ? T("readOnly") : _effect ? T("lockedFx") : T("help");
        Text(_status == "" ? hint : _status, new(34, 676, 940, 38), 15, _status == "" ? Soft : Gold, _regular);
        Text(Dirty ? T("dirty") : T("slots"), new(975, 676, 272, 38), 15,
            Dirty ? Gold : Soft, _bold, HorizontalAlignment.Right);
    }
}
