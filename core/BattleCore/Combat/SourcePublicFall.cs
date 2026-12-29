using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

internal sealed partial class SourceOwnedKnockout
{
    internal int ReceiverFront {get;}
    internal int ReceiverAirFront {get;}
    internal static SourceOwnedKnockout ReadPublicFall(byte[] product)
    {
        ArgumentNullException.ThrowIfNull(product);
        if(Convert.ToHexString(SHA256.HashData(product))!="A1A85DFE92009D03AB642B8CD35BBE7FC328FD91172BA4EA6D648EDA24C936B8")
            throw new ArgumentException("Unverified public airborne receiver.");
        using var doc=JsonDocument.Parse(product);
        return new(doc.RootElement,peer:true,publicFall:true);
    }
}

public sealed partial class SourceActualNeutralProgram
{
    private SourceOwnedKnockout? _castFall;
    internal bool HasCastRecovery=>_castFall!=null;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseParentCastRecovery(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,int startPower)
    {
        var (a,b)=ParseParentCast(pair,subject,peer,cast,startPower);
        var program=SourceOwnedKnockout.ReadPublicFall(recovery);
        if(program.AttackerArchiveSha256!=a._archiveSha256 || program.ArchiveSha256!=b._archiveSha256 ||
           program.ReceiverFront!=b.SourceFront)
            throw new ArgumentException("Unexpected attacker or recovery library owner.");
        a._castFall=b._castFall=program;
        return (a,b);
    }

    // After 5120 the receiver owns the ordinary 0/20 and 200 bodies again.
    // Limit this extension to one forward walk and an isolated whiff. An
    // attempted second contact must go through a future shared ledger.
    private HashSet<string> SampleAfterRise(ref SourcePublicCast data,InputBits key,int frame,int facing)
    {
        var history=data.Recovery!;
        if(history.ReturnFrame<0)
        {
            if(key!=0)throw new ArgumentException("Unproved receiver input before get-up.");
            return [];
        }
        var last=history.Cursor!;
        history=history with{Cursor=last with{AllImmune=Math.Max(0,last.AllImmune-1),
            ThrowImmune=Math.Max(0,last.ThrowImmune-1)}};
        HashSet<string> commands=[];
        if(key==(facing==1?InputBits.Right:InputBits.Left) && history.Punch<0 &&
           (history.WalkStart<0 || frame==history.LastWalk+1 && frame-history.WalkStart<12))
        {
            history=history with{WalkStart=history.WalkStart<0?frame:history.WalkStart,LastWalk=frame};
            commands.Add("holdfwd");
        }
        else if(key==InputBits.LightPunch && history.Punch<0 && history.LastWalk>=0 &&
            frame-history.LastWalk>QuietFrames)
        {
            history=history with{Punch=frame};
            commands.UnionWith([AttackEdge,AttackHold]);
        }
        else if(key!=0)throw new ArgumentException("Unproved post-recovery command.");
        data=data with{Recovery=history};
        return commands;
    }

    private sealed partial class CastPass
    {
        internal bool IsFalling(SourceActualNeutralFrame f)=>Data.Recovery!=null &&
            f.Owner==SourceMixedOpening.SecondRoot && f.State is 5030 or 5035 or 5050 or 5100 or 5101 or 5110 or 5120;

        private object? ResolveFall(SourceOwnedKnockout program,string key,SourceActualNeutralFrame f,
            SourceActualNeutralFrame enemy)
        {
            var live=Data.Recovery!;
            if(IsFalling(f))
            {
                if(key=="statetype")return f.State<5100?"A":"L";
                if(key=="movetype")return f.State==5120?"I":"H";
                if(key=="ctrl")return 0f;
                if(key=="pos y")return F(live.Cursor!.PositionY);
                if(key=="p2bodydist y")return -F(live.Cursor!.PositionY);
            }
            if(f.Owner==SourceMixedOpening.SecondRoot && key=="animtime" && f.Animation>=5030)
                return (float)program.AnimTime(f.Animation,f.AirTime);
            if(IsFalling(enemy))
            {
                if(key=="p2statetype")return enemy.State<5100?"A":"L";
                if(key=="p2movetype")return enemy.State==5120?"I":"H";
                // MUGEN compatibility uses rdDistY, not the gap between size boxes.
                if(key=="p2bodydist y")return F(live.Cursor!.PositionY);
            }
            return null;
        }

        private void AdvanceFall(SourceOwnedKnockout program,ref SourceActualNeutralFrame f,int player,int frame,
            List<SourceActualRequest> requests)
        {
            var prior=Data.Recovery!;
            var hit=Data.Contact!;
            if(f.State==5000)
            {
                if(!hit.Paid || hit.Shake!=f.Time || prior.Cursor!=null || Bits(hit.VelocityX)!=program.LaunchX ||
                   Bits(hit.VelocityY)!=program.LaunchY || hit.HitTime!=12 || f.Animation!=5030)
                    throw new ArgumentException("Invalid airborne release receipt.");
                // The final shaking action still requests feedback and restarts
                // its AIR. Only the successor receives motion and an AIR tick.
                requests.Add(new(player,5000,508,"aux"){Aux=new("forcefeedback",508,15,140,0,0)});
                f=f with{State=5030,PreviousState=f.State,Time=0,AirTime=0};
            }
            var cursor=program.AdvanceLive(ref f,prior.Cursor,player,requests,Data.Chain?.PreviousCursor?.GroundSpeed??0);
            Data=Data with{
                Contact=hit with{HitTime=Math.Max(-1,hit.HitTime-1)},
                Recovery=prior with{Cursor=cursor,ReturnFrame=f.State==0?frame:-1,
                    FallTime=prior.FallTime+(f.State is 5120 or 0?0:1)}};
        }
    }
}
