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

    // A missed X has no payment. Bind its origin to the same independently
    // reconstructed approach as a hit, even after another root has acted.
    // CheckSelections then re-evaluates each active box against this idle AIR.
    private void CheckFollowUp(SourceActualNeutralProgram peer,SourceNormalSequence sequence,
        SourceNeutralMotion motion,SourceActualNeutralFrame fighter)
    {
        if(motion.End<0 || fighter.Pursuit?.Run is not {Far.LateStart:true} run)return;
        bool active=HasActiveIntercept && run.Far.ActiveTick>0;
        bool missed=active && run.Impact==null && run.Body is {Previous:101} &&
            run.Far.Returned>=0 && run.Release is {BackFrom:-1};
        if(!missed && run.Impact is not {Paid:true,Blocked:false,Returned:>=0} || run.Body is not {State:0} idle ||
           run.Returned>=motion.End || run.Push!=null || fighter.Pursuit.Hit?.Pose is not {State:0} landing)
            throw new ArgumentException("Unresolved pursuit before walk.");
        var first=sequence.Last;
        if(first==null || first.Frame<motion.End)return;
        int remaining=sequence.ButtonLimit;
        while(first.Earlier is {} prior && prior.Frame>=motion.End)
        {
            if(--remaining<=0 || prior.Frame>=first.Frame)throw new ArgumentException("Invalid choice order.");
            first=prior;
        }
        if(first.Motion is not {VelocityX:0,Command:null} edge || edge.Back!=motion.LastBack ||
           first.Attacker!=Seat(fighter) || first.DefenderX!=idle.X ||
           edge.Forward<motion.End || first.Frame-edge.Forward-1!=edge.Time ||
           edge.Time<=SourceWalkRelease.CoastLimit || first.Frame>=SourceLaunch.RouteLimit)
            throw new ArgumentException("Unverified standing follow-up.");

        int air=1;
        for(int t=run.Returned;t<first.Frame;t++)
            air=1+(air>=peer.Duration(0)?peer._walk.LoopStartTick(0)??0:air);
        uint x=landing.X;
        void Advance(uint dx)=>x=SourceFloat32.Add(x,fighter.Facing==1?dx:SourceFloat32.Negate(dx));
        var step=_walk.StandMotion(_walk.ForwardBits);
        int clock=0;
        for(int t=motion.End;t<=edge.Forward;t++)
        {
            Advance(step.LocalDisplacementX);
            clock=1+(clock>=Duration(20)?_walk.LoopStartTick(20)??0:clock);
        }
        // The first quiet body still sees the outgoing walk animation.
        uint v=step.VelocityAfterX;
        for(int t=0;t<edge.Time && v!=0;t++)
        {
            int anim=t==0?20:0;
            var body=_quietStand!.Execute(new(t,anim,(t==0?clock:t)-Duration(anim),v,0,true,true,0));
            if(body.RequestedState!=null || body.After.Animation!=0 || body.After.VelocityY!=0)
                throw new ArgumentException("Unverified walk exit.");
            var coast=_walk.StandMotion(body.After.VelocityX);
            Advance(coast.LocalDisplacementX);
            v=coast.VelocityAfterX;
        }
        float gap=fighter.Facing*(F(idle.X)-F(x));
        var selected=active?AtDistance(gap,peer):this;
        if(first.State!=selected.AttackState || x!=first.AttackerX || v!=edge.VelocityX ||
           air!=first.IdleAirTime || gap<SourceFront+peer.SourceFront)
            throw new ArgumentException("Invalid recovered standing origin.");
    }
}
