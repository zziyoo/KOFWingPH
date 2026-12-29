using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;

namespace NewKOF;

/// <summary>Read-only projection of isolated combat objects. Never infers velocity, active frames or lifespan.</summary>
internal sealed partial class SourceObjectVisualLayer : Node2D
{
    private sealed record Entry(Node2D Root, MugenSpriteVisual Sprite, MugenSpriteVisual Source, SourceBirthPalette? Palette);
    private readonly Dictionary<int,Entry> _entries=new();
    private sealed record EffectEntry(Node2D Root,MugenSpriteVisual Sprite,MugenSpriteVisual Source,int Animation,SourceScreenLeftTop? Projection);
    private readonly Dictionary<int,EffectEntry> _explods=new();
    private void RemoveEffect(int id){
        var root=_explods[id].Root;root.Hide();root.GetParent()?.RemoveChild(root);root.QueueFree();_explods.Remove(id);
    }
    // Godot game world uses canvas 0. The isolated source-legacy foreground sits above the world
    // but below application UI/navigation/HUD and fade, independent of the active camera.
    private CanvasLayer? _screenFront;
    private CanvasLayer ScreenFront() {
        if(_screenFront is null) { _screenFront=new CanvasLayer {Name="SourceScreenForeground",Layer=2,FollowViewportEnabled=false}; AddChild(_screenFront); }
        return _screenFront;
    }
    public void Apply(SourceObjectPlan plan,BattleState state,FighterVisual? p1,FighterVisual? p2,Vector2 origin,bool audit)
        => ApplySprites(plan,state,p1?.SpriteSource,p2?.SpriteSource,origin,audit);

    internal void ApplySprites(SourceObjectPlan plan,BattleState state,MugenSpriteVisual? p1,MugenSpriteVisual? p2,Vector2 origin,bool audit)
    {
        var poses=plan.VisualPoses(state);
        foreach(int id in _entries.Keys.Where(id=>!poses.Any(p=>p.InstanceId==id)).ToArray())Remove(id);
        foreach(var p in poses) {
            string clip=$"sourceObject_{p.Animation}";
            var source = p.OwnerSeat == 0 ? p1 : p2;
            // An ID is local to one timeline. A restore/new round may reuse it
            // with another source or selected slot, even for byte-identical ACTs.
            if (_entries.TryGetValue(p.InstanceId, out var prior) &&
                (!ReferenceEquals(source, prior.Source) || prior.Palette != p.BirthPalette))
                Remove(p.InstanceId);
            if(!_entries.TryGetValue(p.InstanceId,out var entry)) {
                if(source is null || !source.HasClip(clip))throw new InvalidOperationException($"Object {p.DefinitionId} requires authored clip {clip} in its owner's visual binding.");
                var root=new Node2D {Name=$"SourceObject{p.InstanceId}"};
                try {
                    var child = source.CreateObjectCompanion(root, p.BirthPalette);
                    AddChild(root);
                    _entries.Add(p.InstanceId, entry = new(root, child, source, p.BirthPalette));
                } catch {
                    root.Free();
                    throw;
                }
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
            RemoveEffect(id);
        }
        int screenOrder=0;
        IEnumerable<SourceExplodInstance> ordered=effects;
        if(effects.Any(e=>e.ScreenLeftTop!=null))ordered=ordered.OrderBy(e=>e.CreatedFrame).ThenBy(e=>e.Owner.Seat).ThenBy(e=>e.InstanceId);
        foreach(var e in ordered) {
            string clip=$"sourceExplod_{e.Animation}";
            var source=e.Owner.Seat==0?p1:p2;
            // Reused instance IDs in a restored timeline can name different owners, art or domains.
            if(_explods.TryGetValue(e.InstanceId,out var prior) && (prior.Projection!=null || e.ScreenLeftTop!=null) &&
               (!ReferenceEquals(source,prior.Source) || prior.Animation!=e.Animation || prior.Projection!=e.ScreenLeftTop))
                RemoveEffect(e.InstanceId);
            if(!_explods.TryGetValue(e.InstanceId,out var entry)) {
                if(source is null || !source.HasClip(clip))throw new InvalidOperationException($"Explod requires authored clip {clip}.");
                source.ValidateEffectClock(clip,e);
                var root=new Node2D {Name=$"SourceExplod{e.InstanceId}"};
                if(e.ScreenLeftTop is not null)ScreenFront().AddChild(root);else AddChild(root);
                _explods.Add(e.InstanceId,entry=new(root,source.CreateCompanion(root),source,e.Animation,e.ScreenLeftTop));
            }
            if(e.ScreenLeftTop is {} screen) {
                // The current duel viewport selects the fight aspect: source screen height=240. Localcoord
                // scaling and the AIR/SFF origin are already applied once, inside the companion Sprite2D.
                float unit=GetViewportRect().Size.Y/240f;
                entry.Root.Position=Vector2.Zero;
                entry.Root.Scale=new Vector2(screen.ScaleX1024,screen.ScaleY1024)*(unit/SourceScreenLeftTop.Unit);
                if(entry.Root.GetIndex()!=screenOrder)ScreenFront().MoveChild(entry.Root,screenOrder);
                screenOrder++;
            } else entry.Root.Position=origin+new Vector2((float)e.X.ToDouble(),-(float)e.Y.ToDouble());
            if(!entry.Sprite.Apply(clip,e.AnimationTick,0,false,e.Facing==Facing.Left))
                throw new InvalidOperationException($"Explod {e.InstanceId} has no authored frame.");
            if(audit)GD.Print($"[SourceExplodRender] frame={state.Frame} id={e.InstanceId} owner={e.Owner.Seat} creator={e.Owner.HelperId?.ToString()??"root"} source={e.SourceId} action={e.Animation} tick={e.AnimationTick} age={e.Time} visible={entry.Sprite.VisibleWorldRect.HasValue}");
        }
    }
    private void Remove(int id)
    {
        var root=_entries[id].Root;root.Hide();RemoveChild(root);root.QueueFree();_entries.Remove(id);
    }
    public void Clear() {
        foreach(int id in _entries.Keys.ToArray())Remove(id);
        foreach(int id in _explods.Keys.ToArray())RemoveEffect(id);
        if(_screenFront!=null){_screenFront.Hide();RemoveChild(_screenFront);_screenFront.QueueFree();_screenFront=null;}
    }
}
