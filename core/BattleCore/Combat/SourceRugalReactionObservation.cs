namespace NewKOF.BattleCore.Combat;

/// <summary>Actual post-step geometry with the already-paid contact identity.
/// This is diagnostic, not an active HitDef or a request to settle damage again.</summary>
public sealed record SourceRugalReactionObservation(int Frame,int AttackerSeat,int AttackAction,int AttackTick,int AttackElement,
    int ReceiverState,int ReceiverAction,int ReceiverTick,int ReceiverElement,int AttackerFacing,int ReceiverFacing,
    uint AttackerX,uint ReceiverX,int PaidHitSite,int PaidContactFrame,int AttackerFreeze,bool ReceiverAlreadyRecovered,
    bool PaymentAlreadyRecorded,SourceRugalGeometryProbe Probe);

public sealed partial class SourceRugalOwnedSession
{
    internal bool CanObserveWideReaction=>_wideTrip==null&&_wideTwoHitGeometry==null&&_wideSettlement&&_wideContact!=null&&_wideIdlePeer!=null;
    internal SourceRugalReactionObservation? ObserveWideReaction(SourceRugalOwnedFrame f,SourceReactionGeometry geometry)
    {
        if(!CanObserveWideReaction)throw new ArgumentException("Unproved reaction source authority.");
        ValidateFrame(f);
        if(f.WideNormalSet is not {Settlement:true,IdleProduct:not null,Cursor:{Returned:false} attack,Receiver:{} receiver,Pending:{} paid})return null;
        // Reuse the actual replayed receiver history, never a free-standing
        // hurt frame supplied by the caller. The first paid hit's original
        // lease survives; no new target or HitDef can be issued from this read.
        _wideContact!.ValidateWideReceiver(receiver);
        if(receiver.Elapsed<1||attack.AirTime!=f.Motion.AirTime||attack.OriginalState!=f.Motion.Animation||
           receiver.PositionX!=f.PeerX||paid!=receiver.Origin.WideNormalSet?.Pending)
            throw new ArgumentException("Unproved live reaction projection.");
        var idle=f.WideNormalSet.Idle;
        var reaction=receiver.Clock.Reaction;
        int receiverState=idle!=null?0:reaction.State;
        int receiverAction=idle?.Animation??reaction.Animation;
        int receiverTick=idle?.AirTime??reaction.ControlTick;
        int receiverFace=idle?.Facing??reaction.Contact.Facing;
        if(receiverFace!=-attack.Facing||idle!=null&&idle.Value.PositionX!=receiver.PositionX)
            throw new ArgumentException("Unproved live reaction facing.");
        int ae=geometry.AttackElement(attack.OriginalState,attack.AirTime);
        int he=geometry.ReceiverElement(receiverAction,receiverTick);
        var probe=geometry.Probe(attack.OriginalState,ae,receiverAction,he,attack.Facing,receiverFace,
            Float(f.Motion.PositionX),0,Float(receiver.PositionX),0);
        return new(f.Global.Command.Frame,f.Global.Command.Seat,attack.OriginalState,attack.AirTime,ae,
            receiverState,receiverAction,receiverTick,he,attack.Facing,receiverFace,f.Motion.PositionX,receiver.PositionX,
            paid.Latch.Hit.Site,paid.Frame,receiver.AttackerFreeze,idle!=null,true,probe);
    }
}
