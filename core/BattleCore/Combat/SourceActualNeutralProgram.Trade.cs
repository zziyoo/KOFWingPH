using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private static bool IsStartupCounter(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralFrame a,SourceActualNeutralFrame b,int frame)=>
        Startup(first,a) && FindMixedContact(first,second,a,b,frame,1)!=null ||
        Startup(second,b) && FindMixedContact(first,second,a,b,frame,0)!=null;

    // Reconstruct the current (pre-animation-advance) box from the two authored
    // strikes. No future input or native trajectory participates in detection.
    private SourceActualNeutralFrame StrikeAt(SourceActualNeutralFrame f,int entry,int frame,uint x)
    {
        int age=frame-entry+1;
        if(age<1 || age>Duration(AttackState) || entry<0 || !float.IsFinite(F(x)) || Math.Abs(F(x))>600)
            throw new ArgumentException("Unproved attack age or position.");
        bool active=age>_activationTick;
        return f with{State=AttackState,Animation=AttackState,Time=age,AirTime=age,PositionX=x,
            VelocityX=0,Hit=null,Attack=new(entry,_juggle,_priority,_hitSite,active,active?entry+_activationTick:null)};
    }

    private static void RequireWindow(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralFrame a,SourceActualNeutralFrame b,int frame)
    {
        int left=a.Attack!.EntryFrame,right=b.Attack!.EntryFrame;
        var earlier=left<right?first:second;
        int startup=earlier._attackDurations.TakeWhile((_,i)=>
            earlier._contactAir[earlier.AttackState].Attack[i].Length==0).Sum();
        if(!first.HasContinuous || !second.HasContinuous || first._strikePriority!=second._strikePriority ||
           left!=right && !earlier.HasQuietSource ||
           left!=right && Math.Abs(left-right)!=startup ||
           F(b.PositionX)-F(a.PositionX) is <69 or >71.271f || a.VelocityX!=0 || b.VelocityX!=0)
            throw new ArgumentException("Unproved simultaneous strike window.");
        // Check every shared action up to the saved collision. A late pair
        // cannot erase an earlier single hit or trade.
        for(int t=Math.Max(left,right);t<frame;t++)
        {
            var x=first.StrikeAt(a,left,t,a.PositionX);
            var y=second.StrikeAt(b,right,t,b.PositionX);
            if(FindMixedContact(first,second,x,y,t,0)!=null || FindMixedContact(first,second,x,y,t,1)!=null)
                throw new ArgumentException("Missed earlier collision.");
        }
    }

    private static SourceActualNeutralStep ResolveCompetition(SourceActualNeutralProgram first,
        SourceActualNeutralProgram second,SourceActualNeutralPair pair,SourceActualNeutralFrame a,
        SourceActualNeutralFrame b,SourceRandomFrame random,ActualRunTrace trace)
    {
        int frame=pair.Frame;
        RequireWindow(first,second,a,b,frame);
        if(ContactCount(a)+2>SessionLimit || a.Attack!.EntryFrame<=a.PrecedingHelper!.ReturnFrame ||
           b.Attack!.EntryFrame<=b.PrecedingHelper!.ReturnFrame)
            throw new ArgumentException("Insufficient exchange capacity.");
        var left=FindMixedContact(first,second,a,b,frame,0);
        var right=FindMixedContact(first,second,a,b,frame,1);
        if((left==null)!=(right==null))throw new ArgumentException("Unproved asymmetric interruption.");
        if(left!=null && right!=null)
        {
            // Ikemen sorts ordinary HitDefs by ascending actor ID. Both see
            // the same committed boxes. Only then replace the two actions.
            var nextB=first.Interrupt(second,a,b,left,trace);
            var nextA=second.Interrupt(first,b,a,right,trace);
            a=nextA;
            b=nextB;
        }
        else if(a.AirTime>=first.Duration(first.AttackState) || b.AirTime>=second.Duration(second.AttackState))
            throw new ArgumentException("Unlinked simultaneous whiffs.");
        return new(new(a,b,random.State,frame+1),trace.sites,trace.reads,trace.writes,trace.draws,
            trace.transfers+(left==null?0:2),trace.animWrites){Requests=trace.requests.AsReadOnly(),ContactWrites=trace.payments.AsReadOnly()};
    }

    private SourceActualNeutralFrame Interrupt(SourceActualNeutralProgram receiver,
        SourceActualNeutralFrame attacker,SourceActualNeutralFrame defender,SourceActualContactBoundary c,
        ActualRunTrace trace)
    {
        if(PriorDamage(defender)+_damage>=receiver.SourceLife || _publicEntry==null)
            throw new ArgumentException("Unproved lethal or foreign trade.");
        trace.payments.Add(new("touch",c.Attacker,1,c.Defender,_strikePriority));
        trace.requests.Add(_publicEntry.ContactSound(c,AttackState));
        trace.requests.Add(_publicEntry.ContactSpark(c,AttackState));
        return defender with{State=5000,PreviousState=defender.State,Time=0,Attack=null,
            Hit=new(c,BindActualHit(defender.Facing,receiver).Enter(false),_damage,_attackPower,_receivePower)
            {Origin=new(attacker.PositionX,defender.PositionX,defender.AirTime,0){Interrupted=true,Mutual=true}}};
    }

    private static void VerifyMutual(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralPair pair,SourceActualHit l,SourceActualHit r,bool active)
    {
        int t=l.Boundary.Frame;
        if(l.Origin is not {Interrupted:true,Mutual:true,InitialFreeze:0} x ||
           r.Origin is not {Interrupted:true,Mutual:true,InitialFreeze:0} y ||
           l.Boundary.Defender!=0 || r.Boundary.Defender!=1 || r.Boundary.Frame!=t ||
           x.AttackerX!=y.ReceiverX || y.AttackerX!=x.ReceiverX || t>=pair.Frame ||
           t<Math.Max(x.IdleAirTime,y.IdleAirTime) || x.IdleAirTime<1 || y.IdleAirTime<1 ||
           l.Paid!=r.Paid)
            throw new ArgumentException("Mismatched mutual contact.");
        var a=first.StrikeAt(pair.P1,t-x.IdleAirTime+1,t,x.ReceiverX);
        var b=second.StrikeAt(pair.P2,t-y.IdleAirTime+1,t,y.ReceiverX);
        RequireWindow(first,second,a,b,t);
        if(FindMixedContact(first,second,a,b,t,0)!=r.Boundary ||
           FindMixedContact(first,second,a,b,t,1)!=l.Boundary)
            throw new ArgumentException("Mutual contact geometry drift.");
        void Check(SourceActualNeutralProgram owner,SourceActualNeutralProgram receiver,
            SourceActualNeutralFrame f,SourceActualHit hit)
        {
            if(hit.Damage!=owner._damage || hit.ReceivePower!=owner._receivePower ||
               hit.AttackPower!=owner._attackPower || hit.Clock.ActiveTicks is <0 or >600)
                throw new ArgumentException("Invalid paired hit amounts.");
            if(!active)
            {
                var bound=owner.BindActualHit(f.Facing,receiver);
                var cursor=bound.Enter(false);
                for(int i=0;i<hit.Clock.ActiveTicks;i++)cursor=bound.Step(cursor,false).After;
                var terminal=bound.Step(cursor,false);
                if(!hit.Paid || terminal.Reaction.ReturnState!=0 || terminal.After!=hit.Clock ||
                   (receiver.HasQuietSession?hit.VoiceRoll is null or <0 or >30:hit.VoiceRoll!=null))
                    throw new ArgumentException("Invalid completed paired hit.");
                return;
            }
            int elapsed=pair.Frame-t-1;
            if(hit.Clock.Reaction.TerminalRequested)
            {
                int idle=elapsed-hit.Clock.ActiveTicks;
                if(idle<1 || f.Time!=idle || f.AirTime!=(idle-1)%receiver.Duration(0)+1)
                    throw new ArgumentException("Early receiver idle drift.");
                f=f with{Time=1,AirTime=1};
            }
            else if(hit.Clock.ActiveTicks!=elapsed)
                throw new ArgumentException("Mutual reaction clock drift.");
            ValidateMixedReceiver(owner,receiver,f);
            if(receiver.HasQuietSession && f.Variables[4]!=(hit.VoiceRoll??LastOrdinaryHit(f)?.VoiceRoll??0))
                throw new ArgumentException("Mutual voice bank drift.");
        }
        Check(second,first,pair.P1,l);
        Check(first,second,pair.P2,r);
    }

    private static SourceActualNeutralStep AdvanceTrade(SourceActualNeutralProgram first,
        SourceActualNeutralProgram second,SourceActualNeutralPair pair,HashSet<string> x,HashSet<string> y)
    {
        if(!first.HasContinuous || x.Count!=0 || y.Count!=0 || pair.P1.Hit==null || pair.P2.Hit==null ||
           pair.P1.Hit.Clock.Reaction.TerminalRequested && pair.P2.Hit.Clock.Reaction.TerminalRequested)
            throw new ArgumentException("Trade recovery requires active reactions and released input.");
        var roots=new[]{pair.P1,pair.P2};
        var programs=new[]{first,second};
        var random=new SourceRandomFrame(pair.Random);
        var trace=new ActualRunTrace();
        void Run(int i)
        {
            var f=roots[i];
            var hit=f.Hit!;
            bool free=hit.Clock.Reaction.TerminalRequested;
            var opponent=programs[1-i];
            var after=programs[i].ActRoot(free?f with{Hit=null}:f,roots[1-i],i==0?x:y,i,pair.Frame,
                free?null:hit,opponent.SourceFront,random,trace,free?null:opponent);
            roots[i]=free?after with{Hit=hit}:after;
        }
        int lead=RootPriority(pair.P2)>RootPriority(pair.P1)?1:0;
        Run(lead);
        Run(1-lead);
        return new(new(roots[0],roots[1],random.State,pair.Frame+1),trace.sites,trace.reads,trace.writes,
            trace.draws,trace.transfers,trace.animWrites){Requests=trace.requests.AsReadOnly(),ContactWrites=trace.payments.AsReadOnly()};
    }
}
