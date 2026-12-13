using Godot;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.State;

namespace NewKOF;

/// <summary>
/// 数据驱动的纯表现 Explod 层（E5）：按招式 tick 生成闪光/爆炸/残影，
/// 只读取权威状态与 binding，不影响坐标、碰撞框、投射物或任何判定。
/// </summary>
internal sealed partial class EffectVisualLayer : Node2D
{
    private sealed class Instance
    {
        public required Node2D Root;
        public required MugenSpriteVisual Sprite;
        public required string Clip;
        public required int Duration;
        public int Age;
        public int Owner;
        public bool Additive;
        public bool Left;
    }

    private readonly List<Instance> _instances = new();
    private readonly int[] _previousTick = { -1, -1 };
    private readonly int[] _previousStart = { -1, -1 };
    private readonly string?[] _previousMove = { null, null };
    private int _lastFrame = -1;

    public Action<string, float>? PlaySound { get; set; }

    public void Apply(BattleState state, FighterVisual? p1, FighterVisual? p2, Vector2 origin)
    {
        if (state.Frame != _lastFrame)
        {
            _lastFrame = state.Frame;
            Advance();
        }
        for (int seat = 0; seat < 2; seat++)
        {
            FighterState fighter = state.Fighter(seat);
            FighterVisual? visual = seat == 0 ? p1 : p2;
            MugenSpriteVisual? source = visual?.SpriteSource;
            if (source is null || fighter.MoveId is not string moveId || !fighter.IsInMove)
            {
                _previousTick[seat] = -1;
                _previousStart[seat] = -1;
                _previousMove[seat] = null;
                continue;
            }
            int tick = fighter.MoveElapsedFrames;
            bool newInstance = _previousStart[seat] != fighter.MoveStartedFrame ||
                _previousMove[seat] != moveId;
            int from = newInstance ? -1 : _previousTick[seat];
            if (tick > from)
            {
                foreach (SpriteEffectBinding effect in source.EffectsFor(moveId))
                {
                    if (effect.Tick > from && effect.Tick <= tick)
                        Spawn(seat, fighter, source, effect, origin);
                }
                foreach (SpriteSoundBinding sound in source.SoundsFor(moveId))
                {
                    if (sound.Tick > from && sound.Tick <= tick)
                        PlayMoveSound(seat, moveId, sound);
                }
            }
            _previousTick[seat] = tick;
            _previousStart[seat] = fighter.MoveStartedFrame;
            _previousMove[seat] = moveId;
        }
    }

    private void Spawn(int seat, FighterState fighter, MugenSpriteVisual source,
        SpriteEffectBinding effect, Vector2 origin)
    {
        if (!source.HasClip(effect.Clip))
            return;
        var root = new Node2D
        {
            Position = origin + new Vector2(
                (float)fighter.PositionX.ToDouble() + (fighter.Facing == BattleCore.State.Facing.Right ? 1 : -1) * effect.OffsetX,
                -(float)fighter.PositionY.ToDouble() + effect.OffsetY),
            Scale = new Vector2((float)effect.Scale, (float)effect.Scale),
            ZIndex = effect.Layer,
            Modulate = new Color(1, 1, 1, (float)effect.Alpha),
        };
        AddChild(root);
        var sprite = source.CreateCompanion(root, effect.Additive);
        _instances.Add(new Instance
        {
            Root = root,
            Sprite = sprite,
            Clip = effect.Clip,
            Duration = effect.Duration,
            Owner = seat,
            Additive = effect.Additive,
            Left = fighter.Facing == BattleCore.State.Facing.Left,
        });
        if (!string.IsNullOrEmpty(effect.Sound))
            PlaySound?.Invoke(effect.Sound!, 0);
        if (SpriteAuditCost.Enabled())
            SpriteAuditCost.Print($"[EffectAudit] fighter={seat} move={fighter.MoveId} " +
                $"tick={fighter.MoveElapsedFrames} clip={effect.Clip} pos=" +
                $"{root.Position.X:0.##},{root.Position.Y:0.##} duration={effect.Duration}");
    }

    /// <summary>纯表现音效：按招式 tick 播放原版 SND 采样，AudioAudit 打印身份与原因。</summary>
    private void PlayMoveSound(int seat, string moveId, SpriteSoundBinding sound)
    {
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--audio-audit") >= 0)
            GD.Print($"[AudioAudit] source=move tick={sound.Tick} move={moveId} seat={seat} " +
                $"sound={sound.Sound} gainDb={sound.VolumeDb} original=snd({sound.Original ?? "?"})");
        PlaySound?.Invoke(sound.Sound, sound.VolumeDb);
    }

    private void Advance()
    {
        for (int i = _instances.Count - 1; i >= 0; i--)
        {
            Instance instance = _instances[i];
            if (instance.Sprite.Apply(instance.Clip, instance.Age, 0, false, instance.Left) != true)
            {
                Remove(i);
                continue;
            }
            instance.Age++;
            if (instance.Age >= instance.Duration)
                Remove(i);
        }
    }

    private void Remove(int index)
    {
        Instance instance = _instances[index];
        instance.Root.QueueFree();
        _instances.RemoveAt(index);
    }

    public void Clear()
    {
        foreach (Instance instance in _instances)
            instance.Root.QueueFree();
        _instances.Clear();
        _previousTick[0] = _previousTick[1] = -1;
        _previousStart[0] = _previousStart[1] = -1;
        _previousMove[0] = _previousMove[1] = null;
        _lastFrame = -1;
    }

    public int Count => _instances.Count;
}
