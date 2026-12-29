using NewKOF.BattleCore.State;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasInterruptReaction {get;private set;}

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseInterruptedReactionSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept,byte[] reaction)
    {
        var (a,b)=ParseRecoveryOverlapSession(pair,subject,peer,cast,recovery,session,commands,recast,close,
            release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept);
        // Owner-bound source product, independent of the observation logs.
        if(Convert.ToHexString(SHA256.HashData(reaction))!="5614782B63E7BB378EA5263FD79FFF4AF39AB4BE4C10700E858894DF1D9E3D88")
            throw new ArgumentException("Unverified reaction geometry.");
        using var source=JsonDocument.Parse(peer);
        using var doc=JsonDocument.Parse(reaction);
        var root=doc.RootElement;
        if(root.GetProperty("owner").GetString()!=source.RootElement.GetProperty("archiveSha256").GetString() ||
           root.GetProperty("air").GetString()!=source.RootElement.GetProperty("airSha256").GetString())
            throw new ArgumentException("Foreign reaction owner.");
        var clocks=source.RootElement.GetProperty("normalAttack").GetProperty("settlement").GetProperty("groundHit")
            .GetProperty("program").GetProperty("animations").EnumerateArray().ToDictionary(e=>e.GetProperty("action").GetInt32());
        foreach(var track in root.GetProperty("tracks").EnumerateArray())
        {
            int id=track.GetProperty("action").GetInt32();
            var times=track.GetProperty("durations").Deserialize<int[]>()!;
            var hurt=track.GetProperty("hurt").Deserialize<int[][][]>()!.Select(row=>row.Select(v=>
                new LocalBox(v[0],v[1],v[2],v[3])).ToArray()).ToArray();
            if(!times.SequenceEqual(clocks[id].GetProperty("durations").Deserialize<int[]>()!) ||
               times.Length!=hurt.Length || hurt.Any(x=>x.Length==0) ||
               track.GetProperty("attack").EnumerateArray().Any(x=>x.GetArrayLength()!=0))
                throw new ArgumentException("Unlinked receiver animation.");
            var body=new ContactAir(times,times.Select(_=>Array.Empty<LocalBox>()).ToArray(),hurt);
            b._contactAir.Add(id,body);
            b._closeVariant!._contactAir.Add(id,body);
        }
        a.HasInterruptReaction=b.HasInterruptReaction=
            a._closeVariant!.HasInterruptReaction=b._closeVariant!.HasInterruptReaction=true;
        return (a,b);
    }

    private static bool ValidImpactAir(SourceActualNeutralProgram receiver,SourceActualHitOrigin origin)=>
        origin.RehitFrom!=null
            ?receiver.HasInterruptReaction && !receiver.HasQuietSource && origin.IdleAirTime==0 &&
             !origin.Interrupted && !origin.Mutual
            :origin.IdleAirTime>=1 && origin.IdleAirTime<=receiver.Duration(0);

    // The old body has already run in the receiver's slot. Its last active
    // tick supplies Clsn2, draw phase and local velocity even at the clamp.
    private static bool CanStrikeReaction(SourceActualNeutralProgram receiver,SourceActualNeutralFrame target,int frame)=>
        receiver.HasInterruptReaction && !receiver.HasQuietSource && target.State==5001 &&
        target.Hit is {Paid:true,Clock:{Shake:0,Reaction:{State:5001,TerminalRequested:false} pose}} old &&
        old.Boundary.Defender==Seat(target) && old.Boundary.Frame+old.Clock.ActiveTicks==frame &&
        F(target.PositionX)==-target.Facing*Screen && target.Animation==pose.Animation &&
        target.Time==pose.Time && target.AirTime==pose.ControlTick && target.VelocityX==pose.VelocityX &&
        target.Animation is 5000 or 5005;

    private static SourceActualNeutralFrame InterruptedPose(SourceActualNeutralProgram receiver,
        SourceActualNeutralFrame target,int id,int frame)
    {
        var old=target.Session?.FirstOrDefault(h=>h.Boundary.Frame==id)
            ??throw new ArgumentException("Missing reaction predecessor.");
        var pose=old.Clock.Reaction;
        var result=target with{State=pose.State,PreviousState=5000,Time=pose.Time,Animation=pose.Animation,
            AirTime=pose.ControlTick,VelocityX=pose.VelocityX,Attack=null,Hit=old};
        if(!CanStrikeReaction(receiver,result,frame))throw new ArgumentException("Invalid interrupted pose.");
        return result;
    }

    private static SourceActualNeutralStep InterruptReaction(SourceActualNeutralProgram first,
        SourceActualNeutralProgram second,SourceActualNeutralPair pair,SourceActualNeutralFrame a,
        SourceActualNeutralFrame d,SourceRandomFrame random,ActualRunTrace trace)
    {
        bool left=first.HasQuietSource;
        if(!CanStrikeReaction(left?second:first,d,pair.Frame) || d.Hit is not {} prior)
            throw new ArgumentException("Unproved reaction overlap.");
        var ledger=(a.Session??[]).Append(prior).ToArray();
        a=a with{Session=ledger};
        d=d with{Session=ledger};
        var step=FinishMixed(first,second,pair,left?a:d,left?d:a,random,trace,true,true,true,true,null);
        if((left?step.After.P2:step.After.P1).Hit?.Origin?.RehitFrom!=prior.Boundary.Frame)
            throw new ArgumentException("Unproved active miss during recovery.");
        return step;
    }
}
