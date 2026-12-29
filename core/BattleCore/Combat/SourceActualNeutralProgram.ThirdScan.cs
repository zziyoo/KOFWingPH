using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseThirdScanSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept)
    {
        var (flyer,runner)=ParseWalkInterceptSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept);
        runner._launch!.Intercept!.ThirdScan=true;
        return (flyer,runner);
    }

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseActiveInterceptSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept)
    {
        var (flyer,runner)=ParseThirdScanSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept);
        runner._launch!.Intercept!.ActiveIntercept=true;
        return (flyer,runner);
    }

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseRunBrakeSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept)
    {
        var (flyer,runner)=ParseActiveInterceptSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept);
        runner._launch!.Intercept!.LateBrake=true;
        return (flyer,runner);
    }

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParsePushRecheckSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept)
    {
        var (flyer,runner)=ParseRunBrakeSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept);
        runner._launch!.Intercept!.PushRecheck=true;
        return (flyer,runner);
    }

    // Maximum uninterrupted walk measured in this profile, in physical
    // input samples. It is independent of the two characters' widths.
    private const int ApproachSamples=34;

    // A missed X has no payment. Bind its origin to the same independently
    // reconstructed approach as a hit, even after another root has acted.
    // CheckSelections then re-evaluates each active box against this idle AIR.
    private void CheckFollowUp(SourceActualNeutralProgram peer,SourceNormalSequence sequence,
        SourceNeutralMotion motion,SourceActualNeutralFrame fighter,SourceActualNeutralFrame opponent,
        SourceActualNeutralHostState? live=null)
    {
        if(motion.End<0 || fighter.Pursuit?.Run is not {Far.LateStart:true} run)return;
        bool active=HasActiveIntercept && run.Far.ActiveTick>0;
        bool missed=active && run.Impact==null && run.Body is {Previous:101} &&
            run.Far.Returned>=0 && run.Release is {BackFrom:-1};
        if(!missed && run.Impact is not {Paid:true,Blocked:false,Returned:>=0} || run.Body is not {State:0} idle ||
           run.Returned>=motion.End || run.Push!=null || fighter.Pursuit.Hit?.Pose is not {State:0} landing)
            throw new ArgumentException("Unresolved pursuit before walk.");
        var first=sequence.Last;
        bool recheck=active && sequence.CanPushRecheck;
        bool pending=first==null || first.Frame<motion.End;
        int end,forward;
        if(pending)
        {
            if(!recheck || live==null)return;
            end=live.Frame;
            forward=live.LastForwardFrame;
        }
        else
        {
            int remaining=sequence.ButtonLimit;
            while(first!.Earlier is {} prior && prior.Frame>=motion.End)
            {
                if(--remaining<=0 || prior.Frame>=first.Frame)throw new ArgumentException("Invalid choice order.");
                first=prior;
            }
            if(first.Motion is not {VelocityX:0,Command:null} edge || edge.Back!=motion.LastBack ||
               first.Attacker!=Seat(fighter) || first.Frame-edge.Forward-1!=edge.Time ||
               edge.Time<=SourceWalkRelease.CoastLimit)
                throw new ArgumentException("Unverified standing follow-up.");
            end=first.Frame;
            forward=edge.Forward;
        }
        if(forward<motion.End || forward>=end || end>=SourceLaunch.RouteLimit ||
           recheck && forward-motion.End>=ApproachSamples)
            throw new ArgumentException("Invalid approach interval.");

        // Replay from the two independently proven return poses. AIR time is
        // one-based after actionRun. The idle root advances even while pushed.
        static int Next(SourceActualNeutralProgram p,int anim,int cursor)=>
            1+(cursor>=p.Duration(anim)?p._walk.LoopStartTick(anim)??0:cursor);
        int air=0;
        for(int t=run.Returned;t<motion.End;t++)air=Next(peer,0,air);
        uint x=landing.X,y=idle.X,v=0;
        var step=_walk.StandMotion(_walk.ForwardBits);
        int clock=0;
        SourceBodyPush? push=null;
        for(int t=motion.End;t<end;t++)
        {
            bool walking=t<=forward;
            int delay=t-forward-1;
            int state=walking?20:0;
            // Once both velocities and the previous overlap have cleared,
            // only the two AIR clocks advance.
            if(!walking && v==0 && push==null)
            {
                clock=Next(this,state,delay==0?0:clock);
                air=Next(peer,0,air);
                continue;
            }
            var stride=step;
            if(!walking)
            {
                // The first quiet body still reads the outgoing walk AIR.
                int anim=delay==0?20:0;
                var body=_quietStand!.Execute(new(delay,anim,clock-Duration(anim),v,0,true,true,0));
                if(body.RequestedState!=null || body.After.Animation!=0 || body.After.VelocityY!=0)
                    throw new ArgumentException("Unverified walk exit.");
                stride=_walk.StandMotion(body.After.VelocityX);
                if(delay==0)clock=0;
            }
            uint dx=stride.LocalDisplacementX;
            x=SourceFloat32.Add(x,fighter.Facing==1?dx:SourceFloat32.Negate(dx));
            v=stride.VelocityAfterX;
            clock=Next(this,state,clock);
            air=Next(peer,0,air);
            if(!recheck)continue;
            var a=fighter with{PositionX=x,State=state,Animation=state,AirTime=clock};
            var b=opponent with{PositionX=y,State=0,Animation=0,AirTime=air};
            push=a.Facing==1?ResolvePush(this,peer,ref a,ref b):ResolvePush(peer,this,ref b,ref a);
            x=a.PositionX;
            y=b.PositionX;
        }
        if(pending)
        {
            bool held=forward==end-1;
            int current=held?20:0;
            if(fighter.State!=current || fighter.Animation!=current || fighter.AirTime!=clock ||
               live!.LastDirection!=(held?1:0) || fighter.PreviousState!=(held?0:20) ||
               fighter.Time!=(held?end-motion.End:end-forward-1) || fighter.VelocityX!=v ||
               fighter.PositionX!=x || opponent.PositionX!=y || opponent.VelocityX!=0 ||
               opponent.State!=0 || opponent.Time!=end-run.Returned || opponent.Animation!=0 || opponent.AirTime!=air || sequence.Push!=push)
                throw new ArgumentException("Recovered walk or push drift.");
            return;
        }
        float gap=fighter.Facing*(F(y)-F(x));
        bool touching=recheck && (fighter.Facing==1
            ?TouchingFronts(this,peer,fighter with{PositionX=x},opponent with{PositionX=y})
            :TouchingFronts(peer,this,opponent with{PositionX=y},fighter with{PositionX=x}));
        var selected=active?AtDistance(gap,peer,touching):this;
        if(first!.State!=selected.AttackState || x!=first.AttackerX || y!=first.DefenderX ||
           v!=first.Motion!.VelocityX || Next(peer,0,air)!=first.IdleAirTime ||
           gap<SourceFront+peer.SourceFront && !touching)
            throw new ArgumentException("Invalid recovered standing origin.");
    }
}
