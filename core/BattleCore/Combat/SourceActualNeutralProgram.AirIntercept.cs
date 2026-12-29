using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceRunPose(int State,int Previous,int Time,int Animation,int AirTime,uint X,uint Vx)
{
    internal bool Matches(SourceActualNeutralFrame f)=>f.State==State && f.PreviousState==Previous &&
        f.Time==Time && f.Animation==Animation && f.AirTime==AirTime && f.PositionX==X && f.VelocityX==Vx;
    internal SourceActualNeutralFrame Apply(SourceActualNeutralFrame f)=>f with{State=State,PreviousState=Previous,
        Time=Time,Animation=Animation,AirTime=AirTime,PositionX=X,VelocityX=Vx};
}

public sealed record SourceReplyImpact(SourceActualContactBoundary Boundary,int Damage,int Gain,int Give,
    int Pause,int Age,SourceGroundHitClockFrame? Ground,SourceGuardClockFrame? Guard,
    SourceCommonGuardFrame? Exit=null,int Returned=-1)
{
    // Releasing Forward does not cancel the attack type until the
    // authored brake actually executes. Keep this fact through recovery.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool HitBeforeBrake {get;init;}
    public bool Blocked=>Guard.HasValue;
    public bool Paid=>Age>0;
    public int Freeze=>Math.Max(0,Pause-Age);
    internal bool Target=>Returned<0 && Exit==null;
    internal int Power(int seat)=>Paid?(seat==Boundary.Attacker?Gain:Give):0;
}

public sealed record SourceReplyRun(int First,int Second=-1,int Back=-1,SourceRunPose? Body=null,
    SourceReplyImpact? Impact=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceAirPush? Push {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceRunRelease? Release {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceFarRun? Far {get;init;}
    internal int Returned=>Impact?.Returned??Far?.Returned??-1;
    internal bool Running=>Second>=0 && Returned<0 && Far?.Walking!=true;
    internal bool RunInterrupted=>Impact!=null && (Release==null || Impact.HitBeforeBrake);
    internal bool ValidHistory(SourceActualNeutralHostState h,SourceBackRun? withdrawal)
    {
        if(First<0 || First>=h.Frame || Second>=h.Frame || Back>=h.Frame)return false;
        int last=Release!=null?Release.Frame-1:Second<0?(Far?.FirstHold.Frame??First):Impact==null?h.Frame-1:Impact.Boundary.Frame-(Back>=0?1:0);
        // A later held interval supersedes only Back. The original FF and
        // its release must still match the same physical input history.
        int back=withdrawal==null?(Back>=0?Back:h.Root.Pursuit!.Edge!.Back):
            (withdrawal.Release<0?h.Frame:withdrawal.Release)-1;
        return h.LastForwardFrame==last && h.LastBackFrame==back &&
            h.LastDirection==(back==h.Frame-1?-1:last==h.Frame-1?1:0);
    }
}

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasAirIntercept=>_launch?.Intercept!=null;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseAirInterceptSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept)
    {
        var (d,a)=ParseAirReplySession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices,reply);
        if(Convert.ToHexString(SHA256.HashData(intercept))!="33EAACD3DE893742CA38B1C2A8152CC05DC71071A8D54683B881BAAAD73D2BED")
            throw new ArgumentException("Unknown running opponent.");
        using var doc=JsonDocument.Parse(intercept);
        using var owners=JsonDocument.Parse(session);
        a._launch!.Intercept=new(doc.RootElement,owners.RootElement,d,a);
        return (d,a);
    }

    private sealed partial class InterceptLibrary
    {
        internal AirGroundBodies? Bodies;
        internal RunBrake? Brake;
        internal readonly int Site,Window,Release;
        private readonly int _site,_priority,_damage,_pause,_shake,_slide,_time,_gain,_give;
        private readonly uint _speed;
        private readonly float _velocity;
        private readonly string _payload;
        private readonly JsonElement _ops,_strike,_sparks;
        private readonly Dictionary<int,ContactAir> _air=[];
        private readonly SourceCommonGuardContactProgram _guard;
        private readonly SourceActualNeutralProgram _runner,_fighter;

        internal InterceptLibrary(JsonElement src,JsonElement session,
            SourceActualNeutralProgram fighter,SourceActualNeutralProgram runner)
        {
            _runner=runner;
            _fighter=fighter;
            Site=src.GetProperty("site").GetInt32();
            Window=src.GetProperty("command").GetProperty("time").GetInt32();
            if(src.GetProperty("runner").GetProperty("archiveSha256").GetString()!=runner._archiveSha256 ||
               src.GetProperty("attacker").GetProperty("archiveSha256").GetString()!=fighter._archiveSha256 ||
               Window!=runner.ForwardTapWindow)
                throw new ArgumentException("Incompatible intercept owners.");
            _ops=src.GetProperty("ops").Clone();
            Release=int.Parse(_ops[6].GetProperty("trigger1").GetString()!.Split(">=")[1]);
            _speed=Bits(src.GetProperty("velocity").GetSingle());
            foreach(var row in src.GetProperty("motion").EnumerateArray())
            {
                var hurt=row.GetProperty("hurt").Deserialize<int[][][]>()!.Select(e=>e.Select(
                    b=>new LocalBox(b[0],b[1],b[2],b[3])).ToArray()).ToArray();
                _air.Add(row.GetProperty("action").GetInt32(),new(row.GetProperty("durations").Deserialize<int[]>()!,[],hurt));
            }
            var h=src.GetProperty("hit");
            _site=h.GetProperty("site").GetInt32();
            _payload=src.GetProperty("payload").GetString()!;
            var effect=h.GetProperty("effect");
            _strike=effect.GetProperty("authored").Clone();
            _sparks=src.GetProperty("sparks").Clone();
            _priority=effect.GetProperty("priority").GetInt32();
            _damage=effect.GetProperty("damage").GetInt32();
            _pause=effect.GetProperty("pause")[0].GetInt32()-1;
            _shake=effect.GetProperty("pause")[1].GetInt32();
            _slide=int.Parse(_strike.GetProperty("ground.slidetime").GetString()!);
            _time=int.Parse(_strike.GetProperty("ground.hittime").GetString()!)+1;
            _velocity=float.Parse(_strike.GetProperty("ground.velocity").GetString()!,System.Globalization.CultureInfo.InvariantCulture);
            var power=src.GetProperty("power");
            _gain=(int)(power.GetProperty("default.attack.lifetopowermul").GetSingle()*_damage);
            _give=(int)(power.GetProperty("default.gethit.lifetopowermul").GetSingle()*_damage);
            _guard=SourceCommonGuardContactProgram.Parse(JsonSerializer.SerializeToElement(new{
                format=1,charSha256=session.GetProperty("engine").GetProperty("src/char.go"),
                guardHit=session.GetProperty("roots")[1].GetProperty("guardHit"),receipt=src.GetProperty("guard"),
                dependencyClosed=false,finalLinked=false}));
        }

        private SourceGroundHitClock Ground(int facing)=>new(_runner._hitBody!,
            new(1,0,Bits(_velocity*facing),facing,_slide,_runner._stand,_runner._crouch),
            _shake,_time,_pause,_payload);

        // The first tap is sampled on the last live action of the near punch.
        // It has no control. Only a later released and re-pressed edge may select 100.
        internal SourceReplyRun Sample(SourceReplyRun? before,SourcePursuit p,int frame,bool forward,bool back)
        {
            if(FarEnabled && p.Choice?.State==200)return SampleFar(before,p,frame,forward,back);
            if(p.Choice?.State!=201 || p.Drive!=null || p.Hit is not {Paid:true} hit ||
               p.Press!=hit.Interrupted.Press || hit.Reply is {} reply && reply.Press-hit.Boundary.Frame is <17 or >19 ||
               p.Stop-p.Walk is <9 or >12 || forward && back)
                throw new ArgumentException("Unverified run prefix.");
            if(before==null)
            {
                if(!forward || frame!=p.Press+_runner.PursuitBody(p).Duration(201)+_runner._pause-2)
                    throw new ArgumentException("Wrong forward buffer.");
                return new(frame);
            }
            if(before.Second<0)
            {
                var clock=SourceDoubleTapClock.Begin(Window,before.First);
                bool complete=false;
                for(int i=before.First+1;i<=frame;i++)clock=clock.Advance(i,i==frame && forward,false,out complete);
                int elapsed=frame-before.First;
                if(elapsed>6 || back || forward && (!complete || elapsed<(Bodies==null?3:2) || hit.Reply==null && !ReplyWindow(p)))
                    throw new ArgumentException("Unproved double forward.");
                return forward?before with{Second=frame}:before;
            }
            if(before.Impact!=null)
            {
                if(forward || back)throw new ArgumentException("Unproved post-contact input.");
                return before;
            }
            int time=frame-before.Second;
            if(Brake!=null && time<_air[100].Durations.Sum())
                return Brake.Sample(before,frame,Release,forward,back);
            if(!forward && (!back || time!=Release) || time>=_air[100].Durations.Sum())
                throw new ArgumentException("Unverified run exit.");
            return back?before with{Back=frame}:before;
        }

        private static int Element(ContactAir air,int age)
        {
            for(int i=0;i<air.Durations.Length;i++)
            {
                if(age<air.Durations[i] || air.Durations[i]<0)return i;
                age-=air.Durations[i];
            }
            throw new ArgumentException("Invalid source AIR cursor.");
        }

        internal SourceReplyRun Move(SourceReplyRun run,int frame,int facing,uint startX,bool threat,ActualRunTrace? trace)
        {
            if(!run.Running)return run;
            int seat=facing==1?0:1;
            if(run.Impact!=null)return Recover(run,seat,facing,frame,trace);
            var p=run.Body??new SourceRunPose(100,20,0,100,0,startX,0);
            if(p.State==101)return FinishBrake(run,p,frame,trace);
            if(p.State!=100 || p.Time!=frame-run.Second)throw new ArgumentException("Wrong run clock.");
            bool brake=p.Time>=Release && (run.Release!=null || run.Back==frame);
            bool noWalk=false;
            foreach(var op in _ops.EnumerateArray())
            {
                if(trace!=null){trace.sites++;trace.reads++;}
                int site=op.GetProperty("site").GetInt32();
                switch(op.GetProperty("type").GetString())
                {
                    case "PlaySnd":
                        int elem=int.Parse(op.GetProperty("trigger1").GetString()!.Split('=')[1]);
                        if(p.AirTime==_air[100].Durations.Take(elem-1).Sum())
                        {
                            var sound=op.GetProperty("value").GetString()![1..].Split(',');
                            trace?.requests.Add(new(seat,100,site,"sound",int.Parse(sound[0]),int.Parse(sound[1]),
                                int.Parse(op.GetProperty("channel").GetString()!)));
                        }
                        break;
                    case "StopSnd":
                        if(brake)trace?.requests.Add(new(seat,100,site,"aux"){Aux=new("stopsnd",site,5,0,0,0)});
                        break;
                    case "AssertSpecial":
                        noWalk=true;
                        trace?.requests.Add(new(seat,100,site,"aux"){Aux=new("nowalk",site,1,0,0,0)});
                        break;
                    case "VelSet":p=p with{Vx=_speed};break;
                    case "ChangeState":
                        // Up and longjump are excluded by the physical input domain.
                        if(op.GetProperty("value").GetString()!="101" || !brake)break;
                        // An empty run can reach the authored brake after the
                        // opponent has landed. No guard transfer is available.
                        bool coasting=ActiveIntercept && run.Far is {ActiveTick:>0} &&
                            run.Release is {BackFrom:-1} && run.Back<0 && run.Push==null;
                        if(!noWalk || !threat && !coasting)
                            throw new ArgumentException("Unlinked brake without threat.");
                        // 101 resets X velocity, regains control and has a finite
                        // AIR. The held Back enters 120 before collision.
                        if(Brake!=null)
                        {
                            p=Brake.Enter(p,_air[101].Durations.Sum(),trace);
                            if(run.Back!=frame)return run with{Body=p};
                        }
                        var guard=_runner._standingGuard!.Pose;
                        var pose=guard.Step(guard.Enter(false,true),true,false,threat).After;
                        if(pose.State!=120 || pose.Time!=1 || _air[101].Durations.Sum()<=0)
                            throw new ArgumentException("Unproved guard transfer.");
                        if(trace!=null){int count=Brake==null?2:1;trace.transfers+=count;trace.animWrites+=count;}
                        return run with{Body=new(120,101,pose.Time,pose.Animation,pose.ControlTick,p.X,0)};
                    default:throw new ArgumentException("Unbound run operation.");
                }
            }
            if(!noWalk || p.Vx!=_speed)throw new ArgumentException("Unlinked running motion.");
            var motion=_runner._walk.StandMotion(p.Vx);
            uint dx=motion.LocalDisplacementX;
            return run with{Body=p with{X=SourceFloat32.Add(p.X,facing==1?dx:SourceFloat32.Negate(dx)),
                Vx=motion.VelocityAfterX,Time=p.Time+1,AirTime=p.AirTime+1}};
        }

        internal SourceReplyRun CheckContact(SourceReplyRun run,ref SourceAirImpact hit,int frame,int facing,ActualRunTrace? trace)
        {
            if(!run.Running || run.Impact!=null)return run;
            // A run that started with active boxes can outlast the entire
            // reply. Keep advancing 100 and the finite 101, but never use
            // retired attack boxes against either grounded body.
            if(ActiveIntercept && run.Far is {ActiveTick:>0} && run.Push==null && run.Back<0 &&
               run.Body is {State:100 or 101} ground && hit.Reply is {Active:false} &&
               (hit.Pose is {State:52,Previous:600} or {State:0,Previous:52}) &&
               (F(hit.Pose.X)-F(ground.X))*facing>=_fighter.SourceFront+_runner.SourceFront)
                return run;
            // Landing retires the aerial HitDef during physics, before
            // collision. A stationary brake may finish its last cell here.
            if(FarEnabled && run.Far!=null && run.Body is {State:101} stopped &&
               hit is {Pose.State:52,Pose.Time:1,Reply.Active:false} &&
               stopped.AirTime==_air[101].Durations.Sum() &&
               (F(hit.Pose.X)-F(stopped.X))*facing>=_fighter.SourceFront+_runner.SourceFront)
                return run;
            if(hit.Pose.State!=600 || hit.Reply is not {Active:true} r || r.Attack!.HitDefSite!=_site)
                throw new ArgumentException("Missing live aerial action.");
            var p=run.Body!;
            bool guarded=p.State==120;
            var attack=_fighter._launch!.Reply!.Geometry;
            var hurt=_air[p.Animation];
            int ai=Element(attack,r.Age-1),hi=Element(hurt,p.AirTime-1);
            int seat=facing==1?1:0;
            if(Bodies!=null)
            {
                run=Bodies.Resolve(run,ref hit,frame,facing,attack,ai,hurt,hi);
                p=run.Body!;
            }
            float x=F(hit.Pose.X),z=F(p.X);
            if((x-z)*facing<(Bodies?.Fronts??_runner.SourceFront+_fighter.SourceFront))
                throw new ArgumentException("Unlinked intercept body push.");
            for(int i=0;i<attack.Attack[ai].Length;i++)
            for(int j=0;j<hurt.Hurt[hi].Length;j++)
            {
                var a=attack.Attack[ai][i];
                var b=hurt.Hurt[hi][j];
                float dx=Math.Min(x+(facing<0?a.R:-a.L),z+(facing<0?-b.L:b.R))-
                         Math.Max(x+(facing<0?a.L:-a.R),z+(facing<0?-b.R:b.L));
                float dy=Math.Min(a.B+F(r.Y),b.B)-Math.Max(a.T+F(r.Y),b.T);
                if(dx<0 || dy<0)continue;
                bool interrupted=run.Release!=null && p.State==100;
                if(interrupted && !(ExtendedScan && run.Far!=null && frame-run.Second<Release))
                    throw new ArgumentException("Unproved pre-brake interruption.");
                if(guarded && (!_strike.GetProperty("guardflag").GetString()!.Contains('H') || run.Back!=frame))
                    throw new ArgumentException("Unlinked guard direction.");
                var boundary=new SourceActualContactBoundary(frame,seat,1-seat,_site,ai+1,hi+1,i,j,dx,dy,
                    _fighter.Owner,_payload){ReceiverOwner=_runner.Owner};
                var strike=new SourceReplyImpact(boundary,guarded?0:_damage,guarded?_gain/2:_gain,
                    guarded?_give/2:_give,_pause,0,guarded?null:Ground(facing).Enter(false),
                    guarded?_guard.Enter(false,facing,120):null){HitBeforeBrake=interrupted};
                if(trace!=null)
                {
                    var sound=_strike.GetProperty(guarded?"guardsound":"hitsound").GetString()![1..].Split(',');
                    var spark=_sparks[guarded?1:0];
                    var offset=_strike.GetProperty("sparkxy").GetString()!.Split(',');
                    trace.payments.Add(new("touch",seat,guarded?2:1,1-seat,_priority));
                    trace.requests.Add(new(seat,600,_site,"sound",int.Parse(sound[0]),int.Parse(sound[1]),-1));
                    trace.requests.Add(new(seat,600,_site,"aux"){Aux=new(guarded?"guard-spark":"hit-spark",_site,
                        spark.GetProperty("action").GetInt32(),int.Parse(offset[0]),int.Parse(offset[1]),
                        spark.GetProperty("durations").Deserialize<int[]>()!.Sum())});
                }
                return run with{Impact=strike,Body=p with{Previous=p.State,State=guarded?150:5000,Time=0}};
            }
            if(ExtendedScan && run.Far!=null && p.State==100 && frame-run.Second>=Release)
                throw new ArgumentException("Unlinked extended pursuit without interception.");
            if(guarded || p.State==101 && run.Far==null)throw new ArgumentException("Unlinked unstruck brake.");
            return run;
        }

        private SourceReplyRun Recover(SourceReplyRun run,int seat,int facing,int frame,ActualRunTrace? trace)
        {
            var h=run.Impact!;
            var p=run.Body!;
            int state=p.State;
            h=h with{Age=h.Age+1};
            if(h.Age==1)
            {
                trace?.payments.Add(new("attack",1-seat,h.Gain));
                if(!h.Blocked)trace?.payments.Add(new("damage",seat,h.Damage));
                trace?.payments.Add(new("receive",seat,h.Give));
            }
            bool done=false;
            uint dx=0;
            if(h.Ground is {} ground)
            {
                var step=Ground(facing).Step(ground,false);
                var r=step.After.Reaction;
                if(step.Reaction.Feedback is {} fb)
                    trace?.requests.Add(new(seat,state,0,"aux"){Aux=new("forcefeedback",0,fb.Duration,0,0,0)});
                h=h with{Ground=step.After};
                dx=step.Reaction.LocalDisplacementX;
                p=new(r.State,state==r.State?p.Previous:state,r.Time,r.Animation,r.ControlTick,p.X,r.VelocityX);
                done=step.Reaction.ReturnState==0;
            }
            else
            {
                var pose=_runner._standingGuard!.Pose;
                SourceCommonGuardStep? exit=null;
                if(h.Exit is {} end)exit=pose.Step(end,false,false,false);
                else
                {
                    var step=_guard.Step(h.Guard!.Value,false,false,120);
                    var r=step.After.Reaction;
                    if(step.Reaction.Feedback is {} fb)
                        trace?.requests.Add(new(seat,state,0,"aux"){Aux=new("forcefeedback",0,fb.Duration,0,0,0)});
                    h=h with{Guard=step.After};
                    dx=step.Reaction.LocalDisplacementX;
                    p=new(r.State,state==r.State?p.Previous:state,r.Time,r.Animation,r.ControlTick,p.X,r.VelocityX);
                    if(step.Reaction.ReturnState is int from)
                        exit=pose.FromHitReturn(r,from,false,false,false);
                }
                if(exit is {} e)
                {
                    var g=e.After;
                    h=h with{Exit=g};
                    done=e.ReturnState==0;
                    p=new(g.State,g.State==state?p.Previous:130,g.Time,g.Animation,g.ControlTick,p.X,0);
                }
            }
            // +1 dust uses the previous action's displacement, with spacing 3.
            if((h.Age==1 && !h.Blocked || h.Age>_shake+1 && (h.Age-_shake-2)%3==0) &&
               h.Exit==null && !done && Math.Abs(F(run.Body!.Vx))>=1)
                trace?.requests.Add(new(seat,state,50,"aux"){Aux=new("makedust",50,0,0,3,0)});
            if(done)
            {
                if(dx!=0 || p.Vx!=0)throw new ArgumentException("Unproved moving ground return.");
                h=h with{Returned=frame};
                p=new(0,state,1,0,1,p.X,0);
            }
            else p=p with{X=SourceFloat32.Add(p.X,facing==1?dx:SourceFloat32.Negate(dx))};
            return run with{Impact=h,Body=p};
        }
    }

    private sealed class SprintPass(InterceptLibrary library,SourceReplyRun data,int frame,ActualRunTrace trace)
    {
        internal SourceReplyRun Data=data;
        private bool _entered;
        internal void Select(int target,int site,ref SourceActualNeutralFrame f)
        {
            if(site!=library.Site || target!=100 || f.State!=20 || Data.Second!=frame || _entered)
                throw new ArgumentException("Unverified running selection.");
            _entered=true;
            trace.requests.Add(new(Seat(f),target,site,"start"));
            trace.transfers++;trace.animWrites++;
        }
        internal bool Execute(ref SourceActualNeutralFrame f)
        {
            if((frame==Data.Second)!=_entered)throw new ArgumentException("FF did not select the run.");
            Data=library.Move(Data,frame,f.Facing,f.PositionX,f.Signals!.InGuardDistance,trace);
            f=Data.Body!.Apply(f);
            if(Data.Returned!=frame)return true;
            f=f with{Time=0,AirTime=0,Pursuit=f.Pursuit! with{Run=Data}};
            return false;
        }
    }
}
