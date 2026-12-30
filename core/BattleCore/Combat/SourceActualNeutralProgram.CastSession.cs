using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Retired object payment before the first ordinary attack. The receipt
/// reserves one slot in the mixed ledger without creating a live target.</summary>
public sealed record SourceHelperEpoch(SourceCastReceipt Payment,int PaidFrame,int RetiredFrame,int ReturnFrame,int FallTime)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceHelperEpoch? Earlier {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ActorId {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Born {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Frozen {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int OwnerPower {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceActualHit? FundingHit {get;init;}
}

/// <summary>Root-only contact flags at the end of globalTick. Target lifetime
/// extends beyond MoveHit, up to the receiver's exit from MoveType H.</summary>
public sealed record SourceContactSignals(int MoveHit,int Countered,bool InGuardDistance,
    int TargetSeat,int TargetedBySeat,int ReceivedHits,int MoveGuarded,bool Guarded,int FallTime);

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasCastSession {get;private set;}
    private int _attackDistance;

    private sealed class StandingGuard
    {
        internal readonly SourceCommonGuardProgram Pose;
        internal readonly SourceCommonGuardContactProgram Impact;
        internal readonly int Spark,Duration,X,Y,Group,Sample;
        internal StandingGuard(SourceActualNeutralProgram actor,JsonElement d,JsonElement engine)
        {
            if(d.GetProperty("owner").GetProperty("archiveSha256").GetString()!=actor._archiveSha256 ||
               d.GetProperty("front").GetInt32()!=actor.SourceFront || d.GetProperty("back").GetInt32()!=actor.SourceBack ||
               d.GetProperty("height").GetInt32() is <1 or >300 ||
               d.GetProperty("attackDistance").GetInt32()!=actor._attackDistance)
                throw new ArgumentException("Foreign standing size proof.");
            actor._sizeDisjoint=true;
            Pose=SourceCommonGuardProgram.Parse(d.GetProperty("guard"));
            Impact=SourceCommonGuardContactProgram.Parse(JsonSerializer.SerializeToElement(new{
                format=1,charSha256=engine.GetProperty("src/char.go"),guardHit=d.GetProperty("guardHit"),
                receipt=d.GetProperty("incoming"),dependencyClosed=false,finalLinked=false}));
            foreach(var row in d.GetProperty("air").EnumerateArray())
            {
                int n=row.GetProperty("action").GetInt32();
                int[] ticks=row.GetProperty("durations").Deserialize<int[]>()!;
                var boxes=row.GetProperty("boxes").EnumerateArray().Select(frame=>frame.EnumerateArray()
                    .Select(b=>new LocalBox(b[0].GetInt32(),b[1].GetInt32(),b[2].GetInt32(),b[3].GetInt32())).ToArray()).ToArray();
                actor._contactAir.Add(n,new(ticks.Select(t=>t==-1?1:t).ToArray(),boxes.Select(_=>Array.Empty<LocalBox>()).ToArray(),boxes));
            }
            var spark=d.GetProperty("spark");
            Spark=spark.GetProperty("animation").GetInt32();
            Duration=spark.GetProperty("durations").Deserialize<int[]>()!.Sum();
            X=spark.GetProperty("offset")[0].GetInt32();
            Y=spark.GetProperty("offset")[1].GetInt32();
            Group=d.GetProperty("sound")[0].GetInt32();
            Sample=d.GetProperty("sound")[1].GetInt32();
        }
    }
    private StandingGuard? _standingGuard;
    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseParentCastSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,byte[] session)
    {
        var (a,b)=ParseParentCastRecovery(pair,subject,peer,cast,recovery,1000);
        ArgumentNullException.ThrowIfNull(session);
        if(Convert.ToHexString(SHA256.HashData(session))!="65EF7BBD51D28BEC78D9D0B71E7C46EBCAFA3B60B71AA2FD18D0D34339D3EFCD")
            throw new ArgumentException("Unverified guard and session source.");
        using var doc=JsonDocument.Parse(session);
        var roots=doc.RootElement.GetProperty("roots");
        var engine=doc.RootElement.GetProperty("engine");
        a._standingGuard=new(a,roots[0],engine);
        b._standingGuard=new(b,roots[1],engine);
        a.HasCastSession=b.HasCastSession=true;
        return (a,b);
    }

    private static int ContactCount(SourceActualNeutralFrame f)=>
        (f.Pursuit?.Run?.Impact==null?0:1)+(f.Pursuit?.Hit==null?0:1)+(f.CompletedLaunch?.Contacts??0)+(f.Session?.Count??0)+(f.PrecedingHelper?.FundingHit==null?0:1)+(f.PrecedingHelper==null?0:f.PrecedingHelper.Earlier==null?1:2)+(f.Exchanges?.Count??0);

    internal static SourceActualNeutralStep PublishSession(SourceActualNeutralProgram first,
        SourceActualNeutralProgram second,SourceActualNeutralStep step,ref SourcePublicCast? cast,SourceWalkRelease? motion=null)
    {
        if(cast is not {AfterRise:true,Recovery:{} recovery})return step;
        var pair=step.After;
        var a=pair.P1;
        var b=pair.P2;
        if(cast.Chain is {} chain && chain.Ready==pair.Frame-1)
        {
            var epoch=chain.Ledger(cast);
            a=a with{PrecedingHelper=epoch};
            b=b with{PrecedingHelper=epoch};
        }
        else if(cast.Chain==null && recovery.ReturnFrame==pair.Frame-1)
        {
            if(cast.Contact is not {Paid:true} hit || cast.Helper!=null || recovery.RetiredFrame<0 ||
                a.State!=0 || b.State!=0 || a.PrecedingHelper!=null || b.PrecedingHelper!=null)
                throw new ArgumentException("Missing terminal helper receipt.");
            var epoch=new SourceHelperEpoch(hit,hit.Boundary.Frame+1,recovery.RetiredFrame,recovery.ReturnFrame,recovery.FallTime);
            a=a with{PrecedingHelper=epoch};
            b=b with{PrecedingHelper=epoch};
        }
        else if(recovery.Cursor is {} last)
        {
            cast=cast with{Recovery=recovery with{Cursor=last with{
                ThrowImmune=Math.Max(0,last.ThrowImmune-1),AllImmune=Math.Max(0,last.AllImmune-1)}}};
        }
        if(first.HasReselect)PublishChoice(first,second,step,ref cast,motion);
        if(first.HasContinuous)RetireExchange(first,second,ref a,ref b,pair.Frame);
        var left=Signals(a,b,first,second);
        var right=Signals(b,a,second,first);
        return step with{After=pair with{P1=a with{Signals=left},P2=b with{Signals=right}}};
    }

    private static SourceContactSignals Signals(SourceActualNeutralFrame f,SourceActualNeutralFrame other,
        SourceActualNeutralProgram self,SourceActualNeutralProgram opponent)
    {
        var air=f.Pursuit?.Hit;
        bool liveAir=air?.Pose.Hurt==true;
        var target=liveAir && air!.Boundary.Attacker==Seat(f) || other.Hit is {Clock.Reaction.TerminalRequested:false};
        var incoming=liveAir && air!.Boundary.Defender==Seat(f) || f.Hit is {Clock.Reaction.TerminalRequested:false};
        int move=target && (f.State==self.AttackState || f.Hit is {Paid:false,Origin.Mutual:true}) && other.Hit is {} hit
            ?1+Math.Max(0,hit.Clock.ActiveTicks-hit.Origin!.InitialFreeze):0;
        if(self.HasRecoveryOverlap && f.Attack is {} current && other.Hit is {} preceding &&
           current.EntryFrame>preceding.Boundary.Frame)move=0;
        if(liveAir && target && f.State==(f.Pursuit!.Choice?.State??self.AttackState))
            move=1+Math.Max(0,f.Time-air!.Boundary.Frame+f.Pursuit!.Press-1);
        // Detection precedes the receiver's ChangeState on the contact tick.
        bool threat=(other.State==100 && other.Pursuit?.Run!=null || other.State==opponent.AttackState || other.State==600 && other.Pursuit?.Hit?.Reply?.Active==true || other.State==201 && other.Pursuit?.Choice?.State==201 || other.Hit is {Paid:false,Origin.Interrupted:true}) &&
                    Math.Abs(F(f.PositionX)-F(other.PositionX))<opponent._attackDistance;
        var epoch=f.PrecedingHelper!;
        bool launched=epoch.Payment.Boundary.Defender==Seat(f);
        var latest=f.Hit??LastOrdinaryHit(f);
        bool struck=latest!=null;
        bool guarded=launched && !struck && epoch.Payment.Guarded || f.Block?.Contact!=null || (f.Exchanges?.LastGuard(Seat(f))??-1)>(latest?.Boundary.Frame??-1);
        // A new contact replaces the live fall clock, including a zero-chip
        // block. The prior paid receipt remains in the chronological ledger.
        int fall=launched && !struck && !guarded?epoch.FallTime:0;
        int count=launched || struck?1:0;
        // A fresh contact increments ghv.hitcount only while the receiver
        // is still in unguarded MoveType H. Retain it after the actual exit.
        if(self.HasInterruptReaction && latest?.Origin?.RehitFrom!=null)
        {
            int index=(f.Session?.Count??0)-(f.Hit==null?2:1);
            for(var link=latest;link.Origin?.RehitFrom is int prior;index--)
            {
                if(index<0 || f.Session![index].Boundary.Frame!=prior ||
                   f.Session[index].Clock.Reaction.TerminalRequested)
                    throw new ArgumentException("Invalid hit-count predecessor.");
                link=f.Session[index];
                count++;
            }
        }
        if(f.CompletedLaunch is {} q && q.Seat!=Seat(f) && q.Latest is {} strike &&
           strike.Boundary.Frame>(latest?.Boundary.Frame??-1))
        {
            count=q.DamageHits;
            guarded=strike.Damage==0;
            fall=q.FallTime;
        }
        if(air!=null && air.Boundary.Defender==Seat(f) && air.Boundary.Frame>(latest?.Boundary.Frame??-1))
        {
            count=1;
            guarded=false;
            fall=0;
        }
        int blocked=other.Block?.Impact is {} guard && f.State==self.AttackState
            ?1+Math.Max(0,guard.ActiveTicks-(self._pause-1)):0;
        int counter=other.Hit?.Origin?.Interrupted==true?move:0;
        if(f.Pursuit?.Run?.Impact is {} contact && contact.Boundary.Frame>(latest?.Boundary.Frame??-1))
        {
            if(contact.Boundary.Attacker==Seat(f))
            {
                target|=contact.Target;
                if(f.State==600)
                {
                    int ticks=1+Math.Max(0,contact.Age-contact.Pause);
                    if(contact.Blocked)blocked=ticks;
                    else
                    {
                        move=ticks;
                        // 100 is attacking. Its controlled successor 101 is idle.
                        if(f.Pursuit.Run.RunInterrupted)counter=ticks;
                    }
                }
                if(contact.Age==0 && !contact.Blocked && f.Pursuit.Run.RunInterrupted)threat=true;
            }
            else
            {
                incoming=contact.Target;
                guarded=contact.Blocked;
                count=1;
                fall=0;
            }
        }
        return new(move,counter,threat,
            target || other.Block?.Impact!=null?Seat(other):-1,
            incoming || f.Block?.Impact!=null?Seat(other):-1,count,blocked,guarded,fall);
    }

    private static void CheckEpoch(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralPair pair)
    {
        var a=pair.P1;
        var b=pair.P2;
        if(first.HasCastSession!=second.HasCastSession || a.Pursuit!=b.Pursuit || a.CompletedLaunch!=b.CompletedLaunch || a.PrecedingHelper!=b.PrecedingHelper ||
           first.HasCastSession!=(a.PrecedingHelper!=null))
            throw new ArgumentException("Unowned helper epoch.");
        if(a.PrecedingHelper is not {} epoch)return;
        if(epoch.Payment is not {Paid:true} || epoch.ReturnFrame>=pair.Frame ||
           a.Signals!=Signals(a,b,first,second) || b.Signals!=Signals(b,a,second,first))
            throw new ArgumentException("Stale helper or contact signal.");
    }

    // Only a first-element startup with no attacking boxes may be interrupted.
    // A trade requires two independent reactions and cannot use this ledger.
    private static bool Startup(SourceActualNeutralProgram program,SourceActualNeutralFrame f)=>
        program.HasCastSession && program.HasQuietSource && f.State==200 && f.Animation==200 &&
        f.Time==1 && f.AirTime==1 && program._contactAir[200].Attack[0].Length==0;

    private static SourceActualNeutralFrame AtImpact(SourceActualNeutralProgram receiver,SourceActualNeutralFrame f,
        SourceActualHitOrigin origin,int frame)
    {
        if(origin.RehitFrom is int id)
            return InterruptedPose(receiver,f with{PositionX=origin.ReceiverX},id,frame);
        int state=origin.Interrupted?200:0;
        var result=f with{State=state,Time=origin.IdleAirTime,Animation=state,AirTime=origin.IdleAirTime,
            PositionX=origin.ReceiverX,Attack=null,Hit=null};
        if(origin.Interrupted && !Startup(receiver,result))throw new ArgumentException("Unverified counter origin.");
        return result;
    }
}
