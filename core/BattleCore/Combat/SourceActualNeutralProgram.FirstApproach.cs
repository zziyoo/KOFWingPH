using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    // The measured opposing walk and the final B hold remain input limits.
    // The neutral wait is not an independent timer: on B the peer has
    // already consumed the leading part of the same uninterrupted walk.
    private const int PeerStart=47,PeerWalkSpan=61,BackSpan=12;
    private const int BeforeBack=PeerWalkSpan-BackSpan;
    private const int BackStart=PeerStart+BeforeBack;

    private readonly record struct WalkRange(int Min,int Max)
    {
        internal bool Supports(int held,bool released)=>held>=0 && held<=Max && (!released || held>=Min);
    }

    internal const int CastStartDistance=60;

    private sealed record FirstApproach(SourceWhiffOrigin Origin,SourceLiveRecoveryFrame Rise,
        int Falling,int HelperAge,uint HelperX,int FirstReach);

    private sealed partial class CastBody
    {
        internal FirstApproach[] Approaches=[];
        internal FirstApproach Proof(int facing)=>Approaches[facing switch{
            1=>0,-1=>1,_=>throw new ArgumentException("Invalid approach facing.")}];

        internal WalkRange Walks(int facing,int stock,bool funding)
        {
            int touch=Proof(facing).FirstReach;
            // Full stock was observed only at the farther miss. The low
            // branch admits both misses. Only the funding host owns a hit.
            if(funding)return new(touch,touch);
            return new(touch-2,stock==2000?touch-2:touch-1);
        }
    }

    // Link the measured, released-X (var 5 == 0), stationary-receiver
    // contract. These values can reject a foreign history but never set
    // position or advance the live clocks. No native output is consumed.
    private FirstApproach BindFirstApproach(SourceActualNeutralProgram peer,int facing)
    {
        var body=_cast!;
        var a=PublicStart(facing,-facing*CastStartDistance).Root;
        var b=peer.PublicStart(-facing,facing*CastStartDistance).Root;
        var rise=_castFall!.FirstRise(b);
        var forward=_walk.ForwardBits;
        uint x=Translate(a.PositionX,facing,forward);
        x=Translate(x,facing,_walk.BackBits,BackSpan);
        x=Translate(x,facing,forward);

        // Of the pinned 2010 VelSets only one is eligible on release.
        // Its inertial tail is consumed on moving actions, not pause slots.
        var sites=body.States[2010].GetProperty("controllers").EnumerateArray();
        var impulse=sites.Single(c=>CastBody.Field(c,"kind")=="velset" &&
            CastBody.Int(c.GetProperty("all")[0].GetProperty("args")[1],"value")==0);
        int Start(System.Text.Json.JsonElement c)=>body.Air[2010].Take(
            CastBody.Int(c.GetProperty("groups")[0][0].GetProperty("args")[0],"value")-1).Sum();
        int born=Start(sites.Single(c=>CastBody.Field(c,"kind")=="helper"));
        int active=Array.FindIndex(body.Boxes,boxes=>boxes.Length!=0);
        if(active<0)throw new ArgumentException("Missing helper attack.");
        int helperAge=body.Air[2020].Take(active).Sum();
        int launch=Start(impulse);
        int travel=born+helperAge-launch;
        uint? helperX=null;
        uint velocity=Bits(CastBody.Int(impulse.GetProperty("effect"),"x"));
        for(int i=0;velocity!=0;i++)
        {
            if(i>=body.Air[2010].Sum()-launch)
                throw new ArgumentException("Unproved parent coast.");
            var motion=_walk.StandMotion(velocity);
            x=Translate(x,facing,motion.LocalDisplacementX);
            if(i==travel)helperX=BoundX(body,2020,a with{PositionX=x});
            velocity=motion.VelocityAfterX;
        }
        var origin=new SourceWhiffOrigin(x,rise.X);
        return new(origin,rise.Cursor,rise.Falling,helperAge,
            helperX??throw new ArgumentException("No bound first contact."),FirstReach(peer,origin,a,b));
    }

    // Static reach budget for this measured, unopposed movement contract.
    // Neither the trial translations nor a predicted hit are published.
    // The ordinary HitDef, AIR collision and payment still run independently.
    private int FirstReach(SourceActualNeutralProgram peer,SourceWhiffOrigin origin,
        SourceActualNeutralFrame a,SourceActualNeutralFrame b)
    {
        var forward=_walk.StandMotion(_walk.ForwardBits);
        var back=_walk.StandMotion(_walk.BackBits);
        var other=peer._walk.StandMotion(peer._walk.ForwardBits);
        var (element,tick)=FirstStrike();
        // The receiver brakes to 0 on the F turn, one action before X.
        var target=b with{PositionX=Translate(origin.PeerX,b.Facing,other.LocalDisplacementX,PeerWalkSpan),
            Animation=0,AirTime=tick+2};
        var hurt=peer._contactAir[0].Hurt[peer.ContactElement(target)];
        var attack=_contactAir[AttackState].Attack[element-1];
        bool Reaches(uint stop)
        {
            uint x=Translate(stop,a.Facing,forward.VelocityAfterX);
            x=Translate(x,a.Facing,back.LocalDisplacementX,BackSpan);
            x=Translate(x,a.Facing,forward.LocalDisplacementX);
            var source=a with{PositionX=x};
            foreach(var strike in attack)
            foreach(var box in hurt)
            {
                var overlap=Overlap(strike,source,box,target);
                if(overlap.X>=0 && overlap.Y>=0)return true;
            }
            return false;
        }

        // The measured domain consists of first reach and up to two
        // immediately shorter walks. Never search past the CMD expiry gap.
        int limit=BackStart-_cast!.Window-2;
        uint walk=origin.OwnerX;
        for(int held=1;held<=limit;held++)
        {
            walk=Translate(walk,a.Facing,forward.LocalDisplacementX);
            if(Reaches(walk))return held;
        }
        throw new ArgumentException("Unproved first contact envelope.");
    }

    private static uint Translate(uint x,int facing,uint step,int count=1)
    {
        uint displacement=facing==1?step:SourceFloat32.Negate(step);
        for(int i=0;i<count;i++)x=SourceFloat32.Add(x,displacement);
        return x;
    }

    // Follow the paid first actor even when its object slot is now reused.
    // The no-push first launch starts at the actual contact origin.
    private void CheckFirstEpoch(SourcePublicCast cast,SourceActualNeutralFrame a,SourceActualNeutralFrame b,
        SourceWhiffRecast history,int recovered,int frame)
    {
        var chain=cast.Chain!;
        var old=chain.Earlier;
        var live=cast.Recovery!;
        var paid=old?.Payment??cast.Contact;
        var cursor=old==null?live.Cursor:chain.PreviousCursor;
        int retired=old?.RetiredFrame??live.RetiredFrame;
        int frozen=old?.Frozen??chain.Frozen;
        var proof=_cast!.Proof(a.Facing);
        if(frame==recovered+1 && (a.PositionX!=proof.Origin.OwnerX || b.PositionX!=proof.Origin.PeerX ||
                a.State!=0 || b.State!=0 || a.VelocityX!=0 || b.VelocityX!=0 ||
                a.Power!=cast.StartPower-1000 || b.Power!=paid?.GivePower) ||
           history.Approach!=null && history.Approach!=proof.Origin || cursor==null ||
           (cursor with{ThrowImmune=proof.Rise.ThrowImmune,AllImmune=proof.Rise.AllImmune})!=proof.Rise ||
           paid is not {ActorId:58,Paid:true,Guarded:false,Origin:{} origin} ||
           cursor.Facing!=b.Facing || cursor.OriginX!=origin.ReceiverX || origin.HelperX!=proof.HelperX ||
           paid.Boundary.Frame-(old?.Born??chain.Born)!=proof.HelperAge ||
           (old?.FallTime??live.FallTime)!=proof.Falling+paid.Shake ||
           retired<=paid.Boundary.Frame+1 || retired>=recovered ||
           recovered-paid.Boundary.Frame!=paid.Shake+frozen+cursor.ActiveTicks ||
           old==null && (!cast.Released || cast.Helper!=null))
            throw new ArgumentException("Unrelated first launch or missing retirement.");
    }

    private static void CheckFirstMotion(SourceActualNeutralFrame a,SourceActualNeutralFrame b,
        SourceWhiffRecast s,int frame,int recovered,int last)
    {
        int age=frame-1-recovered;
        int held=last-recovered;
        int peerAge=age-PeerStart+1;
        bool turned=s.Turn>=0;
        bool moving=s.Back>=0 || held==age;
        int walkAge=s.Back>=0?frame-s.Back:held;
        int air=s.Back<0 || turned?20:21;
        if(moving ? a.State!=20 || a.Time!=walkAge || a.Animation!=air || a.PreviousState!=0
                  : a.State!=0 || a.PreviousState!=20 || a.Time!=age-held)
            throw new ArgumentException("Lost first approach movement.");
        bool validPeer=turned
            ? peerAge==PeerWalkSpan+1 && b is {State:0,PreviousState:20,Time:1,VelocityX:0}
            : peerAge>0 ? b is {State:20,PreviousState:0,Animation:20} && b.Time==peerAge
                        : b is {State:0,PreviousState:5120} && b.Time==age+1;
        if(!validPeer)throw new ArgumentException("Lost peer motion before first normal.");
    }
}

internal sealed partial class SourceOwnedKnockout
{
    // Link-time displacement proof only. Use the same public fall runner
    // as the receiver, without publishing a state, RNG draw or request.
    internal (uint X,int Falling,SourceLiveRecoveryFrame Cursor) FirstRise(SourceActualNeutralFrame peer)
    {
        if(!_publicFall || _release is not {} release)
            throw new ArgumentException("Missing public release.");
        var m=LiveEntry(peer with{State=release.State,PreviousState=release.Previous,Time=0,
            Animation=release.Animation,AirTime=release.AirTime,VelocityX=release.VelocityX});
        int falling=0;
        while(m.State!=0)
        {
            if(m.Age>=600)throw new ArgumentException("Unproved living return.");
            m.Advance(0,null);
            if(m.State is not (5120 or 0))falling++;
        }
        return (m.Apply(peer).PositionX,falling,m.LiveCursor);
    }
}
