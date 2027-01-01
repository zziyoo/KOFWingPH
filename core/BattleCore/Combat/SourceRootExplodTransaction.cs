using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>A private, uncommitted view of the real Explod domain for one root's ordered scan.</summary>
internal sealed class SourceRootExplodTransaction
{
    private readonly SourceExplodFrame _frame;
    private readonly SourceLiveRouteActor _actor;
    private readonly SourceActionBank _actions;
    private readonly SourceExplodOwner _owner;
    private readonly SourceRootHelperBirth? _helper;
    private readonly SourceLiveRouteActor? _peer;
    private readonly (float X,float Y)? _peerPosition;
    private readonly SourceActionCursor? _helperPeer;
    private bool _changed;
    internal SourceRootExplodTransaction(SourceLiveRouteActor actor,SourceActionBank actions,bool preserveRemovals=false,SourceLiveRouteActor? peer=null,(float X,float Y)? peerPosition=null)
    {
        _actor=actor;_actions=actions;_peer=peer;_peerPosition=peerPosition;
        _owner=new(actor.Seat,actor.Seat);
        _frame=new(actor.Explods??throw new ArgumentException("Missing root Explod inventory."),preserveRemovals:preserveRemovals);
    }
    internal SourceRootExplodTransaction(SourceLiveRouteActor actor,SourceActionBank actions,SourceExplodFrame frame,SourceRootHelperBirth helper,SourceLiveRouteActor? peer=null,SourceActionCursor? peerCursor=null)
    {
        _actor=actor;_actions=actions;_frame=frame;_helper=helper;_peer=peer;_helperPeer=peerCursor;
        if(helper.Seat!=actor.Seat||helper.RootNativeId!=actor.NativeActorId||helper.ActionOwner!=actions.Identity)
            throw new InvalidOperationException("Unproved helper effect owner.");
        _owner=new(actor.Seat,actor.Seat,helper.InstanceId);
    }
    internal int Count(int id=-1)=>_frame.Count(_owner,id);
    internal IReadOnlyList<int> Ids()=>_frame.Ids(_owner);
    internal void Remove(int id)
    {
        _frame.Remove(_owner,id);_changed=true;
    }
    internal void Modify(int id,float sx,float sy,bool? ignore)
    {
        if((_helper?.NativeId??_actor.NativeActorId) is not int nativeId)throw new InvalidOperationException("Missing ModifyExplod actor authority.");
        _changed|=_frame.ModifyRoot(_owner,id,sx,sy,ignore,nativeId,_actor.Archive,_actor.Root.Owner);
    }
    internal static (SourceObjectSpace Pose,SourceExplodFloatAnchor? ExactAnchor) Project(float x,float y)
    {
        var anchor=new SourceExplodFloatAnchor(BitConverter.SingleToUInt32Bits(x),BitConverter.SingleToUInt32Bits(y));
        if(!anchor.Valid)throw new InvalidOperationException("Unproved Explod world projection.");
        return (new(SourceFloat32.Project(anchor.X),SourceFloat32.Project(anchor.Y),0,0),anchor.NonExact?anchor:null);
    }
    internal void Create(int phase,int site,int line,string postype,IReadOnlyDictionary<string,SourceActionValue> v,(float X,float Y)? position=null)
        =>CreateAt(phase,_actor.Root.State,site,line,postype,v,position?.X??BitConverter.UInt32BitsToSingle(_actor.Root.PositionX),
            position?.Y??_actor.Body.PositionY??throw new InvalidOperationException("Missing root Y."),_actor.Root.Facing);
    internal void CreateAt(int phase,int state,int site,int line,string postype,IReadOnlyDictionary<string,SourceActionValue> v,float actorX,float actorY,int actorFacing,SourceExplodRandomOffset? randomOffset=null)
    {
        if((_helper?.NativeId??_actor.NativeActorId) is not int nativeId)throw new InvalidOperationException("Missing Explod actor authority.");
        int I(string key)=>v[key].AsInt;
        float F(string key)=>v[key].AsFloat;
        bool Flag(string key)=>F(key)!=0f;
        int id=I("id"),anim=I("anim"),bind=I("bindtime"),remove=I("removetime"),facing=I("facing");
        float x=F("x"),y=F("y"),sx=F("scalex"),sy=F("scaley");
        if(randomOffset is {} rnd)
        {
            if(!rnd.Valid||phase!=0||_helper==null||postype!="p2"||bind!=1||!v.ContainsKey("random.x")||!v.ContainsKey("random.y")||
                rnd.ExtentX!=F("random.x")||rnd.ExtentY!=F("random.y"))throw new InvalidOperationException("Unproved random peer Explod offset.");
            x+=rnd.OffsetX;y+=rnd.OffsetY;
        }
        else if(v.ContainsKey("random.x")||v.ContainsKey("random.y"))throw new InvalidOperationException("Missing native Explod random draws.");
        bool backAnchor=postype=="back";
        if(backAnchor)
        {
            if(_helper==null||phase!=0||actorFacing is not (-1 or 1)||x!=0||y!=0||bind!=1||id<0)
                throw new InvalidOperationException("Unproved native helper BACK screen anchor.");
            postype=actorFacing==1?"left":"right";facing=actorFacing;
        }
        bool screen=postype is "left" or "right",peer=postype=="p2";
        bool oneTickHelperBind=phase==0&&_helper!=null&&bind==1&&(backAnchor||!screen&&!peer);
        if(peer)
        {
            // A persistent positive root bind owns the original peer identity;
            // do not admit persistent helper, negative-state or anonymous binds.
            bool persistent=bind==-1&&_helper==null&&phase==0&&id>=0;
            if(_peer is not {} p||!_actor.Body.P2RootAuthority||!p.Body.P2RootAuthority||p.Seat!=1-_actor.Seat||p.Body.Scale!=1||
               p.Body.RootDrawOffsetX!=0||p.Body.RootDrawOffsetY!=0||bind!=1&&!persistent||p.Body.PositionY is not float py||
               persistent&&(p.NativeActorId is not int peerId||peerId==nativeId) ||
               _helper!=null&&(_helperPeer is not {} hp||hp.Identity!=p.Root.Owner||hp.Frame<_actor.BoundaryTick||hp.Frame>_actor.BoundaryTick+1||
                   p.NativeActorId is not int pid||pid==nativeId||pid==_helper.RootNativeId||_actor.Body.TeamMode!=SourceRouteTeamMode.Single||
                   p.Body.TeamMode!=SourceRouteTeamMode.Single||p.Body.Alive!=true||id<0&&randomOffset==null))
                throw new InvalidOperationException("Unproved P2 Explod anchor.");
            actorX=_helperPeer?.X??_peerPosition?.X??BitConverter.UInt32BitsToSingle(p.Root.PositionX);
            actorY=_helperPeer?.Y??_peerPosition?.Y??py;
            actorFacing=_helperPeer?.Facing??p.Root.Facing;
        }
        if(postype is not ("left" or "right" or "p1" or "p2")||_actor.Body.Scale!=1||id< -1||anim<0||bind!=-1&&!oneTickHelperBind&&(screen||_helper!=null&&!peer||bind!=1&&!(phase==0&&postype=="p1"&&bind is >=2 and <=3600))||id==-1&&(screen||_helper!=null&&!oneTickHelperBind&&randomOffset==null)||remove<-2||facing is not (-1 or 1)||
           !float.IsFinite(x)||!float.IsFinite(y)||!float.IsFinite(sx)||!float.IsFinite(sy)||sx<0||sy<0)
            throw new InvalidOperationException("Unproved root Explod projection or operands.");
        SourceActionAirView air;
        try{air=_actions.ReadAir(anim,0);}catch(ArgumentException e){throw new InvalidOperationException("Unproved root Explod AIR.",e);}
        bool hold=air.TotalTime==-1&&air.Durations[^1]==-1;
        int length=hold?checked(air.Durations.Take(air.Durations.Count-1).Sum()+1):air.TotalTime;
        if(length is <1 or >3600||(hold?air.Durations.Take(air.Durations.Count-1):air.Durations).Any(t=>t<=0))
            throw new InvalidOperationException("Unproved root Explod AIR lifetime.");
        int loop=hold?0:air.Durations.Take(air.LoopElement-1).Sum();
        if(!screen&&(_actor.Body.RootDrawOffsetX!=0||_actor.Body.RootDrawOffsetY!=0||!peer&&(x!=MathF.Truncate(x)||y!=MathF.Truncate(y))||Math.Abs(x)>1000000||Math.Abs(y)>1000000))
            throw new InvalidOperationException("Unproved world Explod offset.");
        if(screen&&(_actor.Body.GameWidth is not float||_actor.Body.GameHeight is not float))
            throw new InvalidOperationException("Missing native game dimensions.");
        bool removeOnHit=v.TryGetValue("removeongethit",out var onHit)&&onHit.Truth;
        bool explicitZeroShadow=v.TryGetValue("shadow",out var shadow);
        if(explicitZeroShadow&&(phase!=0||_helper!=null||shadow.AsFloat!=0))
            throw new InvalidOperationException("Unproved native zero-shadow Explod source.");
        if(removeOnHit&&(phase!=0||_helper!=null&&!backAnchor))throw new InvalidOperationException("Unproved RemoveOnGetHit effect parent.");
        var visual=new SourceRootExplodVisual(nativeId,phase,line,postype=="left",x,y,sx,sy,Flag("ownpal"),Flag("ontop"),I("sprpriority"),_actor.Archive,_actor.Root.Owner)
            {RemoveOnGetHit=removeOnHit,RandomOffset=randomOffset,ExplicitZeroShadow=explicitZeroShadow,BackAnchor=backAnchor,ScreenRight=postype=="right",PeerAnchor=peer,PeerNativeActorId=peer&&(_helper!=null||bind==-1)?_peer!.NativeActorId:null,InitialBindTime=oneTickHelperBind?1:bind>1?bind:0,Helper=_helper is {} h?new(h.InstanceId,h.RootNativeId,h.CreatedFrame):null};
        if(actorFacing is not (-1 or 1))throw new InvalidOperationException("Unproved effect facing.");
        var rootFacing=actorFacing==1?Facing.Right:Facing.Left;
        var (pose,exactAnchor)=Project(screen?0:peer?actorX+x*actorFacing:actorX,screen?0:peer?-actorY-y:-actorY);
        _frame.CreateRoot(_owner,state,site,_actor.BoundaryTick,anim,length,loop,id,remove,bind,
            I("pausemovetime"),I("supermovetime"),Flag("ignorehitpause"),facing,pose,rootFacing,visual,hold,exactAnchor);
        _changed=true;
    }
    internal void RequestGroundImpact(int state,int site,int line,int anim,bool under,float x,float y,int facing)
    {
        if(_helper!=null||_actor.NativeActorId is not int native||_actor.Body.Scale!=1||
           _actor.Body.RootDrawOffsetX!=0||_actor.Body.RootDrawOffsetY!=0)
            throw new InvalidOperationException("Unproved common fightfx source owner.");
        _frame.RequestExternal(new(_actor.Seat,native,_actor.BoundaryTick,state,site,line,anim,under,x,y,facing,_actor.Archive,_actor.Root.Owner));
        _changed=true;
    }
    internal void RequestThrowFightFx(SourceActionEffect effect,float x,float y,int facing)
    {
        if(_helper!=null||_actor.NativeActorId is not int native||_actor.Body.Scale!=1||
           _actor.Body.RootDrawOffsetX!=0||_actor.Body.RootDrawOffsetY!=0||!_actions.OwnsThrowFightFx(effect))
            throw new InvalidOperationException("Unproved throw fightfx source owner.");
        var v=effect.Values;
        _frame.RequestExternal(new(_actor.Seat,native,_actor.BoundaryTick,effect.State,effect.Site,effect.Line,v["anim"].AsInt,
            v["sprpriority"].AsInt<0,x,y,facing,_actor.Archive,_actor.Root.Owner){AuthoredExplod=effect});
        _changed=true;
    }
    internal void RequestBorrowedFightFx(SourceActionBank definition,SourceActionEffect effect,float x,float y,int facing)
    {
        if(_helper!=null||_actor.NativeActorId is not int native||_actor.Body.Scale!=1||
            _actor.Body.RootDrawOffsetX!=0||_actor.Body.RootDrawOffsetY!=0||definition.Identity==_actor.Root.Owner||
            !definition.OwnsThrowFightFx(effect))
            throw new InvalidOperationException("Unproved borrowed shared fightfx source owner.");
        var v=effect.Values;
        _frame.RequestExternal(new(_actor.Seat,native,_actor.BoundaryTick,effect.State,effect.Site,effect.Line,v["anim"].AsInt,
            v["sprpriority"].AsInt<0,x,y,facing,_actor.Archive,_actor.Root.Owner){AuthoredExplod=effect,DefinitionArchive=definition.Archive,DefinitionOwner=definition.Identity});
        _changed=true;
    }

    internal SourceExplodsState? Snapshot()=>_changed?_frame.Snapshot():null;
}
