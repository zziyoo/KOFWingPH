using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Combat;

/// <summary>One own-root Width register, initialized at action preparation and applied across -3/-2/-1.</summary>
internal sealed class SourceRootWidthTransaction
{
    private readonly SourceCommandBank _bank;
    private readonly SourceLiveRouteActor _self,_peer;
    private readonly SourceActionWidth _prior;
    private readonly int _round;
    private SourceRouteFacts? _geometry;
    internal SourceActionWidth Current {get;private set;}
    internal SourceLiveRouteBody PeerBody=>_peer.Body;
    internal (float X,float Y)? CurrentPosition {get;private set;}
    internal bool PositionChanged {get;private set;}
    internal (float X,float Y)? PeerPosition {get;}
    internal SourceRootWidthTransaction(SourceCommandBank bank,SourceLiveRouteActor self,SourceLiveRouteActor peer,
        SourceActionWidth previous,SourceActionWidth peerPrevious,SourceActionWidth? peerCurrent,int round,(float X,float Y)? peerPosition=null)
    {
        _bank=bank;_self=self;_prior=previous;_round=round;
        Current=self.Root.ContactFreeze>0?previous:default;
        var peerWidth=peerCurrent??(peer.Root.ContactFreeze>0?peerPrevious:default);
        _peer=peer with{Body=Adjust(peer.Body,peerPrevious,peerWidth)};
        PeerPosition=peerPosition;
        if(peerPosition is {} pp)_peer=WithPosition(_peer,pp);
        if(self.Body.PositionY is float y)CurrentPosition=(BitConverter.UInt32BitsToSingle(self.Root.PositionX),y);
    }
    private static SourceLiveRouteBody Adjust(SourceLiveRouteBody b,SourceActionWidth prior,SourceActionWidth current)
        =>b with{Front=b.Front-prior.PlayerFront+current.PlayerFront,Back=b.Back+prior.PlayerBack-current.PlayerBack,
            EdgeFront=b.EdgeFront.HasValue?current.EdgeFront:null,EdgeBack=b.EdgeBack.HasValue?current.EdgeBack:null};
    private static SourceLiveRouteActor WithPosition(SourceLiveRouteActor actor,(float X,float Y) pos)=>actor with{Root=actor.Root with{PositionX=BitConverter.SingleToUInt32Bits(pos.X)},Body=actor.Body with{PositionY=pos.Y}};
    private SourceRouteFacts Geometry()
    {
        try{return _geometry??=SourceLiveRouteFacts.Build(_bank,(CurrentPosition is {} pos?WithPosition(_self,pos):_self) with{Body=Adjust(_self.Body,_prior,Current) with{PositionY=CurrentPosition?.Y??_self.Body.PositionY}},_peer,_round,false);}
        catch(ArgumentException e){throw new InvalidOperationException("Unlinked root Width geometry.",e);}
    }
    internal void Set(string field,float front,float back)
    {
        if(!float.IsFinite(front)||!float.IsFinite(back)||Math.Abs(front)>65536||Math.Abs(back)>65536||_self.Body.Scale!=1)
            throw new InvalidOperationException("Unproved root Width operand.");
        Current=field switch
        {
            "edge"=>Current with{EdgeFront=front,EdgeBack=back},
            "player"=>Current with{PlayerFront=front,PlayerBack=back},
            "value"=>new(front,back,front,back),
            _=>throw new InvalidOperationException("Unproved root Width field.")
        };
        _geometry=null;
        _=Geometry();
    }
    internal void Move(string kind,string axis,float amount)
    {
        if(CurrentPosition is not {} pos||_self.Body.Scale!=1||!_self.Body.Unbound||!_self.Body.FlatGround||
           !float.IsFinite(amount)||axis is not ("x" or "y")||kind is not ("posset-root" or "posadd-root"))
            throw new InvalidOperationException("Unproved ordered root position operand.");
        float next=axis=="x"?(kind=="posadd-root"?pos.X+amount*_self.Root.Facing:
            (_self.Body.CameraX??throw new InvalidOperationException("Missing source camera position."))+amount):
            (kind=="posadd-root"?pos.Y+amount:amount);
        if(!float.IsFinite(next)||Math.Abs(next)>1000000)throw new InvalidOperationException("Unproved ordered root position range.");
        CurrentPosition=axis=="x"?(next,pos.Y):(pos.X,next);PositionChanged=true;_geometry=null;_=Geometry();
    }
    private static string Member(string key)=>key.StartsWith("enemy(0),",StringComparison.Ordinal)?key[9..]:
        key.StartsWith("enemynear(0),",StringComparison.Ordinal)?key[13..]:key.StartsWith("target(",StringComparison.Ordinal)&&key.IndexOf("),",StringComparison.Ordinal) is int end&&end>0?key[(end+2)..]:key;
    internal int? Integer(string key)=>Member(key) is "backedgebodydist" or "frontedgebodydist" or "backedgedist" or "frontedgedist"&&Geometry().Integers.TryGetValue(key,out int value)?value:null;
    internal float? Float(string key)=>Member(key) is "p2bodydist x" or "p2bodydist y" or "p2dist x" or "p2dist y" or "pos x" or "pos y"&&Geometry().Floats.TryGetValue(key,out float value)?value:null;
}
