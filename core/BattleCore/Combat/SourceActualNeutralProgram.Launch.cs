using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private LaunchLibrary? _launch;
    internal bool HasLaunch=>_launch!=null;
    private const string LaunchDigest="5C54BBE268AE7E900A922108D0698FB921D0CB3B25E7071078D31763DCFB55D4";

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseLaunchSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch)
    {
        if(Convert.ToHexString(SHA256.HashData(launch))!=LaunchDigest)
            throw new ArgumentException("Unknown launch source.");
        var (a,b)=ParseReleaseSession(pair,subject,peer,cast,recovery,session,commands,recast,close,release);
        using var doc=JsonDocument.Parse(launch);
        var lib=new LaunchLibrary(doc.RootElement.Clone());
        if(lib.Fall.ArchiveSha256!=a._archiveSha256 || lib.Fall.AttackerArchiveSha256!=b._archiveSha256 ||
           lib.Owner.GetProperty("owner").GetProperty("archiveSha256").GetString()!=b._archiveSha256)
            throw new ArgumentException("Wrong launch owners.");
        a._launch=b._launch=a._closeVariant!._launch=b._closeVariant!._launch=lib;
        return (a,b);
    }

    private sealed class LaunchLibrary
    {
        internal RouteLibrary? Routes;
        internal LowLibrary? Low;
        internal RetreatLibrary? Retreat;
        internal AirNormalLibrary? AirNormal;
        internal PursuitLibrary? Choices;
        internal AirReplyLibrary? Reply;
        internal InterceptLibrary? Intercept;
        internal readonly JsonElement Owner,Victim;
        internal readonly SourceOwnedKnockout Fall;
        internal readonly Dictionary<int,ContactAir> Air=[];
        internal readonly Dictionary<int,JsonElement> States=[];
        internal readonly Dictionary<int,JsonElement> Hits=[];
        internal readonly int Gain,MissingAge;
        internal LaunchLibrary(JsonElement d)
        {
            Owner=d.GetProperty("attacker");
            Victim=d.GetProperty("receiver");
            Fall=SourceOwnedKnockout.LaunchReceiver(Victim);
            foreach(var s in Owner.GetProperty("states").EnumerateArray())
            {
                int id=s.GetProperty("state").GetInt32();
                States.Add(id,s);
                foreach(var c in s.GetProperty("controllers").EnumerateArray())
                    if(c.GetProperty("kind").GetString()=="hitdef")Hits.Add(id,c);
            }
            Gain=int.Parse(States[202].GetProperty("header").GetProperty("poweradd").GetString()!);
            foreach(var p in new[]{Owner,Victim})
            foreach(var a in p.GetProperty("animations").EnumerateArray())
            {
                LocalBox[][] Boxes(string key)=>a.GetProperty(key).Deserialize<int[][][]>()!
                    .Select(t=>t.Select(b=>new LocalBox(b[0],b[1],b[2],b[3])).ToArray()).ToArray();
                int id=a.GetProperty("action").GetInt32();
                int[] times=a.GetProperty("durations").Deserialize<int[]>()!;
                Air.Add(id,new(times,Boxes("attack"),Boxes("hurt")));
                if(a.GetProperty("missing").GetArrayLength()!=0)
                    MissingAge=times.Take(a.GetProperty("missing")[0][0].GetInt32()).Sum();
            }
        }

        internal SourceGroundHitClock Ground(SourceActualNeutralProgram receiver,int facing)
        {
            var e=Hits[Low==null?202:400].GetProperty("effect");
            return new(receiver._hitBody!,new(e.GetProperty("ground").GetInt32(),0,
                Bits(e.GetProperty("velocity")[0].GetSingle()*facing),facing,
                e.GetProperty("slide").GetInt32(),receiver._stand,receiver._crouch),
                e.GetProperty("pause")[1].GetInt32(),e.GetProperty("hit").GetInt32(),
                e.GetProperty("pause")[0].GetInt32()-1,Low==null?LaunchDigest:LowDigest);
        }
    }

    internal static SourceActualNeutralStep StepLaunch(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralPair pair,string[] left,string[] right,ref SourcePublicCast? cast,SourceWalkRelease? motion,bool down)
    {
        var chain=cast!.Chain!;
        var sequence=chain.Sequence!;
        var q=sequence.Launch;
        var attacker=first.HasQuietSource?second:first;
        var receiver=first.HasQuietSource?first:second;
        int seat=first.HasQuietSource?1:0;
        var a=seat==0?pair.P1:pair.P2;
        var d=seat==0?pair.P2:pair.P1;
        var input=new HashSet<string>(seat==0?left:right,StringComparer.Ordinal);
        var lib=attacker._launch!;
        var trace=new ActualRunTrace();
        var random=new SourceRandomFrame(pair.Random);
        if(q==null)
        {
            CheckMixedLedger(first,second,pair);
            float gap=(F(d.PositionX)-F(a.PositionX))*a.Facing;
            bool low=lib.Low!=null;
            if(pair.Frame>=SourceRecast.FrameLimit(cast.StartPower) || motion==null ||
               (low ? a.State!=0 || a.VelocityX!=0 || a.Time!=motion.Time || motion.Command!=null ||
                       !attacker.IsolatedPunch(pair.Frame+1,motion.Forward,motion.Back) || input.Count!=0 ||
                       a.Attack!=null || a.Block!=null || d.Block!=null || a.Hit!=null || d.Hit!=null
                   : motion is not {Command:"fwd_x",Time:3 or 5} || motion.Forward!=pair.Frame-1 ||
                     a.State!=20 || !input.SetEquals([attacker.AttackEdge,attacker.AttackHold,motion.Command])) ||
                d.State!=0 || d.VelocityX!=0 || a.Variables[5]!=0 ||
               sequence.Last is not {State:205,Earlier:null} || a.Session is not [{Paid:true}] ||
               chain.Earlier!=null || cast.Contact is not {Paid:true,Guarded:false} ||
               a.Power!=PriorPower(a) || d.Power!=PriorPower(d) || a.CompletedLaunch!=null || (low?!attacker.LowRange(gap):!LaunchRange(motion,gap,lib.Routes!=null)) ||
               (seat==0?right:left).Length!=0 || ContactCount(a)+2>attacker.MixedLimit)
                throw new ArgumentException("Unproved directional launch entry.");
            q=new(pair.Frame,seat,motion,a.PositionX,d.PositionX,d.AirTime,a.Power,d.Power,low?0:lib.Gain){Crouched=low};
            if(lib.Routes!=null)q=q with{Route=new()};
            if(!low)a=attacker.Prepare(a,input);
        }
        else if((q.Crouched && q.Press==pair.Frame
                ? !input.SetEquals([attacker.AttackEdge,attacker.AttackHold]) : input.Count!=0) || q.Route==null && left.Length+right.Length!=0 || motion!=null ||
                q.Seat!=seat || q.Motion.Command!=attacker.ReleaseCommand(q.Motion,q.Press) ||
                q.AttackerPower!=PriorPower(a) || q.ReceiverPower!=PriorPower(d) ||
                q.Crouched!=(lib.Low!=null) || q.EntryGain!=(q.Crouched?0:lib.Gain) || !a.Session!.SequenceEqual(d.Session!))
            throw new ArgumentException("Launch chronology drift.");
        var pass=new LaunchPass(lib,attacker,receiver,q,pair.Frame,trace);
        if(q.Start<pair.Frame)
        {
            CheckSelections(first,second,pair.P1,pair.P2,sequence.Last!,q.Start);
            pass.Validate(a,d);
        }
        var defence=new HashSet<string>(seat==0?right:left,StringComparer.Ordinal);
        if(down)defence.Add("holddown");
        if(!q.Crouched)pass.PrepareGuard(ref d,defence,down);
        // The queue is sorted before a slot samples its own posture keys.
        // A crouch is idle, even if -1 will select an attack this action.
        bool attackerFirst=d.Attack==null && (seat==0 || a.State is 202 or 203 or 204 or 400 || LaunchPass.Hurt(d));
        void Strike()
        {
            if(q.Crouched)pass.PrepareLow(ref a,input);
            a=attacker.ActRoot(a,d,input,seat,pair.Frame,null,receiver.SourceFront,random,trace,launch:pass);
        }
        if(attackerFirst)Strike();
        if(q.Crouched)pass.PrepareGuard(ref d,defence,down);
        d=receiver.ActRoot(d,a,defence,1-seat,pair.Frame,null,attacker.SourceFront,random,trace,launch:pass);
        if(!attackerFirst)Strike();
        if(receiver.HasReversal)pass.TrackReply(d);
        pass.Commit(ref a,ref d);
        var episode=pass.Publish(ref a,ref d);
        if(episode==null && sequence.CanNeutralRetreat && SourceNeutralMotion.Eligible(d.CompletedLaunch))
            sequence=sequence with{Neutral=SourceNeutralMotion.Start(d.CompletedLaunch!.Route!)};
        cast=cast with{Chain=chain with{Sequence=sequence with{Launch=episode}}};
        if(episode==null && d.Attack is {} reply)
        {
            // The first active element cannot precede the peer's return.
            // Both roots have run once. Resolve ordinary contacts *now*,
            // even when the first active element and that return coincide.
            if(!receiver.HasReversal || a is not {State:0,PreviousState:12} ||
               a.AirTime!=attacker.ReplyAirTime(q,pair.Frame) ||
               d.CompletedLaunch?.Route?.Reversal?.Entry!=reply.EntryFrame ||
               reply.EntryFrame+receiver.FirstStrike().Tick<pair.Frame)
                throw new ArgumentException("Unverified reversal handoff.");
            // The common publisher owns entries made this action. Only a
            // selection made before the receiver finished rising needs to
            // be carried over from the live guard episode.
            if(reply.EntryFrame<pair.Frame)
            {
                var choice=new SourceNormalChoice(reply.EntryFrame,1-seat,d.State,d.PositionX,a.PositionX,a.AirTime,sequence.Last);
                cast=cast with{Chain=chain with{Sequence=sequence with{Launch=null,Last=choice,Push=null}}};
            }
            var result=FinishMixed(first,second,pair,seat==0?a:d,seat==0?d:a,random,trace,true,true,true,true,null);
            return PublishSession(first,second,result,ref cast);
        }
        return new(new(seat==0?a:d,seat==0?d:a,random.State,pair.Frame+1),trace.sites,trace.reads,
            trace.writes,trace.draws,trace.transfers,trace.animWrites)
            {Requests=trace.requests.AsReadOnly(),ContactWrites=trace.payments.AsReadOnly()};
    }

    // The wider three-step envelope requires independent active-box tests.
    private static bool LaunchRange(SourceWalkRelease m,float gap,bool routes)=>m.Time switch
    {
        3 when routes=>gap is >=63.5239f and <=140.3241f,
        _ when routes=>false,
        3=>gap is >=63.5239f and <=63.5240f,
        5=>gap is >=57.9239f and <=57.9240f,
        _=>false
    };

    private sealed partial class LaunchPass(LaunchLibrary lib,SourceActualNeutralProgram actor,
        SourceActualNeutralProgram target,SourceLaunch entry,int frame,ActualRunTrace trace)
    {
        internal SourceLaunch Data=entry;
        private int _raw;
        private int Attacker=>Data.Seat;
        private int Defender=>1-Data.Seat;
        internal static bool Hurt(SourceActualNeutralFrame f)=>f.State is 150 or 151 or 152 or 153 or >=5000 and <5120;
        private static string Move(SourceActualNeutralFrame f)=>f.State==5040?"I":Hurt(f)?"H":f.Attack!=null || f.State is 202 or 203 or 204 or 400 or 600 || f.State==100 && f.Pursuit?.Run!=null?"A":"I";
        private string Posture(SourceActualNeutralFrame f)=>f.State switch
        {
            151 or 152 or 153 when Data.Crouched=>Route.Guard!.Value.Reaction.Posture,400=>"C",
            120 when f.Animation==121=>"C",140 when f.Animation==141=>"C",10 or 11 or 131=>"C",105 or 203 or 600 or 5020 or 5030 or 5035 or 5040 or 5050=>"A",>=5100=>"L",
            5000 when Data.Second!=null && f.Time>0=>"A",_=>"S"
        };
        internal int AnimTime(SourceActualNeutralFrame f)
        {
            if(Data.Crouched && Seat(f)==Attacker && f.Animation is 10 or 11 or 12)
                return f.AirTime-lib.Low!.Durations[f.Animation];
            // A held element has no loop but native curtime advances.
            if(target.HasCrouchExit && f.Animation is 11 or 131)return f.Time+1;
            if(AirHit!=null && f.Animation==47)return f.AirTime-lib.AirNormal!.LandingDuration;
            var times=lib.Air[f.Animation].Durations;
            return times[^1]<0?-1:f.AirTime-times.Sum();
        }
        private float Y(SourceActualNeutralFrame f)=>F(Seat(f)==Attacker?Data.Y:AirHit?.Pose.Y??ActiveDash?.Y??Data.Recovery?.PositionY??0);
        internal object? Resolve(string kind,string key,JsonElement args,Func<JsonElement,object> eval,
            SourceActualNeutralFrame f,SourceActualNeutralFrame enemy)
        {
            if(kind=="symbol")return key switch
            {
                "p2bodydist x" when target.HasReversal && (CanAnswer(f) || LockedRead(f))=>(float)Distance(f,enemy),
                "movetype"=>Move(f),"p2movetype"=>Move(enemy),"ctrl"=>Controlled(f.State) || AirHit?.Pose.Control==true?1f:0f,
                "statetype"=>Posture(f),"p2statetype"=>Posture(enemy),
                "animtime" when f.Animation is 10 or 11 or 12 or 105 or 106 or >=120 and <=151 or >=202 and <=204 or 400 or >=5000=>(float)AnimTime(f),
                "vel y"=>F(Seat(f)==Attacker?Data.Vy:AirHit?.Pose.Vy??ActiveDash?.Vy??Data.Recovery?.VelocityY??0),
                "pos y"=>Y(f),"p2bodydist y"=>Y(enemy)-Y(f),
                "life" when Seat(f)==Defender=>(float)(target.SourceLife-PriorDamage(f)-Data.PaidDamage),
                _=>null
            };
            if(kind=="call" && key=="const" && f.State==105 && lib.Retreat is {} motion)
                return args[0].GetProperty("value").GetString() switch
                {
                    "velocity.run.back.x"=>motion.Vx,"velocity.run.back.y"=>motion.Vy,_=>null
                };
            if(f.Attack!=null)return null;
            if(kind=="legacy-animelem" || kind=="call" && key=="animelemtime")
            {
                var times=lib.Air[f.Animation].Durations;
                int i=(int)(float)eval(args[0]);
                if(i<1 || i>times.Length)throw new ArgumentException("Missing launch AIR element.");
                float time=f.AirTime-times.Take(i-1).Sum();
                if(kind=="call")return time;
                if(key!="=")throw new ArgumentException("Unproved launch animation guard.");
                return time==(float)eval(args[1])?1f:0f;
            }
            return null;
        }

        internal bool Begin(int site,JsonElement effect,ref SourceActualNeutralFrame f)
        {
            if(ReplyEdge && Seat(f)==Defender)
            {
                if(lib.Reply==null || AirHit==null || site!=lib.Reply.Site || effect.GetProperty("value").GetInt32()!=600)
                    throw new ArgumentException("Unexpected airborne command.");
                AirHit=lib.Reply.Select(AirHit,frame,Defender,trace);
                return true;
            }
            if(_doubleBack && Seat(f)==Defender)return BeginDash(site,effect,ref f);
            if(Data.Crouched)
            {
                if(site!=lib.Low!.Site || Seat(f)!=Attacker || f.State!=10 || frame!=Data.Press ||
                   effect.GetProperty("value").GetInt32()!=400)
                    throw new ArgumentException("Unproved crouch command transfer.");
                Change(ref f,400);
                trace.requests.Add(new(Attacker,f.State,site,"start"));
                return true;
            }
            if(site!=1518 || Seat(f)!=Attacker || f.State!=0 || Data.Start!=frame ||
                effect.GetProperty("value").GetInt32()!=202)
                throw new ArgumentException("Unproved launch command transfer at "+site);
            Change(ref f,202);
            trace.requests.Add(new(Attacker,202,site,"start"));
            return true;
        }

        private void Change(ref SourceActualNeutralFrame f,int state)
        {
            trace.transfers++;
            if(Data.Route is {} route)Data=Data with{Route=route with{ActiveDamage=0}};
            f=f with{State=state,PreviousState=f.State,Time=0};
            if(state==0)return;
            if(Data.Crouched)
            {
                if(state is not (400 or 11) || f.VelocityX!=0)throw new ArgumentException("Unbound crouching body.");
                f=f with{Animation=state,AirTime=0};
                trace.animWrites++;
                return;
            }
            var s=lib.States[state];
            var velocity=s.GetProperty("velocity");
            trace.animWrites++;
            f=f with{Animation=state,AirTime=0,VelocityX=Bits(velocity[0].GetSingle()),
                Power=f.Power+(state==202?lib.Gain:0)};
            Data=Data with{Vy=Bits(velocity[1].GetSingle())};
        }

        internal bool Advance(ref SourceActualNeutralFrame f,Func<JsonElement,object> eval,int[] bank)
        {
            if(AirHit!=null && Seat(f)==Defender)return AdvanceAirHit(ref f,bank);
            if(Seat(f)==Defender && ActiveDash!=null)return DashBody(ref f,eval);
            if(Seat(f)==Defender && f.Attack!=null)return false;
            if(Seat(f)==Defender)return Data.Route?.GuardStart>=0?ReceiveGuard(ref f,eval):Receive(ref f);
            if(Data.Crouched && f.State is 10 or 11 or 12)return LowPosture(ref f,eval);
            if(f.State==0)
            {
                if(frame==Data.Start)throw new ArgumentException("Directional normal not selected.");
                return false;
            }
            if(f.ContactFreeze>0)
            {
                f=f with{ContactFreeze=f.ContactFreeze-1};
                return true;
            }
            Data=Data with{Width=0};
            for(int depth=0;depth<3;depth++)
            {
                int state=f.State;
                foreach(var c in lib.States[state].GetProperty("controllers").EnumerateArray())
                {
                    trace.sites++;
                    int site=c.GetProperty("line").GetInt32();
                    if((float)eval(c.GetProperty("trigger"))==0)continue;
                    var e=c.GetProperty("effect");
                    float Read(string key)=>(float)eval(e.GetProperty(key));
                    switch(c.GetProperty("kind").GetString())
                    {
                        case "playsnd":
                            Sound(state,site,e,e.GetProperty("channel").GetInt32());
                            break;
                        case "width":
                            Data=Data with{Width=e.GetProperty("width")[0].GetInt32()};
                            break;
                        case "hitdef":
                            _raw=(int)Read("damage");
                            trace.requests.Add(new(Attacker,state,site,"hitdef"));
                            break;
                        case "varset":
                            bank[e.GetProperty("slot").GetInt32()]=(int)Read("value");
                            trace.writes++;
                            break;
                        case "veladd": Data=Data with{Vy=Bits(F(Data.Vy)+Read("y"))};break;
                        case "posset": Data=Data with{Y=Bits(Read("y"))};break;
                        case "changestate":
                            int next=(int)Read("value");
                            if((next==0 || Data.Crouched) && Read("ctrl")!=1)throw new ArgumentException("Missing launch control.");
                            Change(ref f,next);
                            break;
                        default: throw new ArgumentException("Unlinked launch controller.");
                    }
                    if(f.State!=state)break;
                }
                if(f.State==0)return false;
                if(Data.Crouched && f.State==11)return LowPosture(ref f,eval);
                if(f.State!=state)continue;
                if(state!=203 && (f.VelocityX!=0 || Data.Vy!=0))
                    throw new ArgumentException("Unlinked launch friction.");
                Data=Data with{Y=Bits(F(Data.Y)+F(Data.Vy))};
                f=f with{PositionX=Bits(F(f.PositionX)+f.Facing*F(f.VelocityX)),Time=f.Time+1,AirTime=f.AirTime+1};
                return true;
            }
            throw new ArgumentException("Unbounded launch transfers.");
        }

        private void Sound(int state,int site,JsonElement e,int channel)
        {
            var sound=e.GetProperty("sound");
            trace.requests.Add(new(Attacker,state,site,"sound",sound[0].GetInt32(),sound[1].GetInt32(),channel));
        }

        private bool Receive(ref SourceActualNeutralFrame f)
        {
            if(Data.Latest==null)return false;
            if(Data.Second==null)
            {
                var step=lib.Ground(target,f.Facing).Step(Data.Ground!.Value,false);
                if(Data.Crouched && step.Reaction.ReturnState==0)
                {
                    if(step.Reaction.LocalDisplacementX!=0 || step.After.Reaction.VelocityX!=0)
                        throw new ArgumentException("Unsupported ground exit velocity.");
                    Data=Data with{Ground=step.After};
                    Transfer(ref f,0);
                    return false;
                }
                if(step.Reaction.ReturnState!=null)throw new ArgumentException("Unproved single-hit return.");
                var r=step.After.Reaction;
                if(step.Reaction.Feedback is {} feedback)
                    trace.requests.Add(new(Defender,feedback.State,0,"aux"){Aux=new("forcefeedback",0,feedback.Duration,0,0,0)});
                Data=Data with{Ground=step.After,Shake=step.After.Shake,Hit=step.After.Hit};
                var dx=step.Reaction.LocalDisplacementX;
                f=f with{State=r.State,PreviousState=r.State==f.State?f.PreviousState:f.State,
                    Time=r.Time,Animation=r.Animation,AirTime=r.ControlTick,VelocityX=r.VelocityX,
                    PositionX=SourceFloat32.Add(f.PositionX,f.Facing==1?dx:SourceFloat32.Negate(dx))};
                return true;
            }
            if(Data.ReturnFrame>=0)
            {
                var immunity=Data.Recovery!;
                Data=Data with{Recovery=immunity with{ThrowImmune=Math.Max(0,immunity.ThrowImmune-1),
                    AllImmune=Math.Max(0,immunity.AllImmune-1)}};
                return false;
            }
            if(f.State==5000)
            {
                // Common 464–511. The authored 'heard' resolves to animType 3.
                // Restart the shake animation even on the transfer action.
                var cue=lib.Victim.GetProperty("program").GetProperty("shake");
                int site=cue.GetProperty("line").GetInt32();
                trace.requests.Add(new(Defender,5000,site,"aux"){Aux=new("forcefeedback",site,
                    cue.GetProperty("time").GetInt32(),0,0,0)});
                f=f with{Animation=5030,AirTime=0};
                if(Data.Shake>0)
                {
                    Data=Data with{Shake=Data.Shake-1,Hit=Data.Hit-(Data.Shake==1?1:0),FallTime=Data.FallTime+1};
                    f=f with{Time=f.Time+1,AirTime=1};
                    return true;
                }
                f=f with{State=5030,PreviousState=5000,Time=0};
            }
            var rcv=lib.Fall.AdvanceLive(ref f,Data.Recovery,Defender,trace.requests);
            Data=Data with{Recovery=rcv,DefenceScale=rcv.FallCount==1?lib.Fall.FallDefense:Bits(1),Hit=Math.Max(-1,Data.Hit-1),FallTime=Data.FallTime+(Hurt(f)?1:0),
                ReturnFrame=f.State==0?frame:-1};
            return f.State!=0;
        }

        private static int Element(ContactAir air,int next)
        {
            int t=next-1;
            if(t>=0)
                for(int i=0;i<air.Durations.Length;i++)
                {
                    int d=air.Durations[i];
                    if(d<0 || t<d)return i;
                    t-=d;
                }
            throw new ArgumentException("Outside launch AIR.");
        }

        private SourceLaunchStrike? Strike(SourceActualNeutralFrame a,SourceActualNeutralFrame d,int tick,int raw,uint y,bool block=false)
        {
            var c=lib.Hits[a.State];
            var e=c.GetProperty("effect");
            int site=c.GetProperty("line").GetInt32();
            string digest=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(e.GetRawText())));
            var action=lib.Air[a.Animation];
            var reaction=lib.Air[d.Animation];
            int i=Element(action,a.AirTime),j=Element(reaction,d.AirTime);
            var attacks=action.Attack[i];
            var hurts=reaction.Hurt[j];
            for(int m=0;m<attacks.Length;m++)
            for(int n=0;n<hurts.Length;n++)
            {
                var x=World(attacks[m],a);
                var z=World(hurts[n],d);
                float w=Math.Min(x.Right,z.Right)-Math.Max(x.Left,z.Left);
                float h=Math.Min(x.Bottom+F(y),z.Bottom)-Math.Max(x.Top+F(y),z.Top);
                if(w<0 || h<0)continue;
                var b=new SourceActualContactBoundary(tick,Attacker,Defender,site,i+1,j+1,m,n,w,h,actor.Owner,digest)
                    {ReceiverOwner=target.Owner};
                // Both hits precede the first floor impact.
                var power=lib.Owner.GetProperty("power");
                float attack=lib.Owner.GetProperty("attack").GetSingle()/100f;
                float defence=lib.Victim.GetProperty("defence").GetSingle()/100f;
                int damage=(int)MathF.Round(raw*attack/defence,MidpointRounding.AwayFromZero);
                var pause=e.GetProperty("pause");
                if(block)
                {
                    var guard=lib.Routes!.Impacts[a.State].Enter(Data.Crouched && Route.Low,d.Facing);
                    return new(b,a.State,0,(int)(raw*power[0].GetSingle())/2,(int)(raw*power[1].GetSingle())/2,
                        pause[0].GetInt32()-1,guard.Shake,guard.Hit,a.PositionX,y,d.PositionX,d.AirTime);
                }
                return new(b,a.State,damage,(int)(raw*power[0].GetSingle()),(int)(raw*power[1].GetSingle()),
                    pause[0].GetInt32()-1,pause[1].GetInt32(),e.GetProperty("hit").GetInt32(),
                    a.PositionX,y,d.PositionX,d.AirTime);
            }
            if(Data.Route!=null)return null;
            throw new ArgumentException("Directional attack outside verified overlap.");
        }

        private (SourceContactSignals A,SourceContactSignals D) SignalsAt(SourceActualNeutralFrame a,SourceActualNeutralFrame d,int tick)
        {
            var last=Data.Latest;
            bool linked=Hurt(d);
            int move=last?.State==a.State?1+Math.Max(0,tick-last.Boundary.Frame-last.Freeze):0;
            bool threat=Move(a)=="A" && Math.Abs(F(a.PositionX)-F(d.PositionX))<actor._attackDistance;
            bool guard=last is {Damage:0};
            return (new(guard?0:move,0,d.Attack!=null && Math.Abs(F(a.PositionX)-F(d.PositionX))<target._attackDistance,linked?Defender:-1,-1,1,guard?move:0,false,0),
                new(0,0,threat,-1,linked?Attacker:-1,Data.DamageHits,0,guard,Data.FallTime));
        }

        private int ActivationAge(int state)
        {
            var trigger=lib.Hits[state].GetProperty("trigger");
            int elem=int.Parse(trigger.GetProperty("args")[0].GetProperty("value").GetString()!);
            return 1+lib.Air[state].Durations.Take(elem-1).Sum();
        }

        // Independent restore invariant. Compute the clock from the two
        // authored activation elements, then integrate only unfrozen air
        // actions. This never supplies an input, a coordinate or an effect.
        private void ValidateMotion(SourceActualNeutralFrame a,int tick)
        {
            int Freeze(int state)=>lib.Hits[state].GetProperty("effect").GetProperty("pause")[0].GetInt32()-1;
            int one=Data.Start+ActivationAge(202)-1;
            int duration=lib.Air[202].Durations.Sum();
            int airStart=Data.Start+duration+Freeze(202);
            int two=airStart+ActivationAge(203)-1;
            if(Data.Route!=null)
            {
                int first=Data.First?.Boundary.Frame??tick+1;
                airStart=Data.Start+duration+(Data.First!=null?Freeze(202):0);
                int second=Data.Second?.Boundary.Frame??tick+1;
                if(Data.First!=null && (first<one || first>=Data.Start+duration) ||
                   Data.Second!=null && second<airStart+ActivationAge(203)-1)
                    throw new ArgumentException("Contact outside active state.");
                one=first;
                two=second;
            }
            if(!LaunchRange(Data.Motion,(F(Data.ReceiverX)-F(Data.AttackerX))*a.Facing,Data.Route!=null) ||
               Data.IdleAirTime<1 || Data.IdleAirTime>target.Duration(0) ||
               Data.First?.Boundary.Frame!=(tick>=one?(int?)one:null) ||
               Data.Second?.Boundary.Frame!=(tick>=two?(int?)two:null))
                throw new ArgumentException("Invalid launch episode.");
            int age=tick-Data.Start+1-Math.Clamp(tick-one,0,Freeze(202))-Math.Clamp(tick-two,0,Freeze(203));
            float x=F(Data.AttackerX),y=0,vy=0,vx=0;
            int state=202,previous=0;
            if(age>duration)
            {
                state=203;
                previous=202;
                age-=duration;
                var air=lib.States[203];
                var velocity=air.GetProperty("velocity");
                vx=velocity[0].GetSingle();
                vy=velocity[1].GetSingle();
                var sites=air.GetProperty("controllers");
                static float Literal(JsonElement e)=>float.Parse(e.GetProperty("value").GetString()!,
                    System.Globalization.CultureInfo.InvariantCulture);
                var accel=Literal(sites[2].GetProperty("effect").GetProperty("y"));
                var land=sites[4].GetProperty("trigger").GetProperty("args");
                float height=-Literal(land[1].GetProperty("args")[1].GetProperty("args")[0]);
                for(int i=1;i<=age;i++)
                {
                    vy+=accel;
                    if(vy>0 && y>=height)
                    {
                        state=204;
                        previous=203;
                        VerifyPush(a,airStart+i-1,state,1,ref x,0);
                        age-=i-1;
                        vx=y=vy=0;
                        if(age>lib.Air[state].Durations.Sum())
                        {
                            age-=lib.Air[state].Durations.Sum();
                            previous=state;
                            state=0;
                        }
                        break;
                    }
                    x+=a.Facing*vx;
                    y+=vy;
                    VerifyPush(a,airStart+i-1,state,i,ref x,y);
                    if(i==two-airStart+1 && Data.Second is {} h &&
                       (Bits(x)!=h.AttackerX || Bits(y)!=h.AttackerY))
                        throw new ArgumentException("Wrong airborne contact origin.");
                }
            }
            bool confirmed=Data.First is {Damage:>0} && tick>one+Freeze(202) && (state!=0 || age==1);
            if(a.State!=state || a.PreviousState!=previous || a.Time!=age || a.PositionX!=Bits(x) ||
               a.VelocityX!=Bits(vx) || Data.Y!=Bits(y) || Data.Vy!=Bits(vy) ||
               a.Variables[5]!=(confirmed?1:0))
                throw new ArgumentException("Invalid directional motion or confirmation.");
        }

        internal void Validate(SourceActualNeutralFrame a,SourceActualNeutralFrame d)
        {
            if(Data.Crouched)ValidateLow(a,d);else ValidateMotion(a,frame-1);
            var s=SignalsAt(a,d,frame-1);
            if(Data.DefenceScale!=(Data.Recovery?.FallCount==1?lib.Fall.FallDefense:Bits(1)) ||
               a.Signals!=s.A || d.Signals!=s.D || a.State is 202 or 203 or 204 &&
               (a.Animation!=a.State || a.Time!=a.AirTime) ||
               Data.Route==null && (
               Data.First==null && (a.State!=202 || d.State!=0 || d.PositionX!=Data.ReceiverX) ||
               Data.Second==null && Data.First!=null && d.State is not (5000 or 5001) ||
               Data.Second!=null && Data.Recovery==null && d.State!=5000 ||
               Data.ReturnFrame<0 && Data.Recovery!=null && d.State==0))
                throw new ArgumentException("Unproved launch signal or phase.");
            if(Data.Route!=null && !Data.Crouched)ValidateRoute(a,d);
            ValidateReceipts(a,d);
        }

        private int SourceAmount(int state)
        {
            // Independent check of the two pinned literal branches. Live
            // activation always executes the original expression in ActRoot.
            var expr=lib.Hits[state].GetProperty("effect").GetProperty("damage");
            if(state==203)expr=expr.GetProperty("args")[Data.First is {Damage:>0}?1:2];
            return int.Parse(expr.GetProperty("value").GetString()!);
        }

        internal void ValidateReceipts(SourceActualNeutralFrame a,SourceActualNeutralFrame d)
        {
            void Check(SourceLaunchStrike h,uint origin,int animation,int airTime)
            {
                int tick=h.Boundary.Frame;
                int age=tick-Data.Press+1;
                if(h.State==203)age-=lib.Air[202].Durations.Sum()+(Data.First?.Freeze??0);
                if(age<ActivationAge(h.State))throw new ArgumentException("Unarmed directional contact.");
                var from=a with{State=h.State,Animation=h.State,AirTime=age,PositionX=h.AttackerX};
                var to=d with{PositionX=origin,Animation=animation,AirTime=airTime};
                bool blocked=Data.Route?.GuardStart>=0;
                if(Strike(from,to,tick,SourceAmount(h.State),h.AttackerY,blocked)!=(h with{Paid=false}))
                    throw new ArgumentException("Stale launch payment or geometry.");
            }
            uint x=Data.ReceiverX;
            int Idle(SourceLaunchStrike h)=>(Data.IdleAirTime+h.Boundary.Frame-Data.Start)%target.Duration(0)+1;
            if(Data.Crouched)
            {
                ValidateLowReceipt(a,d);
                return;
            }
            if(Data.First is not {} first)
            {
                if(Data.Second is not {} single)return;
                if(single.Damage==0)Check(single,Route.Push?.ReceiverAfter??x,130,1);
                else Check(single,x,0,Idle(single));
                return;
            }
            if(first.AttackerX!=Data.AttackerX || first.AttackerY!=0)
                throw new ArgumentException("Moved standing attack.");
            if(first.Damage==0)
            {
                Check(first,x,130,1);
                if(Data.Second is not {} blocked)return;
                var guard=lib.Routes!.Impacts[202];
                var cursor=guard.Enter(false,d.Facing);
                for(int i=first.Boundary.Frame;i<blocked.Boundary.Frame;i++)
                {
                    var step=guard.Step(cursor,false,false);
                    if(step.Reaction.ReturnState!=null)throw new ArgumentException("Expired block chain.");
                    var dx=step.Reaction.LocalDisplacementX;
                    x=SourceFloat32.Add(x,d.Facing==1?dx:SourceFloat32.Negate(dx));
                    cursor=step.After;
                }
                Check(blocked,x,cursor.Reaction.Animation,cursor.Reaction.ControlTick);
                return;
            }
            Check(first,x,0,Idle(first));
            var bound=lib.Ground(target,d.Facing);
            var ground=bound.Enter(false);
            if(Data.Ground is not {} cutoff || cutoff.ActiveTicks>lib.Air[202].Durations.Sum()+first.InitialShake)
                throw new ArgumentException("Ground reaction expired.");
            while(ground.ActiveTicks<cutoff.ActiveTicks)
            {
                var next=bound.Step(ground,false);
                if(next.Reaction.ReturnState!=null)throw new ArgumentException("Unlinked ground return.");
                var dx=next.Reaction.LocalDisplacementX;
                x=SourceFloat32.Add(x,d.Facing==1?dx:SourceFloat32.Negate(dx));
                ground=next.After;
            }
            if(ground!=cutoff || Data.Second==null && x!=d.PositionX)
                throw new ArgumentException("Stale ground motion.");
            if(Data.Second is {} last)
            {
                Check(last,x,ground.Reaction.Animation,ground.Reaction.ControlTick);
                if((Data.Recovery?.OriginX??d.PositionX)!=x)
                    throw new ArgumentException("Wrong launch origin.");
            }
        }

        internal void Commit(ref SourceActualNeutralFrame a,ref SourceActualNeutralFrame d)
        {
            int front=a.State==203?lib.Owner.GetProperty("airFront").GetInt32():actor.SourceFront;
            int width=Posture(d)=="A"?lib.Fall.ReceiverAirFront:target.SourceFront;
            if(Math.Abs(F(a.PositionX)-F(d.PositionX))<front+width+Data.Width)
                PushGuard(ref a,ref d);
            if(Data.Latest is {Paid:false} h)
            {
                if(h.Boundary.Frame!=frame-1)throw new ArgumentException("Late launch settlement.");
                a=a with{Power=a.Power+h.AttackPower};
                d=d with{Power=d.Power+h.ReceivePower};
                trace.payments.Add(new("attack",Attacker,h.AttackPower));
                if(h.Damage>0)trace.payments.Add(new("damage",Defender,h.Damage));
                trace.payments.Add(new("receive",Defender,h.ReceivePower));
                Data=h.State is 202 or 400?Data with{First=h with{Paid=true}}:Data with{Second=h with{Paid=true}};
            }
            if(!Data.Crouched && Data.Latest is {Damage:>0} prior && frame-prior.Boundary.Frame==lib.MissingAge)
                trace.requests.Add(new(Attacker,prior.State,prior.Boundary.SourceSite,"aux")
                    {Aux=new("missing-sprite",prior.Boundary.SourceSite,7005,10,0,0)});
            if(Data.Route is {} route)
            {
                if(_raw>0)Data=Data with{Route=route with{ActiveDamage=_raw}};
                else _raw=route.ActiveDamage;
            }
            if(_raw>0)
            {
                if(Data.Route==null && (a.State==202 ? Data.First!=null || d.State!=0 :
                    a.State!=203 || Data.First is not {Paid:true} || Data.Second!=null ||
                    d.State!=5001 || a.Variables[5]!=1))
                    throw new ArgumentException("Unproved launch victim.");
                if(Data.DefenceScale!=Bits(1))throw new ArgumentException("Attack during fall defence.");
                bool guard=d.State is 130 or 131 or 151;
                if(target.HasContactRelease)
                {
                    var sample=ObserveGuard(d,_back,frame);
                    guard=sample.UpdatedGuard;
                    if(Route.GuardSample==null)Route=Route with{GuardSample=sample};
                }
                if(Strike(a,d,frame,_raw,Data.Y,guard) is {} pay)
                {
                    if(target.HasContactRelease && Route.GuardSample!.Frame!=frame)
                        throw new ArgumentException("Unproved later active contact.");
                    Contact(ref a,ref d,pay,guard);
                }
                else if(target.HasContactRelease && GuardOrigin==130)
                    throw new ArgumentException("Unproved missed approach.");
            }
            var signals=SignalsAt(a,d,frame);
            a=a with{Signals=signals.A};
            d=d with{Signals=signals.D};
        }

        private void Contact(ref SourceActualNeutralFrame a,ref SourceActualNeutralFrame d,SourceLaunchStrike pay,bool guard)
        {
            // Impact posture belongs to the receiver, independently of
            // the attacking StateDef and the subsequent guard slide.
            bool lowBlock=d.State==131;
            bool released=target.HasContactRelease && d.State==140 && Route.GuardSample is
                {State:140,Previous:130,Back:false,ActionGuard:false,UpdatedGuard:true} sample &&
                sample.Frame==frame && Route.Released==frame;
            bool entering=target.HasGuardStart && d.State==120 && Route.GuardSample is
                {State:120,Previous:0,Animation:120,AirTime:1,Back:true,ActionGuard:true,UpdatedGuard:true} start &&
                start.Frame==frame && Route.GuardStart==frame;
            if(Data.Route is {} route)
            {
                if((Data.Crouched ? d.State is not (0 or 131) && !(target.HasStandingReversal && d.State==130) && !released && !entering || Data.First!=null ||
                        guard && (_down!=lowBlock || route.Low!=lowBlock || lib.Routes!.Rows[a.State].GetProperty("mask").GetString()!="MA")
                    : d.State is not (0 or 130 or 151 or 5001)) || route.GuardStart>=0 && !guard ||
                   guard && (!_back && !released || lib.Routes!.Rows[a.State].GetProperty("mask").GetString() is not ("HA" or "MA")) ||
                   a.State==202 && Data.First!=null || a.State==203 && Data.Second!=null)
                    throw new ArgumentException("Unverified directional impact.");
                Data=Data with{Route=route with{ActiveDamage=0,Pose=null,
                    BackClock=entering && target.HasGuardRetake?
                        Input.SourceDoubleTapClock.Begin(target.BackTapWindow,frame):null,
                    Reversal=guard && target.HasReversal?new():null,
                    Guard=guard?lib.Routes!.Impacts[a.State].Enter(lowBlock,d.Facing,GuardOrigin):null}};
            }
            if(PriorDamage(d)+Data.PaidDamage+pay.Damage>=target.SourceLife)
                throw new ArgumentException("Unlinked lethal launch.");
            Data=Data with{Shake=pay.InitialShake,Hit=pay.InitialHit};
            Data=a.State is 202 or 400?Data with{First=pay,Ground=guard?null:lib.Ground(target,d.Facing).Enter(false)}
                :Data with{Second=pay};
            trace.payments.Add(new("touch",Attacker,guard?2:1,Defender,lib.Low?.Priority??lib.Owner.GetProperty("priority").GetInt32()));
            var e=lib.Hits[a.State].GetProperty("effect");
            int site=pay.Boundary.SourceSite;
            var effect=guard?lib.Routes!.Rows[a.State]:e;
            Sound(a.State,site,effect,-1);
            int spark=effect.GetProperty("spark").GetInt32();
            var offset=e.GetProperty("offset");
            trace.requests.Add(new(Attacker,a.State,site,"aux"){Aux=new("launch-spark",site,spark,
                offset[0].GetInt32(),offset[1].GetInt32(),lib.Air[spark].Durations.Sum())});
            a=a with{ContactFreeze=pay.Freeze};
            d=d with{State=guard?(lowBlock?152:150):5000,PreviousState=d.State,Time=0,VelocityX=0};
        }
    }
}
