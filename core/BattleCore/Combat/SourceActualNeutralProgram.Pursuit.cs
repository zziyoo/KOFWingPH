using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private int ApproachLimit=>HasPursuitChoices?12:5;

    private static bool RecoveryDirection(SourceAirPose? p)=>p is
        {State:5030,Hit:<0} or {State:5040,Control:true} or {State:52,Control:false};

    private static SourceActualNeutralStep StepPursuit(SourceActualNeutralProgram first,
        SourceActualNeutralProgram second,SourceActualNeutralPair pair,string[] left,string[] right,
        SourceWalkRelease? motion,SourceNeutralMotion cursor,out SourceNeutralMotion updated)
    {
        var actor=first.HasQuietSource?second:first;
        var target=first.HasQuietSource?first:second;
        var a=first.HasQuietSource?pair.P2:pair.P1;
        var d=first.HasQuietSource?pair.P1:pair.P2;
        var input=(first.HasQuietSource?left:right).ToHashSet(StringComparer.Ordinal);
        var keys=(first.HasQuietSource?right:left).ToHashSet(StringComparer.Ordinal);
        int tick=pair.Frame,seat=Seat(a);
        bool reply=target.HasAirReply && ReplyWindow(d.Pursuit) &&
            input.SetEquals([target.AttackEdge,target.AttackHold]);
        if(!SourceNeutralMotion.Eligible(d.CompletedLaunch) || tick>=SourceLaunch.RouteLimit ||
           d.Pursuit!=a.Pursuit || !reply && (input.Count>1 || input.Any(c=>c is not ("holdback" or "holdfwd"))) ||
           d.Pursuit?.Hit?.Reply!=null && d.Pursuit.LivePose!=null && input.Count!=0 ||
           a.Power!=PriorPower(a) || d.Power!=PriorPower(d))
            throw new ArgumentException("Invalid pursuit origins.");
        bool back=input.Contains("holdback");
        var next=cursor.Sample(tick,back,out bool bb);
        var p=d.Pursuit??new SourcePursuit(-1);
        if(p.Press<0 && !keys.Contains(actor.AttackEdge))
        {
            bool forward=keys.SetEquals(["holdfwd"]);
            if(!forward && keys.Count!=0 || p.Stop>=0 || !forward && p.Walk<0 ||
               p.Walk>=0 && tick-p.Walk>=actor.ApproachLimit && forward ||
               back || cursor.Runs!=null || d.State!=0 || d.VelocityX!=0 ||
               a.State!=(p.Walk<0?0:20))
                throw new ArgumentException("Unproved forward approach.");
            p=p.Walk<0?new(tick):forward?p:p with{Stop=tick};
            var result=StepMixedNeutral(first,second,pair,left,right,true,true,true,true,true);
            if(result.BodyPush!=null)throw new ArgumentException("Unlinked body push.");
            var after=result.After;
            updated=next;
            return result with{After=after with{P1=after.P1 with{Pursuit=p},P2=after.P2 with{Pursuit=p}}};
        }

        CheckMixedLedger(first,second,pair);
        if(p.Press<0)
        {
            if(!keys.SetEquals([actor.AttackEdge,actor.AttackHold]) || motion is not {Command:null} ||
               !bb && cursor.Dash==null || a.State!=0 || a.VelocityX!=0 ||
               p.Walk>=0 && p.Stop<0 || ContactCount(a)>=actor.MixedLimit)
                throw new ArgumentException("Unproved pursuit attack.");
            p=p with{Press=tick,Edge=motion};
        }
        else if(actor._launch!.Intercept is {} intercept && (p.Run!=null || keys.Count!=0))
        {
            bool go=keys.SetEquals(["holdfwd"]),stop=keys.SetEquals(["holdback"]);
            if(keys.Count!=0 && !go && !stop || input.Count!=0 && !reply)
                throw new ArgumentException("Unproved intercept input.");
            var run=intercept.Sample(p.Run,p,tick,go,stop);
            if(run.Second==tick)
            {
                if(a.State!=0 || a.VelocityX!=0 || !reply && p.Hit?.Reply==null)
                    throw new ArgumentException("Uncontrolled chase.");
                if(run.Far?.Walking!=true)keys.Add("FF");
            }
            p=p with{Run=run};
        }
        else if(keys.Count!=0 || back && !cursor.Clock.Held)
            throw new ArgumentException("Competing pursuit action.");
        bool advance=input.Contains("holdfwd");
        bool walk=false;
        if(advance)
        {
            if(!target.HasPursuitChoices || p.Drive is {Release:>=0} ||
               p.Drive==null && !RecoveryDirection(p.LivePose))
                throw new ArgumentException("Unlinked recovery direction.");
            var drive=p.Drive??new(tick);
            if(p.LivePose is {State:52,Control:true})
            {
                if(a.State!=0 || d.State!=52 || d.VelocityX!=0 || cursor.Clock.Held)
                    throw new ArgumentException("Incomplete landing handoff.");
                drive=drive with{Walk=tick};
                walk=true;
                next=cursor with{End=tick,Dash=null};
                // actionPrepare changes the state, retaining the old AIR
                // until State 20 runs its own animation controller.
                d=d with{State=20,PreviousState=d.State,Time=0};
            }
            p=p with{Drive=drive};
        }
        else if(p.Drive is {Release:-1} held)p=p with{Drive=held with{Release=tick}};
        var trace=new ActualRunTrace();
        var random=new SourceRandomFrame(pair.Random);
        var pass=new LaunchPass(actor._launch!,actor,target,d.CompletedLaunch!,tick,trace);
        pass.ReplyEdge=reply;
        pass.UseMotion(next,bb,cursor.LastBack+1);
        pass.AirHit=p.LivePose!=null?p.Hit:null;
        bool moving=!walk && (bb || cursor.Dash!=null);
        bool actorFirst=RootPriority(a)==RootPriority(d)?seat==0:RootPriority(a)>RootPriority(d);
        SprintPass? sprint=p.Run is {Running:true} runNow?new(actor._launch!.Intercept!,runNow,tick,trace):null;
        // A tap sampled in 201 cannot auto-walk or cancel that state.
        if(p.Run==null || p.Run.Second==tick || p.Run.Returned>=0 || p.Run.Far?.Walking==true)
            a=actor.Prepare(a,keys);
        a=a with{Pursuit=p};
        d=d with{Pursuit=p};
        if(bb)
        {
            d=target.Prepare(d,input);
            input.Add("BB");
        }
        var program=actor.PursuitBody(p);
        void Peer()
        {
            // Both roots have prepared. Only the earlier action has advanced
            // its body and physics when the later action samples distance.
            if(p.Press==tick && actor._launch!.Choices is {} options)
            {
                p=p with{Choice=options.Choose(actor,target,a.PositionX,d.PositionX,d.State,a.Facing)};
                program=actor.PursuitBody(p);
                a=a with{Pursuit=p};
            }
            a=program.ActRoot(a,d,keys,seat,tick,null,p.Choice?.Front??target.SourceFront,random,trace,sprint:sprint);
        }
        if(actorFirst)Peer();
        d=target.ActRoot(d,a,input,1-seat,tick,null,actor.SourceFront,random,trace,launch:moving?pass:null);
        if(!actorFirst)Peer();
        next=pass.FreeMotion!;
        if(moving && next.Dash==null)throw new ArgumentException("Missing source retreat.");
        if(pass.AirHit!=null)p=p with{Hit=pass.AirHit};
        if(reply && p.Hit?.Reply?.Press!=tick)throw new ArgumentException("Aerial reply declined.");
        if(sprint!=null)
        {
            var flight=p.Hit!;
            var run=actor._launch!.Intercept!.CheckContact(sprint.Data,ref flight,tick,a.Facing,trace);
            if(run.Push is {} push && push.Frame==tick)
            {
                // Run.Push owns this displacement. Sequence.Push replays ground walking only.
                a=a with{PositionX=run.Body!.X};
                d=d with{PositionX=flight.Pose.X};
            }
            if(run.Impact is {Age:0} strike)
            {
                if(PriorDamage(a)+strike.Damage>=actor.SourceLife || ContactCount(a)>=actor.MixedLimit)
                    throw new ArgumentException("Unlinked lethal or excess aerial contact.");
                d=d with{ContactFreeze=strike.Pause};
                a=run.Body!.Apply(a);
            }
            if(run.Impact is {Age:1} paid)
            {
                d=d with{Power=PriorPower(d)+paid.Gain};
                a=a with{Power=PriorPower(a)+paid.Give};
            }
            p=p with{Run=run,Hit=flight};
        }
        else if(p.Hit?.Reply is {Active:true})actor._launch!.Reply!.RequireMiss(program,a,d,p.Hit);
        if(moving && d.State==0)
            next=p.Hit==null?next.FinishDash():next with{Dash=null};
        a=a with{Pursuit=p};
        d=d with{Pursuit=p};
        int front=InterceptGap(actor,target,a,d)??actor.SourceFront+target.SourceFront;
        if((F(d.PositionX)-F(a.PositionX))*a.Facing<front)
            throw new ArgumentException("Unlinked pursuit push.");
        if(p.Hit==null && a.Attack is {HitDefActive:true})
        {
            if(next.Dash is {} jump)
            {
                var hit=actor._launch!.AirNormal!.Contact(program,a,d,jump,tick,back);
                if(hit!=null)
                {
                    var c=hit.Boundary;
                    if(PriorDamage(d)+hit.Damage>=target.SourceLife || ContactCount(a)>=actor.MixedLimit ||
                       !program.ActualActivationAtContact(a,c))
                        throw new ArgumentException("Unlinked air settlement.");
                    p=p with{Hit=hit};
                    a=a with{ContactFreeze=program._pause-1};
                    d=d with{State=hit.Pose.State,PreviousState=d.State,Time=0};
                    trace.payments.Add(new("touch",seat,1,1-seat,actor._strikePriority));
                    trace.requests.Add(program._publicEntry!.ContactSound(c,program.AttackState));
                    trace.requests.Add(program._publicEntry.ContactSpark(c,program.AttackState));
                }
            }
            else if(FindMixedContact(first,second,seat==0?a:d,seat==0?d:a,tick)!=null)
                throw new ArgumentException("Unlinked ground pursuit hit.");
        }
        a=a with{Pursuit=p};
        d=d with{Pursuit=p};
        updated=next;
        return FinishMixed(first,second,pair,seat==0?a:d,seat==0?d:a,random,trace,false,true,true,true,null);
    }

    private sealed partial class LaunchPass
    {
        // Recompute horizontal origin and clocks from the completed low normal
        // and the physical walk interval. Never trust a stored collision point.
        private uint CheckApproach(SourceNeutralMotion n,SourceActualNeutralFrame a,SourcePursuit? p)
        {
            if(a.Pursuit!=p)throw new ArgumentException("Missing peer receipt.");
            uint x=Data.AttackerX;
            if(p==null)return x;
            var prog=actor._standard!;
            int until=n.Clock.Frame+1;
            if(lib.AirNormal==null || p.Walk< -1 || p.Stop< -1 || p.Press< -1 || p.Press>=until ||
               p.Walk<0 && (p.Stop!=-1 || p.Press<0) ||
               p.Walk>=0 && (p.Walk<=Route.End || p.Walk>=until || p.Stop>=until ||
                    p.Press>=0 && (p.Stop<0 || p.Press<=p.Stop)) ||
               p.Press<0 && (p.Edge!=null || p.Hit!=null || n.End>=0) ||
               p.Press>=0 && (p.Edge is not {Command:null,VelocityX:0} edge ||
                  edge.Back!=Data.Motion.Back ||
                  edge.Forward!=(p.Walk<0?Data.Motion.Forward:p.Stop-1) ||
                  edge.Time!=p.Press-(p.Walk<0?prog.PeerIdleStart(Data):p.Stop) ||
                  prog.ReleaseCommand(edge,p.Press)!=null))
                throw new ArgumentException("Invalid pursuit edges.");
            if(p.Walk>=0)
            {
                int count=(p.Stop<0?until:p.Stop)-p.Walk;
                if(count<1 || count>prog.ApproachLimit)throw new ArgumentException("Unverified approach length.");
                uint step=prog._walk.StandMotion(prog._walk.ForwardBits).LocalDisplacementX;
                for(int j=0;j<count;j++)x=SourceFloat32.Add(x,a.Facing==1?step:SourceFloat32.Negate(step));
            }
            if(p.Run is {Second:>=0} issued)
            {
                if(issued.Far?.Walking==true)
                {
                    prog.CheckExpiredWalk(issued,x,a,until,n.End>=0);
                    return x;
                }
                if(issued.Body==null || a.ContactFreeze!=0 && n.End<0 ||
                    n.End<0 && (issued.Running?!issued.Body.Matches(a):
                        a.PositionX!=issued.Body.X || a.State!=0 || a.VelocityX!=0 ||
                        a.Time!=until-issued.Returned || a.PreviousState!=issued.Body.Previous))
                    throw new ArgumentException("Sprint body drift.");
                return x;
            }
            if(n.End<0 && a.PositionX!=x)throw new ArgumentException("Pursuit origin drift.");
            if(p.Press<0 && (p.Stop<0?
                a.State!=20 || a.Time!=until-p.Walk || a.Animation!=20 ||
                a.VelocityX!=prog._walk.StandMotion(prog._walk.ForwardBits).VelocityAfterX:
                a.State!=0 || a.Time!=until-p.Stop || a.VelocityX!=0))
                throw new ArgumentException("Approach clock drift.");
            if(p.Press>=0)
            {
                prog=prog.PursuitBody(p);
                int frozen=p.Hit is {} h?Math.Clamp(n.Clock.Frame-h.Boundary.Frame,0,prog._pause-1):0;
                int freeze=p.Hit==null?0:prog._pause-1-frozen;
                int age=until-p.Press-frozen;
                bool active=age<=prog.Duration(prog.AttackState);
                if(n.End<0?(a.ContactFreeze!=freeze || a.VelocityX!=0 || (active?
                   a.Attack?.EntryFrame!=p.Press || a.Time!=age || a.State!=prog.AttackState:
                   a.State!=0 || a.PreviousState!=prog.AttackState || a.Attack!=null ||
                   a.Time!=age-prog.Duration(prog.AttackState))):active)
                    throw new ArgumentException("Pursuit attack clock drift.");
            }
            return x;
        }

        internal SourceAirImpact? AirHit;
        private bool AdvanceAirHit(ref SourceActualNeutralFrame f,int[] bank)
        {
            var hit=AirHit!;
            if(!hit.Paid)
            {
                trace.payments.Add(new("damage",Defender,hit.Damage));
                trace.payments.Add(new("receive",Defender,hit.Give));
                f=f with{Power=PriorPower(f)+hit.Give};
            }
            if(hit.Pose.State==600)
            {
                Fly(ref f);
                return true;
            }
            var pose=lib.AirNormal!.Step(hit.Pose,f.Facing,trace,ReplyEdge);
            AirHit=hit with{Pose=pose,Voice=bank[4]};
            if(pose.State==0)
            {
                Transfer(ref f,0);
                return false;
            }
            f=f with{State=pose.State,PreviousState=pose.Previous,Time=pose.Time,Animation=pose.Animation,
                AirTime=pose.AirTime,PositionX=pose.X,VelocityX=pose.Vx};
            return true;
        }
    }
}
