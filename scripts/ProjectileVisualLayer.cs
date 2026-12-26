using Godot;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.State;

namespace NewKOF;

/// <summary>One scene object per projectile ID in the current bout.</summary>
internal sealed partial class ProjectileVisualLayer : Node2D
{
    internal CombatVisualPlan? Plan { get; set; }

    private sealed record Entry(Node2D Root, Polygon2D Fallback, MugenSpriteVisual? Sprite, string Clip, string EndClip);
    private sealed record Ending(Entry Entry, int StartFrame, int Duration, bool Left, Vector2 Offset);
    private sealed record PendingEnd(ProjectileState Entity, int Frame);
    private readonly Dictionary<int, Entry> _entries = new();
    private readonly List<Ending> _endings = new();
    private readonly Dictionary<int, PendingEnd> _pendingEnds = new();
    private readonly ProjectileVisuals _clock = new();
    private int _effectTick;
    private readonly bool _projectileBoxAudit = OS.GetCmdlineUserArgs().Contains("--projectile-box-audit");

    public void Observe(PresentationFrame frame, bool maxFrozen)
    {
        if (!maxFrozen) _effectTick++;
        _clock.Observe(frame.StateAfter);
        var clashes = frame.EventAnchors.SelectMany(a => new[] {a.ProjectileId, a.OtherProjectileId})
            .Where(id => id is not null).ToHashSet();
        foreach (var entity in frame.StateBefore.Projectiles)
            if (!frame.StateAfter.Projectiles.Any(p => p.ProjectileId == entity.ProjectileId) &&
                (entity.HasContact || clashes.Contains(entity.ProjectileId)))
                _pendingEnds[entity.ProjectileId] = new PendingEnd(entity, _effectTick);
    }

    public void Apply(BattleState state, FighterVisual? p1, FighterVisual? p2, Vector2 origin)
    {
        bool audit = SpriteAuditCost.Enabled();
        if (audit)
            SpriteAuditCost.Print($"[ProjectileSetAudit] state={state.Frame} count={state.Projectiles.Count}");
        // Observe every committed tick, so low render rates cannot lose contact/despawn cues.
        // Expiry, board exit, KO and reset do not create a contact-ending animation.
        foreach (var pending in _pendingEnds.Values)
        {
                var entity = pending.Entity;
                int id = entity.ProjectileId;
                if (!_entries.Remove(id, out var removed))
                    removed = Create(entity, (entity.DefinitionOwner == 0 ? p1 : p2)?.SpriteSource);
                removed.Root.Position = origin + new Vector2((float)entity.PositionX.ToDouble(), -(float)entity.PositionY.ToDouble());
                int duration = removed.Sprite?.ClipDuration(removed.EndClip) ?? 0;
                if (duration > 0 && _effectTick - pending.Frame < duration)
                {
                    // A new clip may opt in independently of the projectile in flight.
                    if (removed.Sprite is { } flight && (flight.UsesBlend(Plan, removed.Clip) ||
                        flight.UsesBlend(Plan, removed.EndClip)))
                    {
                        var ending = flight.CreateCompanion(removed.Root);
                        ending.ConfigureBlend(Plan, removed.EndClip);
                        flight.Dispose();
                        removed = removed with { Sprite = ending };
                    }
                    if (_projectileBoxAudit)
                        GD.Print($"[ProjectileEndAudit] state={state.Frame} id={id} clip={removed.EndClip} duration={duration}");
                    _endings.Add(new Ending(removed, pending.Frame, duration, ProjectileVisuals.FacesLeft(entity), removed.Root.Position - origin));
                }
                else removed.Root.QueueFree();
        }
        _pendingEnds.Clear();
        foreach (int id in _entries.Keys.ToArray())
            if (!state.Projectiles.Any(p => p.ProjectileId == id)) Remove(id);

        foreach (var ending in _endings.ToArray())
        {
            int age = _effectTick - ending.StartFrame;
            if (age < 0 || age >= ending.Duration)
            {
                ending.Entry.Root.QueueFree();
                _endings.Remove(ending);
                continue;
            }
            ending.Entry.Fallback.Visible = false;
            ending.Entry.Root.Position = origin + ending.Offset;
            ending.Entry.Sprite!.Apply(ending.Entry.EndClip, age, 0, false, ending.Left);
        }

        foreach (var projectile in state.Projectiles)
        {
            if (!_entries.TryGetValue(projectile.ProjectileId, out var entry))
            {
                var source = (projectile.DefinitionOwner == 0 ? p1 : p2)?.SpriteSource;
                entry = Create(projectile, source);
                _entries.Add(projectile.ProjectileId, entry);
            }

            int age = _clock.Age(projectile);
            bool left = ProjectileVisuals.FacesLeft(projectile);
            entry.Root.Position = origin + new Vector2((float)projectile.PositionX.ToDouble(), -(float)projectile.PositionY.ToDouble());
            bool sprite = entry.Sprite?.Apply(entry.Clip, age, 0, false, left) == true;
            entry.Fallback.Visible = !sprite;
            entry.Fallback.Scale = new Vector2(left ? -1 : 1, 0.85f + 0.05f * (age % 4));
            if (_projectileBoxAudit)
            {
                string visible = entry.Sprite?.VisibleWorldRect is Rect2 rect
                    ? $"{rect.Position.X},{rect.End.X},{rect.Position.Y},{rect.End.Y}" : "-";
                GD.Print($"[ProjectileAnchorAudit] state={state.Frame} id={projectile.ProjectileId} type={projectile.TypeId} " +
                    $"age={age} left={left} root={entry.Root.Position.X},{entry.Root.Position.Y} visible={visible} fallback={!sprite}");
            }
            if (audit)
                SpriteAuditCost.Print($"[ProjectileRenderAudit] state={state.Frame} id={projectile.ProjectileId} owner={projectile.OwnerFighterId} " +
                    $"age={age} left={left} x={projectile.PositionX.RawValue} y={projectile.PositionY.RawValue} sprite={sprite} " +
                    (entry.Sprite?.Describe(entry.Clip, age, 0, false, null, "") ?? "fallback=geometry"));
        }
    }

    private Entry Create(ProjectileState projectile, MugenSpriteVisual? source)
    {
        var root = new Node2D();
        AddChild(root);
        var fallback = new Polygon2D
        {
            Color = new Color("#FFBC5B"),
            Polygon = new[] { new Vector2(-21, -4), new Vector2(5, -9), new Vector2(13, 0),
                new Vector2(5, 9), new Vector2(-21, 4), new Vector2(-12, 0) },
        };
        root.AddChild(fallback);
        string clip = $"projectile_{projectile.TypeId}";
        var sprite = source?.HasClip(clip) == true ? source.CreateCompanion(root) : null;
        sprite?.ConfigureBlend(Plan, clip);
        return new Entry(root, fallback, sprite,
            clip, $"projectileEnd_{projectile.TypeId}");
    }

    private void Remove(int id)
    {
        var entry = _entries[id];
        entry.Root.Hide();
        entry.Root.QueueFree();
        _entries.Remove(id);
    }

    public void Clear()
    {
        foreach (int id in _entries.Keys.ToArray()) Remove(id);
        foreach (var ending in _endings) ending.Entry.Root.QueueFree();
        _endings.Clear();
        _pendingEnds.Clear();
        _effectTick = 0;
        _clock.Reset();
    }
}
