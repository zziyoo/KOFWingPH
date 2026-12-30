using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseWhiffFallbackSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] product,byte[] bodies,int initialPower)
    {
        if(initialPower is not (1000 or 1999))
            throw new ArgumentException("Unsupported fallback stock.");
        var (a,b)=ParseWhiffRecastSession(pair,subject,peer,cast,recovery,session,commands,product,bodies);
        a.CastPower=b.CastPower=initialPower;
        return (a,b);
    }

    // Recompute the positions from the recorded start of the approach. This
    // is a checkpoint consistency check, not an input to the next root slot.
    private void CheckApproach(SourceActualNeutralProgram peer,SourceWhiffRecast s,SourceRecast chain,
        SourceActualNeutralFrame a,SourceActualNeutralFrame b,int recovered,int frame)
    {
        if(recovered<0 || frame<=recovered+1)
        {
            if(s.Approach!=null)throw new ArgumentException("Premature fallback origin.");
            return;
        }
        int last=s.Back<0?chain.Forward:s.LastWalk;
        if(s.Approach is not {} origin || !SourceFloat32.Finite(origin.OwnerX) ||
           !SourceFloat32.Finite(origin.PeerX) || last<=recovered || last>=frame ||
           a.Facing!=-b.Facing || chain.Earlier!=null && chain.Funding==null || b.Block!=null || b.Session?.Count>1)
            throw new ArgumentException("Unproved fallback origin.");
        uint x=origin.OwnerX,y=origin.PeerX;
        static void Move(ref uint position,int facing,uint step)=>
            position=SourceFloat32.Add(position,facing==1?step:SourceFloat32.Negate(step));
        var forward=_walk.StandMotion(_walk.ForwardBits);
        var back=_walk.StandMotion(_walk.BackBits);
        var other=peer._walk.StandMotion(peer._walk.ForwardBits);
        for(int t=recovered+1;t<=last;t++)Move(ref x,a.Facing,forward.LocalDisplacementX);
        // The owner's common stand preserves the incoming velocity on
        // entry, then clears it. The other owner's State 0 clears it on entry.
        if(frame>last+1)Move(ref x,a.Facing,forward.VelocityAfterX);
        for(int t=recovered+PeerStart;t<=chain.PeerForward;t++)
            Move(ref y,b.Facing,other.LocalDisplacementX);
        if(s.Back>=0)
        {
            for(int i=0;i<BackSpan && s.Back+i<frame;i++)Move(ref x,a.Facing,back.LocalDisplacementX);
            if(s.Turn>=0)Move(ref x,a.Facing,forward.LocalDisplacementX);
        }
        // A hit before the new edges anchors both pre-walk coordinates.
        // The receiver subsequently owns its displacement and fall.
        var earning=chain.Funding;
        var normal=earning?.Receipt??b.Hit??b.Session?.SingleOrDefault();
        if(earning!=null && normal!=null &&
           (normal.Origin is not {Mutual:false,Interrupted:false,RehitFrom:null} originHit ||
            originHit.AttackerX!=x || originHit.ReceiverX!=y ||
            normal.Boundary.Frame!=earning.Normal+FirstStrike().Tick))
            throw new ArgumentException("Unrelated funding origin.");
        if(s.Fresh>=0)
            for(int i=0;i<3 && s.Fresh+i<frame;i++)
                Move(ref x,a.Facing,(i==1?back:forward).LocalDisplacementX);

        if(earning!=null && normal!=null)
        {
            bool casting=chain.Earlier!=null && earning.Window!=null && a.State==2000;
            if((chain.Earlier==null || casting) && x!=a.PositionX ||
               casting && a.VelocityX!=0 || chain.Earlier==null && s.Fresh>=0 &&
               a.VelocityX!=(frame-s.Fresh==2?back:forward).VelocityAfterX)
                throw new ArgumentException("Unproved funding movement.");
            return;
        }
        var hit=b.Hit??b.Session?.SingleOrDefault();
        if(a.PositionX!=x || (hit==null?b.PositionX!=y:
            chain.Attempt==null || hit.Boundary.Frame!=chain.Ready+FirstStrike().Tick ||
            hit.Origin is not {Mutual:false,Interrupted:false} o || o.AttackerX!=x || o.ReceiverX!=y))
            throw new ArgumentException("Displaced fallback or foreign payment.");
    }
}
