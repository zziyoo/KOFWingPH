using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private const string LowDigest="6C40BEF42C530036FDEE7C122CE0888C0BFBBFC558E9F95D0A61842480389522";
    internal bool HasLowNormal=>_launch?.Low!=null;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseLowNormalSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low)
    {
        if(Convert.ToHexString(SHA256.HashData(low))!=LowDigest)
            throw new ArgumentException("Unknown low normal product.");
        var (a,b)=ParseCrouchExitSession(pair,subject,peer,cast,recovery,session,commands,recast,close,release,
            launch,routes,exit);
        using var product=JsonDocument.Parse(low);
        using var roots=JsonDocument.Parse(session);
        var d=product.RootElement.Clone();
        if(d.GetProperty("owner").GetProperty("archiveSha256").GetString()!=b._archiveSha256 ||
           d.GetProperty("receiver").GetString()!=a._archiveSha256)
            throw new ArgumentException("Incorrect low normal owner.");
        var lib=a._launch!;
        lib.Low=new(lib,d,roots.RootElement);
        return (a,b);
    }

    private sealed class LowLibrary
    {
        internal bool GuardEdges,Reversal,StandingReversal,ContactRelease,GuardStart,GuardRetake;
        internal readonly int Site,Priority,MissingAge,MissingGroup,MissingIndex;
        // The two owners have different AIR clocks for actions 10, 11 and 12.
        internal readonly Dictionary<int,int> Durations=[];
        internal readonly Dictionary<int,JsonElement> Posture=[];
        internal readonly Dictionary<int,ContactAir> PostureAir=[];
        internal LowLibrary(LaunchLibrary lib,JsonElement d,JsonElement session)
        {
            Site=d.GetProperty("site").GetInt32();
            var attack=d.GetProperty("attack");
            var hit=attack.GetProperty("controllers")[0];
            Priority=int.Parse(hit.GetProperty("effect").GetProperty("authored").GetProperty("priority").GetString()!);
            lib.States.Add(400,attack);
            lib.Hits.Add(400,hit);
            var guard=d.GetProperty("guard");
            lib.Routes!.Rows.Add(400,guard);
            lib.Routes.Impacts.Add(400,SourceCommonGuardContactProgram.Parse(JsonSerializer.SerializeToElement(new{
                format=1,charSha256=session.GetProperty("engine").GetProperty("src/char.go"),
                guardHit=session.GetProperty("roots")[0].GetProperty("guardHit"),
                receipt=guard.GetProperty("receipt"),dependencyClosed=false,finalLinked=false})));
            foreach(var p in d.GetProperty("posture").EnumerateArray())
                Posture.Add(p.GetProperty("state").GetInt32(),p.GetProperty("controllers"));
            foreach(var air in d.GetProperty("animations").EnumerateArray())
            {
                int id=air.GetProperty("action").GetInt32();
                var times=air.GetProperty("durations").Deserialize<int[]>()!;
                if(Posture.ContainsKey(id))
                {
                    Durations.Add(id,times.Sum());
                    PostureAir.Add(id,new(times,Boxes("attack"),Boxes("hurt")));
                    continue;
                }
                if(id==guard.GetProperty("spark").GetInt32())
                {
                    if(!lib.Air[id].Durations.SequenceEqual(times))throw new ArgumentException("Guard spark drift.");
                    continue;
                }
                LocalBox[][] Boxes(string key)=>air.GetProperty(key).Deserialize<int[][][]>()!
                    .Select(t=>t.Select(b=>new LocalBox(b[0],b[1],b[2],b[3])).ToArray()).ToArray();
                lib.Air.Add(id,new(times,Boxes("attack"),Boxes("hurt")));
            }
            var spark=d.GetProperty("hitSpark");
            var timesHit=spark.GetProperty("durations").Deserialize<int[]>()!;
            var absent=spark.GetProperty("missing")[0];
            MissingAge=timesHit.Take(absent[0].GetInt32()).Sum();
            MissingGroup=absent[1].GetInt32();
            MissingIndex=absent[2].GetInt32();
            lib.Air.Add(spark.GetProperty("action").GetInt32(),new(timesHit,[],[]));
        }
    }

    // The same owned spark is requested again by the later standing X.
    // Publish the absent element at its own AIR boundary, never on a block.
    internal SourceActualNeutralStep PublishMissingSpark(SourceActualNeutralStep step,SourceActualNeutralHostState attacker)
    {
        var low=_launch!.Low!;
        var round=attacker.PublicRound!;
        if(round.SparkAge!=low.MissingAge)return step;
        int seat=Seat(attacker.Root);
        var target=seat==0?step.After.P2:step.After.P1;
        var strike=round.Cast?.Chain?.Sequence?.Launch?.Latest;
        var receipt=round.BlockSparkDuration==0?target.Hit?.Boundary??target.Pursuit?.Hit?.Boundary:strike is {Damage:>0}?strike.Boundary:null;
        if(receipt==null || receipt.Attacker!=seat || receipt.Frame+low.MissingAge!=attacker.Frame)return step;
        int site=receipt.SourceSite;
        SourceActualRequest request=new(seat,strike?.State??(target.Pursuit?.Hit?.Boundary==receipt?target.Pursuit.Choice?.State:null)??200,site,"aux")
            {Aux=new("missing-sprite",site,low.MissingGroup,low.MissingIndex,0,0)};
        return step with{Requests=step.Requests.Append(request).ToArray()};
    }

    // These are entry limits, not collision tests. Even at the same separation
    // the low guard and the standing idle have different active hurt boxes.
    private bool LowRange(float gap)=>HasContactRelease && gap is >=93.5238f and <=93.5240f ||
        (HasStandingReversal
        ? gap is (>=71.9239f and <=71.9240f) or (>=46.3139f and <=46.3140f) or (>=43.7139f and <=43.7140f)
        : HasReversal
        ? gap is (>=71.9239f and <=71.9240f) or (>=48.9139f and <=48.9140f) or (>=46.3139f and <=46.3140f)
        : gap is >=71.9239f and <=91.124f);

    private sealed partial class LaunchPass
    {
        internal void PrepareLow(ref SourceActualNeutralFrame a,HashSet<string> input)
        {
            if(frame==Data.Start)
            {
                Transfer(ref a,10);
                input.Add("holddown");
            }
            else if(frame==Data.Press)
            {
                if(a.State!=10 || a.Time!=1)throw new ArgumentException("Missing crouch before X.");
                input.Add("holddown");
            }
            else if(a.State==11)
            {
                // The downward key has already been released. The first
                // controllable action after the attack can therefore rise.
                Transfer(ref a,12);
            }
        }

        private bool LowPosture(ref SourceActualNeutralFrame f,Func<JsonElement,object> eval)
        {
            if(f.State==10 && frame!=Data.Start)throw new ArgumentException("No confirmed crouch selection.");
            return PostureBody(ref f,eval,lib.Low!.Posture);
        }

        private void ValidateLow(SourceActualNeutralFrame a,SourceActualNeutralFrame d)
        {
            var low=lib.Low!;
            Data.CheckSeal();
            int active=frame-Data.Press;
            int stopped=Data.First is {} h?Math.Clamp(frame-1-h.Boundary.Frame,0,h.Freeze):0;
            int age=active-stopped;
            int length=lib.Air[400].Durations.Sum();
            var (state,prev,time)=age switch
            {
                0=>(10,0,1),
                _ when age<=length=>(400,10,age),
                _ when age==length+1=>(11,400,1),
                _ when age<=length+1+low.Durations[12]=>(12,11,age-length-1),
                _=>(0,12,age-length-1-low.Durations[12])
            };
            int armed=state==400 && age>=ActivationAge(400) && Data.First==null?SourceAmount(400):0;
            // The guard/hit body changes AIR before ending shake. Its direct
            // predecessor must still be the actual collision pose throughout.
            if(target.HasGuardStart && Data.First!=null && Route.GuardSample is {} entry &&
               d.PreviousState!=(d.State switch
               {
                   150 or 5000=>entry.State,
                   151=>150,
                   5001=>5000,
                   _=>d.PreviousState
               }))
                throw new ArgumentException("Lost impact predecessor.");
            if(a.State!=state || a.PreviousState!=prev || a.Animation!=state || a.Time!=time || a.AirTime!=time ||
               a.PositionX!=Data.AttackerX || a.VelocityX!=0 || Route.ActiveDamage!=armed ||
               Route.Pose is {} p && (p.State!=d.State || p.Animation!=d.Animation || p.Time!=d.Time ||
                    p.ControlTick!=d.AirTime || d.VelocityX!=0) ||
               !target.HasContactRelease && Data.First==null && (d.PositionX!=Data.ReceiverX || d.VelocityX!=0 ||
                    (Route.GuardStart<0 ? d.State!=0 : d.State!=120 || Route.Pose==null)))
                throw new ArgumentException("Low normal or receiver clock drift.");
        }


        // Reconstruct the contact and recovery from the same immutable inputs
        // when validating a cursor or retired receipt. Never advance live state here.
        private void ValidateLowReceipt(SourceActualNeutralFrame a,SourceActualNeutralFrame d)
        {
            int strike=Data.Press+ActivationAge(400)-1;
            bool block=Route.GuardStart>=0;
            bool done=Route.End>=0;
            int last=done?Route.End:frame-1;
            CheckGuardKeys(strike,last,block);
            if(target.HasReversal && (!target.HasContactRelease && !block && last>=strike || last<strike && Route.Reversal!=null))
                throw new ArgumentException("Reversal requires a low guard.");
            if(!actor.IsolatedPunch(Data.Press,Data.Motion.Forward,Data.Motion.Back) ||
               Data.Motion is not {VelocityX:0,Command:null,Time:>0} || !actor.LowRange((F(Data.ReceiverX)-F(Data.AttackerX))*a.Facing) ||
               Data.Second!=null || Data.Recovery!=null || Route.Push!=null || Data.EntryGain!=0 ||
               Data.IdleAirTime<1 || Data.IdleAirTime>target.Duration(0) ||
               (target.HasStandingReversal ? !block && Route.Low : block!=Route.Low) || block && (!AdmitsGuardStart(Route.GuardStart) || Route.GuardStart>last) ||
               !block && (Route.Pose!=null || Route.Guard!=null || Route.Exit!=null))
                throw new ArgumentException("Invalid crouch history.");
            int air=block?1:(Data.IdleAirTime+strike-Data.Start)%target.Duration(0)+1;
            var from=a with{State=400,Animation=400,PositionX=Data.AttackerX,AirTime=ActivationAge(400)};
            var to=d with{PositionX=Data.ReceiverX,Animation=block?(Route.Low?131:130):0,AirTime=air};
            if(target.HasContactRelease)to=CheckApproach(d,to,strike,last,done);
            var expected=last<strike?null:Strike(from,to,strike,SourceAmount(400),0,block);
            if(expected!=null && last>strike)expected=expected with{Paid=true};
            if(Data.First!=expected || block && last>=strike && expected==null && !target.HasContactRelease)
                throw new ArgumentException("Low contact or payment drift.");
            int retired=actor.PeerIdleStart(Data);
            if(target.HasGuardMotion && Route.BackClock!=null && Route.Reversal is {Entry:>=0} answer)
                retired=Math.Max(retired,answer.Entry);
            if(target.HasContactRelease && last>=strike && expected==null)
                CheckMiss(d,from,strike,last,done);
            if(expected is {} payment)
            {
                uint x=to.PositionX;
                void MoveBy(uint dx)=>x=Numerics.SourceFloat32.Add(x,d.Facing==1?dx:Numerics.SourceFloat32.Negate(dx));
                if(!block)
                {
                    var body=lib.Ground(target,d.Facing);
                    var hit=body.Enter(false);
                    bool finished=false;
                    for(int i=strike+1;i<=last;i++)
                    {
                        var step=body.Step(hit,false);
                        hit=step.After;
                        MoveBy(step.Reaction.LocalDisplacementX);
                        if(step.Reaction.ReturnState==0){finished=true;retired=Math.Max(retired,i);break;}
                    }
                    var r=hit.Reaction;
                    if(finished!=done || hit!=Data.Ground || !done && (d.State!=r.State || d.Time!=r.Time ||
                       d.PositionX!=x || d.VelocityX!=r.VelocityX || r.Time>0 &&
                       (d.AirTime!=r.ControlTick || d.Animation!=r.Animation)))
                        throw new ArgumentException("Ground hit recovery drift.");
                }
                else
                {
                    var body=lib.Routes!.Impacts[400];
                    var hit=body.Enter(Route.Low,d.Facing,GuardOrigin);
                    int leave=-1;
                    for(int i=strike+1;i<=last;i++)
                    {
                        // Regular -1 sees the position before this action's
                        // guard slide. The nested -1 sees the return pose.
                        if(Route.BackClock!=null && Route.BackGap?.Press==i && hit.Hit<=0 && !target.HasGuardWalk)
                            throw new ArgumentException("Re-press outside active guard stun.");
                        if(target.HasStandingReversal && Route.Reversal?.Press==i && hit.Reaction.State==151)
                            CheckLockedDistance(x,d.Facing);
                        var step=body.Step(hit,false,Route.DownAt(i),GuardOrigin);
                        hit=step.After;
                        MoveBy(step.Reaction.LocalDisplacementX);
                        if(step.Reaction.ReturnState!=null){leave=i;break;}
                    }
                    var r=hit.Reaction;
                    _guardX=x;
                    if(Data.Ground!=null || !done && d.PositionX!=x && Route.Exit?.Walk is not >=0 && Route.Dash==null)
                        throw new ArgumentException("Guard travel drift.");
                    if(leave<0)
                    {
                        ValidateStun(hit,last,strike);
                        if(done || Route.Guard!=hit || Route.Exit!=null || Route.Pose!=null ||
                           d.State!=r.State || d.Time!=r.Time || d.VelocityX!=r.VelocityX || d.Animation!=r.Animation ||
                           d.AirTime!=(r.Time==0?1:r.ControlTick))
                            throw new ArgumentException("Guard reaction drift.");
                    }
                    else
                    {
                        if(Route.Guard!=null)throw new ArgumentException("Unretired guard.");
                        if(Route.BackGap?.Press>leave+(target.HasGuardWalk && Route.BackClock!=null?target.ControlWindow(Route,leave).Duration:0) || Route.DownGap?.Press>leave)
                            throw new ArgumentException("Re-press after guard impact.");
                        if(target.HasStandingReversal && r.State!=151)throw new ArgumentException("Standing impact required.");
                        if(Route.DownAt(leave))
                        {
                            if(Route.Exit is not {} e || e.Start!=leave || e.Walk>=0 ||
                               Route.BackAt(leave) && Route.Released!=Route.Raised ||
                               Route.Raised>=0 && Route.Raised<=leave+target._standingGuard!.Pose.Duration(141))
                                throw new ArgumentException("Missing held guard handoff.");
                            ValidateExitEdges(done?Route.End:frame);
                            retired=Route.Raised<0?int.MaxValue:Route.Raised+lib.Air[12].Durations.Sum();
                            int state=Route.Raised>=0?12:e.Held>=0?11:140;
                            int since=state==12?Route.Raised:state==11?e.Held:leave;
                            if(!done && (d.State!=state || d.PreviousState!=(state==12?11:state==11?140:131) ||
                               d.Time!=frame-since || d.Animation!=(state==140?141:state) || d.AirTime!=d.Time))
                                throw new ArgumentException("Wrong held return.");
                        }
                        else if(!ValidateReversal(d,leave,last,x,retired))
                            retired=Route.Dash is {} dash?ValidateDash(d,dash,leave,last,x):ValidateStandReturn(d,leave,last,x);
                    }
                }
            }
            if(done && Route.End!=retired)
                throw new ArgumentException("Invalid low retirement boundary.");
        }
    }
}
