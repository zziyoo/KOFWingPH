using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF;

/// <summary>
/// 数据驱动的纯表现 Explod 层（E5）：按招式 tick 生成闪光/爆炸/残影，
/// 只读取权威状态与 binding，不影响坐标、碰撞框、投射物或任何判定。
/// </summary>
internal sealed partial class EffectVisualLayer : Node2D
{
    internal CombatVisualPlan? Plan { get; set; }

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
        public SpriteEffectBinding? OwnerBinding;
        public string? MoveId;
        public int MoveStartedFrame;
    }

    private readonly List<Instance> _instances = new();
    // MAX activation follows the fighter's committed action tick, not the global effect age.
    private readonly Instance?[] _activationBursts = new Instance?[2];
    private readonly int[] _activationAuditFrame = { -1, -1 };
    private readonly bool _activationAudit = OS.GetCmdlineUserArgs().Contains("--max-burst-audit");
    private readonly int[] _previousTick = { -1, -1 };
    private readonly int[] _previousStart = { -1, -1 };
    private readonly string?[] _previousMove = { null, null };
    private int _lastFrame = -1;
    private readonly KofXiSuperSparks _superSparks = new();
    private bool _sparksPrepared;
    private readonly bool _boundAudit = OS.GetCmdlineUserArgs().Contains("--bound-effect-audit");
    private int _boundAuditFrame = -1;

    public Action<string, float>? PlaySound { get; set; }
    public Action<int, string, float, int>? PlayChannelSound { get; set; }

    public void Apply(BattleState state, FighterVisual? p1, FighterVisual? p2, Vector2 origin,
        FightRoster? roster, bool playerPresentation = false)
    {
        if (playerPresentation && !_sparksPrepared)
        {
            _superSparks.Preload();
            _sparksPrepared = true;
        }
        if (state.Frame != _lastFrame)
        {
            _lastFrame = state.Frame;
            if (roster is null || !BattleSimulation.IsMaxActivationScreenFrozen(roster, state))
            {
                Advance();
                _superSparks.Advance();
            }
        }
        for (int seat = 0; seat < 2; seat++)
        {
            FighterState fighter = state.Fighter(seat);
            FighterVisual? visual = seat == 0 ? p1 : p2;
            MugenSpriteVisual? source = visual?.SpriteSource;
            if (fighter.MoveId is not string moveId || !fighter.IsInMove)
            {
                ClearActivationBurst(seat);
                _previousTick[seat] = -1;
                _previousStart[seat] = -1;
                _previousMove[seat] = null;
                continue;
            }
            int tick = fighter.MoveElapsedFrames;
            bool newInstance = _previousStart[seat] != fighter.MoveStartedFrame ||
                _previousMove[seat] != moveId;
            int from = newInstance ? -1 : _previousTick[seat];
            MoveDefinition? move = roster?.Fighter(seat).FindMoveById(moveId);
            MaxModeDefinition? activation = move?.MaxMode;
            var effects = source?.EffectsFor(moveId) ?? Array.Empty<SpriteEffectBinding>();
            SpriteEffectBinding? activationEffect = activation is { ActivationEffectFrames: > 0 }
                ? effects.FirstOrDefault(effect => effect.Tick == 0) : null;
            if (source is null)
                ClearActivationBurst(seat);
            else
                ApplyActivationBurst(seat, state.Frame, fighter, source, activation, activationEffect, origin, newInstance);
            if (tick > from)
            {
                var tier = SuperSparkCatalog.ForMove(move, playerPresentation);
                bool replaceLegacy = _superSparks.Has(tier);
                if (replaceLegacy && newInstance && Plan?.Direction.ReduceFlashes != true && _superSparks.Start(this, tier,
                    origin + new Vector2((float)fighter.PositionX.ToDouble(),
                        -(float)fighter.PositionY.ToDouble() - 85)) && SpriteAuditCost.Enabled())
                {
                    SpriteAuditCost.Print($"[EffectAudit] fighter={seat} move={moveId} tick={tick} " +
                        $"clip=kofxi_super_spark_{tier.ToString().ToLowerInvariant()} duration={SuperSparkCatalog.Duration}");
                }
                if (source is not null)
                {
                    foreach (SpriteEffectBinding effect in effects)
                    {
                        if (ReferenceEquals(effect, activationEffect))
                            continue; // The synchronized activation effect is applied above, including tick zero.
                        if (effect.Tick <= from || effect.Tick > tick)
                            continue;
                        // If the optional atlas is unavailable, leave the authored effect intact.
                        if (replaceLegacy && effect.Clip is "sdm_flash_a" or "sdm_flash_b")
                            continue;
                        Spawn(seat, fighter, source, effect, origin);
                    }
                    foreach (SpriteSoundBinding sound in source.SoundsFor(moveId))
                    {
                        if (sound.ExecutedTick(fighter) is int soundTick && soundTick > from && soundTick <= tick)
                            PlayMoveSound(seat, moveId, sound with { Tick=soundTick });
                    }
                }
            }
            _previousTick[seat] = tick;
            _previousStart[seat] = fighter.MoveStartedFrame;
            _previousMove[seat] = moveId;
        }
        UpdateBoundEffects(state, origin);
    }

    private void ApplyActivationBurst(int seat, int frame, FighterState fighter, MugenSpriteVisual source,
        MaxModeDefinition? activation, SpriteEffectBinding? effect, Vector2 origin, bool newInstance)
    {
        int tick = fighter.MoveElapsedFrames;
        bool visible = false;
        int sourceTick = -1;
        if (effect is not null && activation?.IsActivationEffectActive(tick) == true)
        {
            if (newInstance)
                ClearActivationBurst(seat);
            var burst = _activationBursts[seat] ??= CreateInstance(seat, fighter, source, effect, origin);
            if (burst is not null)
            {
                sourceTick = activation.ActivationEffectSourceTick(tick, effect.Duration);
                burst.Sprite.Apply(burst.Clip, sourceTick, 0, false, burst.Left);
                visible = burst.Sprite.VisibleWorldRect.HasValue;
            }
        }
        else
            ClearActivationBurst(seat);

        if (_activationAudit && activation is { ActivationEffectFrames: > 0 } && _activationAuditFrame[seat] != frame)
        {
            _activationAuditFrame[seat] = frame;
            GD.Print($"[MaxBurstVisualAudit] state={frame} seat={seat} tick={tick} visible={visible} " +
                $"clip={effect?.Clip ?? "-"} duration={activation.ActivationEffectFrames} sourceTick={sourceTick}");
        }
    }

    private void ClearActivationBurst(int seat)
    {
        if (_activationBursts[seat] is not { } burst)
            return;
        burst.Root.Hide(); // Disappear this frame, not at the end of Godot's deferred free.
        burst.Root.QueueFree();
        _activationBursts[seat] = null;
    }

    private void Spawn(int seat, FighterState fighter, MugenSpriteVisual source,
        SpriteEffectBinding effect, Vector2 origin)
    {
        if (CreateInstance(seat, fighter, source, effect, origin) is { } instance)
            _instances.Add(instance);
    }

    private Instance? CreateInstance(int seat, FighterState fighter, MugenSpriteVisual source,
        SpriteEffectBinding effect, Vector2 origin)
    {
        if (!source.HasClip(effect.Clip))
            return null;
        float flashScale = effect.Clip is "sdm_flash_a" or "sdm_flash_b"
            ? SuperSparkCatalog.FlashScale : 1f;
        float displayScale = (float)effect.Scale * flashScale;
        var root = new Node2D
        {
            Position = origin + new Vector2(
                (float)fighter.PositionX.ToDouble() + (fighter.Facing == BattleCore.State.Facing.Right ? 1 : -1) * effect.OffsetX,
                -(float)fighter.PositionY.ToDouble() + effect.OffsetY),
            Scale = new Vector2(displayScale, displayScale),
            ZIndex = effect.Layer,
            Modulate = new Color(1, 1, 1, (float)effect.Alpha),
        };
        AddChild(root);
        var sprite = source.CreateCompanion(root, effect.Additive);
        sprite.ConfigureBlend(Plan, effect.Clip);
        if (Plan?.Direction.ReduceFlashes == true && effect.Clip is "sdm_flash_a" or "sdm_flash_b")
            root.Modulate = root.Modulate with { A = root.Modulate.A * .15f };
        var instance = new Instance
        {
            Root = root,
            Sprite = sprite,
            Clip = effect.Clip,
            Duration = effect.Duration,
            Owner = seat,
            Additive = effect.Additive,
            Left = fighter.Facing == BattleCore.State.Facing.Left,
            OwnerBinding = effect.FollowOwner ? effect : null,
            MoveId = fighter.MoveId,
            MoveStartedFrame = fighter.MoveStartedFrame,
        };
        if (!string.IsNullOrEmpty(effect.Sound))
            PlaySound?.Invoke(effect.Sound!, 0);
        if (SpriteAuditCost.Enabled())
            SpriteAuditCost.Print($"[EffectAudit] fighter={seat} move={fighter.MoveId} " +
                $"tick={fighter.MoveElapsedFrames} clip={effect.Clip} pos=" +
                $"{root.Position.X:0.##},{root.Position.Y:0.##} duration={effect.Duration}");
        return instance;
    }

    /// <summary>纯表现音效：按招式 tick 播放原版 SND 采样，AudioAudit 打印身份与原因。</summary>
    private void PlayMoveSound(int seat, string moveId, SpriteSoundBinding sound)
    {
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--audio-audit") >= 0)
            GD.Print($"[AudioAudit] source=move tick={sound.Tick} move={moveId} seat={seat} " +
                $"sound={sound.Sound} gainDb={sound.VolumeDb} original=snd({sound.Original ?? "?"})" +
                (sound.Channel is int sourceChannel ? $" channel={sourceChannel}" : ""));
        if (sound.Channel is int channel && PlayChannelSound is not null)
            PlayChannelSound(seat, sound.Sound, sound.VolumeDb, channel);
        else
            PlaySound?.Invoke(sound.Sound, sound.VolumeDb);
    }

    private void Advance()
    {
        for (int i = _instances.Count - 1; i >= 0; i--)
        {
            Instance instance = _instances[i];
            if (instance.OwnerBinding is not null)
                continue;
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

    private void UpdateBoundEffects(BattleState state, Vector2 origin)
    {
        bool audit = _boundAudit && _boundAuditFrame != state.Frame;
        _boundAuditFrame = state.Frame;
        for (int i = _instances.Count - 1; i >= 0; i--)
        {
            Instance instance = _instances[i];
            if (instance.OwnerBinding is not { } binding)
                continue;
            var sample = binding.SampleOwner(state.Fighter(instance.Owner), instance.MoveId!, instance.MoveStartedFrame);
            if (sample is not { } pose)
            {
                // A finite Explod continues at its last bound position. Preserve existing
                // lifetime policy for effects with no authored detachment.
                if (binding.BindTicks.HasValue && instance.Age < instance.Duration)
                {
                    instance.OwnerBinding = null;
                    continue;
                }
                instance.Root.Hide();
                Remove(i);
                continue;
            }
            instance.Root.Position = origin + new Vector2((float)pose.PositionX.ToDouble(), -(float)pose.PositionY.ToDouble());
            instance.Left = pose.Facing == Facing.Left;
            instance.Age = pose.Tick + 1;
            instance.Sprite.Apply(instance.Clip, pose.Tick, 0, false, instance.Left);
            if (audit)
                GD.Print($"[BoundEffectAudit] logic={state.Frame} fighter={instance.Owner} move={instance.MoveId} " +
                    $"tick={pose.Tick} x={pose.PositionX.RawValue} y={pose.PositionY.RawValue}");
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
        ClearActivationBurst(0);
        ClearActivationBurst(1);
        _activationAuditFrame[0] = _activationAuditFrame[1] = -1;
        _superSparks.Clear();
        _previousTick[0] = _previousTick[1] = -1;
        _previousStart[0] = _previousStart[1] = -1;
        _previousMove[0] = _previousMove[1] = null;
        _lastFrame = -1;
    }

    public int Count => _instances.Count + _superSparks.Count +
        (_activationBursts[0] is null ? 0 : 1) + (_activationBursts[1] is null ? 0 : 1);
}
