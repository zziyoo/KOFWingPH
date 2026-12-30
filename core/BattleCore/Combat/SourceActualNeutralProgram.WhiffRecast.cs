using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasWhiffRecast=>_pushBody!=null;
    private ContactAir? _pushBody;
    private int _releasedBirthDelay;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseWhiffRecastSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] product,byte[] bodies)
    {
        var (a,b)=ParseRecastSession(pair,subject,peer,cast,recovery,session,commands,product);
        if(Convert.ToHexString(SHA256.HashData(bodies))!=
           "FFF754206833EE3BBC6F79E50A77322083579DA99896ABAC58F92E419FEEC8D6")
            throw new ArgumentException("Unproved parent push bodies.");
        using var doc=JsonDocument.Parse(bodies);
        ContactAir Read(int index,string owner,int action,int[] durations)
        {
            var row=doc.RootElement.GetProperty("bodies")[index];
            if(row.GetProperty("owner").GetString()!=owner || row.GetProperty("action").GetInt32()!=action ||
               !durations.SequenceEqual(row.GetProperty("durations").Deserialize<int[]>()!))
                throw new ArgumentException("Different owner, action or body clock.");
            return new(durations,[],row.GetProperty("hurt").Deserialize<int[][][]>()!
                .Select(elem=>elem.Select(x=>new LocalBox(x[0],x[1],x[2],x[3])).ToArray()).ToArray());
        }
        var body=a._cast!;
        // A released X takes the first eligible AnimelemTime change and
        // the new body runs in the same slot. This cross-check is for saved
        // histories only. The live controller still owns the allocation.
        JsonElement Site(int state,string kind)=>body.States[state].GetProperty("controllers").EnumerateArray()
            .Single(c=>c.GetProperty("kind").GetString()==kind);
        int transfer=CastBody.Int(Site(2000,"changestate").GetProperty("all")[0]
            .GetProperty("args")[0].GetProperty("args")[0],"value");
        int birth=CastBody.Int(Site(2010,"helper").GetProperty("groups")[0][0]
            .GetProperty("args")[0],"value");
        a._releasedBirthDelay=body.Air[2000].Take(transfer-1).Sum()+body.Air[2010].Take(birth-1).Sum();
        a._pushBody=Read(0,a._archiveSha256,2010,body.Air[2010]);
        b._pushBody=Read(1,b._archiveSha256,body.ShakeAir,[body.ShakeDuration]);
        body.Approaches=[a.BindFirstApproach(b,1),a.BindFirstApproach(b,-1)];
        return (a,b);
    }

    // Replay physical edges, never a future choice. No pause occurs in the
    // interval between the last walk sample and the new command.
    private static bool Recognized(CastBody body,SourceWhiffRecast s,int tick,int facing,int? normal=null)
    {
        int button=normal??s.Miss;
        var forward=facing==1?InputBits.Right:InputBits.Left;
        var back=facing==1?InputBits.Left:InputBits.Right;
        var cmd=SourceReleaseClock.Begin(body.Window,facing,s.LastWalk);
        var taps=SourceDoubleTapClock.Begin(body.Tap,s.LastWalk);
        bool match=false;
        for(int i=s.LastWalk;i<=tick;i++)
        {
            int edge=s.Fresh<0?-1:i-s.Fresh;
            var sample=edge>=0 && edge<=body.Release.Directions?body.Release.Sample(edge,facing):
                i==s.LastWalk || i==s.Turn?forward:i>=s.Back && i<s.Turn?back:
                i==button?InputBits.LightPunch:InputBits.None;
            cmd=cmd.Advance(i,sample,out match);
            if(i==s.LastWalk)continue;
            taps=taps.Advance(i,sample==forward,sample is not InputBits.None && sample!=forward,out var dash);
            if(dash || match && i==button)throw new ArgumentException("Competing earlier command.");
        }
        return match;
    }

    private sealed partial class CastPass
    {
        internal (HashSet<string>,HashSet<string>) SampleInterlude(SourceWhiffRecast s,
            InputBits key,InputBits other,SourceActualNeutralFrame a,SourceActualNeutralFrame b)
        {
            var chain=Data.Chain!;
            var recovery=Data.Recovery!;
            int age=tick-recovery.ReturnFrame;
            var forward=a.Facing==1?InputBits.Right:InputBits.Left;
            var back=a.Facing==1?InputBits.Left:InputBits.Right;
            // Measured walk spans only. Both roots still run their own walk,
            // stand friction and controller programs on every scan.
            if(s.Back<0 && key!=back)
            {
                if(Data.StartPower<2000 && age==1)
                    s=s with{Approach=new(a.PositionX,b.PositionX)};
                bool walk=key==forward;
                int held=chain.Forward<0?0:chain.Forward-recovery.ReturnFrame;
                var range=body.Walks(a.Facing,Data.StartPower,chain.Funding!=null);
                if(key!=(walk?forward:0) || walk && held+1!=age || !range.Supports(held+(walk?1:0),!walk) ||
                   other!=(age>=PeerStart?back:0) || age>=BackStart)
                    throw new ArgumentException("Unproved approach before miss.");
                Data=Data with{Chain=chain with{Interlude=s,Forward=key!=0?tick:chain.Forward,
                    PeerForward=other!=0?tick:chain.PeerForward}};
                return (key!=0?["holdfwd"]:[],other!=0?["holdfwd"]:[]);
            }
            if(s.Back<0)
            {
                if(age!=BackStart || b.Time!=BeforeBack || tick-chain.Forward<=body.Window+1 || a.State!=0 || b.State!=20 ||
                   Data.Helper!=null || Data.Effects!=null || Data.Contact is not {Paid:true} ||
                   recovery.RetiredFrame<0 || recovery.Cursor is not {AllImmune:0,ThrowImmune:0} ||
                   Data.Pause!=0 || Data.Tint!=0 || Data.Protected!=0 || Data.MoveTime!=0)
                    throw new ArgumentException("First command or object still live.");
                s=new(Data.FirstForward,Data.Turn,Data.Press,chain.Forward,tick){Approach=s.Approach};
            }
            if(other!=(tick-s.Back<BackSpan?back:0))throw new ArgumentException("Unproved opponent edge.");
            if(s.Turn<0)
            {
                if(tick-s.Back<BackSpan && key==back)
                {
                    Data=Data with{Chain=chain with{Interlude=s,PeerForward=tick}};
                    return (["holdback"],["holdfwd"]);
                }
                if(tick-s.Back!=BackSpan || key!=forward)throw new ArgumentException("Unproved back duration.");
                Data=Data with{Chain=chain with{Interlude=s with{Turn=tick}}};
                return (["holdfwd"],[]);
            }
            if(s.Miss<0)
            {
                if(key!=InputBits.LightPunch || tick!=s.Turn+1 || a.State!=20 || b.State!=0 ||
                   Recognized(body,s,tick,a.Facing,tick))
                    throw new ArgumentException("Expected a plain X edge.");
                Data=Data with{Chain=chain.Funding is {} funding
                    ?chain with{Funding=funding with{Normal=tick}}
                    :chain with{Interlude=s with{Miss=tick}}};
                return (["x","holdx"],[]);
            }
            if(s.Fresh<0)
            {
                if(key==0 && (s.Return<0 || tick-s.Return<14))return ([],[]);
                if(s.Return<0 || tick-s.Return is <12 or >14 || key!=forward ||
                   a.State!=0 || b.State!=0 || a.Attack!=null)
                    throw new ArgumentException("Incomplete return or unproved retry.");
                s=s with{Fresh=tick};
                Data=Data with{Chain=chain with{Interlude=s}};
                return (["holdfwd"],[]);
            }
            switch(tick-s.Fresh)
            {
                case 1 when key==back:return (["holdback"],[]);
                case 2 when key==forward:return (["holdfwd"],[]);
                case 3 when key==InputBits.LightPunch && a.State==20 && b.State==0 &&
                    Recognized(body,s,tick,a.Facing):
                    if(Data.StartPower<2000)
                    {
                        // Retain the only paid epoch. Supply both commands to
                        // -1 and let CommitRetry verify its actual transfer.
                        Data=Data with{Chain=chain with{Forward=s.Fresh,Attempt=new(a.Power,tick-1,tick)}};
                        return ([body.Command,"x","holdx"],[]);
                    }
                    // Transfer the spent slot, not its clocks. CNS -1 still
                    // selects the actual state and charges its own poweradd.
                    Data=new(Data.StartPower,FirstForward:s.Fresh,Turn:tick-1,Press:tick,Buffer:Data.Buffer){
                        Chain=chain with{Earlier=chain.Ledger(Data),Born=-1,Frozen=0,
                            PreviousCursor=recovery.Cursor,Forward=s.Fresh},
                        Recovery=new(),ContinueSession=true,Continuous=true};
                    return ([body.Command,"x","holdx"],[]);
                default:throw new ArgumentException("Unproved command after missed X.");
            }
        }
    }

    private void ValidateInterlude(SourceActualNeutralProgram peer,SourcePublicCast cast,SourceWhiffRecast s,
        SourceActualNeutralFrame a,SourceActualNeutralFrame b,int frame)
    {
        var chain=cast.Chain!;
        bool spent=chain.Earlier!=null;
        int recovered=chain.Earlier?.ReturnFrame??cast.Recovery!.ReturnFrame;
        if(chain.Born>=0 && chain.Born-cast.Press!=_releasedBirthDelay ||
           chain.Earlier is {} epoch && epoch.Born-s.FirstPress!=_releasedBirthDelay)
            throw new ArgumentException("Stale command or helper birth.");
        bool fallback=cast.StartPower<2000;
        bool retry=chain.Attempt!=null;
        int last=s.Back<0?chain.Forward:s.LastWalk;
        bool funded=chain.Funding!=null;
        if(recovered>=0)
        {
            CheckFirstEpoch(cast,a,b,s,recovered,frame);
            int held=last<0?0:last-recovered;
            if(!_cast!.Walks(a.Facing,cast.StartPower,funded).Supports(held,s.Back>=0 || last<frame-1 && frame>recovered+1) ||
               s.Back>=0 && (s.Back!=recovered+BackStart || last>=s.Back-_cast.Window-1))
                throw new ArgumentException("Unproved first walk or stale command.");
            if(frame>recovered+1 && (s.Back<0 || frame<=s.Back+BackSpan+1))
                CheckFirstMotion(a,b,s,frame,recovered,last);
        }
        if(fallback)CheckApproach(peer,s,chain,a,b,recovered,frame);
        else if(recovered>=0 && frame>recovered+1 && s.Miss<0)
        {
            // The older two-stock checkpoint did not serialize an origin.
            // Verify its prefix against the source proof without editing it.
            CheckApproach(peer,s with{Approach=_cast!.Proof(a.Facing).Origin},chain,a,b,recovered,frame);
        }
        if(s.Back<0)
        {
            if(s!=new SourceWhiffRecast{Approach=s.Approach} || spent || retry || chain.Funding is {Normal:not -1} ||
               recovered>=0 && (frame-recovered>BackStart ||
                  (frame<=recovered+1?chain.Forward!=-1:chain.Forward<=recovered) ||
                  chain.PeerForward!=(frame<=recovered+PeerStart?-1:frame-1)))
                throw new ArgumentException("Lost approach history.");
            return;
        }
        if(s.Push is {} push)CheckRecastPush(peer,a,b,push);
        if(funded)
        {
            ValidateFunding(peer,cast,s,a,b,recovered,frame);
            return;
        }
        int miss=s.Back+BackSpan+1;
        int exit=miss+Duration(200);
        if(recovered<0 || s.Back>=frame ||
           s.First<0 || s.FirstTurn!=s.First+BackSpan+1 || s.FirstPress!=s.FirstTurn+1 ||
           s.FirstPress>=recovered || s.FirstPress+1>=frame ||
           s.Turn!=(frame>=miss?miss-1:-1) || s.Miss!=(frame>miss?miss:-1) ||
           s.Return!=(frame>exit?exit:-1) || chain.PeerForward!=Math.Min(frame-1,s.Back+BackSpan-1) ||
           s.Fresh< -1 || s.Fresh>=frame || (s.Fresh<0?frame>exit+14:s.Fresh-exit is <12 or >14) ||
           (spent || retry)!=(s.Fresh>=0 && frame>s.Fresh+3) ||
           retry && (!fallback || chain.Ready!=s.Fresh+3 || !Recognized(_cast!,s,chain.Ready,a.Facing)) ||
           !spent && (chain.Forward!=(retry?s.Fresh:s.LastWalk) || cast.FirstForward!=s.First ||
               cast.Turn!=s.FirstTurn || cast.Press!=s.FirstPress || !cast.Released ||
               cast.Contact is not {Paid:true} || cast.Helper!=null || s.Push!=null) ||
           spent && (cast.Press!=s.Fresh+3 || cast.FirstForward!=s.Fresh ||
               !Recognized(_cast!,s,cast.Press,a.Facing)))
            throw new ArgumentException("Invalid interlude command history.");
        bool active=frame>miss+_activationTick;
        if(s.Attack!=(s.Miss<0?null:new SourceActualAttackFrame(miss,_juggle,_priority,_hitSite,
               active,active?miss+_activationTick:null)) ||
           (s.Miss>=0 && s.Return<0 && s.Attack!=a.Attack))
            throw new ArgumentException("Missing or stale first attack.");
        if(!spent && !retry)
        {
            Validate(a);
            if(s.Miss>=0 && s.Return<0 && (Recognized(_cast!,s,s.Miss,a.Facing) ||
                    a.State!=AttackState || a.PreviousState!=0 || a.Time!=frame-miss) ||
               s.Miss<0 && (a.State!=20 || a.Time!=frame-s.Back) ||
               s.Return>=0 && (s.Fresh<0 ? a.State!=0 || a.PreviousState!=AttackState || a.Time!=frame-exit :
                    a.State!=20 || a.Time!=frame-s.Fresh))
                throw new ArgumentException("Invalid whiff animation or entry.");
        }
    }

    private void CheckRecastPush(SourceActualNeutralProgram peer,SourceActualNeutralFrame a,
        SourceActualNeutralFrame b,SourceBodyPush push)
    {
        var x=a.Facing==1?a:b;
        var y=a.Facing==1?b:a;
        float delta=F(push.Overlap)*0.5f;
        int target=b.State==5000 && b.Time>0?_castFall!.ReceiverAirFront:peer.SourceFront;
        int front=a.Facing==1?SourceFront:target;
        if(!(delta>0) || !float.IsFinite(delta) || a.State!=2010 || b.State is not(0 or 5000) ||
           Bits((F(push.Left)+front)-(F(push.Right)-(SourceFront+target-front)))!=push.Overlap ||
           Bits(F(push.Left)-delta)!=x.PositionX || Bits(F(push.Right)+delta)!=y.PositionX)
            throw new ArgumentException("Displaced cast body.");
    }

    internal int RecastGap(SourceActualNeutralProgram peer,SourceActualNeutralFrame target)=>
        SourceFront+(target.State is 5030 or 5035 or 5050 || target.State==5000 && target.Time>0?
            _castFall!.ReceiverAirFront:peer.SourceFront);

    private void PushBeforeHelper(SourceActualNeutralProgram peer,ref SourceActualNeutralFrame a,
        ref SourceActualNeutralFrame b,ref SourcePublicCast data)
    {
        if(data.Chain is not {Earlier:not null,Interlude:{} history} chain)return;
        if(a.State!=2010)return;
        int front=RecastGap(peer,b)-SourceFront;
        float overlap=(F(a.PositionX)*a.Facing+SourceFront)-(F(b.PositionX)*a.Facing-front);
        if(overlap<=0)return;
        var x=a;var y=b;
        var second=b.State==0?peer._contactAir[0]:peer._pushBody!;
        if(a.Facing!=-b.Facing || a.Animation!=2010 || b.State is not(0 or 5000) ||
           b.Animation!=(b.State==0?0:_cast!.ShakeAir) || data.Helper is not {Time:<=21,BindWrites:>0} child ||
           !(_pushBody!.Hurt[ContactElement(a,_pushBody)].Any(u=>
             second.Hurt[ContactElement(y,second)].Any(v=>{
                 var o=Overlap(u,x,v,y);
                 return o.X>=0 && o.Y>=0;
             }))))
            throw new ArgumentException("Unproved parent push geometry.");
        var push=a.Facing==1?new SourceBodyPush(a.PositionX,b.PositionX,Bits(overlap)):
            new SourceBodyPush(b.PositionX,a.PositionX,Bits(overlap));
        float delta=a.Facing*overlap*0.5f;
        a=a with{PositionX=Bits(F(a.PositionX)-delta)};
        b=b with{PositionX=Bits(F(b.PositionX)+delta)};
        // rebindIfPushed follows both actor slots and precedes hit detection.
        // Reuse the applied BindToParent, without advancing the child again.
        data=data with{Chain=chain with{Interlude=history with{Push=push}},
            Helper=child with{X=BoundX(_cast!,child.State,a)}};
    }

    private static uint BoundX(CastBody body,int state,SourceActualNeutralFrame a)
    {
        var bind=body.States[state].GetProperty("controllers").EnumerateArray()
            .Single(x=>x.GetProperty("kind").GetString()=="bindtoparent").GetProperty("effect");
        return Bits(F(a.PositionX)+a.Facing*int.Parse(CastBody.Field(bind,"pos").Split(',')[0]));
    }
}
