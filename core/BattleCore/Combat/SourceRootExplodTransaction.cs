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
    private bool _changed;
    internal SourceRootExplodTransaction(SourceLiveRouteActor actor,SourceActionBank actions,bool preserveRemovals=false)
    {
        _actor=actor;_actions=actions;
        _owner=new(actor.Seat,actor.Seat);
        _frame=new(actor.Explods??throw new ArgumentException("Missing root Explod inventory."),preserveRemovals:preserveRemovals);
    }
    internal SourceRootExplodTransaction(SourceLiveRouteActor actor,SourceActionBank actions,SourceExplodFrame frame,SourceRootHelperBirth helper)
    {
        _actor=actor;_actions=actions;_frame=frame;_helper=helper;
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
    internal void CreateAt(int phase,int state,int site,int line,string postype,IReadOnlyDictionary<string,SourceActionValue> v,float actorX,float actorY,int actorFacing)
    {
        if((_helper?.NativeId??_actor.NativeActorId) is not int nativeId)throw new InvalidOperationException("Missing Explod actor authority.");
        int I(string key)=>v[key].AsInt;
        float F(string key)=>v[key].AsFloat;
        bool Flag(string key)=>F(key)!=0f;
        int id=I("id"),anim=I("anim"),bind=I("bindtime"),remove=I("removetime"),facing=I("facing");
        float x=F("x"),y=F("y"),sx=F("scalex"),sy=F("scaley");
        bool screen=postype is "left" or "right";
        if(postype is not ("left" or "right" or "p1")||_actor.Body.Scale!=1||id< -1||anim<0||bind!=-1&&(bind!=1||screen||_helper!=null)||id==-1&&(screen||_helper!=null)||remove<-2||facing is not (-1 or 1)||
           !float.IsFinite(x)||!float.IsFinite(y)||!float.IsFinite(sx)||!float.IsFinite(sy)||sx<0||sy<0)
            throw new InvalidOperationException("Unproved root Explod projection or operands.");
        SourceActionAirView air;
        try{air=_actions.ReadAir(anim,0);}catch(ArgumentException e){throw new InvalidOperationException("Unproved root Explod AIR.",e);}
        bool hold=air.TotalTime==-1&&air.Durations[^1]==-1;
        int length=hold?checked(air.Durations.Take(air.Durations.Count-1).Sum()+1):air.TotalTime;
        if(length is <1 or >3600||(hold?air.Durations.Take(air.Durations.Count-1):air.Durations).Any(t=>t<=0))
            throw new InvalidOperationException("Unproved root Explod AIR lifetime.");
        int loop=hold?0:air.Durations.Take(air.LoopElement-1).Sum();
        if(!screen&&(_actor.Body.RootDrawOffsetX!=0||_actor.Body.RootDrawOffsetY!=0||x!=MathF.Truncate(x)||y!=MathF.Truncate(y)||Math.Abs(x)>1000000||Math.Abs(y)>1000000))
            throw new InvalidOperationException("Unproved world Explod offset.");
        if(screen&&(_actor.Body.GameWidth is not float||_actor.Body.GameHeight is not float))
            throw new InvalidOperationException("Missing native game dimensions.");
        var visual=new SourceRootExplodVisual(nativeId,phase,line,postype=="left",x,y,sx,sy,Flag("ownpal"),Flag("ontop"),I("sprpriority"),_actor.Archive,_actor.Root.Owner)
            {ScreenRight=postype=="right",Helper=_helper is {} h?new(h.InstanceId,h.RootNativeId,h.CreatedFrame):null};
        if(actorFacing is not (-1 or 1))throw new InvalidOperationException("Unproved effect facing.");
        var rootFacing=actorFacing==1?Facing.Right:Facing.Left;
        var (pose,exactAnchor)=Project(screen?0:actorX,screen?0:-actorY);
        _frame.CreateRoot(_owner,state,site,_actor.BoundaryTick,anim,length,loop,id,remove,bind,
            I("pausemovetime"),I("supermovetime"),Flag("ignorehitpause"),facing,pose,rootFacing,visual,hold,exactAnchor);
        _changed=true;
    }
    internal SourceExplodsState? Snapshot()=>_changed?_frame.Snapshot():null;
}
