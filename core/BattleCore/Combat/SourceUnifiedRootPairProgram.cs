using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Candidate state for a deterministic two-root object frame. Not a full battle cursor.</summary>
public sealed record SourceUnifiedRootPairCursor(SourceUnifiedRootCursor Left,SourceUnifiedRootCursor Right,
    SourceExplodsState Explods,SourceRandomState? Random);
public sealed record SourceUnifiedRootPairStep(SourceUnifiedRootStatus Status,SourceUnifiedRootPairCursor After,
    int? RefusedSeat=null,string? Reason=null,SourceUnifiedRootStep? Left=null,SourceUnifiedRootStep? Right=null);

/// <summary>Root scans in explicit seat order over host-supplied boundary facts. The object
/// inventory and RNG are staged across both scans and advanced once; no contact,
/// physical interaction, rendering or match timeline is admitted by this candidate.</summary>
public sealed class SourceUnifiedRootPairProgram(SourceUnifiedRootProgram left,SourceUnifiedRootProgram right)
{
    private static bool Same(SourceExplodsState? a,SourceExplodsState b)=>a is not null&&
        a.NextInstanceId==b.NextInstanceId&&a.Instances.SequenceEqual(b.Instances)&&a.Removals.SequenceEqual(b.Removals);
    public SourceUnifiedRootPairStep Step(SourceUnifiedRootPairCursor before,SourceLiveRouteActor l,SourceLiveRouteActor r,
        SourceCommandSample li,SourceCommandSample ri,SourceActionFacts lf,SourceActionFacts rf)
    {
        int tick=before.Left.Action.Frame;
        if(l.Seat!=0||r.Seat!=1||l.BoundaryTick!=tick||r.BoundaryTick!=tick||before.Right.Action.Frame!=tick||
           !Same(l.Explods,before.Explods)||!Same(r.Explods,before.Explods)||l.NativeActorId is not int a||r.NativeActorId is not int b||a==b)
            throw new ArgumentException("Mixed dual-root object boundary.");
        if(lf.SharedRandom is {} lr&&lr!=before.Random||rf.SharedRandom is {} rr&&rr!=before.Random)
            throw new ArgumentException("Mixed dual-root RNG boundary.");
        var first=left.StepOrdered(before.Left,li,l,r,lf with{SharedRandom=before.Random},false);
        if(first.Status!=SourceUnifiedRootStatus.Advanced)return new(SourceUnifiedRootStatus.Refused,before,0,first.Reason);
        var staged=first.ExplodsAfterControllers??before.Explods;
        var second=right.StepOrdered(before.Right,ri,r with{Explods=staged},l with{Explods=staged},
            rf with{SharedRandom=first.After.Action.Random??before.Random},first.ExplodsAfterControllers!=null);
        if(second.Status!=SourceUnifiedRootStatus.Advanced)return new(SourceUnifiedRootStatus.Refused,before,1,second.Reason);
        bool changed=first.ExplodsAfterControllers!=null||second.ExplodsAfterControllers!=null;
        var final=second.ExplodsAfterControllers??staged;
        try
        {
            var committed=SourceRootExplodClock.Advance(final,tick,l,r,first.After.Action,second.After.Action,SourceObjectPause.None,changed);
            return new(SourceUnifiedRootStatus.Advanced,new(first.After,second.After,committed,second.After.Action.Random??first.After.Action.Random??before.Random),Left:first,Right:second);
        }
        catch(InvalidOperationException e){return new(SourceUnifiedRootStatus.Refused,before,null,e.Message);}
    }
}

/// <summary>Versioned candidate checkpoint. FixedPoint raw values must not use default JSON deserialization.</summary>
public static class SourceUnifiedRootPairCheckpoint
{
    private sealed record Wire(int Format,SourceUnifiedRootPairCursor Cursor);
    private sealed class FixedRaw:JsonConverter<FixedPoint>
    {
        public override FixedPoint Read(ref Utf8JsonReader r,Type t,JsonSerializerOptions o)=>FixedPoint.FromRaw(r.GetInt64());
        public override void Write(Utf8JsonWriter w,FixedPoint x,JsonSerializerOptions o)=>w.WriteNumberValue(x.RawValue);
    }
    private static JsonSerializerOptions MakeOptions()
    {
        var o=new JsonSerializerOptions{UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
        o.Converters.Add(new FixedRaw());return o;
    }
    private static readonly JsonSerializerOptions Options=MakeOptions();
    private static void Validate(SourceUnifiedRootPairCursor state)
    {
        int tick=state.Left.Action.Frame;
        if(tick<0||state.Right.Action.Frame!=tick||state.Left.NativeActorId is not int l||state.Right.NativeActorId is not int r||l==r||
           state.Left.Attack is {} la&&!la.Valid||state.Right.Attack is {} ra&&!ra.Valid||
           state.Explods.Instances.Any(e=>e.RootVisual is not {} v||e.CreatedFrame>=tick||e.Time>tick-e.CreatedFrame||
             v.NativeActorId!=(e.Owner.Seat==0?l:r)||v.ActionOwner!=(e.Owner.Seat==0?state.Left.Action.Identity:state.Right.Action.Identity)))
            throw new ArgumentException("Unproved root object checkpoint.");
        state.Random?.Validate();
    }
    public static byte[] Capture(SourceUnifiedRootPairCursor state){Validate(state);return JsonSerializer.SerializeToUtf8Bytes(new Wire(1,state),Options);}
    public static SourceUnifiedRootPairCursor Restore(byte[] wire)
    {
        if(wire.Length is <1 or >32*1024*1024)throw new ArgumentException("Invalid candidate checkpoint length.");
        try
        {
            var value=JsonSerializer.Deserialize<Wire>(wire,Options)??throw new ArgumentException("Missing candidate checkpoint.");
            if(value.Format!=1)throw new ArgumentException("Unsupported candidate checkpoint.");
            Validate(value.Cursor);return value.Cursor;
        }
        catch(JsonException e){throw new ArgumentException("Invalid candidate checkpoint.",e);}
    }
}

/// <summary>Single post-controller candidate clock, also usable when the host freezes root scans.
/// Receipts may be carried only from the current frame, not its previous finalized state.</summary>
public static class SourceRootExplodClock
{
    public static SourceExplodsState Advance(SourceExplodsState staged,int tick,SourceLiveRouteActor l,SourceLiveRouteActor r,
        SourceActionCursor la,SourceActionCursor ra,SourceObjectPause pause,bool currentFrameRemovals=false)
    {
        if((pause&~(SourceObjectPause.Hitstop|SourceObjectPause.Scripted|SourceObjectPause.Super|SourceObjectPause.MaxActivation))!=0||tick<0||l.Seat!=0||r.Seat!=1||l.BoundaryTick!=tick||r.BoundaryTick!=tick||l.NativeActorId is not int lid||r.NativeActorId is not int rid||lid==rid||
           l.Root.Owner!=la.Identity||r.Root.Owner!=ra.Identity||
           la.Frame<tick||la.Frame>tick+1||ra.Frame<tick||ra.Frame>tick+1)
            throw new InvalidOperationException("Mixed root effect clock boundary.");
        var roots=new[]{l,r};var after=new[]{la,ra};
        foreach(var e in staged.Instances)
        {
            var actor=roots[e.Owner.Seat];var v=e.RootVisual;
            if(v is null||e.Owner.RootId!=actor.Seat||e.Owner.HelperId!=null||v.NativeActorId!=actor.NativeActorId||
               v.Archive!=actor.Archive||v.ActionOwner!=actor.Root.Owner||e.CreatedFrame>tick||e.Time>tick-e.CreatedFrame||
               e.HeldProgress is {} h&&(h.LastAdvanceFrame>=tick||h.LastAdvanceFrame<e.CreatedFrame-1||h.SkippedBeforeAdvance<0||
                  (long)h.LastAdvanceFrame-e.CreatedFrame+1-h.SkippedBeforeAdvance!=e.Time))
                throw new InvalidOperationException("Unproved candidate effect clock or owner.");
        }
        var frame=new SourceExplodFrame(staged,preserveRemovals:currentFrameRemovals);
        return frame.CommitCandidate(tick,pause,roots,after);
    }
}
