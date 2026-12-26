using Godot;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.State;

namespace NewKOF;

/// <summary>
/// Presentation-only layer for hyper-jump afterimages. Each ghost is an isolated
/// snapshot node at the sampled world position; the live fighter and the rest of
/// the screen are never blended or blurred.
/// </summary>
public sealed partial class AfterimageVisualLayer : Node2D
{
    private static readonly Color Tint = new(0.80f, 0.93f, 1.0f);

    private sealed class Entry
    {
        public required int Serial { get; init; }
        public required Node2D Root { get; init; }
    }

    private readonly HyperJumpAfterimageController _controller = new();
    private readonly List<Entry> _entries = new();

    public int ActiveGhostCount => _controller.GhostCount;

    public bool TryBeginSample(int seat, int logicFrame, FighterState fighter) =>
        _controller.ShouldSample(seat, logicFrame, fighter);

    public void AddSample(int seat, int logicFrame, FighterState fighter, string clip, int visualFrame,
        Node2D root)
    {
        AfterimageSample sample = _controller.AddSample(seat, logicFrame,
            fighter.PositionX.ToDouble(), fighter.PositionY.ToDouble(),
            fighter.Facing, fighter.JumpKind, clip, visualFrame);
        AddChild(root);
        _entries.Add(new Entry { Serial = sample.Serial, Root = root });
        Sync(0);
    }

    // BattleScene supplies the actual step length during I2 frame advance.
    internal double? StepSeconds { get; set; }
    public override void _Process(double delta) => Sync(StepSeconds ?? delta);

    private void Sync(double delta)
    {
        _controller.Advance(delta);
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            Entry entry = _entries[i];
            if (TryFind(entry.Serial, out int index))
            {
                float alpha = (float)_controller.OpacityAt(index);
                entry.Root.Modulate = new Color(Tint.R, Tint.G, Tint.B, alpha);
            }
            else
            {
                entry.Root.QueueFree();
                _entries.RemoveAt(i);
            }
        }
    }

    private bool TryFind(int serial, out int index)
    {
        for (int i = 0; i < _controller.GhostCount; i++)
        {
            if (_controller.SampleAt(i).Serial != serial) continue;
            index = i;
            return true;
        }
        index = -1;
        return false;
    }

    public void Reset()
    {
        _controller.Reset();
        foreach (Entry entry in _entries)
            entry.Root.QueueFree();
        _entries.Clear();
    }
}
