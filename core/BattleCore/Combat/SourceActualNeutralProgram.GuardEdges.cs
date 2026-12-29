using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasGuardEdges=>_launch?.Low?.GuardEdges==true;

    // Same pinned owners, commands, AIR and controllers. Only the host input
    // contract and its checkpoint schema change.
    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseGuardEdgeSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low)
    {
        var (a,b)=ParseLowNormalSession(pair,subject,peer,cast,recovery,session,commands,recast,
            close,release,launch,routes,exit,low);
        // The close and far normal variants share this same per-session library.
        a._launch!.Low!.GuardEdges=true;
        return (a,b);
    }

    // input.go InputBuffer.State: /$B matches DB, but plain B in B,B
    // conflicts with Down. Admit a short return only with uninterrupted
    // Down from the original low guard, and only during this impact.
    internal bool IsContinuousDownReturn(SourceActualNeutralHostState prior)=>
        HasGuardEdges && HasQuietSource && prior.PublicRound?.Cast?.Chain?.Sequence?.Launch is
        {Crouched:true,Route:{Low:true,Guard:not null,Released:>=0,Raised:-1,BackGap:null,DownGap:null}};

    private sealed partial class LaunchPass
    {
        private void ChangeGuardKeys(ref SourceActualNeutralFrame d)
        {
            if(Route.Guard!=null)
            {
                // A cardinal re-press needs a proven expired command.
                // A diagonal return has its own continuous Down proof.
                if(_back && !_down && (Route.Released>=0 || Route.DownGap!=null) && !CanRetake())
                    throw new ArgumentException("Unproved cardinal Back change.");
                (int,SourceGuardGap?) Sample(bool held,int up,SourceGuardGap? gap)
                {
                    if(!held)return (up<0?frame:up,gap);
                    if(up<0)return (up,gap);
                    if(gap!=null)throw new ArgumentException("Second guard re-press.");
                    return (-1,new(up,frame));
                }
                var (released,back)=Sample(_back,Route.Released,Route.BackGap);
                var (raised,down)=Route.Low?Sample(_down,Route.Raised,Route.DownGap):(-1,null);
                Route=Route with{Released=released,Raised=raised,BackGap=back,DownGap=down};
                return;
            }
            // Pre-contact 120 keeps its initial guard chord. A standing 140
            // reached with Back held may walk on the following action.
            if(d.State!=140)
            {
                if(target.HasContactRelease && d.State==120 && !_back && !_down && !Route.Low)
                {
                    Route=Route with{Released=frame};
                    return;
                }
                if(d.State!=120 || _down!=Route.Low || !_back)
                    throw new ArgumentException("Guard must hold through contact.");
                return;
            }
            if(_down || d.Animation!=140 || Route.Low && Route.Raised<0 || d.Signals!.InGuardDistance)
                throw new ArgumentException("Unlinked direction during standing guard end.");
            if(!_back)
            {
                if(Route.Released<0)Route=Route with{Released=frame};
                return;
            }
            if(Route.Released>=0 || d.Time!=1 || Route.Pose is not {Control:true,Posture:"S"})
                throw new ArgumentException("Unproved walk from guard.");
            Route=Route with{Exit=new(frame-d.Time,Walk:frame),Pose=null};
            Transfer(ref d,20);
        }

        // Revalidate the physical edges on restore, including the interval
        // in which a direction was absent. Do not derive the inputs from pose.
        private void CheckGuardKeys(int strike,int last,bool block)
        {
            if(!target.HasGuardEdges && (Route.DownGap!=null || Route.BackGap!=null || Route.Raised!=Route.Released))
                throw new ArgumentException("Unowned guard edges.");
            bool standing=target.HasContactRelease && !Route.Low && block;
            int first=standing?strike:strike+1;
            void Check(int up,SourceGuardGap? gap)
            {
                if(up< -1 || up>=0 && (!block || up<first || up>last) ||
                   gap!=null && (!block || gap.Lift<first || gap.Lift>=gap.Press || gap.Press>last ||
                       up>=0 && up<=gap.Press))
                    throw new ArgumentException("Guard key order drift.");
            }
            Check(Route.Raised,Route.DownGap);
            Check(Route.Released,Route.BackGap);
            bool sampled=CheckGuardTap(strike,last);
            if(standing)
            {
                if(Route.DownGap!=null || Route.Raised!=-1 || !sampled && Route.BackGap is {} repeated &&
                   (repeated.Lift!=strike || !RetakeOutsideWindow(repeated.Lift,repeated.Press)))
                    throw new ArgumentException("Unproved standing re-press.");
                return;
            }
            if(Route.DownGap!=null && Route.Raised>=0 && Route.BackAt(Route.Raised) ||
               Route.BackGap is {} b && (!Route.DownAt(b.Press) ||
                   b.Press-b.Lift<=target.BackTapWindow && Route.DownGap is {} d && d.Lift<=b.Press))
                throw new ArgumentException("Unverified double Back.");
        }

        private int ValidateStandReturn(SourceActualNeutralFrame d,int leave,int last,uint x)
        {
            bool done=Route.End>=0;
            if(Route.Exit==null)
            {
                int end=leave+target._standingGuard!.Pose.Duration(140);
                if(FirstWalk(leave,last)>=0 || !done && (last>=end || Route.Pose==null ||
                   d.State!=140 || d.PreviousState!=130 || d.Time!=frame-leave || d.Animation!=140 ||
                   d.PositionX!=x || d.AirTime!=d.Time))
                    throw new ArgumentException("Wrong lifted return.");
                return end;
            }
            var e=Route.Exit;
            if(!target.HasGuardEdges || e.Start!=leave || e.Held!=-1 || e.Walk!=FirstWalk(leave,last) || e.Walk<0 ||
               !Route.BackAt(e.Walk) || last<e.Walk || Route.Pose!=null ||
               done!=(Route.Released>=0) || last-e.Walk+(done?0:1)>MaxRetreat)
                throw new ArgumentException("Invalid guard walk boundary.");
            if(done)return Route.Released;
            var walk=target._walk;
            var motion=walk.StandMotion(walk.BackBits);
            uint dx=d.Facing==1?motion.LocalDisplacementX:SourceFloat32.Negate(motion.LocalDisplacementX);
            for(int i=e.Walk;i<=last;i++)x=SourceFloat32.Add(x,dx);
            if(d.State!=20 || d.PreviousState!=140 || d.Time!=frame-e.Walk || d.Animation!=21 ||
               d.AirTime!=d.Time || d.PositionX!=x || d.VelocityX!=motion.VelocityAfterX)
                throw new ArgumentException("Guard walk motion drift.");
            return int.MaxValue;
        }
    }
}
