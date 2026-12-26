using Godot;

namespace NewKOF.Game;

internal sealed partial class PaletteEditor
{
    private Control? _stage;
    private Node2D _actor = null!;
    private MugenSpriteVisual? _body, _fx;
    private double _ticks;
    private int _duration;
    private string _clip = "";
    private readonly List<(string Clip, string Label)> _poses = new();

    private void PreparePreview()
    {
        _stage?.QueueFree();
        _stage = new Control
        {
            Position = new(33, 141), Size = new(454, 388), ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_stage);
        _actor = new Node2D();
        _stage.AddChild(_actor);
        _body = MugenSpriteVisual.TryLoad(_actor, Entry.VisualId);
        _fx = _body?.CreateCompanion(_actor);
        _poses.Clear();
        if (_body is null) return;
        foreach (var (clip, label) in new[] { ("idle","idle"), ("walk","walk"), ("state200","attack"), ("hurt","hurt") })
            if (_body.HasClip(clip)) _poses.Add((clip, T(label)));
        StartPose();
    }

    private void UpdatePreview()
    {
        _body?.SetPalette(_asset is null || _compare || _draft.Changes.Count == 0 ? null :
            new SpritePalette(Entry.VisualId, _asset.Banks, _draft.ByBank(), _asset.AtlasSha256));
        Present();
    }

    private void StartPose()
    {
        _ticks = 0;
        _body?.Hide();
        _fx?.Hide();
        if (_body is null || _fx is null || _poses.Count == 0) return;
        bool fx = _effect && _rows.Length > 0;
        var visual = fx ? _fx : _body;
        _clip = fx ? Bank.Clip : _poses[_pose].Clip;
        _duration = Math.Clamp(visual.ClipDuration(_clip), 1, 240);
        // Fit a single transform to the whole clip, so the sprite retains its
        // authored origin through punches, recoil and moving projectile frames.
        _actor.Position = Vector2.Zero;
        _actor.Scale = Vector2.One;
        Rect2? bounds = null;
        float largest = 0;
        for (int t = 0; t < _duration; t++)
        {
            if (visual.Apply(_clip, t, t, false, false) && visual.VisibleWorldRect is Rect2 world)
            {
                Rect2 rect = _actor.GlobalTransform.AffineInverse() * world;
                bounds = bounds?.Merge(rect) ?? rect;
                if (_paused && rect.Area > largest && (fx || _poses[_pose].Clip == "state200"))
                {
                    largest = rect.Area;
                    _ticks = t;
                }
            }
        }
        if (bounds is Rect2 area)
        {
            float scale = Math.Clamp(Mathf.Floor(Mathf.Min(428 / area.Size.X, 348 / area.Size.Y)), 1, 5);
            _actor.Scale = Vector2.One * scale;
            _actor.Position = new Vector2(227 - area.GetCenter().X * scale,
                fx ? 194 - area.GetCenter().Y * scale : 360 - area.End.Y * scale).Round();
        }
        Present();
        QueueRedraw();
    }

    private void Present()
    {
        if (_body is null || _fx is null || _duration < 1) return;
        bool fx = _effect && _rows.Length > 0;
        var visual = fx ? _fx : _body;
        int tick = (int)_ticks % _duration;
        visual.Apply(_clip, tick, tick, false, false);
    }

    public override void _Process(double delta)
    {
        if (_paused || _dialog) return;
        int oldTick = (int)_ticks;
        _ticks += delta * (_effect ? 24 : 36);
        if (oldTick != (int)_ticks) Present();
    }
}
