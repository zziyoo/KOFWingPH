using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasHitFunding {get;private set;}

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseHitFundedSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] product,byte[] bodies,int initialPower)
    {
        if(initialPower!=1999)throw new ArgumentException("Unsupported funding stock.");
        var (a,b)=ParseWhiffFallbackSession(pair,subject,peer,cast,recovery,session,commands,product,bodies,initialPower);
        a.HasHitFunding=b.HasHitFunding=true;
        return (a,b);
    }

    // Direction sampling begins five scans after the owner's real return.
    // This restricts the input, never the receiver's reaction length.
    private const int FundingDelay=5;

    private void ValidateFunding(SourceActualNeutralProgram peer,SourcePublicCast cast,SourceWhiffRecast s,
        SourceActualNeutralFrame a,SourceActualNeutralFrame b,int recovered,int frame)
    {
        var chain=cast.Chain!;
        var funding=chain.Funding!;
        int press=s.Back+BackSpan+1;
        int contact=press+FirstStrike().Tick;
        int exit=press+Duration(AttackState)+_pause-1;
        int start=exit+FundingDelay;
        bool spent=chain.Earlier!=null;
        var hit=funding.Receipt??b.Hit;
        if(recovered<0 || s.LastWalk!=recovered+WalkSpan+2 || s.Back!=recovered+WalkSpan+IdleSpan+1 ||
           s.Back>=frame || s.First<0 || s.FirstTurn!=s.First+BackSpan+1 || s.FirstPress!=s.FirstTurn+1 ||
           s.FirstPress>=recovered || s.Miss!=-1 || s.Turn!=(frame>=press?press-1:-1) ||
           funding.Normal!=(frame>press?press:-1) || s.Return!=(frame>exit?exit:-1) ||
           s.Fresh!=(frame>start?start:-1) || spent!=(frame>start+3) ||
           chain.Forward!=(spent?start:s.LastWalk) || chain.PeerForward!=Math.Min(frame-1,press-2) ||
           s.Attack!=(frame<=press?null:new SourceActualAttackFrame(press,_juggle,_priority,_hitSite,true,press+_activationTick)) ||
           frame>press && frame<=exit && a.Attack!=s.Attack ||
           (hit!=null)!=(frame>contact) || hit!=null && (hit.Boundary.Attacker!=Seat(a) ||
               hit.Paid!=(frame>contact+1) || hit.Boundary.Frame!=contact || WallHit(hit)) ||
           Recognized(_cast!,s,press,a.Facing,press))
            throw new ArgumentException("Unproved funding prefix or normal.");
        if(!spent)
        {
            if(s.Push!=null || cast.FirstForward!=s.First || cast.Turn!=s.FirstTurn || cast.Press!=s.FirstPress ||
               cast.Contact is not {Paid:true} || cast.Helper!=null || !cast.Released ||
               a.Session!=null || b.Session!=null || a.Hit!=null ||
               frame<=press && (a.State!=20 || a.Time!=frame-s.Back) ||
               frame>exit && (a.Attack!=null || (frame<=start
                  ?a.State!=0 || a.PreviousState!=AttackState || a.Time!=frame-exit || a.VelocityX!=0
                  :a.State!=20 || a.Time!=frame-start || b.State!=5001)))
                throw new ArgumentException("Funding walk or previous receipt drift.");
            return;
        }
        if(cast.FirstForward!=s.Fresh || cast.Press!=start+3 ||
           !Recognized(_cast!,s,cast.Press,a.Facing,press) ||
           funding.Receipt==null || a.Session!=null || b.Session!=null || a.Hit!=null || b.Hit!=null ||
           chain.Ready>=0 && (cast.Contact is not {ActorId:59,Paid:true} ||
               a.Power!=PriorPower(a) || b.Power!=PriorPower(b)))
            throw new ArgumentException("Incomplete funding handoff.");
        // Recompute the original AIR overlap and full ground-hit clock from
        // the archived origin, including the receiver's terminal controller.
        var pair=new SourceActualNeutralPair(a.Facing==1?a:b,a.Facing==1?b:a,default,frame);
        ValidateMixedCompleted(a.Facing==1?this:peer,a.Facing==1?peer:this,pair,funding.Receipt,false);
    }

    internal SourceActualNeutralStep StepFunding(SourceActualNeutralProgram second,SourceActualNeutralPair pair,
        FrameInput input,ref SourcePublicCast? cast)
    {
        int seat=HasQuietSource?0:1;
        var owner=seat==0?this:second;
        var peer=seat==0?second:this;
        var a=seat==0?pair.P1:pair.P2;
        var b=seat==0?pair.P2:pair.P1;
        int tick=pair.Frame;
        var chain=cast!.Chain!;
        var s=chain.Interlude!;
        var funding=chain.Funding!;
        var key=seat==0?input.Player1:input.Player2;
        if((seat==0?input.Player2:input.Player1)!=0 || !chain.FundingActive)
            throw new ArgumentException("Unproved peer action during funding.");
        if(s.Return<0 || tick-s.Return<FundingDelay)
        {
            if(key!=0)throw new ArgumentException("Unproved action before funding.");
            var step=StepMixedNeutral(this,second,pair,[],[],true,true,true,true,true);
            var next=seat==0?step.After.P1:step.After.P2;
            var target=seat==0?step.After.P2:step.After.P1;
            if(tick>=funding.Normal+owner.FirstStrike().Tick && target.Hit==null)
                throw new ArgumentException("Unconfirmed funding contact.");
            if(a.State==owner.AttackState && next.State==0 && next.Attack==null)
                cast=cast with{Chain=chain with{Interlude=s with{Return=tick}}};
            return step;
        }

        CheckMixedLedger(this,second,pair);
        owner.Validate(a);
        ValidateMixedReceiver(owner,peer,b);
        if(b.State!=5001 || b.Hit is not {Paid:true,Clock.Reaction.TerminalRequested:false} hit ||
           a.ContactFreeze!=0 || a.Power<1000 || a.Attack!=null || RootPriority(a)<=RootPriority(b) ||
           tick!=hit.Boundary.Frame+1+hit.Clock.ActiveTicks || cast.Pause!=0 || cast.Effects!=null)
            throw new ArgumentException("Funding transfer outside the active recovery.");
        int edge=tick-s.Return-FundingDelay;
        var forward=a.Facing==1?InputBits.Right:InputBits.Left;
        var back=a.Facing==1?InputBits.Left:InputBits.Right;
        var expected=edge switch{0 or 2=>forward,1=>back,3=>InputBits.LightPunch,
            _=>throw new ArgumentException("Stale funded command.")};
        if(key!=expected)throw new ArgumentException("Unverified edge in funded command.");
        if(edge==0)s=s with{Fresh=tick};

        var rng=new SourceRandomFrame(pair.Random);
        var trace=new ActualRunTrace();
        CastPass? pass=null;
        HashSet<string> movement=edge==3?[]:[key==forward?"holdfwd":"holdback"];
        a=owner.Prepare(a,movement);
        var commands=movement;
        if(edge==3)
        {
            if(!Recognized(owner._cast!,s,tick,a.Facing,funding.Normal) ||
               cast.Recovery!.Cursor is not {ThrowImmune:0,AllImmune:0} cursor)
                throw new ArgumentException("Incomplete source release or recovery.");
            var next=new SourcePublicCast(cast.StartPower,s.Fresh,tick-1,tick,Buffer:cast.Buffer){
                Chain=chain with{Earlier=chain.Ledger(cast),Born=-1,Frozen=0,Ready=-1,PreviousCursor=cursor,
                    Forward=s.Fresh,Interlude=s},Recovery=new(),ContinueSession=true,Continuous=true};
            pass=new(owner._cast!,owner._castFall,next,rng,seat,tick,trace){ReceiverLife=peer.SourceLife};
            pass.Prepare();
            commands=[owner._cast!.Command,"x","holdx"];
        }
        // The controllable root has priority over MoveType H. A SuperPause
        // request is buffered. The receiver still owns its current action.
        a=owner.ActRoot(a,b,commands,seat,tick,hit,peer.SourceFront,rng,trace,cast:pass);
        b=peer.ActRoot(b,a,[],1-seat,tick,hit,owner.SourceFront,rng,trace,owner);
        ValidateMixedReceiver(owner,peer,b);
        if(pass==null)
        {
            if(a.State!=20 || b.State!=5001)throw new ArgumentException("Unexpected early transfer.");
            cast=cast with{Chain=chain with{Interlude=s}};
        }
        else
        {
            if(a.State!=2000 || a.Time!=1 || a.Power!=PriorPower(a)+hit.AttackPower-1000 ||
               trace.requests.Count(r=>r.Kind=="start" && r.Seat==seat && r.Site==owner._cast!.Change)!=1 ||
               b.State!=0 || b.Time!=1 || b.Hit is not {Clock.Reaction.TerminalRequested:true} completed ||
               b.Power!=PriorPower(b)+completed.ReceivePower)
                throw new ArgumentException("Unproved cast or receiver exit.");
            ValidateMixedCompleted(this,second,pair,completed,false);
            pass.Complete(a,b);
            cast=pass.Data with{Chain=pass.Data.Chain! with{Funding=funding with{Receipt=completed}}};
            a=a with{Signals=null,PrecedingHelper=null};
            b=b with{Signals=null,PrecedingHelper=null,Hit=null};
        }
        return new(new(seat==0?a:b,seat==0?b:a,rng.State,tick+1),trace.sites,trace.reads,trace.writes,
            trace.draws,trace.transfers,trace.animWrites){Requests=trace.requests.AsReadOnly(),ContactWrites=trace.payments.AsReadOnly()};
    }
}
