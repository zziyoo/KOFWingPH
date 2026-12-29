using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasRecoveryOverlap {get;private set;}

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseRecoveryOverlapSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept)
    {
        var (a,b)=ParseLateWallSession(pair,subject,peer,cast,recovery,session,commands,recast,close,
            release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept);
        a.HasRecoveryOverlap=b.HasRecoveryOverlap=
            a._closeVariant!.HasRecoveryOverlap=b._closeVariant!.HasRecoveryOverlap=true;
        return (a,b);
    }

    // The source 5001 tests Hit < 0 before decrement, then runs 0 in
    // that action slot. Earlier Clsn1 requires a separate reaction AIR proof.
    private bool CanOverlap(SourceActualNeutralFrame attacker,SourceActualNeutralFrame target)
    {
        if(!HasRecoveryOverlap || !HasQuietSource ||
           attacker is not {State:0,Attack:null,VelocityX:0,ContactFreeze:0,Hit:null} ||
           target is not {State:5001,Hit:{Paid:true,Origin:{Interrupted:false,Mutual:false},
               Clock:{Shake:0,Reaction.TerminalRequested:false}} hit} ||
           F(target.PositionX)!=Screen*attacker.Facing || hit.Boundary.Attacker!=Seat(attacker))
            return false;
        if(HasInterruptReaction && hit.Clock.Hit+1>FirstStrike().Tick)
            return target.VelocityX==hit.Clock.Reaction.VelocityX && F(target.VelocityX)<0;
        return target.VelocityX==0 && hit.Clock.Hit>=-1 && hit.Clock.Hit+1<=FirstStrike().Tick;
    }

    // Keep the committed reaction with its original HitDef owner. A new
    // attack may use a different variant and starts with no MoveContact.
    private static SourceActualNeutralStep AdvanceOverlap(SourceActualNeutralProgram first,
        SourceActualNeutralProgram second,SourceActualNeutralPair pair,SourceNormalSequence sequence,
        HashSet<string> x,HashSet<string> y,SourceActualHit hit,SourceWalkRelease? motion)
    {
        bool left=first.HasQuietSource;
        var actor=left?first:second;
        var a=left?pair.P1:pair.P2;
        var d=left?pair.P2:pair.P1;
        var command=left?x:y;
        int now=pair.Frame,seat=Seat(a);
        var priorLeft=first;
        var priorRight=second;
        SelectHistorical(ref priorLeft,ref priorRight,hit.Boundary);
        var source=left?priorLeft:priorRight;
        var receiver=left?priorRight:priorLeft;
        var origin=hit.Origin!;
        if(!actor.HasRecoveryOverlap || !sequence.CanRecoveryOverlap || sequence.Wall?.PeerStop==null ||
           !source.WallHit(hit) || hit.Boundary.Attacker!=seat || hit.Boundary.Defender!=Seat(d) ||
           d.Hit!=hit || !hit.Paid || d.State!=5001 || (!actor.HasInterruptReaction && d.VelocityX!=0) || a.Hit!=null ||
           now!=hit.Boundary.Frame+1+hit.Clock.ActiveTicks || a.ContactFreeze!=0 || a.VelocityX!=0 ||
           (left?y:x).Count!=0 || RootPriority(a)<=RootPriority(d))
            throw new ArgumentException("Invalid overlapping root phases.");
        actor.Validate(a);
        ValidateMixedReceiver(source,receiver,d);
        if(source.RecoilX(hit,receiver,out var targetX)!=a.PositionX || targetX!=d.PositionX ||
           F(targetX)!=Screen*a.Facing || origin.InitialFreeze>=hit.Clock.ActiveTicks)
            throw new ArgumentException("Unfinished physical recovery.");
        if(a.Attack==null)
        {
            var prior=sequence.Last!;
            int idle=now-prior.Frame-origin.InitialFreeze-source.Duration(source.AttackState);
            if(!actor.CanOverlap(a,d) || a.PreviousState!=source.AttackState || idle<=0 || a.Time!=idle ||
               motion is not {Command:null,VelocityX:0} ||
               !command.SetEquals([actor.AttackEdge,actor.AttackHold]))
                throw new ArgumentException("Unproved startup during recovery.");
            a=actor.Prepare(a,command);
        }
        else if(command.Count!=0 || motion!=null || a.PreviousState!=0 ||
                sequence.Last?.RecoveringFrom!=hit.Boundary.Frame ||
                a.Attack.EntryFrame+a.Time!=now || !actor.AllowsOverlapAge(a.Time))
            throw new ArgumentException("Overlapping attack clock drift.");

        var trace=new ActualRunTrace();
        var random=new SourceRandomFrame(pair.Random);
        a=actor.ActRoot(a,d,command,seat,now,null,receiver.SourceFront,random,trace);
        d=receiver.ActRoot(d,a,left?y:x,1-seat,now,hit,actor.SourceFront,random,trace,source);
        actor.Validate(a);
        ValidateMixedReceiver(source,receiver,d);
        if(a.Attack==null || a.PositionX!=(left?pair.P1:pair.P2).PositionX ||
           d.PositionX!=targetX || trace.payments.Count!=0 ||
           a.Power!=PriorPower(a)+hit.AttackPower || d.Power!=PriorPower(d)+hit.ReceivePower)
            throw new ArgumentException("Unverified startup or repeated payment.");

        var updated=d.Hit!;
        if(!updated.Clock.Reaction.TerminalRequested)
        {
            if(d.State!=5001 || !actor.AllowsOverlapAge(a.Time-1))
                throw new ArgumentException("Active box before verified return.");
            if(a.Time>actor.FirstStrike().Tick)
            {
                if(!actor.HasInterruptReaction || !sequence.CanInterruptReaction)
                    throw new ArgumentException("Unlinked active reaction.");
                // A new HitDef owns no receipt until the two displayed AIRs intersect.
                // A miss leaves the old reaction live for the next action slot.
                if(!actor.CanMissReaction || !sequence.CanReactionWhiff ||
                   ReactionContact(actor,receiver,a,d,now))
                {
                    if(a.Time!=actor.FirstStrike().Tick+1)
                        throw new ArgumentException("Unproved delayed reaction hit.");
                    return InterruptReaction(first,second,pair,a,d,random,trace);
                }
            }
            return new(new(left?a:d,left?d:a,random.State,now+1),trace.sites,trace.reads,trace.writes,
                trace.draws,trace.transfers,trace.animWrites)
                {Requests=trace.requests.AsReadOnly(),ContactWrites=trace.payments.AsReadOnly()};
        }
        // Archive only after 5001 actually ran its transition. Collision
        // follows both actions and may create a distinct receipt this tick.
        if(d.State!=0 || d.PreviousState!=5001 || d.Time!=1 || d.AirTime!=1 ||
           updated.Clock.ActiveTicks!=hit.Clock.ActiveTicks)
            throw new ArgumentException("Missing grounded recovery.");
        var ledger=(a.Session??[]).Append(updated).ToArray();
        a=a with{Session=ledger};
        d=d with{Session=ledger,Hit=null};
        return FinishMixed(first,second,pair,left?a:d,left?d:a,random,trace,true,true,true,true,null);
    }
}
