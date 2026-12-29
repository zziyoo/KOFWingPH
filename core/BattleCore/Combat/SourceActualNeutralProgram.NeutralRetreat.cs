using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasNeutralRetreat=>_launch?.Retreat?.NeutralControl==true;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseNeutralRetreatSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat)
    {
        var owners=ParseGuardMotionSession(pair,subject,peer,cast,recovery,session,commands,recast,
            close,release,launch,routes,exit,low,system,retreat);
        owners.Subject._launch!.Retreat!.NeutralControl=true;
        return owners;
    }

    // The guard receipt stays sealed. Only the input clock crosses this
    // boundary. Neutral ground motion and forward re-entry use the normal host.
    internal static SourceActualNeutralStep StepNeutralMotion(SourceActualNeutralProgram first,
        SourceActualNeutralProgram second,SourceActualNeutralPair pair,string[] left,string[] right,
        ref SourcePublicCast? cast,SourceWalkRelease? motion)
    {
        var chain=cast!.Chain!;
        var sequence=chain.Sequence!;
        var cursor=sequence.Neutral!;
        var actor=first.HasQuietSource?second:first;
        var target=first.HasQuietSource?first:second;
        var a=first.HasQuietSource?pair.P2:pair.P1;
        var d=first.HasQuietSource?pair.P1:pair.P2;
        var input=(first.HasQuietSource?left:right).ToHashSet(StringComparer.Ordinal);
        if(target.HasPursuit && ((first.HasQuietSource?right:left).Length!=0 ||
           d.Pursuit is {Walk:>=0,Stop:<0} || d.Pursuit is {Press:>=0} &&
           (!input.Contains("holdfwd") || target.HasPursuitChoices && d.Pursuit.LivePose!=null)))
        {
            var resultP=StepPursuit(first,second,pair,left,right,motion,cursor,out var updated);
            cast=cast with{Chain=chain with{Sequence=sequence with{Neutral=updated}}};
            return resultP;
        }
        if(d.Pursuit!=null && input.Contains("holdfwd") && (a.State!=0 || d.Pursuit.Press<0 || d.Pursuit.Hit?.Pose.State>0))
            throw new ArgumentException("Unfinished pursuit.");
        if((first.HasQuietSource?right:left).Length!=0 || !target.HasNeutralRetreat ||
           !SourceNeutralMotion.Eligible(d.CompletedLaunch) || pair.Frame>=SourceLaunch.RouteLimit ||
           a.State!=0 || a.VelocityX!=0 || d.Signals!.InGuardDistance ||
           input.Count>1 || input.Any(c=>c is not ("holdback" or "holdfwd")) ||
           d.Power!=PriorPower(d) || a.Power!=PriorPower(a) || d.Variables[22]!=target.SourceLife)
            throw new ArgumentException("Unproved neutral motion context.");

        var next=cursor;
        bool bb=false;
        if(input.Contains("holdfwd"))
        {
            if(d.State!=0 || d.VelocityX!=0 || cursor.Clock.Held || cursor.Dash!=null)
                throw new ArgumentException("Moving or airborne handoff.");
            next=cursor with{End=pair.Frame};
        }
        else next=cursor.Sample(pair.Frame,input.Contains("holdback"),out bb);

        SourceActualNeutralStep result;
        if(!bb && cursor.Dash==null)
            result=StepMixedNeutral(first,second,pair,left,right,true,true,true,true,true);
        else
        {
            CheckMixedLedger(first,second,pair);
            var trace=new ActualRunTrace();
            var pass=new LaunchPass(actor._launch!,actor,target,d.CompletedLaunch!,pair.Frame,trace);
            if(bb)
            {
                // actionPrepare makes 20 visible to -1 but never runs its
                // velocity controller before the source can select 105.
                d=target.Prepare(d,input);
                input.Add("BB");
            }
            pass.UseMotion(next,bb,cursor.LastBack+1);
            var random=new SourceRandomFrame(pair.Random);
            int seat=d.CompletedLaunch!.Seat;
            bool actorFirst=RootPriority(a)==RootPriority(d)?seat==0:RootPriority(a)>RootPriority(d);
            void Peer()=>a=actor.ActRoot(a,d,[],seat,pair.Frame,null,target.SourceFront,random,trace);
            if(actorFirst)Peer();
            d=target.ActRoot(d,a,input,1-seat,pair.Frame,null,actor.SourceFront,random,trace,launch:pass);
            if(!actorFirst)Peer();
            next=pass.FreeMotion!;
            if(next.Dash==null)throw new ArgumentException("No source BB selection.");
            if(d.State==0)next=next.FinishDash();
            // No HitDef or push is possible in this isolated, separating
            // interval. Retreat AIRs are not attack/hurt collision profiles.
            if(a.Attack!=null || d.Attack!=null || a.State!=0 || d.State is not (105 or 106 or 0) ||
               (F(d.PositionX)-F(a.PositionX))*a.Facing<actor.SourceFront+target.SourceFront)
                throw new ArgumentException("Unproved competition during retreat.");
            result=FinishMixed(first,second,pair,seat==0?a:d,seat==0?d:a,random,trace,false,true,true,true,null);
        }
        cast=cast with{Chain=chain with{Sequence=sequence with{Neutral=next}}};
        return result;
    }

    private sealed partial class LaunchPass
    {
        private uint? _guardX;
        private int _lift;
        internal SourceNeutralMotion? FreeMotion {get;private set;}
        internal void UseMotion(SourceNeutralMotion cursor,bool bb,int lift)
        {
            FreeMotion=cursor;
            _doubleBack=bb;
            _lift=lift;
        }

        private SourceGuardDash? ActiveDash
        {
            get=>FreeMotion==null?Data.Route?.Dash:FreeMotion.Dash;
            set
            {
                if(FreeMotion!=null)FreeMotion=FreeMotion with{Dash=value};
                else Route=Route with{Dash=value};
            }
        }

        // Restore validation uses only physical edges, the guard's friction
        // endpoint and source constants. It cannot supply any runtime pose.
        internal void CheckMotion(SourceNeutralMotion n,SourceActualNeutralFrame a,SourceActualNeutralFrame d)
        {
            ValidateReceipts(a,d);
            if(_guardX is not uint x || Route.BackClock?.Frame!=Route.End ||
               n.Clock.Frame<Route.End || n.Clock.Frame>=SourceLaunch.RouteLimit)
                throw new ArgumentException("Invalid neutral origin.");
            uint vx=0;
            var walk=target._walk;
            var m=SourceNeutralMotion.Start(Route);
            void Move(uint dx)=>x=SourceFloat32.Add(x,d.Facing==1?dx:SourceFloat32.Negate(dx));
            void Ground(uint velocity)
            {
                var step=walk.StandMotion(velocity);
                Move(step.LocalDisplacementX);
                vx=step.VelocityAfterX;
            }
            var chase=d.Pursuit;
            uint startX=CheckApproach(n,a,chase);
            SourceAirImpact? expected=null;
            SourceReplyRun? proof=null;
            var history=chase?.Run;
            var intercept=lib.Intercept;
            if(history!=null && (intercept==null || chase!.Hit==null || history.First<=chase.Hit.Boundary.Frame))
                throw new ArgumentException("Foreign running pursuit.");
            int state=0,previous=140,age=1,air=1;
            if(Route.Exit is {Walk:>=0} start)
            {
                for(int t=start.Walk;t<Route.End;t++)Ground(walk.BackBits);
                Ground(vx);
                previous=20;
            }
            void Pose(int id,int from)
            {
                state=id;
                previous=from;
                age=air=0;
            }
            for(int t=Route.End+1;t<=n.Clock.Frame;t++)
            {
                int before=state;
                uint beforeX=x;
                int lift=m.LastBack+1;
                bool back=n.Held(t);
                m=m.Sample(t,back,out bool bb);
                if(chase?.Drive is {} drive && t==drive.Press &&
                   !RecoveryDirection(expected?.Pose))
                    throw new ArgumentException("Premature recovery input.");
                if(history!=null && t>=history.First)
                {
                    if(expected==null || back || bb)throw new ArgumentException("Competing intercept prefix.");
                    bool forward=t<=(history.Far?.FirstHold.Frame??history.First) ||
                        history.Second>=0 && t>=history.Second &&
                        proof?.Impact==null && (history.Release is {} e?t<e.Frame:t!=history.Back);
                    bool holdingBack=history.Release is {BackFrom:>=0} edge?t>=edge.BackFrom && t<=history.Back:t==history.Back;
                    proof=intercept!.Sample(proof,chase! with{Hit=expected},t,forward,holdingBack);
                    if(proof.Running)
                        proof=intercept.Move(proof,t,a.Facing,startX,expected.Pose.State==600,null);
                }
                if(expected is {Pose.State:>0})
                {
                    var reply=chase!.Hit!.Reply;
                    if(reply?.Press==t || expected.Pose.State==600)
                    {
                        if(lib.Reply==null || chase.Drive!=null || reply==null)
                            throw new ArgumentException("Unbound aerial action.");
                        if(reply.Press==t)
                        {
                            if(!ReplyWindow(chase with{Hit=expected}))
                                throw new ArgumentException("Wrong aerial command clock.");
                            if(expected.Pose.State==5030)
                                expected=expected with{Pose=lib.AirNormal!.Step(expected.Pose,d.Facing,null,true)};
                            expected=lib.Reply.Select(expected,t,Seat(d),null);
                        }
                        if(proof?.Impact is not {} landed || landed.Age>landed.Pause)
                            expected=lib.Reply.Advance(expected,d.Facing,lib.AirNormal!,null);
                    }
                    else expected=expected with{Pose=lib.AirNormal!.Step(expected.Pose,d.Facing,null)};
                    if(proof?.Running==true)proof=intercept!.CheckContact(proof,ref expected,t,a.Facing,null);
                    var pose=expected.Pose;
                    expected=expected with{Pose=pose,Voice=t-expected.Boundary.Frame>=2?chase!.Hit!.Voice:expected.Voice};
                    state=pose.State;
                    age=pose.Time;
                    previous=pose.Previous;
                    air=pose.AirTime;
                    vx=pose.Vx;
                    x=pose.X;
                    if(state==0)m=m with{Dash=null};
                    continue;
                }
                if(bb)
                {
                    if(state!=0)throw new ArgumentException("Non-neutral command origin.");
                    m=m with{Dash=new(lift,t)};
                    Pose(105,20);
                }
                if(m.Dash is {} jump)
                {
                    var p=lib.Retreat!;
                    int impulse=jump.Press+lib.Air[105].Durations[0];
                    if(t==impulse){vx=Bits(p.Vx);jump=jump with{Vy=Bits(p.Vy)};}
                    if(state==105 && t>=impulse && F(jump.Vy)>0 && F(jump.Y)>=0)
                    {
                        Pose(106,105);
                        vx=0;
                        jump=jump with{Land=t,Y=0,Vy=0};
                    }
                    if(state==105)
                    {
                        Move(vx);
                        jump=jump with{Y=SourceFloat32.Add(jump.Y,jump.Vy),
                            Vy=SourceFloat32.Add(jump.Vy,p.Gravity)};
                    }
                    m=m with{Dash=jump};
                    if(state==106 && age==lib.Air[106].Durations.Sum())
                    {
                        m=m.FinishDash();
                        Pose(0,106);
                    }
                }
                else
                {
                    if(state!=(back?20:0))Pose(back?20:0,state);
                    Ground(back?walk.BackBits:age==0?vx:0);
                }
                if(state is 0 or 20 && air>=target.Duration(state==0?0:21))
                    air=walk.LoopStartTick(state==0?0:21)??0;
                age++;
                air++;
                if(chase is {Press:>=0} && t>=chase.Press && expected==null)
                {
                    var root=actor._standard!;
                    if(t==chase.Press)
                    {
                        bool peerFirst=Seat(a)==0;
                        var choice=lib.Choices?.Choose(root,target,startX,peerFirst?beforeX:x,
                            peerFirst?(bb?20:before):state,a.Facing);
                        if(choice!=chase.Choice)throw new ArgumentException("Pursuit distance or action order drift.");
                    }
                    var prog=root.PursuitBody(chase);
                    int elapsed=t-chase.Press+1;
                    if(t==chase.Press && m.Dash==null)
                        throw new ArgumentException("No retreat at strike selection.");
                    if(m.Dash!=null && elapsed>prog._activationTick && elapsed<=prog.Duration(prog.AttackState))
                    {
                        var from=a with{PositionX=startX,State=prog.AttackState,Animation=prog.AttackState,
                            Time=elapsed,AirTime=elapsed,Attack=new(chase.Press,prog._juggle,prog._priority,
                            prog._hitSite,true,chase.Press+prog._activationTick)};
                        var to=d with{State=state,Animation=state,AirTime=air,Time=age,PositionX=x,VelocityX=vx};
                        expected=lib.AirNormal!.Contact(prog,from,to,m.Dash,t,back);
                        if(expected!=null)
                        {
                            if(chase.Hit==null || !prog.ActualActivationAtContact(from,expected.Boundary))
                                throw new ArgumentException("Unrecorded or late airborne hit.");
                            expected=expected with{Voice=Route.Voice};
                            previous=state;
                            state=expected.Pose.State;
                            age=0;
                        }
                    }
                }
            }
            bool walking=false;
            if(chase?.Drive is {} held)
            {
                if(lib.Choices==null || expected==null || held.Press<=expected.Boundary.Frame ||
                   held.Press>n.Clock.Frame || held.Release< -1 || held.Walk< -1 ||
                   held.Release>=0 && (held.Release<=held.Press || held.Release>n.Clock.Frame) ||
                   held.Release<0 && (expected.Pose.State==0 || held.Walk!=n.End))
                    throw new ArgumentException("Invalid recovery direction.");
                walking=held.Walk>=0;
                if(walking)
                {
                    if(held.Release!=-1 || held.Walk!=n.End || expected.Pose is not {State:52,Control:true} ||
                       n.End!=n.Clock.Frame+1)
                        throw new ArgumentException("Invalid landing control handoff.");
                    m=m with{Dash=null};
                }
            }
            int animation=expected is {Pose.State:>0}?expected.Pose.Animation:state==20?21:state;
            if(proof!=history || history!=null && (n.End>=0 && history.Returned<0 ||
               n.End<0 && d.ContactFreeze!=(proof?.Impact?.Freeze??0)))
                throw new ArgumentException("Intercept history drift.");
            if(expected!=chase?.Hit || m!=n with{End=-1} || (n.End>=0 ? !walking && state!=0 || vx!=0 :
               d.State!=state || d.PreviousState!=previous || d.Time!=age ||
               d.Animation!=animation || d.AirTime!=air || d.PositionX!=x || d.VelocityX!=vx))
                throw new ArgumentException("Neutral motion history or pose drift.");
        }
    }
}
