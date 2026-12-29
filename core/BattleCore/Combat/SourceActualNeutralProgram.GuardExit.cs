using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasCrouchExit=>_launch?.Routes?.Posture.ContainsKey(11)==true;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseCrouchExitSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit)
    {
        if(Convert.ToHexString(SHA256.HashData(exit))!="17669B13188995554A26083DE90CE50B8C362620F2C6048E2C26148F23547597")
            throw new ArgumentException("Unknown crouch owner product.");
        var (a,b)=ParseLaunchRoutes(pair,subject,peer,cast,recovery,session,commands,recast,close,release,launch,routes);
        using var product=JsonDocument.Parse(exit);
        var root=product.RootElement;
        var header=root.GetProperty("header");
        var anim=root.GetProperty("animation");
        if(root.GetProperty("receiver").GetString()!=a._archiveSha256 ||
           header.GetProperty("type").GetString()!="C" || header.GetProperty("physics").GetString()!="C" ||
           header.GetProperty("sprpriority").GetString()!="0" || header.GetProperty("anim").GetString()!="11" ||
           anim.GetProperty("action").GetInt32()!=11 || anim.GetProperty("missing").GetArrayLength()!=0)
            throw new ArgumentException("Unbound crouch header.");
        var lib=a._launch!;
        lib.Air.Add(11,new(anim.GetProperty("durations").Deserialize<int[]>()!,[],[]));
        lib.Routes!.Posture.Add(11,root.GetProperty("controllers").Clone());
        return (a,b);
    }

    private sealed partial class LaunchPass
    {
        // Only falling edges of the entry chord are valid here. Down controls
        // the native stand-up test before -3. Back held one action longer can
        // select the ordinary walk on the next action, and braking still runs.
        private void PrepareExit(ref SourceActualNeutralFrame d,HashSet<string> input)
        {
            var exit=Route.Exit!;
            if(d.Signals!.InGuardDistance || _back && Route.Released>=0 || _down && Route.Raised>=0)
                throw new ArgumentException("New chord during crouch recovery.");
            if(Data.Crouched && (target.HasGuardEdges
                ? d.State!=20 && (_down ? _back!=(Route.Released<0) : _back || d.State==140)
                : _back!=_down || d.State==140 && !_down))
                throw new ArgumentException("Unlinked release before held crouch.");
            if(!_back && Route.Released<0)Route=Route with{Released=frame};
            if(!_down && Route.Raised<0)
            {
                if(d.State is not (140 or 11))throw new ArgumentException("Wrong crouch release origin.");
                Route=Route with{Raised=frame,Pose=null};
                Transfer(ref d,12);
            }
            else if(d.State==12 && _back)
            {
                if(d.Time!=1 || d.VelocityX!=0)throw new ArgumentException("Unlinked delayed walk.");
                Route=Route with{Exit=exit with{Walk=frame}};
                Transfer(ref d,20);
            }
            else if(d.State==20)
            {
                if(_back && d.Time>=MaxRetreat)throw new ArgumentException("Outside measured retreat.");
                d=target.Prepare(d,input);
            }
        }

        private const int MaxRetreat=8;

        private void Transfer(ref SourceActualNeutralFrame f,int state)
        {
            f=f with{State=state,PreviousState=f.State,Time=0};
            trace.transfers++;
        }

        private bool PostureBody(ref SourceActualNeutralFrame f,Func<JsonElement,object> eval,
            Dictionary<int,JsonElement>? local=null)=>
            RunPosture(ref f,eval,local??lib.Routes!.Posture,local!=null,trace);

        private void ValidateExit(SourceActualNeutralFrame a,SourceActualNeutralFrame d)
        {
            if(Route.Exit is not {} exit)
            {
                if(d.State is 11 or 12 or 20 or 140 || Route.Raised>=0 || Route.Released>=0)
                    throw new ArgumentException("Unowned exit state.");
                return;
            }
            if(a.State!=0 || a.PreviousState!=204 || exit.Start!=frame-a.Time+1 ||
               d.Signals!.InGuardDistance || Data.Latest!=null || !Route.Low || Route.Guard!=null)
                throw new ArgumentException("Invalid guard threat boundary.");
            ValidateExitEdges(frame);
            bool Valid(int state,int previous,int since,int anim)=>
                d.State==state && d.PreviousState==previous && d.Time==frame-since &&
                d.Animation==anim && d.AirTime==d.Time;
            if(exit.Walk>=0)
            {
                float x=F(Route.Push?.ReceiverAfter??Data.ReceiverX);
                var walk=target._walk;
                var motion=walk.StandMotion(walk.BackBits);
                for(int i=exit.Walk;i<frame;i++)x+=d.Facing*F(motion.LocalDisplacementX);
                if(!Valid(20,12,exit.Walk,21) || d.VelocityX!=motion.VelocityAfterX || d.PositionX!=Bits(x))
                    throw new ArgumentException("Invalid retreat motion.");
            }
            else if(Route.Raised>=0
                ? !Valid(12,exit.Held>=0?11:140,Route.Raised,12)
                : exit.Held>=0 ? !Valid(11,140,exit.Held,11)
                : !Valid(140,131,exit.Start,141) || Route.Pose is not {Posture:"C",Physics:"C",Control:true})
                throw new ArgumentException("Stale guard end or posture clock.");
        }

        private void ValidateExitEdges(int next)
        {
            var exit=Route.Exit!;
            int terminal=exit.Start+target._standingGuard!.Pose.Duration(141);
            int up=Route.Raised,release=Route.Released;
            bool raised=up>=0;
            int held=next>terminal && (!raised || up>terminal)?terminal:-1;
            int walk=raised && next>up+1 && (release<0 || release>up+1)?up+1:-1;
            if(exit.Start<=Route.GuardStart || exit.Start>=next || up< -1 || release< -1 ||
               raised && (up<=exit.Start || up>=next) || release>=0 && (!target.HasGuardEdges && release<=exit.Start || release>=next && release!=Route.End) ||
               exit.Held!=held || exit.Walk!=walk ||
               Route.End<0 && (raised || held>=0)!=(Route.Pose==null) ||
               walk>=0 && (next-walk>MaxRetreat || release>=0 && Route.End<0) ||
               Route.End<0 && raised && walk<0 && next-up>lib.Air[12].Durations.Sum())
                throw new ArgumentException("Crouch release history mismatch.");
        }

        internal void ValidateExitHistory()
        {
            if(!target.HasCrouchExit || Data.Crouched)return;
            if(Route.Exit is not {} exit || Route.Raised<0 || Route.Released<0 ||
               Data.Latest!=null || !Route.Low || Route.End>=frame ||
               Route.End!=(exit.Walk>=0?Route.Released:Route.Raised+lib.Air[12].Durations.Sum()))
                throw new ArgumentException("Incomplete posture retirement.");
            ValidateExitEdges(Route.End);
        }
    }

    private static bool RunPosture(ref SourceActualNeutralFrame f,Func<JsonElement,object> eval,
        Dictionary<int,JsonElement> controllers,bool low,ActualRunTrace trace)
    {
        int state=f.State;
        if(f.Time==0)
        {
            f=f with{Animation=state,AirTime=0};
            trace.animWrites++;
        }
        foreach(var c in controllers[state].EnumerateArray())
        {
            trace.sites++;
            if((float)eval(c.GetProperty("trigger"))==0)continue;
            var effect=c.GetProperty("effect");
            int Value()=>(int)(float)eval(effect.GetProperty("value"));
            switch(c.GetProperty("kind").GetString())
            {
                case "velmul" when low && state==10:
                    f=f with{VelocityX=Bits(F(f.VelocityX)*(float)eval(effect.GetProperty("x")))};
                    break;
                case "velset":
                    f=f with{VelocityX=Bits((float)eval(effect.GetProperty("x")))};
                    break;
                case "changeanim":
                    int action=Value();
                    if(action!=state)throw new ArgumentException("Unlinked idle animation.");
                    f=f with{Animation=action,AirTime=0};
                    trace.animWrites++;
                    break;
                case "changestate":
                    int next=Value();
                    if(state!=12 || next!=0)throw new ArgumentException("Unproved rise transfer.");
                    f=f with{State=next,PreviousState=f.State,Time=0};
                    trace.transfers++;
                    return false; // execute the receiver's actual standing body
                default:throw new ArgumentException("Unknown posture controller.");
            }
        }
        if(f.VelocityX!=0)throw new ArgumentException("Moving crouch physics is not linked.");
        f=f with{Time=f.Time+1,AirTime=f.AirTime+1};
        return true;
    }
}
