using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF;

/// <summary>
/// 判定框调试绘制节点（阶段 06A，D76）：Hitbox 红色半透明 / Hurtbox 蓝色半透明 /
/// Pushbox 绿色轮廓。<b>几何全部来自 BattleCore 权威查询</b>（<see cref="FighterBoxes"/>），
/// 表现层只做世界坐标 → 屏幕坐标的显示换算，绝不根据色块重新计算命中。
///
/// <para>作为独立子节点挂在 <c>BattleScene</c> 最后（渲染在最上层——
/// BattleScene 自身的 _Draw 会被不透明的全屏 Background 子节点盖住）。</para>
/// </summary>
public partial class DebugBoxDrawer : Node2D
{
    private BattleSession? _session;
    private FightRoster? _roster;
    private readonly bool _projectileBoxAudit = OS.GetCmdlineUserArgs().Contains("--projectile-box-audit");

    private bool _enabled = true;

    /// <summary>调试显示开关（F2 切换）。</summary>
    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value)
                return;
            _enabled = value;
            // CanvasItem caches its previous draw commands. Redraw once even
            // when disabling so _Draw clears the old boxes; Refresh still
            // skips subsequent disabled frames.
            QueueRedraw();
        }
    }

    private bool _showGuardThreats;

    /// <summary>Independent training overlay. Clear cached geometry immediately when switched off.</summary>
    public bool ShowGuardThreats
    {
        get => _showGuardThreats;
        set
        {
            if (_showGuardThreats == value)
                return;
            _showGuardThreats = value;
            QueueRedraw();
        }
    }

    public float OriginX { get; set; } = 640f;
    public float GroundY { get; set; } = 560f;

    /// <summary>绑定会话与配置（只读消费权威状态）。</summary>
    public void Bind(BattleSession session, FightRoster roster)
    {
        _session = session;
        _roster = roster;
    }

    /// <summary>权威状态变化后由场景调用（触发一次重绘）；关闭判定框时避免无谓重绘。</summary>
    public void Refresh()
    {
        if (Enabled || ShowGuardThreats)
            QueueRedraw();
    }

    public override void _Draw()
    {
        if ((!Enabled && !ShowGuardThreats) || _session is null || _roster is null)
            return;

        BattleState state = _session.CurrentState;
        for (int i = 0; i < 2; i++)
        {
            FighterState fighter = state.Fighter(i);
            FighterDefinition definition = _roster.Fighter(i);

            if (ShowGuardThreats)
                DrawGuardThreat(GuardThreat.ForMove(fighter, definition));
            if (!Enabled)
                continue;

            // Hurtbox：蓝色半透明（受击面）。
            if (!BattleSimulation.IsMoveInvulnerable(definition, fighter, HitImmunity.Strike) ||
                !BattleSimulation.IsMoveInvulnerable(definition, fighter, HitImmunity.Projectile))
            {
                foreach (FixedRect hurtbox in FighterBoxes.GetHurtboxes(fighter, definition))
                    DrawRect(ToScreenRect(hurtbox), new Color(0.3f, 0.55f, 1f, 0.30f));
            }

            // Pushbox：绿色轮廓（实体占位；权威推挤仍由内核 D73 负责）。
            GroundBodyWidths? widths = _roster.FacingGroundSeparation.HasValue ? definition.GroundBodyWidths : null;
            FixedRect pushbox = _roster.Fighter(0).OriginalPush is not null && _roster.Fighter(1).OriginalPush is not null
                ? FighterBoxes.GetOriginalPushbox(fighter, definition)
                : FighterBoxes.GetPushbox(fighter, widths);
            DrawRect(ToScreenRect(pushbox), new Color(0.2f, 1f, 0.3f, 0.9f),
                filled: false, width: 2f);

            // Mirror the kernel's explicit projectile response windows, including startup and recovery.
            if (fighter.MoveId is { } moveId && definition.FindMoveById(moveId) is { } move &&
                fighter.HitstopRemainingFrames == 0 && !state.SuperPause.Frozen(i))
                foreach (var response in move.Reversals)
                    if (response.ProjectileResponse != ProjectileResponse.LegacyReversal && response.IsActive(fighter))
                        for (int k = 0; k < response.Boxes.Count; k++)
                            DrawRect(ToScreenRect(response.WorldBox(fighter, k)),
                                response.ProjectileResponse == ProjectileResponse.Reflect ? ReflectionColor : ClashColor,
                                filled: false, width: 2f);

            // Hitbox：红色半透明（仅 Active 生效帧存在）。
            foreach (FixedRect hitbox in FighterBoxes.GetActiveHitboxes(fighter, definition))
                DrawRect(ToScreenRect(hitbox), new Color(1f, 0.15f, 0.1f, 0.45f));
        }

        // 飞行道具（08D，D99）：橙色半透明 = 权威碰撞盒；位置完全来自快照，表现层不模拟。
        foreach (ProjectileState projectile in state.Projectiles)
        {
            ProjectileDefinition? definition = ResolveProjectile(projectile);
            if (definition is null)
                continue;

            if (ShowGuardThreats)
                DrawGuardThreat(GuardThreat.ForProjectile(projectile, definition,
                    _roster.Fighter(projectile.OwnerFighterId).ForwardGuardDistance));
            if (!Enabled)
                continue;

            FixedRect? hitbox = BattleSimulation.ProjectileHitboxForDisplay(projectile, definition);
            if (_projectileBoxAudit)
            {
                string rect = hitbox is { } b ? $"{b.MinX.RawValue},{b.MaxX.RawValue},{b.MinY.RawValue},{b.MaxY.RawValue}" : "-";
                GD.Print($"[ProjectileBoxAudit] state={state.Frame} id={projectile.ProjectileId} type={projectile.TypeId} " +
                    $"age={definition.LifetimeFrames-projectile.RemainingLifetime} facing={projectile.SpawnFacing} box={rect}");
            }
            if (hitbox is { } box)
            {
                DrawRect(ToScreenRect(box), new Color(1f, 0.6f, 0.1f, 0.55f));
                DrawRect(ToScreenRect(box), new Color(1f, 0.85f, 0.2f, 0.95f), filled: false, width: 2f);
            }

            // Independent outlines remain visible even when the attack is inactive or shares the same edges.
            if (definition.Interaction is { } policy && !(policy.FreezeDuringSuperPause && state.SuperPause.IsActive))
            {
                foreach (var clash in BattleSimulation.ProjectileInteractionBoxesForDisplay(projectile, definition, false))
                    DrawRect(ToScreenRect(clash), ClashColor, filled: false, width: 4f);
                foreach (var reflect in BattleSimulation.ProjectileInteractionBoxesForDisplay(projectile, definition, true))
                    DrawRect(ToScreenRect(reflect), ReflectionColor, filled: false, width: 2f);
            }
        }

        // A single-use HitDef may be spent before Godot draws its commit.
        // Show the exact contact geometry for that logic frame only, as an
        // outline rather than pretending the spent effect is still active.
        if (Enabled && _session.LastCommittedStep is { } step && step.FrameAfter == state.Frame)
        {
            foreach (AttackContactBox contact in step.ContactBoxes)
            {
                bool alreadyDrawn;
                if (contact.ProjectileId is { } id)
                {
                    alreadyDrawn = state.Projectiles.Any(p => p.ProjectileId == id
                        && ResolveProjectile(p) is { } definition
                        && BattleSimulation.ProjectileHitboxForDisplay(p, definition) == contact.Box);
                }
                else
                {
                    alreadyDrawn = FighterBoxes.GetActiveHitboxes(state.Fighter(contact.AttackerSeat),
                        _roster.Fighter(contact.AttackerSeat)).Contains(contact.Box);
                }
                if (_projectileBoxAudit)
                {
                    var b = contact.Box;
                    GD.Print($"[AttackContactBoxAudit] state={state.Frame} seat={contact.AttackerSeat} " +
                        $"move={contact.MoveId} proj={contact.ProjectileId?.ToString() ?? "-"} blocked={contact.Blocked} " +
                        $"box={b.MinX.RawValue},{b.MaxX.RawValue},{b.MinY.RawValue},{b.MaxY.RawValue} separate={!alreadyDrawn}");
                }
                if (!alreadyDrawn)
                    DrawRect(ToScreenRect(contact.Box),
                        contact.ProjectileId.HasValue ? new Color(1f, .85f, .2f, .9f) : new Color(1f, .2f, .15f, .9f),
                        filled: false, width: 2f);
            }
        }
    }

    private static readonly Color ClashColor = new(0.68f, 0.35f, 1f);
    private static readonly Color ReflectionColor = new(1f, 0.2f, 0.72f);

    private void DrawGuardThreat(GuardThreatArea? threat)
    {
        if (threat is not { } area)
            return;
        var cyan = new Color(0.1f, 1f, 0.92f);
        if (area.Box is { } box)
        {
            Rect2 screen = ToScreenRect(box);
            DrawRect(screen, new Color(cyan, 0.14f));
            DrawRect(screen, cyan, filled: false, width: 2f);
            return;
        }

        // A distance-only threat has no Y bounds. Mark the two ends of its open interval.
        var start = new Vector2(OriginX + (float)area.X.ToDouble(), GroundY - (float)area.Y.ToDouble());
        var end = start + Vector2.Right * (float)area.Distance.ToDouble() * (area.Facing == Facing.Left ? -1 : 1);
        DrawDashedLine(start, end, cyan, 2f, 8f);
        DrawCircle(start, 4f, cyan, filled: false, width: 2f);
        DrawCircle(end, 4f, cyan, filled: false, width: 2f);
    }

    /// <summary>按来源身份查投掷物定义（只读展示用；规则仍在内核）。</summary>
    private ProjectileDefinition? ResolveProjectile(ProjectileState projectile)
    {
        if (_roster is null)
            return null;

        MoveDefinition? move = _roster.Fighter(projectile.DefinitionOwner).FindMoveById(projectile.SourceMoveId);
        if (move is null)
            return null;

        for (int i = 0; i < move.Projectiles.Count; i++)
        {
            if (move.Projectiles[i].ProjectileTypeId == projectile.TypeId)
                return move.Projectiles[i];
        }

        return null;
    }

    /// <summary>世界坐标（Y 向上、地面 0）→ 屏幕矩形（Godot Y 向下）。</summary>
    private Rect2 ToScreenRect(FixedRect rect)
    {
        float left = OriginX + (float)rect.MinX.ToDouble();
        float top = GroundY - (float)rect.MaxY.ToDouble();
        float width = (float)(rect.MaxX - rect.MinX).ToDouble();
        float height = (float)(rect.MaxY - rect.MinY).ToDouble();
        return new Rect2(left, top, width, height);
    }
}
