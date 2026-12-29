using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasGuardWalk=>_launch?.Retreat!=null;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseGuardWalkSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat)
    {
        if(Convert.ToHexString(SHA256.HashData(retreat))!="163528AB51F41446E1BE2FA6F4AB75860BDC6B9E350665EDB38C839D01230EB1")
            throw new ArgumentException("Unknown retreat source.");
        var (a,b)=ParseGuardRetakeSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system);
        using var doc=JsonDocument.Parse(retreat);
        var d=doc.RootElement.Clone();
        if(d.GetProperty("owner").GetProperty("archiveSha256").GetString()!=a._archiveSha256 ||
           d.GetProperty("window").GetInt32()!=a.BackTapWindow)
            throw new ArgumentException("Retreat owner or command drift.");
        var lib=a._launch!;
        lib.Retreat=new(d);
        foreach(var row in d.GetProperty("animations").EnumerateArray())
            lib.Air.Add(row.GetProperty("action").GetInt32(),new(row.GetProperty("durations").Deserialize<int[]>()!,[],[]));
        foreach(var state in d.GetProperty("bodies").EnumerateArray())
            lib.States.Add(state.GetProperty("state").GetInt32(),state);
        return (a,b);
    }

    private sealed class RetreatLibrary(JsonElement d)
    {
        internal readonly int Site=d.GetProperty("site").GetInt32();
        internal readonly float Vx=d.GetProperty("speed")[0].GetSingle(),Vy=d.GetProperty("speed")[1].GetSingle();
        internal readonly uint Gravity=Bits(d.GetProperty("gravity").GetSingle());
    }

    // The ordinary -1 runs before guard release. Only the nested -1 on
    // recovery and the first controlled action can transfer to a backstep.
    private static bool ReturnDecision(SourceLaunchRoute route,int tick)=>
        route.Reversal is {Press:-1} w && (route.Guard is {Hit:-1,Reaction.State:151} ||
            w.Return==tick-1 && route.Pose is {State:140,Time:1,Control:true});

    internal bool GuardReturnEdge(SourceActualNeutralHostState h)
    {
        if(!HasGuardWalk || !HasQuietSource || h.LastDirection!=0 ||
           h.PublicRound?.Cast?.Chain?.Sequence?.Launch is not
             {Crouched:true,First:{Damage:0},Route:{GuardSample:{State:120},BackClock:{Held:false} clock,
                 Dash:null,Reversal:{Press:-1}} route} || h.LastBackFrame!=route.Released-1 ||
           clock.Window!=BackTapWindow || route.Released<=route.GuardStart)return false;
        clock.Advance(h.Frame,true,false,out bool complete);
        if(complete)return route.BackGap!=null && ReturnDecision(route,h.Frame);
        return route.BackGap==null && (route.Guard!=null || ReturnDecision(route,h.Frame));
    }

    private sealed partial class LaunchPass
    {
        private bool _doubleBack;

        // Walk selection precedes globals. At a nested selection the guard
        // body has already run and must not be integrated a second time.
        private bool PrepareRetreat(ref SourceActualNeutralFrame d,HashSet<string> input)
        {
            if(Route.Dash is {} dash)
            {
                if(input.Count!=0 && (!_back || Route.Released>=0 || frame>=dash.Press+lib.Air[105].Durations[0]))
                    throw new ArgumentException("Unlinked input during retreat.");
                if(!_back && Route.Released<0)Route=Route with{Released=frame};
                return true;
            }
            if(_doubleBack)
            {
                if(!_back || !input.SetEquals(["holdback"]) || Route.Released<0)
                    throw new ArgumentException("Unbound retreat command.");
                if(Route.Guard==null)Transfer(ref d,20);
                input.Add("BB");
                return true;
            }
            if(Route.Reversal is not {Press:-1,Return:>=0} w || input.Contains(target.AttackEdge))return false;
            if(d.Signals!.InGuardDistance || _down)throw new ArgumentException("New threat on recovery.");
            if(d.State==20 && Route.Exit?.Walk>=0)
            {
                if(_back && d.Time>=MaxRetreat)throw new ArgumentException("Unverified extended walk.");
                if(!_back)Route=Route with{Released=frame};
                d=target.Prepare(d,input);
                return true;
            }
            if(d.State!=140 || Route.Pose is not {Control:true,Posture:"S"} || Route.Exit!=null)
                throw new ArgumentException("Invalid standing guard exit.");
            if(!_back)
            {
                if(Route.Released<0)Route=Route with{Released=frame};
                return true;
            }
            if(frame!=w.Return+1 || d.Time!=1 || Route.Released>=0 && Route.BackGap!=null)
                throw new ArgumentException("Unlinked walk after recovery.");
            if(Route.Released>=0)Route=Route with{BackGap=new(Route.Released,frame),Released=-1};
            Route=Route with{Exit=new(w.Return,Walk:frame),Pose=null};
            Transfer(ref d,20);
            return true;
        }

        private bool BeginDash(int site,JsonElement effect,ref SourceActualNeutralFrame f)
        {
            int state=effect.GetProperty("value").GetInt32();
            if(site!=lib.Retreat!.Site || state!=105 || Route.Dash!=null || Route.BackGap==null ||
               f.State!=(_nested?140:20) || f.VelocityX!=0 || Route.Released<=Route.BackGap.Press)
                throw new ArgumentException("Wrong source retreat selection.");
            Route=Route with{Dash=new(Route.Released,frame),Released=-1,Pose=null};
            Transfer(ref f,state);
            f=f with{Animation=state,AirTime=0};
            trace.animWrites++;
            trace.requests.Add(new(Defender,state,site,"start"));
            return true;
        }

        internal bool DashBody(ref SourceActualNeutralFrame f,Func<JsonElement,object> eval)
        {
            // The two AIR clocks and both controller lists belong to the
            // receiver. A ChangeState immediately starts the next body.
            if(Route.Dash==null || Seat(f)!=Defender)throw new ArgumentException("Orphan retreat.");
            for(int depth=0;depth<2;depth++)
            {
                int state=f.State;
                foreach(var op in lib.States[state].GetProperty("controllers").EnumerateArray())
                {
                    trace.sites++;
                    if(!op.GetProperty("terms").EnumerateArray().All(term=>(float)eval(term)!=0))continue;
                    int site=op.GetProperty("line").GetInt32();
                    var e=op.GetProperty("effect");
                    float Read(string key)=>(float)eval(e.GetProperty(key));
                    var air=Route.Dash!;
                    switch(op.GetProperty("kind").GetString())
                    {
                        case "playsnd":
                            var pair=e.GetProperty("sound");
                            trace.requests.Add(new(Defender,state,site,"sound",pair[0].GetInt32(),pair[1].GetInt32(),-1));
                            break;
                        case "velset":
                            f=f with{VelocityX=Bits(Read("x"))};
                            Route=Route with{Dash=air with{Vy=Bits(Read("y"))}};
                            break;
                        case "posset":
                            Route=Route with{Dash=air with{Y=Bits(Read("y"))}};
                            break;
                        case "makedust":
                            var pos=e.GetProperty("offset");
                            trace.requests.Add(new(Defender,state,site,"aux")
                                {Aux=new("makedust",site,pos[0].GetInt32(),pos[1].GetInt32(),e.GetProperty("spacing").GetInt32(),0)});
                            break;
                        case "changestate":
                            int next=(int)Read("value");
                            if(state==106 && next==0 && Read("ctrl")==1)
                            {
                                Transfer(ref f,next);
                                return false;
                            }
                            if(state!=105 || next!=106)throw new ArgumentException("Unlinked retreat transfer.");
                            Transfer(ref f,next);
                            f=f with{Animation=next,AirTime=0};
                            Route=Route with{Dash=air with{Land=frame}};
                            trace.animWrites++;
                            break;
                        default:throw new ArgumentException("Unlinked retreat operation.");
                    }
                    if(f.State!=state)break;
                }
                if(f.State!=state)continue;
                if(state==105)
                {
                    var air=Route.Dash!;
                    uint dx=f.Facing==1?f.VelocityX:SourceFloat32.Negate(f.VelocityX);
                    f=f with{PositionX=SourceFloat32.Add(f.PositionX,dx)};
                    Route=Route with{Dash=air with{Y=SourceFloat32.Add(air.Y,air.Vy),
                        Vy=SourceFloat32.Add(air.Vy,lib.Retreat!.Gravity)}};
                }
                else if(state!=106 || f.VelocityX!=0)throw new ArgumentException("Unlinked landing.");
                f=f with{Time=f.Time+1,AirTime=f.AirTime+1};
                return true;
            }
            throw new ArgumentException("Retreat transition limit.");
        }

        private void ValidateGuardExit(SourceGuardReversal w,int leave,int last)
        {
            if(!target.HasGuardWalk || Route.BackClock==null || Route.Low || Route.DownGap!=null ||
               w!=new SourceGuardReversal(PreviousControl:Route.Dash==null ||
                     last==leave || last==Route.End,Return:leave) ||
               Route.Dash!=null && Route.Exit!=null)
                throw new ArgumentException("Guard exit command drift.");
        }

        // Reintegrate the physical segment independently on restore. Start
        // from guard friction. Landing tests read pre-integration Y and Vy.
        private int ValidateDash(SourceActualNeutralFrame d,SourceGuardDash dash,int leave,int last,uint x)
        {
            if(Route.BackGap is not {} gap || dash.Lift<=gap.Press || dash.Lift>=dash.Press ||
               dash.Press<leave || dash.Press>leave+1 || dash.Press>last || Route.Pose!=null ||
               Route.Released>=0 && (Route.Released<=dash.Press || Route.Released>dash.Press+lib.Air[105].Durations[0]) ||
               Route.Released<0 && last>=dash.Press+lib.Air[105].Durations[0])
                throw new ArgumentException("Invalid BB edges.");
            int impulse=dash.Press+lib.Air[105].Durations[0];
            var p=lib.Retreat!;
            uint vx=0,y=0,vy=0;
            int land=-1;
            for(int i=dash.Press;i<=last;i++)
            {
                if(i==impulse){vx=Bits(p.Vx);vy=Bits(p.Vy);}
                if(i>=impulse && F(vy)>0 && F(y)>=0){land=i;vx=y=vy=0;break;}
                x=SourceFloat32.Add(x,d.Facing==1?vx:SourceFloat32.Negate(vx));
                y=SourceFloat32.Add(y,vy);
                vy=SourceFloat32.Add(vy,p.Gravity);
            }
            int end=land<0?int.MaxValue:land+lib.Air[106].Durations.Sum();
            int state=land<0?105:106;
            int previous=land>=0?105:dash.Press==leave?140:20;
            if(dash.Y!=y || dash.Vy!=vy || dash.Land!=land ||
               Route.End<0 && (last>=end || d.State!=state || d.PreviousState!=previous ||
                 d.Animation!=state || d.AirTime!=d.Time || d.Time!=last-(land<0?dash.Press:land)+1 ||
                 d.PositionX!=x || d.VelocityX!=vx))
                throw new ArgumentException("Retreat physics drift.");
            return end;
        }
    }
}
