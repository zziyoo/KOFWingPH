using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Candidate-only native normal-helper birth. Script ID is not the allocated character ID.
/// The actor starts in the buffered own state; its positive body runs at the helper's turn.</summary>
public sealed record SourceRootHelperBirth(int InstanceId,int NativeId,int SourceId,int Seat,int RootNativeId,
    int EntryState,int CreatedFrame,int Phase,int SourceLine,string Archive,string ActionOwner,string Name,
    float X,float Y,int Facing,bool OwnPalette,int PauseMoveTime,int SuperMoveTime,int LifeMax,int PowerMax)
{
    internal bool Valid=>InstanceId>0&&NativeId>=0&&SourceId>=0&&Seat is 0 or 1&&RootNativeId>=0&&NativeId!=RootNativeId&&
        EntryState>=0&&CreatedFrame>=0&&Phase is -3 or -2 or -1&&SourceLine>0&&
        Archive is {Length:64}&&Archive.All(Uri.IsHexDigit)&&ActionOwner is {Length:64}&&ActionOwner.All(Uri.IsHexDigit)&&
        Name is {Length:<=128}&&float.IsFinite(X)&&float.IsFinite(Y)&&Facing is -1 or 1&&PauseMoveTime>=0&&SuperMoveTime>=0&&LifeMax>0&&PowerMax>=0;
}
public sealed record SourceRootHelper(SourceRootHelperBirth Birth,SourceActionCursor Cursor);

/// <summary>The native ID allocator and live, completed helper cursors are explicit checkpoint state.
/// Only this candidate owns the two roots and their idle, keyctrl=0 helpers.</summary>
public sealed class SourceRootHelpersState
{
    public int NextInstanceId {get;}
    public int NextNativeId {get;}
    public int MaxPerSeat {get;}
    public IReadOnlyList<SourceRootHelper> Instances {get;}
    [JsonConstructor]
    public SourceRootHelpersState(int nextInstanceId,int nextNativeId,int maxPerSeat,IReadOnlyList<SourceRootHelper> instances)
    {
        ArgumentNullException.ThrowIfNull(instances);
        if(instances.Any(x=>x is null||x.Birth is null||x.Cursor is null||x.Cursor.Execution is null))
            throw new ArgumentException("Incomplete root helper checkpoint.");
        if(nextInstanceId<1||nextNativeId<0||maxPerSeat is <1 or >128||instances.Count>2*maxPerSeat||
           instances.GroupBy(x=>x.Birth.Seat).Any(g=>g.Count()>maxPerSeat)||
           instances.Any(x=>!x.Birth.Valid||x.Birth.InstanceId>=nextInstanceId||x.Birth.NativeId>=nextNativeId||
              x.Cursor.Identity!=x.Birth.ActionOwner||x.Cursor.Frame<=x.Birth.CreatedFrame||x.Cursor.Execution.MoveType!="I"||x.Cursor.Control||x.Cursor.PowerMax!=x.Birth.PowerMax)||
           instances.Select(x=>x.Birth.NativeId).Distinct().Count()!=instances.Count||
           !instances.Select(x=>x.Birth.InstanceId).SequenceEqual(instances.Select(x=>x.Birth.InstanceId).Distinct().Order()))
            throw new ArgumentException("Invalid native root helper checkpoint.");
        NextInstanceId=nextInstanceId;NextNativeId=nextNativeId;MaxPerSeat=maxPerSeat;
        Instances=Array.AsReadOnly(instances.ToArray());
    }
}
public sealed record SourceRootHelperStep(SourceRootHelperBirth Birth,SourceActionStep Action);
internal sealed class SourceRootHelperTransaction
{
    private sealed record Pending(SourceRootHelperBirth Birth,SourceActionCursor? Cursor);
    private readonly List<Pending> _live;
    private readonly SourceLiveRouteActor[] _actors;
    private readonly SourceUnifiedRootProgram[] _programs;
    private readonly int _capacity;
    private int _next,_native;
    internal SourceRootHelperTransaction(SourceRootHelpersState before,SourceLiveRouteActor l,SourceLiveRouteActor r,
        SourceUnifiedRootProgram left,SourceUnifiedRootProgram right)
    {
        _actors=[l,r];_programs=[left,right];_capacity=before.MaxPerSeat;_next=before.NextInstanceId;_native=before.NextNativeId;
        _live=before.Instances.Select(h=>new Pending(h.Birth,h.Cursor)).ToList();
        if(l.NativeActorId is not int lid||r.NativeActorId is not int rid||lid>=rid||_native<0||
           l.Body.Scale!=1||r.Body.Scale!=1||l.Root.ContactFreeze!=0||r.Root.ContactFreeze!=0||
           l.Helpers is not {Count:0}||r.Helpers is not {Count:0}||
           l.Body.MoveType=="I"&&r.Body.MoveType=="A"||
           l.Body.MoveType is not ("I" or "A")||r.Body.MoveType is not ("I" or "A"))
            throw new InvalidOperationException("Unproved idle helper seat order or native boundary.");
        foreach(var h in before.Instances)
        {
            var b=h.Birth;var actor=_actors[b.Seat];var bank=_programs[b.Seat].Actions;
            if(b.RootNativeId!=actor.NativeActorId||b.NativeId==lid||b.NativeId==rid||
               b.Archive!=bank.Archive||b.ActionOwner!=bank.Identity||h.Cursor.Frame!=actor.BoundaryTick||
               h.Cursor.Execution.MoveType!="I"||h.Cursor.Control||h.Cursor.PowerMax!=b.PowerMax)
                throw new InvalidOperationException("Unproved saved native helper owner or clock.");
            bank.ValidateCursor(h.Cursor);
        }
    }
    internal int Count(int seat,int id=-1)=>_live.Count(h=>h.Birth.Seat==seat&&(id<=0||h.Birth.SourceId==id));
    internal bool HasCapacity(int seat)=>Count(seat)<_capacity;
    private static Dictionary<int,int> Ints(SourceActionCursor c)=>c.Execution.Variables.ToDictionary(
        x=>int.Parse(x.Key.AsSpan(4,x.Key.Length-5),System.Globalization.CultureInfo.InvariantCulture),x=>x.Value);
    private static Dictionary<int,int> ZeroInts()=>Enumerable.Range(0,60).ToDictionary(i=>i,_=>0);
    private static Dictionary<int,float> ZeroFloats()=>Enumerable.Range(0,40).ToDictionary(i=>i,_=>0f);
    private static SourceActionSubject Subject(Pending p)
    {
        var b=p.Birth;
        // The deferred native header has not yet run. Only known newborn fields are exposed.
        if(p.Cursor is not {} c)return new(b.SourceId,State:b.EntryState,Time:0,Facing:b.Facing,Life:b.LifeMax,Variables:ZeroInts(),Floats:ZeroFloats()){NativeId=b.NativeId};
        return new(b.SourceId,c.State,c.Time,c.Animation,c.Execution.MoveType,c.Execution.StateType,c.Control,c.Facing,
            Life:b.LifeMax,Variables:Ints(c),Floats:c.Floats){NativeId=b.NativeId,HitOver=true};
    }
    internal IReadOnlyList<SourceActionSubject> Subjects(int seat)=>_live.Where(p=>p.Birth.Seat==seat).Select(Subject).ToArray();
    internal void Create(int seat,int phase,int line,string name,IReadOnlyDictionary<string,SourceActionValue> v)
    {
        var actor=_actors[seat];var bank=_programs[seat].Actions;
        if(!HasCapacity(seat))throw new InvalidOperationException("Helper capacity changed during allocation.");
        int I(string k)=>v[k].AsInt;
        float F(string k)=>v[k].AsFloat;
        int id=I("id"),state=I("stateno"),face=I("facing"),pause=I("pausemovetime"),super=I("supermovetime");
        if(id<0||state<0||face is not (-1 or 1)||pause<0||super<0||
           actor.Body.PositionY is not float py||_next==int.MaxValue)
            throw new InvalidOperationException("Unproved normal-helper operands.");
        if(!bank.States.Contains(state))throw new InvalidOperationException("Unavailable helper body "+state+": "+
            bank.Rejected.FirstOrDefault(r=>r.State==state)?.Reason);
        while(_native==_actors[0].NativeActorId||_native==_actors[1].NativeActorId||_live.Any(x=>x.Birth.NativeId==_native))
        {if(_native==int.MaxValue)throw new InvalidOperationException("Native helper ID exhausted.");_native++;}
        if(_native==int.MaxValue)throw new InvalidOperationException("Native helper ID exhausted.");
        float x=BitConverter.UInt32BitsToSingle(actor.Root.PositionX)+F("x")*actor.Root.Facing;
        float y=py+F("y");
        var birth=new SourceRootHelperBirth(_next++,_native++,id,seat,actor.NativeActorId!.Value,state,actor.BoundaryTick,
            phase,line,bank.Archive,bank.Identity,name,x,y,face*actor.Root.Facing,F("ownpal")!=0,pause,super,actor.Body.LifeMax,actor.Body.PowerMax);
        if(!birth.Valid)throw new InvalidOperationException("Unproved native helper birth.");
        _live.Add(new(birth,null));
    }
    private static SourceActionSubject RootSubject(SourceUnifiedRootCursor c,SourceLiveRouteActor actor)
    {
        var a=c.Action;
        return new(c.NativeActorId!.Value,a.State,a.Time,a.Animation,a.Execution.MoveType,a.Execution.StateType,
            a.Control,a.Facing,Math.Max(0,actor.Body.LifeMax-actor.Round.Damage),Ints(a),a.Floats)
            {NativeId=c.NativeActorId,Power=a.Power,HitOver=actor.Body.HitOver,Win=actor.Body.Win};
    }
    private static SourceUnifiedRootCursor ParentWrite(SourceUnifiedRootCursor root,string slot,SourceActionValue value,bool add)
    {
        var a=root.Action;var e=a.Execution;
        if(slot.StartsWith("fvar(",StringComparison.Ordinal))
        {
            int n=int.Parse(slot.AsSpan(5,slot.Length-6),System.Globalization.CultureInfo.InvariantCulture);
            var floats=new Dictionary<int,float>(a.Floats);
            float x=value.AsFloat;
            if(add)x+=floats.TryGetValue(n,out float old)?old:throw new InvalidOperationException("Missing parent float.");
            if(!float.IsFinite(x))throw new InvalidOperationException("Nonfinite parent float.");
            floats[n]=x;return root with{Action=a with{Floats=new ReadOnlyDictionary<int,float>(floats)}};
        }
        var vars=new Dictionary<string,int>(e.Variables,StringComparer.Ordinal);
        if(add&&!vars.ContainsKey(slot))throw new InvalidOperationException("Missing parent integer.");
        SourceControllerProgram.WriteVariable(vars,slot,value.AsInt,add);
        var after=new SourceActionState(e.MoveId,e.StartedFrame,vars,e.FiredTicks,e.ActiveHitDef,e.MoveType,e.StateType,e.ContactEpoch,e.MotionFiredTicks)
          {RangeTeamAge=e.RangeTeamAge,RepeatCounters=e.RepeatCounters,TerminalRequested=e.TerminalRequested,EvaluatedHitDef=e.EvaluatedHitDef};
        return root with{Action=a with{Execution=after}};
    }
    internal (SourceUnifiedRootCursor Left,SourceUnifiedRootCursor Right,SourceRootHelpersState State,SourceRandomState? Random,IReadOnlyList<SourceRootHelperStep> Steps,SourceExplodsState Explods)
        Advance(SourceUnifiedRootCursor l,SourceUnifiedRootCursor r,SourceActionFacts lf,SourceActionFacts rf,SourceRandomState? rng,SourceExplodsState staged,bool currentRemovals)
    {
        var roots=new[]{l,r};var rootFacts=new[]{lf,rf};var steps=new List<SourceRootHelperStep>();
        var frame=new SourceExplodFrame(staged,preserveRemovals:currentRemovals);
        // Native CharList.action appends new helpers to runOrder. The supported I helpers
        // run after both I/A roots: existing I helpers sort by ID, births append; no attack helpers.
        foreach(var h in _live.Where(x=>x.Cursor!=null).OrderBy(x=>x.Birth.NativeId).Concat(_live.Where(x=>x.Cursor==null)).ToArray())
        {
            var b=h.Birth;int seat=b.Seat;var bank=_programs[seat].Actions;var actor=_actors[seat];var host=rootFacts[seat];
            var peer=roots[1-seat].Action;var peerBody=_actors[1-seat];var box=_programs[1-seat].Actions.PlayerBox(peer.Execution.StateType);
            SourceActionSubject Parent()=>RootSubject(roots[seat],actor);
            var effectContext=new SourceRootExplodTransaction(actor,bank,frame,b);
            var context=new SourceActionHelperContext(Parent,Parent,(slot,value,add)=>roots[seat]=ParentWrite(roots[seat],slot,value,add),()=>roots[seat].Action.Power);
            // Helpers have independent life and register banks. Power reads redirect to the
            // owning root in the supported single-player team domain.
            if(actor.Body.TeamMode!=SourceRouteTeamMode.Single||host.GlobalPaused||host.HitPause!=0||roots[seat].Action.PowerMax!=b.PowerMax)
                throw new InvalidOperationException("Unproved helper team/pause context.");
            var facts=new SourceActionFacts(0,default,new(peer.X,peer.Y,peer.Facing,peer.State,peer.Execution.StateType,peer.Execution.MoveType,
                Math.Max(0,peerBody.Body.LifeMax-peerBody.Round.Damage),box.Right,-box.Left),[],b.LifeMax,b.LifeMax,
                host.RoundState,actor.Body.Palette,host.GameTime,AutoTurn:false,CameraX:host.CameraX,SharedRandom:rng,Alive:true,
                Subjects:new(Helpers:Subjects(seat),TargetHitIds:[],ProjectileIds:[],ExplodIds:effectContext.Ids()),
                HitCounts:new(0,0,0),NativeActorId:b.NativeId){HelperContext=context,ExplodContext=effectContext,TeamSide=actor.Body.TeamSide,NumPartner=0,HitOver=true,Win=actor.Body.Win};
            SourceActionStep step;
            if(h.Cursor is {} prior)
                step=bank.Step(prior with{Power=roots[seat].Action.Power},facts);
            else
            {
                var selection=new SourceActionSelection(bank.Archive,bank.CommandSource,b.EntryState,Definition:bank.Definition,DefinitionSource:bank.DefinitionSource);
                var origin=new SourceActionOrigin(b.CreatedFrame,0,"S","I","N",false,b.Facing,b.X,b.Y,0,0,roots[seat].Action.Power,
                    b.PowerMax,ZeroInts(),ZeroFloats(),Random:rng);
                step=bank.BeginSelected(selection,origin,facts);
            }
            if(step.After.Execution.MoveType!="I"||step.After.Control||step.After.CurrentHit!=null||
                step.Effects.Any(e=>e.Kind is not ("assertspecial" or "explod" or "removeexplod" or "modifyexplod")))
                throw new InvalidOperationException("Helper body needs unlinked combat/effect/command host.");
            steps.Add(new(b,step));rng=step.After.Random??rng;
            int index=_live.FindIndex(p=>p.Birth.InstanceId==b.InstanceId);
            if(step.Destroyed){frame.MarkCandidateHelperRetired(new(seat,seat,b.InstanceId),actor.BoundaryTick);_live.RemoveAt(index);}
            else _live[index]=h with{Cursor=step.After};
        }
        return (roots[0],roots[1],new(_next,_native,_capacity,_live.Select(h=>new SourceRootHelper(h.Birth,h.Cursor!)).ToArray()),rng,steps.AsReadOnly(),frame.Snapshot());
    }
}
