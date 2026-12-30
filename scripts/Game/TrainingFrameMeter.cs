using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Presentation;

namespace NewKOF.Game;

/// <summary>A two-seat, committed-frame timeline. No per-render timing or gameplay input.</summary>
public sealed partial class TrainingFrameMeter : Control
{
    internal const int ClassicHeight = 70;
    private const int TimelineX = TrainingStripLayout.Left;
    private const int TimelineWidth = TrainingStripLayout.Width;
    private static readonly Color[] Palette =
    {
        new("#57CDB0"), new("#62A3FF"), new("#FF635C"), new("#B59CF7"),
        new("#FFAF52"), new("#55DFEB"), new("#E386BD"), new("#93A1B9")
    };
    private static readonly string[] Phases =
        { "meter.ready", "meter.start", "meter.active", "meter.recovery", "meter.hit", "meter.block", "meter.down", "meter.move" };
    private static readonly (MeterMark Flag, string Label)[] Markers =
    {
        (MeterMark.Cancel, "meter.cancel"), (MeterMark.HitPause, "meter.hitPause"),
        (MeterMark.WorldPause, "meter.worldPause"), (MeterMark.Invulnerable, "meter.invulnerable"),
        (MeterMark.Projectile, "meter.projectile"), (MeterMark.Contact, "meter.contact")
    };
    private readonly TrainingMeterHistory _history = new();
    private readonly Font _font;
    private TrainingStripLayout _layout = new(1);
    private int _pitch => _layout.Pitch;
    private bool _strips;
    private int _inspectAge = -1;
    internal int? InspectedFrame => IsVisibleInTree() && _inspectAge >= 0 && _inspectAge < _history.Count
        ? _history.FromEnd(_inspectAge).Frame : null;
    internal TrainingMeterHistory History => _history;

    public TrainingFrameMeter(Font font)
    {
        Name = "TrainingFrameMeter";
        _font = font;
        Size = new Vector2(1256, ClassicHeight);
        Position = new Vector2(12, 650);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    internal void SetLayout(int scale, bool top, bool strips)
    {
        int height = strips ? 114 : ClassicHeight;
        var position = new Vector2(12, top ? 148 : 720 - height);
        if (scale == _layout.Scale && Position == position && strips == _strips) return;
        _layout = new TrainingStripLayout(scale);
        _strips = strips;
        _inspectAge = -1;
        Position = position;
        Size = new Vector2(1256, height);
        QueueRedraw();
    }

    private Vector2? _pointer;

    // Viewport input has already been mapped from the actual window to the game canvas.
    // Do not consume the event or poll the desktop pointer while the game is paused.
    public override void _Input(InputEvent input)
    {
        if (input is InputEventMouseMotion motion) _pointer = motion.Position;
    }

    // Looking back never seeks the clip or battle.
    internal void UpdateInspection(bool paused)
    {
        int age = -1;
        if (paused && _strips && IsVisibleInTree() && _pointer is { } pointer)
        {
            var point = GetGlobalTransformWithCanvas().AffineInverse() * pointer;
            age = _layout.AgeAt(point.X, point.Y, _history.Count);
        }
        if (age == _inspectAge) return;
        _inspectAge = age;
        QueueRedraw();
    }

    public void Reset()
    {
        _inspectAge = -1;
        _history.Reset();
        QueueRedraw();
    }

    public void Observe(PresentationFrame frame, FightRoster roster)
    {
        _history.Observe(frame, roster);
        if (Visible) QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.035f, 0.045f, 0.075f, 0.96f));
        DrawLine(Vector2.Zero, new Vector2(Size.X, 0), new Color("#475164"));
        int count = Math.Min(_history.Count, TimelineWidth / _pitch);
        if (_strips)
        {
            DrawStrips(count);
            return;
        }
        for (int seat = 0; seat < 2; seat++) DrawRow(seat, count);
        DrawLegend(count);
    }

    private void DrawRow(int seat, int count)
    {
        int y = 4 + 23 * seat;
        var now = _history.Latest.Side(seat);
        Text($"P{seat + 1}", 9, y + 15, 18, GameUi.Gold);
        if (count > 0)
        {
            string key = now.Has(MeterMark.WorldPause) ? "meter.worldPause" :
                now.Has(MeterMark.HitPause) ? "meter.hitPause" : Phases[(int)now.Phase];
            Text(L10n.T(key), 43, y + 15, 15, now.Frozen ? GameUi.Text : Palette[(int)now.Phase], 79);
            Text(now.Run.ToString(), 120, y + 15, 15, GameUi.Text, 48, HorizontalAlignment.Right);
        }

        int right = TimelineX + TimelineWidth;
        for (int age = 0; age < TimelineWidth / _pitch; age++)
        {
            int x = right - (age + 1) * _pitch;
            if (age >= count)
            {
                DrawRect(new Rect2(x, y, _pitch - 1, 19), new Color("#252B38"));
                continue;
            }
            var cell = _history.FromEnd(age).Side(seat);
            Color fill = cell.Frozen ? new Color("#636B7E") : Palette[(int)cell.Phase];
            DrawRect(new Rect2(x, y, _pitch - 1, 19), fill);
            DrawMarks(x, y, _pitch - 1, cell.Marks);
        }
        // Label every streak once, leaving singletons free for the contact
        // and pause symbols. Run includes the part that has scrolled away.
        for (int age = 0; age < count;)
        {
            var end = _history.FromEnd(age).Side(seat);
            int span = Math.Min(count - age, end.Run);
            int width = span * _pitch;
            int x = right - age * _pitch - width;
            age += span;
            if (end.Run == 1) continue;
            string duration = end.Run.ToString();
            int size = _pitch == 16 ? 16 : 15;
            int required = (int)Math.Ceiling(_font.GetStringSize(duration, HorizontalAlignment.Left, -1, size).X);
            if (required + 4 > width) continue;
            // Mask the center portion of the grid line under the number. Keep
            // both frame edges and the marker bands visible above and below.
            int backing = Math.Min(width - 1, required + (end.Frozen ? 8 : 4));
            DrawRect(new Rect2(x + (width - backing) / 2, y + 3, backing, 13),
                end.Frozen ? GameUi.Ink : Palette[(int)end.Phase]);
            Text(duration, x, y + 15, size, end.Frozen ? Colors.White : GameUi.Ink,
                width, HorizontalAlignment.Center);
        }
        string advantage = _history.Measuring ? "…" : "—";
        if (_history.AdvantageP1 is { } diff) advantage = (seat == 0 ? diff : -diff).ToString("+0;-0;0") + "F";
        Text(advantage, right + 9, y + 15, 17, advantage.StartsWith('+') ? GameUi.Gold : GameUi.Text,
            98, HorizontalAlignment.Center);
    }

    private void DrawLegend(int count)
    {
        if (count > 0)
            Text($"F{_history.FromEnd(count - 1).Frame}–{_history.Latest.Frame}", 10, 63, 14, GameUi.Muted, 158);
        const int fontSize = 13;
        int x = TimelineX;
        var names = Phases.Select(k => L10n.T(k)).Concat(Markers.Select(m => L10n.T(m.Label))).ToArray();
        int[] widths = names.Select(t => (int)Math.Ceiling(_font.GetStringSize(t, HorizontalAlignment.Left, -1, fontSize).X)).ToArray();
        int gap = Math.Max(1, (TimelineWidth - widths.Sum() - names.Length * 18) / (names.Length - 1));
        for (int i = 0; i < names.Length; i++)
        {
            DrawRect(new Rect2(x, 52, 13, 13), i < Palette.Length ? Palette[i] : new Color("#474F62"));
            if (i >= Palette.Length) DrawMarks(x, 52, 13, Markers[i - Palette.Length].Flag, 13);
            Text(names[i], x + 17, 63, fontSize, GameUi.Text);
            x += 18 + widths[i] + gap;
        }
        Text(L10n.T("meter.advantage"), TimelineX + TimelineWidth + 9, 63, 13, GameUi.Muted, 98, HorizontalAlignment.Center);
    }

    private void DrawMarks(int x, int y, int width, MeterMark flags, int height = 19)
    {
        if ((flags & MeterMark.HitPause) != 0)
            DrawLine(new(x + 1, y + height - 1), new(x + width - 1, y + 1), new Color("#CED6E5"), 2);
        if ((flags & MeterMark.WorldPause) != 0)
        {
            DrawRect(new Rect2(x + 2, y + 1, 2, height - 2), GameUi.Text);
            DrawRect(new Rect2(x + width - 4, y + 1, 2, height - 2), GameUi.Text);
        }
        if ((flags & MeterMark.Cancel) != 0) DrawRect(new Rect2(x, y, width, 3), GameUi.Gold);
        if ((flags & MeterMark.Invulnerable) != 0) DrawRect(new Rect2(x, y + height - 3, width, 3), Colors.White);
        if ((flags & MeterMark.Projectile) != 0)
            DrawRect(new Rect2(x, y + height - 3, width, (flags & MeterMark.Invulnerable) != 0 ? 2 : 3), new Color("#522AB6"));
        if ((flags & MeterMark.Contact) != 0) DrawCircle(new Vector2(x + width - 3, y + 3), 2.5f, Colors.White);
    }

    private void Text(string label, int x, int baseline, int size, Color color, int width = -1,
        HorizontalAlignment align = HorizontalAlignment.Left)
    {
        while (size > 10 && width > 0 && _font.GetStringSize(label, HorizontalAlignment.Left, -1, size).X > width) size--;
        DrawString(_font, new Vector2(x, baseline), label, align, width, size, color);
    }
}
