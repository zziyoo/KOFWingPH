using Godot;

namespace NewKOF.Game;

/// <summary>Overview of the whole retained segment, independent of meter zoom.</summary>
internal sealed partial class TrainingReviewRail : Control
{
    private readonly TrainingReplay _log;
    private readonly Action<int> _seek;
    private int _cursor;
    private const float Pad = 8;

    internal TrainingReviewRail(TrainingReplay log, Action<int> seek)
    {
        _log = log;
        _seek = seek;
        Position = new(96, 474);
        Size = new(1088, 50);
        MouseDefaultCursorShape = CursorShape.PointingHand;
    }

    internal void Select(int index)
    {
        _cursor = index;
        QueueRedraw();
    }

    private float X(int index) => Pad + (Size.X - 2 * Pad) * index / Math.Max(1, _log.Count - 1);

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, Size.X, Size.Y), new Color("131e30"));
        float width = Math.Clamp(X(1) - X(0), 1, 2 * Pad);
        for (int i = 0; i < _log.Count; i++)
        {
            var entry = _log[i];
            float x = X(i);
            if (entry.Frame.LogicFrame % 30 == 0)
                DrawLine(new(x, 3), new(x, 47), new Color("304158"));
            for (int seat = 0; seat < 2; seat++)
            {
                float y = 13 + seat * 24;
                var cell = entry.Meter.Side(seat);
                var color = seat == 0 ? GameUi.Cyan : GameUi.Gold;
                if (cell.Phase is MeterPhase.Startup or MeterPhase.Active or MeterPhase.Recovery)
                    DrawRect(new Rect2(x - width / 2, y - 3, width, 6), new Color(color, cell.Frozen ? .21f : .52f));
                if (cell.Has(MeterMark.Contact)) DrawCircle(new(x, y), 5, color);
            }
        }
        float cursor = X(_cursor);
        DrawLine(new(cursor, 0), new(cursor, Size.Y), Colors.White, 2);
        DrawColoredPolygon([new(cursor - 5, 0), new(cursor + 5, 0), new(cursor, 7)], Colors.White);
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            int index = Nearest(click.Position.X);
            // Named seat lanes make a dense contact selectable even on a long clip.
            int seat = click.Position.Y < Size.Y / 2 ? 0 : 1;
            float nearest = 6;
            for (int i = 0; i < _log.Count; i++)
            {
                float distance = Math.Abs(X(i) - click.Position.X);
                if (distance >= nearest || !_log[i].Meter.Side(seat).Has(MeterMark.Contact)) continue;
                nearest = distance;
                index = i;
            }
            _seek(index);
            AcceptEvent();
        }
        if (input is InputEventMouseMotion motion && motion.ButtonMask.HasFlag(MouseButtonMask.Left))
        {
            _seek(Nearest(motion.Position.X));
            AcceptEvent();
        }
    }

    private int Nearest(float x) => Math.Clamp(
        (int)Math.Round((x - Pad) * (_log.Count - 1) / (Size.X - 2 * Pad)), 0, _log.Count - 1);
}
