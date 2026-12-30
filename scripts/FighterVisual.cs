using Godot;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;

namespace NewKOF;

/// <summary>
/// <b>角色视觉控制器</b>（阶段 10C，D125）：把 <see cref="AnimationResolver"/> 解析出的姿态
/// 应用到 Godot 节点上。
///
/// <para><b>单向数据流</b>：<c>FighterState → AnimationResolver → ResolvedPose → Node2D/ColorRect</c>。
/// 本类<b>绝不</b>写回战斗状态、不改位置速度、不判定命中或硬直；动画只是权威状态的投影。</para>
///
/// <para>姿态坐标以「脚在原点、Y 向上」定义，转成 Godot 的 Y 向下：矩形顶边 =
/// <c>-(offsetY + height)</c>。朝左时水平偏移与旋转取镜像。</para>
/// </summary>
public sealed class FighterVisual
{
    private readonly Node2D _root;
    private readonly ColorRect _body;
    private readonly FighterVisualClock _clock;

    private AnimationSet _set;
    private MugenSpriteVisual? _sprite;
    private readonly CombatSurface _combatSurface = new();
    internal CharacterMotionBlur? Motion { get; set; }
    internal void DrawMotion(int logicFrame, bool suppressed)
    {
        if (Motion == null) return;
        if (suppressed || _heldHitFlash || _heldMaxBlink || !_body.Visible && _sprite?.Silhouette == true)
        {
            Motion.Clear();
            return;
        }
        Motion.Draw(logicFrame, _body.Visible ? _body : _sprite?.CanvasSprite,
            _body.Visible ? null : _sprite?.ActiveLookup);
    }
    internal bool ReduceFlashes { get; set; }
    internal void RestoreBody() => _combatSurface.Restore();
    internal Rect2? DrawPalette(PaletteSample? sample)
    {
        _combatSurface.Restore();
        CanvasItem? target = _body.Visible ? _body : _sprite?.CanvasSprite;
        if (target is not { Visible: true }) return null;
        if (sample is { } s) _combatSurface.Show(target, s, ReduceFlashes, _body.Visible ? null : _sprite?.ActiveLookup);
        return _body.Visible ? _body.GetGlobalRect() : _sprite?.VisibleWorldRect;
    }

    private readonly VisualFlash _flash = new();
    private readonly GuardVisualPose _guardPose;
    private readonly HitReactionVisualPose _hitReaction;
    private CommandDirection? _walkDirection;
    private bool _guardStance;
    private bool _heldMaxBlink;
    private bool _heldHitFlash;
    private readonly ThrowVisual? _throwVisual;

    private readonly string? _visualOverride;
    private readonly string? _overrideFighter;
    private readonly AfterimageVisualLayer? _afterimages;
    private readonly int _seat;

    public FighterVisual(Node2D root, ColorRect body, AnimationSet set, string? visualOverride = null,
        string? overrideFighter = null, ThrowVisual? throwVisual = null,
        AfterimageVisualLayer? afterimages = null, int seat = 0)
    {
        _root = root ?? throw new System.ArgumentNullException(nameof(root));
        _body = body ?? throw new System.ArgumentNullException(nameof(body));
        _set = set ?? throw new System.ArgumentNullException(nameof(set));
        _clock = new();
        _guardPose = new();
        _hitReaction = new();
        _visualOverride = visualOverride;
        _overrideFighter = overrideFighter;
        _throwVisual = throwVisual;
        _afterimages = afterimages;
        _seat = seat;
        _sprite = MugenSpriteVisual.TryLoad(_root, VisualId(set), OverrideApplies(set));
    }

    // A speculative track shares only the drawing target and immutable sprite bindings.
    // All pose clocks are independent. In particular no afterimage sampler or feedback
    // sink is installed, and any visible hit flash is owned by the confirmed track.
    private readonly FighterVisual? _confirmed;
    internal int PoseLogicFrame => _clock.LastLogicFrame;
    internal FighterVisual(FighterVisual confirmed, ThrowVisual throwVisual)
    {
        _confirmed = confirmed;
        _root = confirmed._root;
        _body = confirmed._body;
        _sprite = confirmed._sprite;
        _set = confirmed._set;
        _seat = confirmed._seat;
        _throwVisual = throwVisual;
        _clock = confirmed._clock.Fork();
        _guardPose = confirmed._guardPose.Fork();
        _hitReaction = confirmed._hitReaction.Fork();
        _walkDirection = confirmed._walkDirection;
        _guardStance = confirmed._guardStance;
        _heldMaxBlink = confirmed._heldMaxBlink;
    }

    /// <summary>当前使用的表现配置。</summary>
    public AnimationSet AnimationSet => _set;
    internal MugenSpriteVisual? SpriteSource => _sprite;
    internal void SetPalette(SpritePalette? palette) => _sprite?.SetPalette(palette);
    internal void PreloadBoundTextures() => _sprite?.PreloadBoundTextures();

    /// <summary>当前动画名（诊断/HUD 用）。</summary>
    public string CurrentClip { get; private set; } = "-";

    /// <summary>切换表现配置（换人/换角色时）；同一实例不重置时钟。</summary>
    public void SetAnimationSet(AnimationSet set)
    {
        if (set is null)
            throw new System.ArgumentNullException(nameof(set));
        if (ReferenceEquals(_set, set))
            return;

        RestoreBody();
        _set = set;
        _sprite?.Dispose();
        _sprite = MugenSpriteVisual.TryLoad(_root, VisualId(set), OverrideApplies(set));
        Reset();
    }

    private string VisualId(AnimationSet set) =>
        _visualOverride is not null && OverrideApplies(set) ? _visualOverride : set.VisualId;
    private bool OverrideApplies(AnimationSet set) => _visualOverride is not null &&
        (_overrideFighter is null || _overrideFighter == set.FighterId);

    private AirTechPose? AutoAirTechPose(FighterState state)
    {
        if (state.RecoveryAfterHit.AutomaticAirTechTicks <= 0)
            return null;
        var timing = _sprite?.AutomaticAirTechTiming;
        return AirTechPose.Resolve(state, timing.HasValue, false, timing?.Frames, timing?.Repeats == true);
    }
    private (string Clip, int? Tick) SpriteClip(FighterState fighter, string clip)
    {
        if(fighter.SourceNeutral is {} neutral && fighter.LogicState==FighterLogicState.Standing)
        {
            string authored=$"sourceNeutral_{neutral.Animation}";
            if(_sprite?.HasClip(authored)!=true)throw new InvalidOperationException($"Missing linked source-neutral AIR {neutral.Animation}.");
            return (authored,neutral.AnimationTick);
        }
        if (_throwVisual?.Clip(fighter) is string throwClip && _sprite?.HasClip(throwClip) == true)
            return (throwClip, null);
        if (AutoAirTechPose(fighter) is { SpriteClip: string roll } airTech)
            return (roll, airTech.Tick);
        if (_sprite is not null && fighter.LaunchReaction is { } reaction)
        {
            if (reaction.Profile.DiveSlam is not null)
            {
                string? exact = reaction.IsInInitialFlight ? "launch_dive_flight" : reaction.Phase switch
                {
                    LaunchReactionPhase.Impact => "launch_dive_impact",
                    LaunchReactionPhase.Bounce => "launch_dive_bounce",
                    _ => null,
                };
                if (exact is not null && _sprite.HasClip(exact))
                    return (exact, reaction.IsInInitialFlight ? _hitReaction.Elapsed : reaction.Ticks - 1);
            }
            if (reaction.Profile.Slide is { } slide)
            {
                string? slideClip = reaction.IsInInitialFlight ? "launch_slide_flight"
                    : reaction.Phase == LaunchReactionPhase.Lying
                        ? (reaction.Ticks <= slide.StopTick ? "launch_slide_contact" : "launch_slide_rest") : null;
                if (slideClip is not null && _sprite.HasClip(slideClip))
                    return (slideClip, reaction.IsInInitialFlight ? _hitReaction.Elapsed : reaction.Ticks - 1);
            }
            // HitDef animtype is authored independently of launch velocity. Up/Diagup retain
            // their AIR variants through impact, rebound and wakeup; airborne Hard uses Back.
            var kind = reaction.Profile.AnimationType;
            if (kind != LaunchAnimationType.Standard)
            {
                int variant = kind == LaunchAnimationType.Up ? 1 : kind == LaunchAnimationType.DiagonalUp ? 2 : 0;
                // Pinned common_kof5050 tests native VelY>=1 before that tick's gravity.
                FixedPoint descentThreshold = -FixedPoint.One - (fighter.HitLaunchGravity ?? FixedPoint.Zero);
                bool descending = reaction.Phase == LaunchReactionPhase.Fall && fighter.VelocityY <= descentThreshold;
                // AIR may omit5060 (Back). Native SelfAnimExist then keeps5050 and
                // its existing clock; do not restart the generic Fall clip instead.
                descending &= _sprite.HasClip($"launch_authored_descend_{variant}");
                string authored = reaction.IsInInitialFlight
                    ? $"launch_authored_{(descending ? "descend" : "flight")}_{variant}"
                    : $"launch_authored_{reaction.Phase}_{variant}";
                if (_sprite.HasClip(authored))
                {
                    int tick = reaction.IsInInitialFlight ? _hitReaction.Elapsed : reaction.Ticks - 1;
                    if (descending && fighter.HitLaunchGravity is { } gravity)
                        tick = Math.Max(0, (int)((descentThreshold-fighter.VelocityY).ToDouble()/gravity.ToDouble()));
                    return (authored, tick);
                }
            }
            string launch = reaction.Profile.StartInFall && reaction.Phase is LaunchReactionPhase.Shake or LaunchReactionPhase.Fall
                ? "launch_trip" : $"launch_{reaction.Phase}";
            if (_sprite.HasClip(launch))
                return (launch, reaction.Phase switch
                {
                    LaunchReactionPhase.Shake or LaunchReactionPhase.Lift => 0,
                    LaunchReactionPhase.Tech or LaunchReactionPhase.AirTech => reaction.Ticks - 1,
                    _ when reaction.Profile.StartInFall => reaction.Ticks - 1,
                    _ => _sprite.LaunchReactionTick(_hitReaction.MoveId, reaction.Ticks),
                });
        }
        if (fighter.LogicState == FighterLogicState.Hitstun &&
            _sprite?.HitReactionClip(_hitReaction.MoveId,
                fighter.GroundReaction.Kind is GroundHitReaction.Heavy or GroundHitReaction.CrouchingLight
                    or GroundHitReaction.HeavyLow or GroundHitReaction.LightLow
                    ? fighter.GroundReaction.Tick - 1 : _hitReaction.Elapsed,
                fighter.GroundReaction.Crouching) is { } hitClip)
            return hitClip;
        if (fighter.LogicState == FighterLogicState.Blockstun && _guardPose.Crouching &&
            _sprite?.HasClip("guard_crouch") == true)
            return ("guard_crouch", null);
        // 击飞 / 倒地 / 起身：没有来源脚本反应曲线（JCD、地面 CD、扫倒等）时，
        // 统一按逻辑状态映射到原版 AIR 动作，避免表现层回落到待机姿态。
        if (fighter.LaunchReaction is null && _sprite is not null &&
            KnockdownClip(fighter) is { } knockdown)
            return knockdown;
        if (fighter.CrouchReturnTicks > 0 && _sprite?.HasClip("crouch_rise") == true)
            return ("crouch_rise", fighter.CrouchReturnTicks - 1);
        string state = fighter.LogicState == FighterLogicState.Standing && _walkDirection is not null
            ? "Walking" : fighter.LogicState.ToString();
        // Move clips come from the sprite binding by MoveId; a state-level override such as
        // AirAttack -> jump must not replace them.
        if (!fighter.IsInMove)
            clip = _sprite?.StateClip(clip, state) ?? clip;
        if (clip == "walk" && _guardStance && _sprite?.HasClip("guard") == true)
            return ("guard", null);
        if (clip == "walk" && _walkDirection == CommandDirection.Back &&
            _sprite?.HasClip("walk_back") == true)
            return ("walk_back", null);
        if (clip == "jump" && _sprite is not null)
        {
            // 原版小跳/影跳（State 55）统一使用 Action 49；普通跳/大影跳按水平方向
            // 使用 41/42/43（State 50 的 ChangeAnim）。
            string variant = fighter.LogicState == FighterLogicState.PreJump ? "pre_jump"
                : fighter.JumpKind is JumpKind.ShortHop or JumpKind.HyperHop ? "jump_hop"
                : fighter.VelocityX == FixedPoint.Zero ? clip
                : (fighter.VelocityX > FixedPoint.Zero) == (fighter.Facing == Facing.Right)
                    ? "jump_forward" : "jump_back";
            if (_sprite.HasClip(variant))
                return (variant, null);
        }
        return (clip, null);
    }

    /// <summary>
    /// 击飞 / 倒地 / 起身的公共动画选择：只有权威状态进入这些逻辑状态才播放对应原版动作。
    /// 倒地首帧播放在地冲击，其余播放躺地；起身播放起身动作。全部来自 AIR 绑定，
    /// 缺失时返回 null 走原有降级，不伪造姿态。
    /// </summary>
    private (string Clip, int? Tick)? KnockdownClip(FighterState fighter)
    {
        switch (fighter.LogicState)
        {
            case FighterLogicState.AirHitstun:
                return _sprite?.HasClip("launch_Fall") == true ? ("launch_Fall", null) : null;
            case FighterLogicState.Knockdown:
                // 权威状态时钟：进入倒地的那一帧为 1。前几帧播放在地冲击，随后躺地。
                int elapsed = Math.Max(0, fighter.LogicStateTicks - 1);
                if (elapsed < KnockdownImpactFrames && _sprite?.HasClip("launch_Impact") == true)
                    return ("launch_Impact", elapsed);
                return _sprite?.HasClip("launch_Lying") == true ? ("launch_Lying", elapsed) : null;
            case FighterLogicState.Wakeup:
                return _sprite?.HasClip("launch_Wakeup") == true ? ("launch_Wakeup", null) : null;
            default:
                return null;
        }
    }

    /// <summary>落地冲击动作的持续帧数：之后切到躺地动作。</summary>
    private const int KnockdownImpactFrames = 4;

    /// <summary>重置动画时钟（新回合/新交锋）。</summary>
    public void Reset()
    {
        RestoreBody();
        Motion?.Reset();
        _clock.Reset();
        _flash.Reset();
        _guardPose.Reset();
        _hitReaction.Reset();
        _walkDirection = null;
        _guardStance = false;
        _heldMaxBlink = _heldHitFlash = false;
        _sprite?.SetFlash(false);
    }

    /// <summary>受击闪白：在指定逻辑帧之前把姿态染成白色（纯表现，不改任何状态）。</summary>
    public void FlashUntil(int logicFrame) =>
        _flash.Until(logicFrame);

    public void ClearFlash()
    {
        _flash.Reset();
        _sprite?.SetFlash(false);
    }

    public bool AdvanceTerminalFlash(int logicFrame, double delta) => _flash.AdvanceTerminal(logicFrame, delta);

    /// <summary>
    /// 观察一个已提交逻辑帧（阶段 10 最终补修，D127/D128）：推进动画时钟。
    ///
    /// <para>必须按时间顺序、<b>每个逻辑帧调用一次</b>（不管该帧有没有事件）。冻结判据取
    /// <b>帧开始状态</b>的 <c>HitstopRemainingFrames</c>——递减到 0 的那一帧仍是冻结帧。</para>
    /// </summary>
    public void ObserveFrame(in PresentationFrame frame, int fighterIndex, bool guardStance = false,
        bool maxPaused = false, bool holdBurstPose = false, bool noAirGuard = false)
    {
        FighterState before = frame.StateBefore.Fighter(fighterIndex);
        FighterState after = frame.StateAfter.Fighter(fighterIndex);
        if (holdBurstPose) after = BurstPose(after);
        bool frozen = FighterVisualClock.IsFrozen(frame, fighterIndex, maxPaused);
        Motion?.Observe(frame, fighterIndex, frozen);
        if (!frozen || after.LogicState != before.LogicState)
            _walkDirection = AnimationResolver.ResolveWalkDirection(before, after);
        if (!maxPaused)
            _guardStance = guardStance;
        else
            _flash.HoldAt(frame.LogicFrame);
        bool blocked = frame.Events.Any(e => e.TargetFighterId == fighterIndex &&
            e.Type is BattleEventType.Blocked or BattleEventType.ProjectileBlocked);
        var directions = after.RecognitionState.Directions;
        _guardPose.Observe(before.LogicState, after.LogicState, frozen,
            directions.Count > 0 ? directions[^1].Direction : null, blocked);
        string? incoming = frame.Events.FirstOrDefault(e => e.TargetFighterId == fighterIndex
            && e.Type is BattleEventType.Hit or BattleEventType.ProjectileHit).MoveId;
        _hitReaction.Observe(after.LogicState == FighterLogicState.Hitstun || after.LaunchReaction.HasValue, frozen, incoming);
        (string clip, int? tick) = SpriteClip(after, AnimationResolver.ResolveClipName(after, _set, _walkDirection, noAirGuard));
        _clock.Observe(
            frame.LogicFrame,
            after.LogicState,
            after.MoveId,
            frozen,
            clip);
        if (_sprite is not null && SpriteAuditCost.Enabled())
        {
            bool resolveMove = _throwVisual?.Clip(after) != clip;
            SpriteAuditCost.Print($"[SpriteFrameAudit] fighter={fighterIndex} logic={frame.LogicFrame} state={after.LogicState} move={after.MoveId ?? "-"} frozen={frozen} facing={after.Facing} " +
                _sprite.Describe(clip, tick ?? _clock.VisualFrame, after.MoveElapsedFrames, after.IsInMove, resolveMove ? after.MoveId : null, after.LogicState.ToString()));
        }
    }

    /// <summary>按权威状态刷新一次画面（只读投影；不再自行推进时钟）。</summary>
    public void Apply(FighterState fighter, int logicFrame, bool maxPaused = false, bool holdBurstPose = false,
        bool noAirGuard = false)
    {
        RestoreBody();
        if (holdBurstPose) fighter = BurstPose(fighter);
        // 时钟只由 ObserveFrame 推进：渲染频率、重复渲染都不会改变动画时间线。
        int visualFrame = _clock.VisualFrame;

        ResolvedPose pose = AnimationResolver.Resolve(fighter, _set, visualFrame, _walkDirection, noAirGuard);
        PoseFrame frame = pose.Frame;
        (string spriteClip, int? tick) = SpriteClip(fighter, pose.ClipName);
        visualFrame = tick ?? visualFrame;
        AirTechPose? airTech = AutoAirTechPose(fighter);
        CurrentClip = $"{spriteClip}#{visualFrame}";

        bool facingLeft = fighter.Facing == Facing.Left;
        string? moveId = _throwVisual?.Clip(fighter) == spriteClip ? null : fighter.MoveId;
        bool usedSprite = _sprite?.Apply(spriteClip, visualFrame, fighter.MoveElapsedFrames, fighter.IsInMove, facingLeft,
            moveId, fighter.LogicState.ToString(),
            rotationDegrees: airTech is { SpriteClip: null } fallbackRoll ? fallbackRoll.FallbackRotationDegrees : 0) == true;
        if(fighter.SourceNeutral is not null && !usedSprite)
            throw new InvalidOperationException("Cannot render the linked source-neutral AIR.");
        if(fighter.SourceLocalPaletteFx is not null && !usedSprite)
            throw new InvalidOperationException("Cannot render a linked source PalFX without its authored sprite.");
        _sprite?.SetSourceLocalPaletteFx(fighter.SourceLocalPaletteFx);
        if (_sprite is not null && SpriteAuditCost.Enabled())
            SpriteAuditCost.Print($"[SpriteRenderAudit] fighter={fighter.Id} logic={logicFrame} state={fighter.LogicState} sprite_selected={usedSprite} " +
                _sprite.Describe(spriteClip, visualFrame, fighter.MoveElapsedFrames, fighter.IsInMove, moveId, fighter.LogicState.ToString()));
        if (!maxPaused)
        {
            _heldHitFlash = !ReduceFlashes && _flash.ActiveAt(logicFrame);
            _heldMaxBlink = !ReduceFlashes && fighter.MaxModeRemainingFrames > 0 && (logicFrame & 1) == 0;
        }
        if (_confirmed is not null)
            _heldHitFlash = _confirmed._heldHitFlash;
        _sprite?.SetFlash(_heldHitFlash);
        // The normal MAX blink must not change the held pose during the cut-in.
        _sprite?.SetMaxBlink(usedSprite && _heldMaxBlink);
        _body.Visible = !usedSprite;
        if (usedSprite)
        {
            _root.RotationDegrees = 0;
            MaybeCaptureAfterimage(fighter, logicFrame, spriteClip, visualFrame, maxPaused);
            return;
        }
        _sprite?.Hide();
        int offsetX = facingLeft ? -frame.OffsetX : frame.OffsetX;

        _body.Size = new Vector2(frame.Width, frame.Height);
        _body.PivotOffset = _body.Size * 0.5f;
        _body.RotationDegrees = airTech?.FallbackRotationDegrees ?? 0;
        _body.Position = new Vector2(
            offsetX - frame.Width / 2f,
            -(frame.OffsetY + frame.Height));
        _body.Color = _heldHitFlash
            ? Colors.White
            : Color.FromHtml(frame.Color);
        _root.RotationDegrees = facingLeft ? -frame.RotationDegrees : frame.RotationDegrees;
        MaybeCaptureAfterimage(fighter, logicFrame, spriteClip, visualFrame, maxPaused);
    }

    private void MaybeCaptureAfterimage(FighterState fighter, int logicFrame, string clip, int visualFrame,
        bool maxPaused)
    {
        if (_afterimages is null || maxPaused)
            return;
        if (!_afterimages.TryBeginSample(_seat, logicFrame, fighter))
            return;
        var ghost = new Node2D { Transform = _root.Transform };
        bool captured;
        if (_body.Visible)
        {
            var body = new ColorRect
            {
                Position = _body.Position,
                Size = _body.Size,
                PivotOffset = _body.PivotOffset,
                RotationDegrees = _body.RotationDegrees,
                Color = _body.Color,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            ghost.AddChild(body);
            captured = true;
        }
        else
        {
            captured = _sprite?.CaptureSnapshot(ghost) == true;
        }
        if (captured)
            _afterimages.AddSample(_seat, logicFrame, fighter, clip, visualFrame, ghost);
        else
            ghost.Free();
    }

    internal void ValidateWinnerRoot(SourceWinnerRootBranch branch)
    {
        if(_sprite is null)throw new InvalidOperationException($"No authored visual loaded for {branch.Clip}.");
        _sprite.ValidateWinnerRoot(branch);
    }

    internal void ApplyWinnerRoot(FighterState fighter,SourceWinnerRootPose pose,int logicFrame)
    {
        // This path is only reached for the already validated exact isolated binding.
        if(_sprite is null || !_sprite.HasClip(pose.Clip) ||
            !_sprite.Apply(pose.Clip,pose.AnimationTick,0,false,pose.Facing==Facing.Left) || !_sprite.VisibleWorldRect.HasValue)
            throw new InvalidOperationException($"Cannot draw winner root {pose.Clip} element {pose.AnimElem}.");
        CurrentClip=$"{pose.Clip}#{pose.AnimationTick}";
        _root.RotationDegrees=0;
        _body.Visible=false;
        _heldHitFlash=_flash.ActiveAt(logicFrame);
        _heldMaxBlink=fighter.MaxModeRemainingFrames>0 && (logicFrame&1)==0;
        _sprite.SetSourceLocalPaletteFx(fighter.SourceLocalPaletteFx);
        _sprite.SetFlash(_heldHitFlash);
        _sprite.SetMaxBlink(_heldMaxBlink);
        if(SpriteAuditCost.Enabled())
            SpriteAuditCost.Print($"[SourceWinnerRootRender] logic={logicFrame} seat={pose.Seat} branch={pose.Branch} sourceState={pose.SourceState} element={pose.AnimElem} " +
                _sprite.Describe(pose.Clip,pose.AnimationTick,0,false,null,"") +
                (pose.Profile.TerminalHold?$" terminal=True elemTime={pose.ElementElapsed}":""));
    }

    private static FighterState BurstPose(FighterState state) =>
        state with { LogicState = FighterLogicState.Startup, MoveElapsedFrames = 0 };
}

// Batch adjacent audit rows; callers flush before any other output or returning to Godot.
internal static class SpriteAuditCost
{
    private static readonly bool Probe = OS.GetCmdlineUserArgs().Contains("--audit-cost-probe");
    private static readonly bool Unbatched = OS.GetCmdlineUserArgs().Contains("--sprite-audit-unbatched");
    private static readonly System.Text.StringBuilder Pending = new();
    private static long _argumentTicks, _printTicks, _argumentCalls, _printCalls, _rows, _reported;
    public static bool Enabled()
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        bool enabled = OS.GetCmdlineUserArgs().Contains("--sprite-frame-audit");
        if (Probe) { _argumentTicks += System.Diagnostics.Stopwatch.GetTimestamp() - start; _argumentCalls++; }
        return enabled;
    }
    public static void Print(string line)
    {
        _rows++;
        if (Unbatched) { Write(line); return; }
        if (Pending.Length > 0) Pending.Append('\n');
        Pending.Append(line);
    }
    public static void Flush()
    {
        if (Pending.Length == 0) return;
        string lines = Pending.ToString();
        Pending.Clear();
        Write(lines);
    }
    private static void Write(string lines)
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        GD.Print(lines);
        if (!Probe) return;
        _printTicks += System.Diagnostics.Stopwatch.GetTimestamp() - start;
        _printCalls++;
        if (_rows / 600 > _reported)
        {
            _reported = _rows / 600;
            GD.Print($"[AuditCostProbe] rows={_rows} printCalls={_printCalls} printMs={1000d * _printTicks / System.Diagnostics.Stopwatch.Frequency} " +
                $"argumentCalls={_argumentCalls} argumentMs={1000d * _argumentTicks / System.Diagnostics.Stopwatch.Frequency}");
        }
    }
}
