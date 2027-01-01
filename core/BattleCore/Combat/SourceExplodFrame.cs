using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>One logical tick's ordered effect transaction. Never stored on the simulation or renderer.</summary>
public sealed class SourceExplodFrame
{
    private readonly List<SourceExplodInstance> _live;
    private readonly List<SourceExternalFightFx> _external;
    private readonly List<SourceExplodRemoval> _removed = [];
    private int _next;
    private bool _enabled;
    private readonly BattleState? _start;
    public SourceExplodFrame(SourceExplodsState? prior,BattleState? start=null,bool preserveRemovals=false)
    {
        _start=start;
        _live = prior?.Instances.ToList() ?? [];
        _external=prior?.ExternalFightFx?.ToList()??[];
        _next = prior?.NextInstanceId ?? 1;
        _enabled = prior is not null;
        if(preserveRemovals&&prior is not null)_removed.AddRange(prior.Removals);
    }
    internal IReadOnlyList<int> Ids(SourceExplodOwner owner)=>_live.Where(e=>e.Owner==owner&&e.SourceId>=0).Select(e=>e.SourceId).ToArray();
    private bool Unknown(SourceExplodOwner owner,int id)=>owner.HelperId==null&&id<=0&&_external.Any(e=>e.Seat==owner.Seat);
    public int Count(SourceExplodOwner owner, int sourceId = -1) =>
        Unknown(owner,sourceId)?throw new InvalidOperationException("Unresolved common fightfx lifetime in Explod count."):
        _live.Count(e => e.Owner == owner && e.SourceId>=0 && (sourceId < 0 || e.SourceId == sourceId));
    internal void RequestExternal(SourceExternalFightFx effect)
    {
        if(!effect.Valid||_live.Count+_external.Count>=SourceExplodsState.Capacity||_external.Contains(effect))
            throw new InvalidOperationException("Unproved common fightfx request or allocation budget.");
        _external.Add(effect);_enabled=true;
    }

    internal void Create(SourceExplodOwner owner, string? definition, int state, int site, int frame,
        IReadOnlyDictionary<string,int> values, SourceObjectSpace pose, Facing facing,SourceScreenLeftTop? screen=null)
    {
        if (_live.Count+_external.Count >= SourceExplodsState.Capacity || _next == int.MaxValue)
            throw new InvalidOperationException("Explod allocation budget exceeded.");
        ValidateOperands(values);
        int V(string key)=>values[key];
        int id=V("id"),target=V("target"),length=V("length"),loop=V("loopstart");
        bool hold=values.ContainsKey("terminalhold");
        if((target==3)!=(screen!=null))throw new InvalidOperationException("Screen Explod requires a compiled projection.");
        if(screen!=null){pose=new(0,0,0,0);facing=Facing.Right;}
        _enabled = true;
        _live.Add(new(_next++,owner,id,state,site,definition,frame,V("anim"),length,loop,V("removetime"),0,
            pose.X+FixedPoint.FromInt(V("x"))*(facing==Facing.Right?1:-1),pose.Y-FixedPoint.FromInt(V("y")),V("facing")==1?facing:Flip(facing),facing,V("facing"),target,target==0?owner.HelperId:null,
            V("bindtime"),V("x"),V("y"),V("pausemovetime"),V("supermovetime"),V("ignorehitpause")!=0) {TerminalHold=hold,ScreenLeftTop=screen,HeldProgress=hold?new SourceExplodProgress(frame-1,0):null});
    }
    // Controllers run before the global effect clock. Root effects preserve a
    // separate native visual contract and remain candidate-only until match admission.
    internal void CreateRoot(SourceExplodOwner owner,int state,int site,int frame,int anim,int length,int loop,
        int id,int remove,int bind,int pause,int super,bool ignore,int facing,SourceObjectSpace pose,Facing rootFacing,SourceRootExplodVisual visual,bool hold=false,SourceExplodFloatAnchor? exactAnchor=null)
    {
        if(_live.Count+_external.Count>=SourceExplodsState.Capacity||_next==int.MaxValue)throw new InvalidOperationException("Explod allocation budget exceeded.");
        if(!visual.Valid||site is <0 or >65535||state<0||frame<0||id< -1||id==-1&&(visual.Screen||owner.HelperId!=null&&visual.InitialBindTime!=1&&visual.RandomOffset==null)||anim<0||length is <1 or >3600||loop<0||loop>=length||remove<-2||bind!=-1&&!(visual.InitialBindTime>0&&visual.InitialBindTime==bind)&&(visual.Screen||owner.HelperId!=null&&!visual.PeerAnchor||bind!=1)||visual.InitialBindTime>0&&visual.InitialBindTime!=bind||
           pause<-2||super<-2||facing is not (-1 or 1))throw new InvalidOperationException("Unproved root Explod operands.");
        bool screen=visual.Screen;
        Facing anchor=screen?Facing.Right:rootFacing;
        int x=screen||visual.PeerAnchor?0:checked((int)visual.X),y=screen||visual.PeerAnchor?0:checked((int)visual.Y);
        _enabled=true;
        _live.Add(new(_next++,owner,id,state,site,owner.HelperId.HasValue?visual.ActionOwner:null,frame,anim,length,loop,remove,0,
            screen?FixedPoint.Zero:pose.X+FixedPoint.FromInt(x)*(rootFacing==Facing.Right?1:-1),
            screen?FixedPoint.Zero:pose.Y-FixedPoint.FromInt(y),facing==1?anchor:Flip(anchor),anchor,facing,
            screen?4:visual.PeerAnchor?2:0,screen||visual.PeerAnchor?null:owner.HelperId,bind,x,y,pause,super,ignore){RootVisual=visual,FloatAnchor=exactAnchor,TerminalHold=hold,HeldProgress=hold?new SourceExplodProgress(frame-1,0):null});
    }
    internal bool ModifyRoot(SourceExplodOwner owner,int id,float sx,float sy,bool? ignore,int nativeId,string archive,string actionOwner)
    {
        if(Unknown(owner,id))throw new InvalidOperationException("Unresolved common fightfx modification.");
        if(id < -1||!float.IsFinite(sx)||!float.IsFinite(sy)||sx<0||sy<0)
            throw new InvalidOperationException("Unproved root ModifyExplod operands.");
        var targets=_live.Select((e,i)=>(e,i)).Where(t=>t.e.Owner==owner&&t.e.SourceId>=0&&(id==-1||t.e.SourceId==id)).ToArray();
        if(targets.Any(t=>t.e.RootVisual is not {} v||v.NativeActorId!=nativeId||v.Archive!=archive||v.ActionOwner!=actionOwner))
            throw new InvalidOperationException("Unproved root ModifyExplod ownership.");
        foreach(var (e,i) in targets)
            _live[i]=e with{RootVisual=e.RootVisual! with{ScaleX=sx,ScaleY=sy},IgnoreHitPause=ignore??e.IgnoreHitPause};
        return targets.Length>0;
    }
    internal void MarkCandidateHelperRetired(SourceExplodOwner owner,int tick)
    {
        for(int i=0;i<_live.Count;i++)
        {
            var e=_live[i];if(e.Owner!=owner)continue;
            if(e.RootVisual is not {} v||v.Helper is not {} h||h.RetiredFrame.HasValue||tick<e.CreatedFrame)
                throw new InvalidOperationException("Unproved candidate helper effect retirement.");
            _live[i]=e with{RootVisual=v with{Helper=h with{RetiredFrame=tick}}};
        }
    }
    internal SourceExplodsState Snapshot()=>new(_next,_live,_removed,_external.Count==0?null:_external);
    internal static void ValidateOperands(IReadOnlyDictionary<string,int> values)
    {
        int V(string key) => values[key];
        int id=V("id"), target=V("target"), length=V("length"), loop=V("loopstart");
        if (values.TryGetValue("terminalhold",out int held) && (held!=1 || loop!=0) || id < 0 || V("anim") < 0 || length is < 1 or > 3600 || loop < 0 || loop >= length ||
            V("removetime") < -2 || V("bindtime") < -1 || target is < 0 or > 3 ||
            SourceScreenLeftTop.Fields.Any(k=>values.ContainsKey(k)!=(target==3)) ||
            target==3 && (loop!=0 || V("screenlocalcoord")!=320 || !SourceScreenLeftTop.Valid(V("screenscalex"),V("screenscaley")) || V("bindtime")!=-1 || V("x")!=0 || V("y")!=0 || V("facing")!=1) ||
            V("facing") is not (-1 or 1) || V("ignorehitpause") is not (0 or 1) ||
            V("x") is < -1000000 or > 1000000 || V("y") is < -1000000 or > 1000000 ||
            V("pausemovetime") < -2 || V("supermovetime") < -2)
            throw new InvalidOperationException("Explod operands exceed their proved domain.");
    }
    internal void Remove(SourceExplodOwner owner, int sourceId)
    {
        if(owner.HelperId==null&&sourceId<=0)_external.RemoveAll(e=>e.Seat==owner.Seat);
        foreach (var e in _live.Where(e=>e.Owner==owner && e.SourceId>=0 && (sourceId<0 || e.SourceId==sourceId)).ToArray())
            Retire(e,SourceExplodExit.Explicit);
    }
    private void Retire(SourceExplodInstance e, SourceExplodExit reason)
    {
        _live.Remove(e); _removed.Add(new(e.InstanceId,reason));
    }
    private static Facing Flip(Facing f)=>f==Facing.Right?Facing.Left:Facing.Right;

    // The two callers share timer/retirement semantics while the candidate
    // supplies its own exact root coordinates instead of inventing FighterState.
    private static bool Expired(SourceExplodInstance e,int frame)=>e.CreatedFrame<frame&&
        (e.RemoveTime>=0&&e.Time>=e.RemoveTime||e.RemoveTime==-2&&!e.TerminalHold&&e.Time>=e.AnimationLength);
    private static bool Frozen(SourceExplodInstance e,bool hitstop,SourceObjectPause pause)
    {
        bool blocked=(pause&SourceObjectPause.MaxActivation)!=0||
            (pause&SourceObjectPause.Super)!=0?e.SuperMoveTime>=0&&e.Time>=e.SuperMoveTime:
            (pause&SourceObjectPause.Scripted)!=0&&e.PauseMoveTime>=0&&e.Time>=e.PauseMoveTime;
        return (pause&SourceObjectPause.MaxActivation)!=0||blocked||hitstop&&!e.IgnoreHitPause;
    }
    private static SourceExplodInstance AdvanceAge(SourceExplodInstance e,int frame)=>e with{
        Time=checked(e.Time+1),HeldProgress=e.HeldProgress?.Advance(frame),BindTime=e.BindTime>0?e.BindTime-1:e.BindTime};
    internal SourceExplodsState CommitCandidate(int frame,SourceObjectPause pause,IReadOnlyList<SourceLiveRouteActor> roots,IReadOnlyList<SourceActionCursor> next,SourceRootHelpersState? helpers=null)
    {
        foreach(var previous in _live.ToArray())
        {
            var e=previous;
            if(Expired(e,frame)){Retire(e,e.RemoveTime==-2?SourceExplodExit.AnimationEnd:SourceExplodExit.Lifetime);continue;}
            var actor=roots[e.Owner.Seat];var v=e.RootVisual!;
            SourceActionCursor? after=v.PeerAnchor?next[1-e.Owner.Seat]:e.Owner.HelperId is int hi?helpers?.Instances.FirstOrDefault(h=>h.Birth.InstanceId==hi)?.Cursor:next[e.Owner.Seat];
            // A destroyed helper no longer binds position or supplies hitpause. The owned
            // Explod persists at its last position unless DestroySelf explicitly removed it.
            bool frozen=Frozen(e,e.Owner.HelperId==null&&actor.Root.ContactFreeze>0,pause),birth=e.CreatedFrame==frame;
            if(!v.Screen&&after!=null&&(birth&&v.InitialBindTime==0&&!(v.PeerAnchor&&e.BindTime==-1&&frozen)||!frozen&&e.BindTime!=0))
            {
                if(actor.Body.Scale!=1||actor.Body.RootDrawOffsetX!=0||actor.Body.RootDrawOffsetY!=0||v.PeerAnchor&&(roots[1-e.Owner.Seat].Body.Scale!=1||roots[1-e.Owner.Seat].Body.RootDrawOffsetX!=0||roots[1-e.Owner.Seat].Body.RootDrawOffsetY!=0))
                    throw new InvalidOperationException("Unproved candidate effect binding projection.");
                var direction=after.Facing==1?Facing.Right:Facing.Left;
                // Preserve old negative-root checkpoint behavior. Positive controller
                // relative offsets and facing are captured at the actual firing site.
                if(birth&&v.Phase<0&&v.Helper is null&&!v.PeerAnchor)e=e with{AnchorFacing=direction,Facing=e.FacingFactor==1?direction:Flip(direction)};
                int sign=e.AnchorFacing==Facing.Right?1:-1;
                var (pose,exactAnchor)=SourceRootExplodTransaction.Project(v.PeerAnchor?after.X+v.X*sign:after.X,v.PeerAnchor?-after.Y-v.Y:-after.Y);
                e=e with{X=pose.X+FixedPoint.FromInt(e.OffsetX)*sign,
                    Y=pose.Y-FixedPoint.FromInt(e.OffsetY),FloatAnchor=exactAnchor};
            }
            _live[_live.IndexOf(previous)]=frozen?e:AdvanceAge(e,frame);
        }
        return Snapshot();
    }
    internal SourceExplodsState? Commit(int frame, IReadOnlyList<FighterState> roots,
        IReadOnlyList<SourceObjectInstance> helpers, SourceObjectPause pause)
    {
        if (!_enabled) return null;
        foreach (var previous in _live.ToArray()) {
            var e=previous;
            // Reference update removes before advancing, after all player controllers have run.
            // A one-tick effect therefore remains queryable in the next controller pass.
            if (Expired(e,frame)) {
                Retire(e,e.RemoveTime==-2?SourceExplodExit.AnimationEnd:SourceExplodExit.Lifetime);continue;
            }
            var sourceHelpers=_start?.SourceObjects?.Instances??helpers;
            var sourceRoots=_start?.Fighters??roots;
            var creator=e.Owner.HelperId is int id?sourceHelpers.FirstOrDefault(h=>h.InstanceId==id):null;
            bool hitstop=e.Owner.HelperId.HasValue?creator?.Combat?.HitstopRemaining>0:
                sourceRoots[e.Owner.Seat].HitstopRemainingFrames>0;
            bool frozen=Frozen(e,hitstop,pause);
            bool birth=e.CreatedFrame==frame;
            if (e.ScreenLeftTop is null && e.RootVisual?.Screen!=true && (birth || !frozen && e.BindTime!=0)) {
                SourceObjectSpace? basis;
                Facing direction;
                if(e.BindTarget==0 && e.BindHelperId.HasValue) {
                    var h=helpers.FirstOrDefault(h=>h.InstanceId==e.BindHelperId);
                    basis=h?.WorldPose;direction=h?.Facing??e.Facing;
                } else {
                    var r=roots[e.BindTarget==2?1-e.Owner.Seat:e.Owner.Seat];
                    basis=new(r.PositionX,r.PositionY,0,0);direction=r.Facing;
                }
                if(basis is {} p) {
                    if(birth)e=e with {AnchorFacing=direction,Facing=e.FacingFactor==1?direction:Flip(direction)};
                    int sign=e.AnchorFacing==Facing.Right?1:-1;
                    e=e with {X=p.X+FixedPoint.FromInt(e.OffsetX)*sign,Y=p.Y-FixedPoint.FromInt(e.OffsetY)};
                }
            }
            if(frozen){_live[_live.IndexOf(previous)]=e;continue;}
            e=AdvanceAge(e,frame);
            _live[_live.IndexOf(previous)]=e;
        }
        return new(_next,_live,_removed,_external.Count==0?null:_external);
    }
}
