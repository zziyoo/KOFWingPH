using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal int LaunchAirFront=>_launch!.Owner.GetProperty("airFront").GetInt32();
    internal bool HasRoutes=>_launch?.Routes!=null;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseLaunchRoutes(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,byte[] routes)
    {
        if(Convert.ToHexString(SHA256.HashData(routes))!="A944A6F37DAFA955F635404579E15B4BB8A37DFDB584263CAC5080C0ECA83F71")
            throw new ArgumentException("Unknown directional branch library.");
        var (a,b)=ParseLaunchSession(pair,subject,peer,cast,recovery,session,commands,recast,close,release,launch);
        using var doc=JsonDocument.Parse(routes);
        using var guard=JsonDocument.Parse(session);
        var r=doc.RootElement.Clone();
        if(r.GetProperty("receiver").GetString()!=a._archiveSha256 ||
           r.GetProperty("attacker").GetProperty("archiveSha256").GetString()!=b._archiveSha256)
            throw new ArgumentException("Unverified guard owners.");
        a._launch!.Routes=new RouteLibrary(a,r,guard.RootElement);
        return (a,b);
    }

    private sealed class RouteLibrary
    {
        internal readonly int AttackHeight,ReceiveHeight;
        internal readonly Dictionary<int,SourceCommonGuardContactProgram> Impacts=[];
        internal readonly Dictionary<int,JsonElement> Rows=[],Posture=[];
        internal RouteLibrary(SourceActualNeutralProgram receiver,JsonElement r,JsonElement session)
        {
            var sizes=r.GetProperty("sizes");
            AttackHeight=sizes[1].GetProperty("height").GetInt32();
            ReceiveHeight=sizes[0].GetProperty("height").GetInt32();
            if(sizes.EnumerateArray().Any(x=>x.GetProperty("weight").GetInt32()!=100 ||
               x.GetProperty("factor").GetSingle()!=1))throw new ArgumentException("Unlinked push weights.");
            var air=receiver._launch!.Air;
            foreach(var n in new[]{120,121,130,131,140,141,150,151})air.Add(n,receiver._contactAir[n]);
            foreach(var row in r.GetProperty("guard").EnumerateArray())
            {
                int n=row.GetProperty("state").GetInt32();
                Rows.Add(n,row);
                Impacts.Add(n,SourceCommonGuardContactProgram.Parse(JsonSerializer.SerializeToElement(new{
                    format=1,charSha256=session.GetProperty("engine").GetProperty("src/char.go"),
                    guardHit=session.GetProperty("roots")[0].GetProperty("guardHit"),
                    receipt=row.GetProperty("receipt"),dependencyClosed=false,finalLinked=false})));
            }
            foreach(var row in r.GetProperty("crouch").EnumerateArray())
                Posture.Add(row.GetProperty("state").GetInt32(),row.GetProperty("controllers"));
            foreach(string key in new[]{"posture","animations"})
            foreach(var row in r.GetProperty(key).EnumerateArray())
            {
                int n=row.GetProperty("action").GetInt32();
                if(n is 121 or 131)continue; // already linked from the same guard owner
                air.Add(n,new(row.GetProperty("durations").Deserialize<int[]>()!,[],[]));
            }
        }
    }

    private sealed partial class LaunchPass
    {
        private bool _back,_down,_enter;
        private SourceLaunchRoute Route
        {
            get=>Data.Route!;
            set=>Data=Data with{Route=value};
        }

        internal void PrepareGuard(ref SourceActualNeutralFrame d,HashSet<string> input,bool down)
        {
            if(Data.Route==null || frame==Data.Start)return;
            _back=input.Contains("holdback");
            _down=down;
            if(Route.BackClock!=null)
            {
                SampleGuardTap(input.Contains(target.AttackEdge));
                if(target.HasGuardWalk && PrepareRetreat(ref d,input))return;
            }
            if(target.HasContactRelease && ContactInput(ref d,input))return;
            if(target.HasReversal)
            {
                PrepareReversal(d,input);
                if(d.Attack!=null)return;
            }
            if(target.HasCrouchExit)
            {
                if(Route.Exit!=null)
                {
                    PrepareExit(ref d,input);
                    return;
                }
                if(Data.Crouched && target.HasGuardEdges && Route.GuardStart>=0)
                {
                    ChangeGuardKeys(ref d);
                    return;
                }
                if(Data.Crouched)
                {
                    if(!target.HasStandingReversal && _back!=down || _back && Route.Released>=0)
                        throw new ArgumentException("Unsupported crouch chord.");
                    if(Route.GuardStart>=0)
                    {
                        if(!_back && Route.Released<0)
                        {
                            if(Route.Guard==null)throw new ArgumentException("Premature guard lift.");
                            Route=Route with{Released=frame,Raised=frame};
                        }
                        return;
                    }
                    if(!_back)return;
                }
                else if(!_back || !down || Data.Latest!=null)
                    throw new ArgumentException("Held guard must outlast the attack.");
            }
            bool lower=false,raise=false;
            if(_back && Route.GuardStart<0)
            {
                if(d.State!=0 || d.VelocityX!=0 || !d.Signals!.InGuardDistance || Data.Latest!=null ||
                   !AdmitsGuardStart(frame))
                    throw new ArgumentException("Unproved late guard entry.");
                Route=Route with{GuardStart=frame,Low=down};
                _enter=true;
                lower=down;
            }
            else if(Route.GuardStart>=0)
            {
                if(_back && Route.Released>=0 || down && (!Route.Low || Route.Raised>=0))
                    throw new ArgumentException("Guard re-entry is not linked.");
                if(Route.Low && Route.Raised<0 && !down)
                {
                    if(!_back || d.State!=131 || !d.Signals!.InGuardDistance)
                        throw new ArgumentException("Unproved crouch exit.");
                    Route=Route with{Raised=frame};
                    _enter=raise=true;
                }
                if(!_back && Route.Released<0)
                {
                    if(Route.Guard==null && !(Route.Raised>=0 && d.State==130))
                        throw new ArgumentException("Unproved guard release.");
                    Route=Route with{Released=frame};
                }
            }
            // The walk/posture pass precedes globals. StateDef anim is
            // applied at the positive-state boundary, before late guard.
            if(raise || lower)
            {
                d=d with{State=lower?10:12,PreviousState=d.State,Time=0};
                trace.transfers++;
            }
        }

        internal bool LateGuard(ref SourceActualNeutralFrame f)
        {
            if(!_enter || Seat(f)!=Defender)return false;
            var pose=target._standingGuard!.Pose;
            var step=pose.Step(pose.Enter(_down,true),_back,_down,f.Signals!.InGuardDistance);
            SetPose(ref f,step,f.State);
            return true;
        }

        private bool ReceiveGuard(ref SourceActualNeutralFrame f,Func<JsonElement,object> eval)
        {
            if(Route.Exit!=null && f.State is 11 or 12)return PostureBody(ref f,eval);
            if(Route.Exit!=null && f.State==20)return false;
            if(f.State is 10 or 12)
            {
                f=f with{Animation=f.State,AirTime=0};
                trace.animWrites++;
                foreach(var c in lib.Routes!.Posture[f.State].EnumerateArray())
                {
                    trace.sites++;
                    if((float)eval(c.GetProperty("trigger"))==0)continue;
                    if(c.GetProperty("kind").GetString()!="velmul")
                        throw new ArgumentException("Unlinked posture transfer.");
                    f=f with{VelocityX=Bits(F(f.VelocityX)*(float)eval(c.GetProperty("effect").GetProperty("x")))};
                }
                if(!LateGuard(ref f))throw new ArgumentException("Unlinked free crouch.");
                return true;
            }
            if(f.State==0)return false;
            var pose=target._standingGuard!.Pose;
            bool threat=f.Signals!.InGuardDistance;
            if(Route.Guard is {} hit)
            {
                var step=lib.Routes!.Impacts[Data.Latest!.State].Step(hit,false,_down,GuardOrigin);
                if(step.Reaction.Feedback is {} cue)
                    trace.requests.Add(new(Defender,f.State,0,"aux"){Aux=new("forcefeedback",0,cue.Duration,0,0,0)});
                var r=step.After.Reaction;
                uint dx=step.Reaction.LocalDisplacementX;
                f=f with{PositionX=SourceFloat32.Add(f.PositionX,f.Facing==1?dx:SourceFloat32.Negate(dx)),
                    VelocityX=r.VelocityX,State=r.State,Time=r.Time,Animation=r.Animation,AirTime=r.ControlTick,
                    PreviousState=f.State==r.State?f.PreviousState:f.State};
                Data=Data with{Shake=step.After.Shake,Hit=step.After.Hit};
                Route=Route with{Guard=step.After};
                if(step.Reaction.ReturnState is not {} exit)return true;
                if(target.HasGuardEdges ? threat || exit is not (130 or 131) :
                   _back && (!Data.Crouched || !_down || threat || exit!=131))
                    throw new ArgumentException("Unlinked held impact exit.");
                // Low vs standing return depends on Down after the common
                // 130/131 transfer, even if Back was already released.
                bool crouch=target.HasGuardEdges?_down:_back;
                Route=Route with{Guard=null,Exit=crouch?new(frame):null};
                var resumed=pose.FromHitReturn(r,exit,_back,_down,threat);
                // A changed posture can cause a second transfer through the opposite guard.
                return SetPose(ref f,resumed,resumed.SecondTransfer!=null?resumed.FirstTransfer!.Value:exit);
            }
            var next=pose.Step(Route.Pose!.Value,_back,_down,threat);
            if(target.HasCrouchExit && next.ReturnState==11)
            {
                // char.go runs the new positive body before posUpdate. The
                // negative states already ran for 140 and must not run twice.
                if(Route.Exit is not {} exit || !_down || f.State!=140 ||
                   next.After.Posture!="C" || next.After.Physics!="C")
                    throw new ArgumentException("Unproved crouch handoff.");
                Route=Route with{Pose=null,Exit=exit with{Held=frame}};
                Transfer(ref f,next.ReturnState.Value);
                return PostureBody(ref f,eval);
            }
            if(target.HasCrouchExit && f.State==131 && next.After.State==140)
            {
                if(threat || !_back || !_down || next.After.Posture!="C")
                    throw new ArgumentException("Unverified guard end.");
                Route=Route with{Exit=new(frame)};
            }
            return SetPose(ref f,next,next.SecondTransfer!=null && target.HasContactRelease
                ?next.FirstTransfer!.Value:f.State);
        }

        private bool SetPose(ref SourceActualNeutralFrame f,SourceCommonGuardStep step,int previous)
        {
            var p=step.After;
            if(step.ReturnState==0)
            {
                Route=Route with{Pose=null};
                f=f with{State=0,PreviousState=p.State,Time=0};
                return false;
            }
            if(step.ReturnState!=null || p.State is not(120 or 130 or 131 or 140) || f.VelocityX!=0)
                throw new ArgumentException("Unproved directional guard.");
            Route=Route with{Pose=p};
            f=f with{State=p.State,Time=p.Time,Animation=p.Animation,AirTime=p.ControlTick,
                PreviousState=p.State==f.State?f.PreviousState:previous};
            return true;
        }

        private void ValidateRoute(SourceActualNeutralFrame a,SourceActualNeutralFrame d)
        {
            Data.CheckSeal();
            if(target.HasCrouchExit)ValidateExit(a,d);
            uint origin=Route.Push?.ReceiverAfter??Data.ReceiverX;
            int expected=0;
            if(a.State is 202 or 203 && a.Time>=ActivationAge(a.State) &&
               (a.State==202?Data.First==null:Data.Second==null))expected=SourceAmount(a.State);
            if(Route.ActiveDamage!=expected || Route.Guard is {} g && (g.Reaction.State!=d.State || g.Reaction.Time!=d.Time ||
                g.Hit!=Data.Hit || g.Shake!=Data.Shake) ||
               Route.Pose is {} p && (p.State!=d.State || p.Animation!=d.Animation || p.Time!=d.Time ||
                   p.ControlTick!=d.AirTime || d.VelocityX!=0) ||
               Route.Push is {} moved && (!Route.Low || moved.Frame>=frame ||
                   Data.Latest!=null && moved.Frame>=Data.Latest.Boundary.Frame) ||
               Data.Latest==null && Route.Exit?.Walk is not >=0 && (d.PositionX!=origin || d.VelocityX!=0) ||
               Data.Second is {Damage:>0} && Data.Recovery==null && d.State!=5000 ||
               Data.ReturnFrame<0 && Data.Recovery!=null && d.State==0)
                throw new ArgumentException("Unproved directional route cursor.");
        }

        // char.go pushDetection requires both overlapping size boxes and
        // intersecting hurt boxes. The active Width only changes the former.
        private SourceLaunchPush? MeasurePush(SourceActualNeutralFrame a,SourceActualNeutralFrame d,
            int tick,float y,int width,SourceLaunchPush? previous)
        {
            var sizes=lib.Routes!;
            int front=(a.State==203?actor.LaunchAirFront:actor.SourceFront)+width;
            float x=F(a.PositionX),z=F(d.PositionX);
            float overlap=a.Facing*((x+a.Facing*front)-(z+d.Facing*target.SourceFront));
            if(overlap<=0 || y< -sizes.ReceiveHeight || y>sizes.AttackHeight)return null;
            var left=lib.Air[a.Animation];
            var right=lib.Air[d.Animation];
            bool intersect=left.Hurt[Element(left,a.AirTime)].Any(u=>
                right.Hurt[Element(right,d.AirTime)].Any(v=>{
                    var ab=World(u,a);
                    var db=World(v,d);
                    return Math.Min(ab.Right,db.Right)>=Math.Max(ab.Left,db.Left) &&
                        Math.Min(ab.Bottom+y,db.Bottom)>=Math.Max(ab.Top+y,db.Top);
                }));
            if(!intersect)return null;
            float delta=overlap*0.5f;
            var before=new SourceBodyPush(Attacker==0?a.PositionX:d.PositionX,
                Attacker==0?d.PositionX:a.PositionX,Bits(overlap));
            return new(tick,before,Bits(x-a.Facing*delta),Bits(z-d.Facing*delta),
                d.Animation,d.AirTime,width,previous);
        }

        private void PushGuard(ref SourceActualNeutralFrame a,ref SourceActualNeutralFrame d)
        {
            if(Data.Route is not {Low:true} || Data.Latest!=null || a.State is not (203 or 204) ||
               d.State is not (120 or 130 or 131 or 140))
                throw new ArgumentException("Unlinked directional push.");
            var push=MeasurePush(a,d,frame,F(Data.Y),Data.Width,Route.Push);
            if(push==null)return;
            Route=Route with{Push=push};
            a=a with{PositionX=push.AttackerAfter};
            d=d with{PositionX=push.ReceiverAfter};
        }

        private void VerifyPush(SourceActualNeutralFrame a,int tick,int state,int time,ref float x,float y)
        {
            for(var item=Data.Route?.Push;item!=null;item=item.Previous)
            {
                if(item.Frame!=tick)continue;
                var attacker=a with{State=state,Animation=state,AirTime=time,PositionX=Bits(x)};
                var defender=a with{Facing=-a.Facing,PositionX=item.Previous?.ReceiverAfter??Data.ReceiverX,
                    Animation=item.ReceiverAnimation,AirTime=item.ReceiverClock};
                if(MeasurePush(attacker,defender,tick,y,item.Width,item.Previous)!=item)
                    throw new ArgumentException("Impossible launch push.");
                x=F(item.AttackerAfter);
                break;
            }
        }

        internal SourceLaunch? Publish(ref SourceActualNeutralFrame a,ref SourceActualNeutralFrame d)
        {
            if(Data.Route==null)return Data;
            if(a.State!=0 || d.State!=0 && d.Attack==null || a.Variables[5]!=0 ||
               Data.Recovery is {ThrowImmune:>0} or {AllImmune:>0})return Data.Seal();
            if(target.HasCrouchExit && !Data.Crouched && Route.Exit==null || Data.Latest is {Paid:false} || Route.ActiveDamage!=0 || Route.Guard!=null || Route.Pose!=null ||
               Route.GuardStart>=0 && Route.Released<0 || Data.Second is {Damage:>0} && Data.ReturnFrame<0)
                throw new ArgumentException("Premature attack retirement.");
            Route=Route with{End=frame,Voice=d.Variables[4]};
            var history=Data.Seal();
            a=a with{CompletedLaunch=history};
            d=d with{CompletedLaunch=history};
            return null;
        }
    }
}
