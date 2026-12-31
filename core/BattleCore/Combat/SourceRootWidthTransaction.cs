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
    internal SourceRootWidthTransaction(SourceCommandBank bank,SourceLiveRouteActor self,SourceLiveRouteActor peer,
        SourceActionWidth previous,SourceActionWidth peerPrevious,SourceActionWidth? peerCurrent,int round)
    {
        _bank=bank;_self=self;_prior=previous;_round=round;
        Current=self.Root.ContactFreeze>0?previous:default;
        var peerWidth=peerCurrent??(peer.Root.ContactFreeze>0?peerPrevious:default);
        _peer=peer with{Body=Adjust(peer.Body,peerPrevious,peerWidth)};
    }
    private static SourceLiveRouteBody Adjust(SourceLiveRouteBody b,SourceActionWidth prior,SourceActionWidth current)
        =>b with{Front=b.Front-prior.PlayerFront+current.PlayerFront,Back=b.Back+prior.PlayerBack-current.PlayerBack,
            EdgeFront=b.EdgeFront.HasValue?current.EdgeFront:null,EdgeBack=b.EdgeBack.HasValue?current.EdgeBack:null};
    private SourceRouteFacts Geometry()
    {
        try{return _geometry??=SourceLiveRouteFacts.Build(_bank,_self with{Body=Adjust(_self.Body,_prior,Current)},_peer,_round,false);}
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
    private static string Member(string key)=>key.StartsWith("enemy(0),",StringComparison.Ordinal)?key[9..]:
        key.StartsWith("enemynear(0),",StringComparison.Ordinal)?key[13..]:key;
    internal int? Integer(string key)=>Member(key) is "backedgebodydist" or "frontedgebodydist"&&Geometry().Integers.TryGetValue(key,out int value)?value:null;
    internal float? Float(string key)=>Member(key)=="p2bodydist x"&&Geometry().Floats.TryGetValue(key,out float value)?value:null;
}
