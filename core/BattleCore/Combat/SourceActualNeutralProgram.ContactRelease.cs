using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasContactRelease=>_launch?.Low?.ContactRelease==true;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseContactReleaseSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system)
    {
        var (a,b)=ParseStandingReversalSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system);
        a._launch!.Low!.ContactRelease=true;
        return (a,b);
    }

    private sealed partial class LaunchPass
    {
        private bool FromGuardEnd=>target.HasContactRelease && Route.GuardSample?.State==140;

        // Only one return to cardinal Back, outside even the conservative
        // double-tap margin. The original up edge remains in BackGap.
        private bool CanRetake()=>target.HasContactRelease && Route.BackGap==null &&
            Route.GuardSample is {State:140} first && Route.Released==first.Frame &&
            frame-Route.Released>target.BackTapWindow && Route.Guard!=null;

        private bool ContactInput(ref SourceActualNeutralFrame d,HashSet<string> input)
        {
            if(_down)throw new ArgumentException("Standing contact only.");
            if(frame==Data.Press && _back)
            {
                if(d.State!=0 || d.Signals!.InGuardDistance)throw new ArgumentException("Unexpected threat on walk.");
                Route=Route with{BackStep=true};
                d=target.Prepare(d,input);
                return true;
            }
            if(Route.BackStep || Route.GuardSample!=null && Data.First==null)
            {
                if(input.Count!=0)throw new ArgumentException("Unverified input before recovery.");
                if(d.State==20)d=target.Prepare(d,input);
                return true;
            }
            return false;
        }

        // In the admitted grounded, unpaused, manual input scope, actionRun
        // clears SCF_guard on release. Char.update sets it again for a guard
        // StateDef, including 140. Collision still needs AIR overlap and MA.
        private static SourceGuardSample ObserveGuard(SourceActualNeutralFrame d,bool back,int tick)
        {
            bool guarding=d.State is 130 or 140;
            if(!guarding && (d.State!=0 || back))throw new ArgumentException("Unproved standing impact pose.");
            return new(tick,d.State,d.PreviousState,d.Animation,d.AirTime,back,back,back || guarding);
        }

        // Independently reconstruct the first active element from the entry
        // positions and the recorded physical edges. Never copy this cursor
        // into a live root or use the observation as a contact decision.
        private SourceActualNeutralFrame CheckApproach(SourceActualNeutralFrame d,SourceActualNeutralFrame to,
            int strike,int last,bool done)
        {
            if(Route.Low || Route.Raised!=-1 || Route.Exit!=null || Route.DownGap!=null ||
               Route.BackStep && (last<Data.Press || Route.GuardStart>=0 || Route.Released!=-1 || Route.BackGap!=null) ||
               !Route.BackStep && (Route.GuardStart>=0)!=(last>Data.Press) ||
               (Route.GuardSample!=null)!=(last>=strike) || strike!=Data.Press+2)
                throw new ArgumentException("Unverified guard approach.");
            if(last<Data.Press || !Route.BackStep && last==Data.Press)
            {
                if(d.State!=0 || d.Animation!=0 || d.PositionX!=Data.ReceiverX || d.VelocityX!=0 || Route.Pose!=null)
                    throw new ArgumentException("Guard approach origin drift.");
                return to;
            }
            if(Route.BackStep)
            {
                var walk=target._walk;
                var w=walk.Execute(new(0,0,Data.IdleAirTime%target.Duration(0)+1-target.Duration(0),0,true),true,false);
                uint x=Data.ReceiverX,v=w.VelocityX;
                for(int i=Data.Press;i<=Math.Min(last,strike);i++)
                {
                    int anim=w.Animation;
                    if(i>Data.Press)
                    {
                        int age=i-Data.Press-1;
                        anim=age==0?w.Animation:0;
                        var stand=target._quietStand!.Execute(new(age,anim,1-target.Duration(anim),v,0,true,true,0));
                        if(stand.RequestedState!=null || stand.After.Animation!=0 || stand.After.VelocityY!=0)
                            throw new ArgumentException("Different braking body.");
                        v=stand.After.VelocityX;
                    }
                    var motion=walk.StandMotion(v);
                    uint dx=motion.LocalDisplacementX;
                    x=SourceFloat32.Add(x,d.Facing==1?dx:SourceFloat32.Negate(dx));
                    v=motion.VelocityAfterX;
                }
                bool walking=last==Data.Press;
                if(Route.Pose!=null || last<strike && (d.PositionX!=x || d.VelocityX!=v || d.Time!=1 ||
                   d.AirTime!=1 || d.State!=(walking?20:0) || d.Animation!=(walking?w.Animation:0) ||
                   d.PreviousState!=(walking?0:20)))
                    throw new ArgumentException("Wrong walk or brake cursor.");
                to=to with{State=0,PreviousState=20,Animation=0,AirTime=strike-Data.Press,PositionX=x};
            }
            else
            {
                var pose=target._standingGuard!.Pose;
                var start=pose.Step(pose.Enter(false,true),true,false,true);
                if(last<strike)
                {
                    if(Route.Pose!=start.After || d.State!=120 || d.PreviousState!=0 || d.PositionX!=Data.ReceiverX)
                        throw new ArgumentException("Unverified standing guard start.");
                    return to;
                }
                var body=pose.Step(start.After,Route.BackAt(strike),false,true);
                var p=body.After;
                to=to with{State=p.State,PreviousState=body.SecondTransfer!=null?body.FirstTransfer!.Value:start.After.State,
                    Animation=p.Animation,AirTime=p.ControlTick};
            }
            if(last>=strike && (Route.GuardSample!=ObserveGuard(to,!Route.BackStep && Route.BackAt(strike),strike)
               || !done && last==strike && Data.First!=null && (d.PreviousState!=to.State ||
                   d.Animation!=to.Animation || d.AirTime!=to.AirTime)))
                throw new ArgumentException("Guard flag or contact animation drift.");
            return to;
        }

        private void CheckMiss(SourceActualNeutralFrame d,SourceActualNeutralFrame attacking,int strike,int last,bool done)
        {
            if(last>Data.Press+lib.Air[400].Durations.Sum()+1+lib.Low!.Durations[12] ||
               Route.BackStep || Route.Released!=strike || Route.BackGap!=null || Route.Guard!=null ||
               Route.GuardSample is not {State:140} || Data.Ground!=null)
                throw new ArgumentException("Unverified missed low attack.");
            var pose=target._standingGuard!.Pose;
            var start=pose.Step(pose.Enter(false,true),true,false,true);
            SourceCommonGuardFrame? cursor=start.After;
            int idle=0;
            for(int i=strike;i<=last;i++)
            {
                if(cursor is {} prior)
                {
                    var step=pose.Step(prior,false,false,true);
                    cursor=step.ReturnState==null?step.After:null;
                }
                if(cursor==null)idle++;
                int age=i-Data.Press+1;
                if(age>lib.Air[400].Durations.Sum())continue;
                var victim=d with{PositionX=Data.ReceiverX,Animation=cursor?.Animation??0,AirTime=cursor?.ControlTick??idle};
                if(Strike(attacking with{AirTime=age},victim,i,SourceAmount(400),0,cursor!=null)!=null)
                    throw new ArgumentException("Missing active contact.");
            }
            if(Route.Pose!=cursor || !done && (d.State!=(cursor?.State??0) || d.PreviousState!=(cursor!=null?130:140) ||
               d.Time!=(cursor?.Time??idle) || d.Animation!=(cursor?.Animation??0) || d.AirTime!=(cursor?.ControlTick??idle) ||
               d.PositionX!=Data.ReceiverX || d.VelocityX!=0))
                throw new ArgumentException("Missed guard exit drift.");
        }
    }
}
