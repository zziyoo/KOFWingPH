using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    // Each variant carries its own incoming receipt on the opposite root.
    // Never mutate the shared simulation when restoring across the selection.
    private SourceActualNeutralProgram? _closeVariant;
    private int _frontSum;
    internal bool HasClose=>_closeVariant!=null;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseCloseRetrySession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,int initialPower)
    {
        if(initialPower is not (1000 or 1999) || Convert.ToHexString(SHA256.HashData(close))!=
           "80DC4BE0A52A67EC493B5948F96350FD9B84E1A6EFF4748F34723F03361DC394")
            throw new ArgumentException("Unverified mixed normal selection.");
        var (a,b)=ParseRetrySession(pair,subject,peer,cast,recovery,session,commands,recast,initialPower);
        using var doc=JsonDocument.Parse(close);
        using var raw=JsonDocument.Parse(pair);
        using var peerDoc=JsonDocument.Parse(peer);
        var d=doc.RootElement;
        var near=Parse(d.GetProperty("normalSet"))._profiles![205];
        var receiver=Parse(peerDoc.RootElement);
        var cue=d.GetProperty("cue");
        var roots=raw.RootElement.GetProperty("roots");
        if(near._hitSite!=cue.GetProperty("line").GetInt32() || near.AttackState!=cue.GetProperty("state").GetInt32() ||
           d.GetProperty("weight").GetInt32()!=100 || d.GetProperty("pushFactor").GetInt32()!=1)
            throw new ArgumentException("Unverified mixed impact or weight.");
        void Bind(SourceActualNeutralProgram far,SourceActualNeutralProgram variant,int i)
        {
            if(far._archiveSha256!=variant._archiveSha256)
                throw new ArgumentException("Unrelated close attack source.");
            variant._profiles=null;
            variant._owner=far.Owner;
            variant._publicEntry=i==0?new SourceMixedOpening(roots[0],true,
                roots[1].GetProperty("host").GetProperty("name").GetString(),1,far.Owner,cue):far._publicEntry;
            variant.CastPower=far.CastPower;
            variant._cast=far._cast;
            variant._castFall=far._castFall;
            variant._recastGuard=far._recastGuard;
            variant.HasCastSession=far.HasCastSession;
            variant.HasContinuous=far.HasContinuous;
            variant._horizontalX=far._horizontalX;
            variant._strikePriority=far._strikePriority;
            variant._standingGuard=new(variant,d.GetProperty("roots")[i],d.GetProperty("engine"));
            far._frontSum=variant._frontSum=a.SourceFront+b.SourceFront;
            far._closeVariant=variant._closeVariant=variant;
        }
        Bind(a,near,0);
        Bind(b,receiver,1);
        return (a,b);
    }

    private int StandingDistance(float gap,int enemyFront)=>(int)(gap-SourceFront-enemyFront);

    // Select the verified body library before the -1 pass. The actual transfer
    // must still fire, identify this body, consume X and activate its HitDef.
    internal static void SelectClose(ref SourceActualNeutralProgram left,ref SourceActualNeutralProgram right,
        SourcePublicCast cast,SourceActualNeutralFrame l,SourceActualNeutralFrame r,FrameInput keys)
    {
        var chain=cast.Chain!;
        var selection=chain.Close!;
        bool first=left.HasQuietSource;
        var owner=first?left:right;
        var a=first?l:r;
        var b=first?r:l;
        if(owner.HasReselect && chain.Ready>=0)
        {
            SelectNext(ref left,ref right,l,r,chain.Sequence!,keys);
            return;
        }
        if(!owner.HasReselect && keys.Frame>=600)throw new ArgumentException("Unverified close session length.");
        if(selection.Push is {} push)
        {
            var x=l with{PositionX=push.Left};
            var y=r with{PositionX=push.Right};
            if(ResolvePush(left,right,ref x,ref y)!=push || x.PositionX!=l.PositionX || y.PositionX!=r.PositionX)
                throw new ArgumentException("Stale body push.");
        }
        bool selecting=chain.Attempt is {Turn:>=0,Press:<0};
        if(!selecting && chain.Ready<0)return;
        float dx=selecting?F(r.PositionX)-F(l.PositionX):
            (F(selection.PeerX)-F(selection.OwnerX))*a.Facing;
        var receiver=first?right:left;
        bool near=owner.StandingDistance(dx,receiver.SourceFront)<owner._closeVariant!._quietNearThreshold;
        if(!float.IsFinite(dx) || dx<owner._frontSum || dx>600 ||
           !selecting && selection.Selected!=(near?205:200))
            throw new ArgumentException("Unverified body distance receipt.");
        if(near)
        {
            left=left._closeVariant!;
            right=right._closeVariant!;
        }
        if(selecting)return;
        // This phase permits no more walking. After knockback, use the
        // immutable pre-displacement origins, including retired receipts.
        var struck=(b.Hit??LastOrdinaryHit(b))?.Origin;
        var blocked=b.Block??b.Exchanges?.Guard;
        var answer=(a.Hit??LastOrdinaryHit(a))?.Origin;
        uint originA=struck?.AttackerX??answer?.ReceiverX??a.PositionX;
        uint originB=struck?.ReceiverX??blocked?.OriginX??b.PositionX;
        if(selection.OwnerX!=originA || selection.PeerX!=originB ||
           a.Attack!=null && a.Attack.EntryFrame!=chain.Ready)
            throw new ArgumentException("Displaced selection origin.");
        var subject=first?keys.Player1:keys.Player2;
        var peer=first?keys.Player2:keys.Player1;
        var back=b.Facing>0?InputBits.Left:InputBits.Right;
        if(subject!=0 || peer!=0 && !(peer==back && (a.Attack!=null || b.Block!=null)) &&
           !(peer==InputBits.LightPunch && a.State==0 && b.State==0 && b.Block==null &&
             a.Hit==null && b.Hit==null && answer==null))
            throw new ArgumentException("Unproved close follow-up.");
    }

    private static SourceBodyPush? ResolvePush(SourceActualNeutralProgram left,SourceActualNeutralProgram right,
        ref SourceActualNeutralFrame l,ref SourceActualNeutralFrame r,SourceWallWalk? wall=null)
    {
        // Native order is smaller actor ID first. Round each world-space
        // edge before subtraction. Only grounded, equal-weight roots here.
        float x=F(l.PositionX),y=F(r.PositionX);
        float overlap=(x+left.SourceFront)-(y-right.SourceFront);
        if(overlap<=0)return null;
        var a=l;
        var b=r;
        if(a.Facing!=1 || b.Facing!=-1 || x>=y || a.State is not (0 or 20) || b.State is not (0 or 20) ||
           !left._contactAir[a.Animation].Hurt[left.ContactElement(a)].Any(u=>
               right._contactAir[b.Animation].Hurt[right.ContactElement(b)].Any(v=>{
                   var o=Overlap(u,a,v,b);
                   return o.X>=0 && o.Y>=0;
               })))
            throw new ArgumentException("Unproved push geometry.");
        float delta=overlap*0.5f;
        if(wall!=null)return PushAtScreen(a,b,ref l,ref r,x,y,overlap,delta,wall.PeerStop.HasValue);
        l=l with{PositionX=Bits(x-delta)};
        r=r with{PositionX=Bits(y+delta)};
        return new(a.PositionX,b.PositionX,Bits(overlap));
    }

    private void PushBeforeStrike(SourceActualNeutralProgram peer,ref SourceActualNeutralFrame a,
        ref SourceActualNeutralFrame b,ref SourcePublicCast data)
    {
        if(data.Chain?.Close is not {} close || data.Recovery!.ReturnFrame<0)return;
        var push=a.Facing==1?ResolvePush(this,peer,ref a,ref b):ResolvePush(peer,this,ref b,ref a);
        data=data with{Chain=data.Chain with{Close=close with{Push=push}}};
    }
}
