using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private const string CastDigest="0890FD83947370D9C24D091DABDA8D96206B33B97C7A61611AC6C37084F82672";
    private CastBody? _cast;
    internal int? CastPower {get;private set;}

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseParentCast(byte[] pair,byte[] subject,byte[] peer,byte[] product,int startPower)
    {
        ArgumentNullException.ThrowIfNull(product);
        if(startPower is not(0 or 1000) || Convert.ToHexString(SHA256.HashData(product))!=CastDigest)
            throw new ArgumentException("Unverified parent command or opening power.");
        var (a,b)=ParsePublicPair(pair,subject,peer,1,1);
        using var doc=JsonDocument.Parse(product);
        var d=doc.RootElement.Clone();
        if(d.GetProperty("owner").GetProperty("archiveSha256").GetString()!=a._archiveSha256 ||
           d.GetProperty("receiver").GetString()!=b._archiveSha256)
            throw new ArgumentException("Wrong parent or target.");
        a._cast=new(d);
        a.CastPower=b.CastPower=startPower;
        return(a,b);
    }

    private sealed partial class CastBody(JsonElement d)
    {
        internal readonly Dictionary<int,JsonElement> States=d.GetProperty("states").EnumerateArray()
            .ToDictionary(s=>s.GetProperty("state").GetInt32());
        internal readonly Dictionary<int,int[]> Air=d.GetProperty("air").EnumerateArray().ToDictionary(
            a=>a.GetProperty("action").GetInt32(),a=>a.GetProperty("durations").EnumerateArray().Select(x=>x.GetInt32()).ToArray());
        internal readonly LocalBox[][] Boxes=d.GetProperty("air").EnumerateArray().Single(
            a=>a.GetProperty("action").GetInt32()==2020).GetProperty("attack").EnumerateArray()
            .Select(f=>f.EnumerateArray().Select(b=>new LocalBox(b[0].GetInt32(),b[1].GetInt32(),
                b[2].GetInt32(),b[3].GetInt32())).ToArray()).ToArray();
        internal readonly int Change=d.GetProperty("changeSite").GetInt32();
        internal readonly int ShakeAir=d.GetProperty("shake").GetProperty("action").GetInt32();
        internal readonly int ShakeDuration=d.GetProperty("shake").GetProperty("durations")[0].GetInt32();
        internal readonly float Rate=float.Parse(d.GetProperty("getHitRate").GetString()!,CultureInfo.InvariantCulture);
        internal readonly ReleaseSequence Release=new(Field(d.GetProperty("command"),"command"));
        internal readonly string Command=d.GetProperty("command").GetProperty("name").GetString()!.Trim('"');
        internal readonly int Window=Int(d.GetProperty("command"),"time"),Tap=Int(d.GetProperty("tap"),"time");
        internal static string Field(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
        internal static int Int(JsonElement e,string k)=>int.Parse(Field(e,k),CultureInfo.InvariantCulture);
    }

    // One transaction. Controller expressions use the same ordered/eager CNS evaluator
    // as the root globals, including the actual command comparison and random cursor.
    private sealed partial class CastPass(CastBody body,SourceOwnedKnockout? fall,SourcePublicCast prior,SourceRandomFrame random,int seat,int tick,ActualRunTrace trace)
    {
        internal SourcePublicCast Data=prior;
        internal SourceActualNeutralFrame? Parent;
        internal bool Frozen;
        private static string Field(JsonElement e,string k)=>CastBody.Field(e,k);
        private static int Int(JsonElement e,string k)=>CastBody.Int(e,k);
        private static int[] Pair(JsonElement e,string k)=>Field(e,k).TrimStart('s','S').Split(',')
            .Select(x=>int.Parse(x,CultureInfo.InvariantCulture)).ToArray();
        internal int Duration(int action)=>body.Air[action].Sum();
        private void Aux(int state,int line,string kind,int a=0,int b=0,int c=0,int d=0)=>
            trace.requests.Add(new(seat,state,line,"aux"){Aux=new(kind,line,a,b,c,d)});

        internal HashSet<string> Sample(InputBits key,int facing)=>Sample(key,facing,ref Data);

        private HashSet<string> Sample(InputBits key,int facing,ref SourcePublicCast cursor)
        {
            var forward=facing>0?InputBits.Right:InputBits.Left;
            var back=facing>0?InputBits.Left:InputBits.Right;
            if(cursor.FirstForward<0)
            {
                if(key==0)return [];
                if(key==forward){cursor=cursor with{FirstForward=tick};return ["holdfwd"];}
            }
            else if(cursor.Turn<0)
            {
                int age=tick-cursor.FirstForward;
                if(key==back && age<15)return ["holdback"];
                if(key==forward && age>body.Tap+1 && age is 13 or 15 && (cursor.StartPower!=0 || age==13))
                {
                    cursor=cursor with{Turn=tick};
                    return ["holdfwd"];
                }
            }
            else if(cursor.Press<0)
            {
                if(key==InputBits.LightPunch && tick==cursor.Turn+1 && tick-cursor.FirstForward<=body.Window)
                {
                    cursor=cursor with{Press=tick};
                    return [body.Command,"x","holdx"];
                }
            }
            else if(key==0)
            {
                cursor=cursor with{Released=true};
                return [];
            }
            else if(!cursor.Released && key==InputBits.LightPunch && tick-cursor.Press<38 && cursor.StartPower!=0)
                return ["holdx"];
            throw new ArgumentException("Outside the observed release, tap and button domain.");
        }

        internal void Prepare()
        {
            int pause=Data.Buffer<0?~Data.Buffer:Math.Max(0,Data.Pause-1);
            Frozen=pause>0 && Data.MoveTime==0;
            if(Frozen && Data.Chain is {} chain && Data.Helper!=null)
                Data=Data with{Chain=chain with{Frozen=chain.Frozen+1}};
            SourceCastEffect? Age(SourceCastEffect? e)
            {
                if(e==null)return null;
                var tail=Age(e.Next);
                int age=e.Age+(pause==0 || e.SuperMove?1:0);
                return e.Id!=2000 && age>Duration(e.Animation)?tail:e with{Age=age,Next=tail};
            }
            Data=Data with{Pause=pause,Buffer=Data.Buffer<0?pause:Data.Buffer,Flash=0,
                MoveTime=Math.Max(0,Data.MoveTime-1),Effects=Age(Data.Effects),
                Protected=Math.Max(0,Data.Protected-(Frozen?0:1)),Tint=Math.Max(0,Data.Tint-(Frozen?0:1))};
        }

        internal object? Resolve(string kind,string key,JsonElement args,SourceActualNeutralFrame f,SourceActualNeutralFrame enemy)
        {
            if(kind=="symbol")
            {
                if(Data.Chain!=null)
                {
                    if(key=="inguarddist" && f.Owner==SourceMixedOpening.SecondRoot)return Data.Chain.InGuardDistance?1f:0f;
                    if(key=="life" && f.Owner==SourceMixedOpening.SecondRoot)
                        return (float)(ReceiverLife-(Data.Chain.Funding?.Receipt?.Damage??0)-(Data.Chain.Earlier?.Payment.Damage??0)-
                            (Data.Contact is {Paid:true} payment?payment.Damage:0));
                    if(key=="movetype" && f.Block?.Impact!=null || key=="p2movetype" && enemy.Block?.Impact!=null)return "H";
                    if(key=="ctrl" && f.Block?.Impact!=null)return 0f;
                }
                if(fall!=null && ResolveFall(fall,key,f,enemy) is {} resolved)return resolved;
                if(key=="p2movetype" && enemy.State==2010)return "A";
                if(key=="p2statetype" && enemy.State==5000 && enemy.Time>0)return "A";
                if(f.State==5000 && f.Time>0)
                {
                    if(key=="statetype")return "A";
                    if(key=="animtime")return (float)(f.AirTime-body.ShakeDuration);
                }
                if(body.States.TryGetValue(f.State,out var state))
                {
                    if(key=="animtime")return (float)(f.AirTime-Duration(f.Animation));
                    if(key=="ctrl")return 0f;
                    if(key=="movetype")return Field(state.GetProperty("header"),"movetype");
                    if(key is "movehit" or "movecontact" && Parent!=null && Data.Contact is {} contact)
                        return contact.Guarded && key=="movehit"?0f:(float)((Data.Recovery?.FallTime??enemy.Time)+1);
                }
            }
            if(kind=="redirect" && Parent!=null && args[0].GetProperty("value").GetString()=="root" &&
               args[1].GetProperty("value").GetString()=="stateno")return (float)Parent.State;
            if((kind=="legacy-animelem" || kind=="call" && key=="animelemtime") && body.Air.TryGetValue(f.Animation,out var durations))
            {
                int n=Int(args[0],"value");
                int delta=f.AirTime-durations.Take(n-1).Sum();
                return kind=="call"?(float)delta:delta==Int(args[1],"value")?1f:0f;
            }
            return null;
        }

        private void Enter(int n,ref SourceActualNeutralFrame f,Func<JsonElement,object> eval)
        {
            int old=f.State;
            if(n==0)f=f with{State=0,PreviousState=old,Time=0};
            else
            {
                int action=(int)(float)eval(body.States[n].GetProperty("header").GetProperty("anim"));
                if(action!=n)throw new ArgumentException("Unlinked alternate button.");
                f=f with{State=n,PreviousState=old,Time=0,Animation=action,AirTime=0,VelocityX=0};
                trace.animWrites++;
            }
            trace.transfers++;
        }

        internal bool Begin(int line,JsonElement effect,ref SourceActualNeutralFrame f,Func<JsonElement,object> eval)
        {
            if(line!=body.Change || f.Owner!=SourceMixedOpening.FirstRoot)return false;
            int state=effect.GetProperty("value").GetInt32();
            if(f.State!=0 || Data.Press!=tick || state!=2000)throw new ArgumentException("Unproved command context.");
            Enter(state,ref f,eval);
            trace.requests.Add(new(seat,state,line,"start"));
            return true;
        }

        internal void Execute(SourceActualNeutralProgram actor,ref SourceActualNeutralFrame f,int player,
            Func<JsonElement,object> eval,Func<JsonElement,bool> all)
        {
            if(fall!=null && (IsFalling(f) || f.State==5000 && f.Time==Data.Contact?.Shake))
            {
                AdvanceFall(fall,ref f,player,tick,trace.requests);
                return;
            }
            if(f.State==5000)
            {
                // Pinned common1 IkSys_GetHitShaking, fall anim type Back.
                // Each shake tick reissues ChangeAnim. No inherited hitpause.
                if(player==seat || Data.Contact is not {} hit || f.Time>=hit.Shake)
                    throw new ArgumentException("Next receiver action requires the airborne 5030 body.");
                if(!hit.Paid)
                {
                    f=f with{Power=f.Power+hit.GivePower};
                    Data=Data with{Contact=hit with{Paid=true}};
                    if(Data.Continuous)
                    {
                        trace.payments.Add(new("damage",player,hit.Damage));
                        trace.payments.Add(new("receive",player,hit.GivePower));
                    }
                }
                // char.go decrements hit time on the action that exhausts shake.
                if(Data.Recovery is {} recovery)Data=Data with{Recovery=recovery with{FallTime=f.Time+1}};
                if(f.Time+1==hit.Shake)Data=Data with{Contact=Data.Contact! with{HitTime=hit.HitTime-1}};
                f=f with{Animation=body.ShakeAir,AirTime=1,Time=f.Time+1};
                trace.requests.Add(new(player,5000,508,"aux"){Aux=new("forcefeedback",508,15,140,0,0)});
                return;
            }
            while(f.State!=0)
            {
                bool transfer=false;
                int n=f.State;
                foreach(var c in body.States[n].GetProperty("controllers").EnumerateArray())
                {
                    trace.sites++;
                    if(!all(c.GetProperty("all")) || !c.GetProperty("groups").EnumerateArray().Any(all))continue;
                    int line=c.GetProperty("line").GetInt32();
                    var e=c.GetProperty("effect");
                    string kind=Field(c,"kind");
                    switch(kind)
                    {
                        case "nothitby":
                            int protect=e.TryGetProperty("time",out _)?Int(e,"time"):1;
                            if(Parent==null)Data=Data with{Protected=protect};
                            Aux(n,line,kind,protect);break;
                        case "width":Aux(n,line,kind,Pair(e,"edge")[0]);break;
                        case "assertspecial":Aux(n,line,Field(e,"flag").ToLowerInvariant());
                            if(e.TryGetProperty("flag2",out _))Aux(n,line,Field(e,"flag2").ToLowerInvariant());
                            break;
                        case "envcolor":Data=Data with{Flash=Int(e,"time")};
                            Aux(n,line,kind,Data.Flash,Int(e,"under"));break;
                        case "palfx":Data=Data with{Tint=Int(e,"time")};Aux(n,line,kind,Data.Tint);break;
                        case "superpause":
                            int cost=e.TryGetProperty("poweradd",out var power)?(int)(float)eval(power):0;
                            if(f.Power+cost<0 || Data.Buffer<0)throw new ArgumentException("Unfunded or competing pause.");
                            f=f with{Power=f.Power+cost};
                            Data=Data with{Buffer=~Int(e,"time"),MoveTime=e.TryGetProperty("movetime",out _)?Int(e,"movetime"):0};
                            Aux(n,line,kind,~Data.Buffer,Data.MoveTime,cost);
                            if(e.TryGetProperty("sound",out _))trace.requests.Add(new(seat,n,line,"sound",Int(e,"sound"),0,-1));
                            break;
                        case "playsnd":
                            var sound=Pair(e,"value");
                            trace.requests.Add(new(seat,n,line,"sound",sound[0],sound[1],e.TryGetProperty("channel",out _)?Int(e,"channel"):-1));
                            break;
                        case "explod":
                            int anim=Int(e,"anim"),id=e.TryGetProperty("id",out _)?Int(e,"id"):0;
                            var pos=Pair(e,"pos");
                            float x=pos[0],y=pos[1];
                            if(e.TryGetProperty("random",out _))
                            {
                                float Offset(int span)
                                {
                                    random.Next();trace.draws++;
                                    return -span/2f+(float)random.State.Seed*span/int.MaxValue;
                                }
                                var span=Pair(e,"random");
                                x+=Offset(span[0]);y+=Offset(span[1]);
                            }
                            _=Duration(anim);
                            Data=Data with{Effects=new(anim,id,1,e.TryGetProperty("supermove",out _),Data.Effects)};
                            Aux(n,line,"cast-explod",anim,id,BitConverter.SingleToInt32Bits(x),BitConverter.SingleToInt32Bits(y));
                            break;
                        case "removeexplod":
                            int remove=Int(e,"id");
                            SourceCastEffect? Remove(SourceCastEffect? air)=>air==null?null:
                                air.Id==remove?Remove(air.Next):air with{Next=Remove(air.Next)};
                            Data=Data with{Effects=Remove(Data.Effects)};
                            Aux(n,line,kind,remove);break;
                        case "velset":f=f with{VelocityX=Bits(Int(e,"x"))};break;
                        case "helper":
                            if(Data.Chain is {} chain)
                            {
                                if(chain.Born>=0 || Data.Contact!=null || Data.Recovery!.RetiredFrame>=0)
                                    throw new ArgumentException("Contended helper slot.");
                                Data=Data with{Chain=chain with{LastId=checked(chain.LastId+1),Born=tick}};
                            }
                            if(Data.Helper!=null)throw new ArgumentException("Duplicate parent slot.");
                            Data=Data with{Helper=new(Int(e,"id"),Int(e,"stateno"),0,
                                Bits(F(f.PositionX)+f.Facing*Pair(e,"pos")[0]))};
                            Aux(n,line,kind,Data.Helper.Id,Data.Helper.State);break;
                        case "bindtoparent":
                            int local=Pair(e,"pos")[0];
                            f=f with{PositionX=Bits(F(Parent!.PositionX)+f.Facing*local)};
                            Data=Data with{Helper=Data.Helper! with{BindWrites=Data.Helper.BindWrites+1}};
                            Aux(n,line,kind,local);break;
                        case "hitdef":
                            Data=Data with{Helper=Data.Helper! with{HitSite=line}};
                            trace.requests.Add(new(seat,n,line,"hitdef"));break;
                        case "hitoverride":
                            Data=Data with{Helper=Data.Helper! with{Override=Int(e,"stateno")}};
                            Aux(n,line,kind,Data.Helper.Override);break;
                        case "destroyself":
                            Data=Data with{Helper=null,Recovery=Data.Recovery is {} live?live with{RetiredFrame=tick}:null};
                            Aux(n,line,kind);return;
                        case "changestate":
                            int next=Int(e,"value");
                            if(next is not(0 or 2010))throw new ArgumentException("Unlinked alternate exit.");
                            Enter(next,ref f,eval);transfer=true;break;
                        default:throw new ArgumentException("Unlinked parent controller "+line);
                    }
                    if(transfer)break;
                }
                if(transfer)continue;
                if(Parent!=null)
                {
                    Data=Data with{Helper=Data.Helper! with{Time=f.Time+1,X=f.PositionX}};
                    return;
                }
                var motion=actor._walk.StandMotion(f.VelocityX);
                var dx=f.Facing==1?motion.LocalDisplacementX:SourceFloat32.Negate(motion.LocalDisplacementX);
                f=f with{PositionX=SourceFloat32.Add(f.PositionX,dx),VelocityX=motion.VelocityAfterX,
                    Time=f.Time+1,AirTime=f.AirTime+1};
                return;
            }
        }

        internal void Collide(SourceActualNeutralProgram peer,SourceActualNeutralFrame root,ref SourceActualNeutralFrame target)
        {
            if(Data.Contact!=null || Data.Helper is not {HitSite:>0} h)return;
            bool guard=Data.Chain!=null && target.Block is {Contact:null} && target.State is 120 or 130;
            if(target.State!=0 && !guard)throw new ArgumentException("Unproved helper opponent.");
            int age=h.Time-1,element=0;
            foreach(int ticks in body.Air[h.State]){if(age<ticks)break;age-=ticks;element++;}
            var attack=body.Boxes[element];
            int hurtIndex=peer.ContactElement(target);
            var hurt=peer._contactAir[target.Animation].Hurt[hurtIndex];
            var from=root with{PositionX=h.X};
            for(int i=0;i<attack.Length;i++)
            for(int j=0;j<hurt.Length;j++)
            {
                var overlap=Overlap(attack[i],from,hurt[j],target);
                if(overlap.X<0 || overlap.Y<0)continue;
                var hit=body.States[h.State].GetProperty("controllers").EnumerateArray()
                    .Single(c=>c.GetProperty("line").GetInt32()==h.HitSite).GetProperty("effect");
                var boundary=new SourceActualContactBoundary(tick,seat,1-seat,h.HitSite,element+1,hurtIndex+1,i,j,
                    overlap.X,overlap.Y,root.Owner,Convert.ToHexString(SHA256.HashData(
                        System.Text.Encoding.UTF8.GetBytes(hit.GetRawText())))){ReceiverOwner=target.Owner};
                int damage=Pair(hit,"damage")[0],shake=Pair(hit,"pausetime")[1];
                float[] vel=Field(hit,"ground.velocity").Split(',').Select(s=>float.Parse(s,CultureInfo.InvariantCulture)).ToArray();
                int spark=int.Parse(Field(hit,guard?"guard.sparkno":"sparkno")[1..],CultureInfo.InvariantCulture);
                // Nonzero vertical knockback selects air.hittime even on a standing
                // victim. The pinned pre-Ikemen attacker gets one compatibility tick.
                int hitTime=Int(hit,vel[1]!=0?"air.hittime":"ground.hittime")+1;
                int power=(int)(damage*body.Rate);
                if(guard)
                {
                    damage=Pair(hit,"damage")[1];
                    power/=2;
                    hitTime=Int(hit,"ground.slidetime");
                    vel[1]=0;
                }
                Data=Data with{Contact=new(boundary,damage,power,shake,vel[0],vel[1],hitTime)
                    {ActorId=Data.Chain?.LastId??0,Guarded=guard,
                        Origin=Data.Chain==null?null:new(h.X,target.PositionX,target.Animation)},
                    Effects=new(spark,-1,1,true,Data.Effects)};
                if(Data.Continuous)trace.payments.Add(new("touch",seat,guard?2:1,1-seat,
                    int.Parse(Field(hit,"priority").Split(',')[0],CultureInfo.InvariantCulture),true)
                    {ActorId=Data.Chain?.LastId??0});
                var sound=Pair(hit,guard?"guardsound":"hitsound");
                trace.requests.Add(new(seat,h.State,h.HitSite,"sound",sound[0],sound[1],-1));
                var pos=Pair(hit,"sparkxy");
                Aux(h.State,h.HitSite,"helper-spark",spark,pos[0],pos[1]);
                if(guard)
                {
                    target=target with{State=150,PreviousState=target.State,Time=0,
                        Block=target.Block! with{Contact=boundary,Pose=null,Impact=GuardImpact!.Enter(false,target.Facing)}};
                    return;
                }
                Aux(h.State,h.HitSite,"target-palfx",Int(hit,"palfx.time"));
                target=target with{State=5000,PreviousState=target.State,Time=0};
                return;
            }
        }
    }

    internal SourceActualNeutralStep StepCast(SourceActualNeutralProgram second,SourceActualNeutralPair pair,
        FrameInput input,ref SourcePublicCast? data)
    {
        int seat=HasQuietSource?0:1;
        var owner=seat==0?this:second;
        var peer=seat==0?second:this;
        var a=seat==0?pair.P1:pair.P2;
        var b=seat==0?pair.P2:pair.P1;
        int tick=pair.Frame;
        var peerKey=seat==0?input.Player2:input.Player1;
        if(data==null || tick>=(HasRecast?data.RecastLimit:600) || data.Recovery==null && peerKey!=0)
            throw new ArgumentException("Unexpected input or cast lifetime.");
        var rng=new SourceRandomFrame(pair.Random);
        var trace=new ActualRunTrace();
        var pass=new CastPass(owner._cast!,owner._castFall,data,rng,seat,tick,trace);
        var key=seat==0?input.Player1:input.Player2;
        HashSet<string> commands,peerCommands;
        if(data.Chain!=null)
        {
            pass.GuardImpact=peer._recastGuard;
            pass.GuardPose=peer._standingGuard!.Pose;
            pass.Distance=owner._attackDistance;
            pass.ReceiverLife=peer.SourceLife;
            (commands,peerCommands)=pass.SampleChain(key,peerKey,a,ref b);
        }
        else
        {
            commands=pass.Sample(key,a.Facing);
            peerCommands=data.Recovery==null?[]:peer.SampleAfterRise(ref pass.Data,peerKey,tick,b.Facing);
        }
        pass.Prepare();
        if(pass.Data.Pause>0 && pass.Data.Chain is {FundingSuspended:true} waiting)
        {
            var funding=waiting.Funding!;
            var window=funding.Window!;
            pass.Data=pass.Data with{Chain=waiting with{Funding=funding with{
                Window=window with{Skipped=window.Skipped+1}}}};
        }
        if(pass.Data.Chain is {Interlude:{Push:not null} history} chain)
            pass.Data=pass.Data with{Chain=chain with{Interlude=history with{Push=null}}};
        if(!pass.Frozen)
        {
            // Sort existing actors before prepare. A newborn is appended after both roots.
            bool peerFirst=pass.Data.Chain?.FundingSuspended!=true &&
                (b.State==200 || seat==1 && a.State is not(200 or 2010) &&
                b.State is not(5000 or 5030 or 5035 or 5050 or 5100 or 5101 or 5110));
            bool queued=data.Helper!=null;
            if(a.State is 0 or 20)a=owner.Prepare(a,commands.Where(x=>x is "holdfwd" or "holdback").ToHashSet());
            if(pass.Data.Recovery is {ReturnFrame:>=0})b=peer.Prepare(b,peerCommands);
            int PeerFront()=>owner._castFall is {} fall &&
                (b.State is 5030 or 5035 or 5050 || b.State==5000 && b.Time>0)?fall.ReceiverAirFront:peer.SourceFront;
            void Peer()
            {
                if(pass.Data.Chain is {FundingSuspended:true} pending)
                {
                    b=peer.ActRoot(b,a,peerCommands,1-seat,tick,b.Hit,owner.SourceFront,rng,trace,owner);
                    ValidateMixedReceiver(owner,peer,b);
                    var funding=pending.Funding!;
                    if(b.State==5001 && b.Hit is {Clock.Reaction.TerminalRequested:false} &&
                       tick-pass.Data.Press-funding.Window!.Skipped<funding.Window.OverlapSlots)
                        return;
                    if(b.State!=0 || b.Hit is not {Clock.Reaction.TerminalRequested:true} completed)
                        throw new ArgumentException("Unproved action beyond the recovery window.");
                    pass.Data=pass.Data with{Chain=pending with{Funding=funding with{
                        Window=funding.Window! with{Exit=tick}}}};
                    ArchiveFunding(this,second,pair,ref a,ref b,ref pass.Data,completed);
                    return;
                }
                b=peer.ActRoot(b,a,peerCommands,1-seat,tick,null,
                    owner.SourceFront+PeerFront()-peer.SourceFront,rng,trace,cast:pass);
            }
            void ObjectSlot()
            {
                if(pass.Data.Helper is not {} h)return;
                pass.Parent=a;
                var child=new SourceActualNeutralFrame(a.Owner,h.State,0,h.Time,h.State,h.Time,a.Facing,h.X,0,0,new int[60]);
                owner.ActRoot(child,b,[],seat,tick,null,PeerFront(),rng,trace,cast:pass);
                pass.Parent=null;
            }
            if(peerFirst && pass.Data.Pause==0)Peer();
            a=owner.ActRoot(a,b,commands,seat,tick,null,PeerFront(),rng,trace,cast:pass);
            if(queued)ObjectSlot();
            if(!peerFirst && pass.Data.Pause==0)Peer();
            if(!queued)ObjectSlot();
            owner.PushBeforeStrike(peer,ref a,ref b,ref pass.Data);
            if(owner.HasWhiffRecast)owner.PushBeforeHelper(peer,ref a,ref b,ref pass.Data);
            pass.Collide(peer,a,ref b);
            if(data.Chain!=null)pass.Complete(a,b);
            if((a.Attack is {HitDefActive:true} || b.Attack is {HitDefActive:true}) && FindMixedContact(this,second,seat==0?a:b,seat==0?b:a,tick)!=null)
                throw new ArgumentException("Unproved fallback punch collision.");
        }
        data=pass.Data;
        return new(new(seat==0?a:b,seat==0?b:a,rng.State,tick+1),trace.sites,trace.reads,trace.writes,
            trace.draws,trace.transfers,trace.animWrites){Requests=trace.requests.AsReadOnly(),ContactWrites=trace.payments.AsReadOnly()};
    }
}
