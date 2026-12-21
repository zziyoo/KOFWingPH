using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;

namespace NewKOF;

/// <summary>Read-only projection of isolated combat objects. Never infers velocity, active frames or lifespan.</summary>
internal sealed partial class SourceObjectVisualLayer : Node2D
{
    private sealed record Entry(Node2D Root,MugenSpriteVisual Sprite);
    private readonly Dictionary<int,Entry> _entries=new();
    private readonly Dictionary<int,Entry> _explods=new();
    public void Apply(SourceObjectPlan plan,BattleState state,FighterVisual? p1,FighterVisual? p2,Vector2 origin,bool audit)
        => ApplySprites(plan,state,p1?.SpriteSource,p2?.SpriteSource,origin,audit);

    internal void ApplySprites(SourceObjectPlan plan,BattleState state,MugenSpriteVisual? p1,MugenSpriteVisual? p2,Vector2 origin,bool audit)
    {
        var poses=plan.VisualPoses(state);
        foreach(int id in _entries.Keys.Where(id=>!poses.Any(p=>p.InstanceId==id)).ToArray())Remove(id);
        foreach(var p in poses) {
            string clip=$"sourceObject_{p.Animation}";
            if(!_entries.TryGetValue(p.InstanceId,out var entry)) {
                var source=p.OwnerSeat==0?p1:p2;
                if(source is null || !source.HasClip(clip))throw new InvalidOperationException($"Object {p.DefinitionId} requires authored clip {clip} in its owner's visual binding.");
                var root=new Node2D {Name=$"SourceObject{p.InstanceId}"};
                AddChild(root); _entries.Add(p.InstanceId,entry=new(root,source.CreateCompanion(root)));
            }
            var sprite=entry.Sprite;
            entry.Root.Position=origin+new Vector2((float)p.X.ToDouble(),-(float)p.Y.ToDouble());
            if(!sprite.HasClip(clip) || !sprite.Apply(clip,p.AnimationTick,0,false,p.Facing==Facing.Left))
                throw new InvalidOperationException($"Missing authored object frame: {p.DefinitionId} animation {p.Animation} tick {p.AnimationTick}.");
            if(audit)
                GD.Print($"[SourceObjectRender] stateFrame={state.Frame} id={p.InstanceId} owner={p.OwnerSeat} state={p.SourceState} age={p.AnimationTick} face={p.Facing} " +
                    $"x={p.X.RawValue} y={p.Y.RawValue} hp={p.Health} stop={p.HitstopRemaining} active={p.AttackBoxes.Count} hurt={p.HurtBoxes.Count} " +
                    $"visible={sprite.VisibleWorldRect.HasValue} {sprite.Describe(clip,p.AnimationTick,0,false,null,"")}");
        }
        var effects=state.SourceObjects?.Explods?.Instances??[];
        foreach(int id in _explods.Keys.Where(id=>!effects.Any(e=>e.InstanceId==id)).ToArray()) {
            var root=_explods[id].Root;root.Hide();root.QueueFree();_explods.Remove(id);
        }
        foreach(var e in effects) {
            string clip=$"sourceExplod_{e.Animation}";
            if(!_explods.TryGetValue(e.InstanceId,out var entry)) {
                var source=e.Owner.Seat==0?p1:p2;
                if(source is null || !source.HasClip(clip))throw new InvalidOperationException($"Explod requires authored clip {clip}.");
                source.ValidateEffectClock(clip,e);
                var root=new Node2D {Name=$"SourceExplod{e.InstanceId}"};AddChild(root);
                _explods.Add(e.InstanceId,entry=new(root,source.CreateCompanion(root)));
            }
            entry.Root.Position=origin+new Vector2((float)e.X.ToDouble(),-(float)e.Y.ToDouble());
            if(!entry.Sprite.Apply(clip,e.AnimationTick,0,false,e.Facing==Facing.Left))
                throw new InvalidOperationException($"Explod {e.InstanceId} has no authored frame.");
            if(audit)GD.Print($"[SourceExplodRender] frame={state.Frame} id={e.InstanceId} owner={e.Owner.Seat} creator={e.Owner.HelperId?.ToString()??"root"} source={e.SourceId} action={e.Animation} tick={e.AnimationTick} age={e.Time} visible={entry.Sprite.VisibleWorldRect.HasValue}");
        }
    }
    private void Remove(int id)
    {
        var root=_entries[id].Root;root.Hide();root.QueueFree();_entries.Remove(id);
    }
    public void Clear() {
        foreach(int id in _entries.Keys.ToArray())Remove(id);
        foreach(var e in _explods.Values){e.Root.Hide();e.Root.QueueFree();}_explods.Clear();
    }
}
