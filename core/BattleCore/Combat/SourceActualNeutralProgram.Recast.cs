using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasRecast=>_recastGuard!=null;
    private SourceCommonGuardContactProgram? _recastGuard;

    /// <summary>Explicit two-stock start. Both presses must independently pass
    /// the compiled command and -1 controller. No stock is awarded on reuse.</summary>
    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseRecastSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] product)
    {
        if(Convert.ToHexString(SHA256.HashData(product))!=
           "598A740DA77BEDD2E493935B8888E81463CBC570F0F64D70634627990BC69422")
            throw new ArgumentException("Unverified repeat-cast product.");
        var (a,b)=ParseContinuousSession(pair,subject,peer,cast,recovery,session,commands);
        using var doc=JsonDocument.Parse(product);
        using var combat=JsonDocument.Parse(session);
        var d=doc.RootElement;
        var source=combat.RootElement;
        if(d.GetProperty("owner").GetProperty("archiveSha256").GetString()!=a._archiveSha256 ||
           d.GetProperty("receiver").GetString()!=b._archiveSha256 || a._quietPowerLimit<2000)
            throw new ArgumentException("Wrong helper or receiver owner.");
        a._recastGuard=b._recastGuard=SourceCommonGuardContactProgram.Parse(JsonSerializer.SerializeToElement(new{
            format=1,charSha256=source.GetProperty("engine").GetProperty("src/char.go"),
            guardHit=source.GetProperty("roots")[1].GetProperty("guardHit"),receipt=d.GetProperty("receipt"),
            dependencyClosed=false,finalLinked=false}));
        a._cast!.Air.Add(d.GetProperty("animation").GetInt32(),d.GetProperty("durations").Deserialize<int[]>()!);
        a.CastPower=b.CastPower=2000;
        return (a,b);
    }

    // Authentication of both roots alone does not prove a legal receipt.
    // Re-evaluate the source animation element, box pair and HitDef fingerprint
    // even after the object has gone away and the slot has been reused.
    internal void ValidateRecast(SourceActualNeutralProgram second,SourcePublicCast cast,
        SourceActualNeutralHostState leftHost,SourceActualNeutralHostState rightHost)
    {
        var left=leftHost.Root;
        var right=rightHost.Root;
        var owner=HasQuietSource?this:second;
        var peer=HasQuietSource?second:this;
        var a=HasQuietSource?left:right;
        var b=HasQuietSource?right:left;
        var body=owner._cast!;
        var chain=cast.Chain!;
        if(chain.Interlude is {} history)
            owner.ValidateInterlude(peer,cast,history,a,b,leftHost.Frame);
        if(chain.Sequence?.Neutral is {} motion)
        {
            var pass=new LaunchPass(peer._launch!,peer,owner,a.CompletedLaunch!,motion.Clock.Frame+1,new ActualRunTrace());
            pass.CheckMotion(motion,b,a);
            if(owner.HasThirdScan)owner.CheckFollowUp(peer,chain.Sequence,motion,a,b,
                HasQuietSource?leftHost:rightHost);
        }
        var air=body.Air[2020];
        int duration=air.Sum();
        void Validate(SourceCastReceipt pay,int born)
        {
            var c=pay.Boundary;
            var origin=pay.Origin!;
            int age=c.Frame-born;
            if(age<0 || age>=duration || !float.IsFinite(F(origin.HelperX)) ||
               !float.IsFinite(F(origin.ReceiverX)) || Math.Abs(F(origin.HelperX))>600 ||
               Math.Abs(F(origin.ReceiverX))>600 ||
               (pay.Guarded?origin.HurtAir is not (120 or 130):origin.HurtAir!=0))
                throw new ArgumentException("Corrupt helper contact origin.");
            int element=0;
            while(age>=air[element])age-=air[element++];
            var hurt=peer._contactAir[origin.HurtAir].Hurt;
            var attack=body.Boxes[element];
            if(c.AttackElement!=element+1 || c.HurtElement<1 || c.HurtElement>hurt.Length ||
               (uint)c.AttackBox>=(uint)attack.Length || (uint)c.HurtBox>=(uint)hurt[c.HurtElement-1].Length)
                throw new ArgumentException("Unknown helper collision frame.");
            var overlap=Overlap(attack[c.AttackBox],a with{PositionX=origin.HelperX},
                hurt[c.HurtElement-1][c.HurtBox],b with{PositionX=origin.ReceiverX});
            var site=body.States[2020].GetProperty("controllers").EnumerateArray()
                .Single(x=>x.GetProperty("kind").GetString()=="hitdef");
            string digest=Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(
                site.GetProperty("effect").GetRawText())));
            if(c.OverlapX!=overlap.X || c.OverlapY!=overlap.Y ||
               c.SourceSite!=site.GetProperty("line").GetInt32() || c.HitDefPayloadSha256!=digest)
                throw new ArgumentException("Stale helper geometry or attack.");
        }
        if(chain.Earlier is {} old)
        {
            if(old.RetiredFrame-old.Born!=duration+old.Frozen)
                throw new ArgumentException("Invalid archived helper lifetime.");
            Validate(old.Payment,old.Born);
        }
        if(cast.Recovery!.RetiredFrame>=0 && cast.Recovery.RetiredFrame-chain.Born!=duration+chain.Frozen)
            throw new ArgumentException("Invalid child exit.");
        if(cast.Contact is {} payment)Validate(payment,chain.Born);
        if(cast.Helper is {Time:<=21} h)
        {
            if(F(h.X)!=F(BoundX(body,h.State,a)))
                throw new ArgumentException("Helper lost parent binding.");
        }
    }

    private sealed partial class CastPass
    {
        internal SourceCommonGuardContactProgram? GuardImpact;
        internal int Distance,ReceiverLife;

        // Neutral walking and the command prefix share the same physical F.
        // Only the following B turns an isolated forward edge into a candidate.
        internal (HashSet<string>,HashSet<string>) SampleChain(InputBits key,InputBits other,
            SourceActualNeutralFrame a,ref SourceActualNeutralFrame b)
        {
            var chain=Data.Chain!;
            var recovery=Data.Recovery!;
            var forward=a.Facing>0?InputBits.Right:InputBits.Left;
            var back=a.Facing>0?InputBits.Left:InputBits.Right;
            if(chain.Earlier==null && recovery.ReturnFrame>=0)
            {
                var cursor=recovery.Cursor!;
                recovery=recovery with{Cursor=cursor with{ThrowImmune=Math.Max(0,cursor.ThrowImmune-1),
                    AllImmune=Math.Max(0,cursor.AllImmune-1)}};
                Data=Data with{Recovery=recovery};
                if(chain.Interlude is {} history)
                    return SampleInterlude(history,key,other,a,b);
                if(Data.StartPower<2000 && (key==back || chain.Attempt!=null))
                    return SampleRetry(key,other,a,b);
                if(key==back)
                {
                    if(other!=0 || chain.Forward!=tick-1 || b.State!=0 || a.State!=20 || a.Time!=1 ||
                       Data.Helper!=null || Data.Effects!=null || Data.Contact is not {Paid:true} ||
                       recovery.RetiredFrame<0 || recovery.ReturnFrame>=chain.Forward ||
                       cursor.AllImmune!=0 || cursor.ThrowImmune!=0 || a.Power<=0 ||
                       Data.Pause!=0 || Data.Tint!=0 || Data.Protected!=0 || Data.MoveTime!=0)
                        throw new ArgumentException("Previous cast is not retired.");
                    // The queue owns the ID cursor. Keep the old payment while
                    // replacing only the spent recognizer and its local clocks.
                    Data=new(Data.StartPower,FirstForward:chain.Forward,Buffer:Data.Buffer){
                        Chain=chain with{Earlier=chain.Ledger(Data),Born=-1,Frozen=0,PreviousCursor=cursor},
                        Recovery=new(),ContinueSession=true,Continuous=true};
                }
                else
                {
                    if(key!=0 && key!=forward || other!=0 && other!=back ||
                       key!=0 && tick-chain.Forward<=body.Tap+1 && a.State!=20 ||
                       other!=0 && tick-chain.PeerForward<=body.Tap+1 && b.State!=20)
                        throw new ArgumentException("Unproved walk between casts.");
                    Data=Data with{Chain=chain with{Forward=key!=0?tick:chain.Forward,
                        PeerForward=other!=0?tick:chain.PeerForward}};
                    return (key!=0?["holdfwd"]:[],other!=0?["holdfwd"]:[]);
                }
            }
            if(chain is {Earlier:not null,Interlude:not null} && (key!=0 || other!=0))
                throw new ArgumentException("Unproved input during second cast.");
            if(key!=0 && (Data.Turn<0 && tick-Data.FirstForward>13 && Data.FirstForward>=0 ||
                Data.Press>=0))throw new ArgumentException("Unproved repeat duration.");
            var commands=Sample(key,a.Facing);
            if(other==0 && b.Block==null)return (commands,[]);
            bool held=other==forward;
            if(chain.Earlier==null || !held && other!=0 || b.Hit!=null ||
               b.Block==null && (!chain.InGuardDistance || Data.Helper is not {Time:1} h || b.State!=0 || Data.Contact!=null ||
                  Math.Abs(F(h.X)-F(b.PositionX))>=Distance || Data.Pause>0))
                throw new ArgumentException("Unproved helper guard entry.");
            if(b.Block==null)
                b=b with{State=120,PreviousState=0,Time=0,
                    Block=new(tick,b.PositionX,GuardPose!.Enter(false,true))};
            else
            {
                if(!held && b.Block.Contact==null || held && (b.Block.Released || b.State==140))
                    throw new ArgumentException("Interrupted helper guard.");
                b=b with{Block=b.Block with{Released=!held}};
            }
            return (commands,held?["holdback"]:[]);
        }

        internal SourceCommonGuardProgram? GuardPose;

        internal void PublishGuard(ref SourceActualNeutralFrame receiver,int player)
        {
            if(Data.Contact is {Guarded:true,Paid:false} hit)
            {
                if(hit.Boundary.Frame!=tick-1 || receiver.Block?.Impact==null)
                    throw new ArgumentException("Stale helper chip.");
                receiver=receiver with{Power=receiver.Power+hit.GivePower};
                Data=Data with{Contact=hit with{Paid=true}};
                trace.payments.Add(new("damage",player,hit.Damage));
                trace.payments.Add(new("receive",player,hit.GivePower));
            }
            if(receiver.Block is {ReturnFrame:>=0})
            {
                Data=Data with{Chain=Data.Chain! with{GuardReturn=tick}};
                receiver=receiver with{Block=null};
            }
        }

        internal void Complete(SourceActualNeutralFrame a,SourceActualNeutralFrame b)
        {
            // Both the attacking parent and any live child publish proximity.
            bool InRange(uint x)
            {
                float distance=(F(b.PositionX)-F(x))*a.Facing;
                return distance>0 && distance<Distance;
            }
            if(Data.Chain is {Funding:{} funding,Interlude:{} prefix} active && funding.Normal==tick)
            {
                if(a.State!=200 || a.Time!=1 || a.Attack is not {HitDefActive:true} entry ||
                   entry.EntryFrame!=tick || b.State!=0 || a.Power!=Data.StartPower-1000 ||
                   trace.requests.Count(r=>r.Seat==seat && r.Kind=="start" && r.State==a.State)!=1)
                    throw new ArgumentException("Unproved first normal before recast.");
                Data=Data with{Chain=active with{Ready=tick,Interlude=prefix with{Attack=entry}}};
            }
            if(Data.Chain?.Interlude is {Miss:>=0,Return:<0} history)
            {
                if(a.State==200 && a.Attack is {} attack && attack.EntryFrame==history.Miss)
                    history=history with{Attack=attack};
                else if(a.State==0 && a.PreviousState==200 && a.Time==1 && a.Attack==null &&
                        history.Attack is {HitDefActive:true})
                    history=history with{Return=tick};
                else throw new ArgumentException("Interrupted miss.");
                Data=Data with{Chain=Data.Chain with{Interlude=history}};
            }
            bool threat=(a.State==2010 || Data.Chain?.Interlude!=null && a.State==200) && InRange(a.PositionX) || Data.Helper is {} h && InRange(h.X);
            Data=Data with{Chain=Data.Chain! with{InGuardDistance=threat}};
            if(Data.Chain.Attempt is {Press:>=0})
            {
                CommitRetry(a,b);
                return;
            }
            if(Data.Chain is not {Earlier:not null} chain || Data.Helper!=null ||
               Data.Recovery is not {RetiredFrame:>=0} recovery || Data.Effects!=null ||
               a.State!=0 || b.State!=0 || Data.Pause!=0 || Data.Tint!=0 || Data.Protected!=0)return;
            if(Data.Contact is {Guarded:false} && recovery.ReturnFrame!=tick ||
               Data.Contact is {Guarded:true} && chain.GuardReturn<0)
                throw new ArgumentException("Unsupported return order.");
            Data=Data with{Chain=chain with{Ready=tick}};
        }
    }
}
