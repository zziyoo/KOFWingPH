using System.Text.Json;
using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length!=12)
    throw new ArgumentException("LaunchCheck PAIR SUBJECT PEER CAST FALL SESSION COMMANDS RECAST CLOSE RELEASE LAUNCH NATIVE");
var p=args.Take(10).Select(File.ReadAllBytes).ToArray();
BattleSimulation Load(int seat,bool launch=false)
{
    var (a,b)=launch?SourceActualNeutralProgram.ParseLaunchSession(
        p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],File.ReadAllBytes(args[10])):
        SourceActualNeutralProgram.ParseReleaseSession(p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9]);
    return BattleSimulation.ForActualMixedSession(seat==0?a:b,seat==0?b:a,new(-600,600,0,34));
}

FrameInput Keys(int t,int seat,int press,int walk)
{
    InputBits f=seat==0?InputBits.Right:InputBits.Left;
    InputBits b=seat==0?InputBits.Left:InputBits.Right;
    InputBits k=t switch{
        184 or 197 or >=386 and <440 or 480 or 493=>f,
        >184 and <197 or >=481 and <493=>b,
        198 or 494=>InputBits.LightPunch,_=>0};
    InputBits d=t is >=428 and <493 || t>=press-walk && t<press?b:t==press?InputBits.LightPunch:0;
    return new(t,seat==0?k:d,seat==0?d:k);
}

string label="";
int steps=0,refusals=0,hits=0,missing=0;
long draws=0;
void Check(bool valid,string why){if(!valid)throw new InvalidDataException(label+" "+why);}
void Reject(Action operation)
{
    try{operation();}
    catch(ArgumentException){refusals++;return;}
    throw new InvalidDataException("Missing rejection "+label);
}
// Re-seal both sides so that semantic validation, not a stale digest, rejects the edit.
static BattleState Alter(BattleState s,Func<SourceActualNeutralFrame,SourceActualNeutralFrame> change,
    Func<SourcePublicCast,SourcePublicCast>? patch=null)
{
    var hosts=s.Fighters.Select(f=>{
        var h=f.SourceActualNeutralHost!;
        return h with{PublicRound=h.PublicRound! with{
            PairDigest="",Cast=patch==null?h.PublicRound.Cast:patch(h.PublicRound.Cast!)},Root=change(h.Root)};
    }).ToArray();
    var data=new{a=hosts[0],b=hosts[1],random=s.SourceRandom!.Value};
    var digest=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(data)));
    var fighters=s.Fighters.Select((f,i)=>f with{SourceActualNeutralHost=hosts[i] with{
        PublicRound=hosts[i].PublicRound! with{PairDigest=digest}}}).ToArray();
    return new BattleState(s.Frame,fighters,s.StateVersion){SourceRandom=s.SourceRandom};
}

var proof=File.ReadAllBytes(args[10]);
using var launchDoc=JsonDocument.Parse(proof);
using var pair=JsonDocument.Parse(p[0]);
using var cast=JsonDocument.Parse(p[3]);
using var fall=JsonDocument.Parse(p[4]);
var air=new Dictionary<int,int[]>[]{new(),new()};
using var session=JsonDocument.Parse(p[5]);
var guardSpark=new int[2];
var sparks=new int[2];
for(int i=0;i<2;i++)
{
    using var actor=JsonDocument.Parse(p[i+1]);
    var root=actor.RootElement;
    var opening=pair.RootElement.GetProperty("roots")[i];
    sparks[i]=opening.GetProperty("spark").GetProperty("animation").GetInt32();
    void Track(int id,JsonElement a)=>air[i][id]=a.GetProperty("durations").Deserialize<int[]>()!;
    void Tracks(JsonElement animations)
    {
        foreach(var a in animations.EnumerateArray())Track(a.GetProperty("action").GetInt32(),a);
    }
    var guard=session.RootElement.GetProperty("roots")[i];
    Tracks(guard.GetProperty("air"));
    guardSpark[i]=guard.GetProperty("spark").GetProperty("animation").GetInt32();
    Tracks(root.GetProperty("walk").GetProperty("animations"));
    foreach(var a in opening.GetProperty("bodies").EnumerateArray())Track(a.GetProperty("state").GetInt32(),a);
    var normal=root.GetProperty("normalAttack");
    Track(200,normal);
    if(i==0)
    {
        using var source=JsonDocument.Parse(File.ReadAllBytes(args[8]));
        Track(205,source.RootElement.GetProperty("normalSet").GetProperty("profiles")[1].GetProperty("normalAttack"));
    }
    Tracks(normal.GetProperty("settlement").GetProperty("groundHit").GetProperty("program").GetProperty("animations"));
    Tracks(launchDoc.RootElement.GetProperty(i==0?"receiver":"attacker").GetProperty("animations"));
    Tracks(i==0?cast.RootElement.GetProperty("air"):fall.RootElement.GetProperty("animations"));
}
static int Elem(int[] times,int age)
{
    for(int i=0;i<times.Length;i++)if(times[i]<0 || (age-=times[i])<0)return i+1;
    return 1;
}
static string Bool(bool x)=>x?"true":"false";
static int Code(InputBits x)=>x switch{InputBits.Right=>8,InputBits.Left=>4,InputBits.LightPunch=>128,_=>0};

var (oldSubject,_)=SourceActualNeutralProgram.ParseReleaseSession(p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9]);
var (_,newPeer)=SourceActualNeutralProgram.ParseLaunchSession(p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],proof);
Reject(()=>BattleSimulation.ForActualMixedSession(oldSubject,newPeer,new(-600,600,0,34)));
Reject(()=>SourceActualNeutralProgram.ParseLaunchSession(p[0],p[2],p[1],p[3],p[4],p[5],p[6],p[7],p[8],p[9],proof));
proof[^2]^=1;
Reject(()=>SourceActualNeutralProgram.ParseLaunchSession(p[0],p[1],p[2],p[3],p[4],p[5],p[6],p[7],p[8],p[9],proof));
foreach(var (name,press,walk) in new[]{("launch",538,3),("later",549,5)})
for(int seat=0;seat<2;seat++)
{
    var prior=Load(seat);
    var s=prior.CreatePublicOpeningStart(-60,60,1);
    for(int t=0;t<press;t++)s=prior.Step(s,Keys(t,seat,press,walk)).State;
    try{prior.Step(s,Keys(press,seat,press,walk));throw new InvalidDataException("Missing legacy gate");}
    catch(ArgumentException ex) when(ex.Message.Contains("202 at 1518"))
    {Console.WriteLine($"RED {name} seat{seat} t{press} {ex.Message}");}
    var sim=Load(seat,true);
    s=sim.CreatePublicOpeningStart(-60,60,1);
    var frozen=Load(seat,true);
    Reject(()=>sim.CreatePublicOpeningStart(-60,60,2));
    Reject(()=>prior.Step(s,FrameInput.Empty(0)));
    var records=File.ReadLines(Path.Combine(args[11],$"{name}-{seat}.log"))
        .Where(x=>x.Length!=0).Select(x=>x.Split(' ')).ToLookup(x=>x[0]);
    string[][] Rows(string key)=>records[key].OrderBy(r=>int.Parse(r[1])).ToArray();
    ILookup<int,string> Events(string key)=>records[key].ToLookup(r=>int.Parse(r[1]),r=>r[2]);
    var rows=Rows("STEP");
    var motion=Rows("FALL");
    var flags=Rows("LEDGER");
    var lift=Rows("LIFT");
    var order=Events("ORDER");
    var overlap=Events("AIR");
    var direct=Events("REQUEST");
    var live=new BattleSession(s,simulation:sim);
    var rng=new SourceRandomFrame(SourceRandomState.Begin(1));
    int paid=0;
    using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    for(int t=0;t<760;t++)
    {
        label=$"{name} seat{seat} t{t}";
        var row=rows[t];
        var input=Keys(t,seat,press,walk);
        Check(int.Parse(row[1])==t && int.Parse(row[2])==Code(seat==0?input.Player1:input.Player2) &&
            int.Parse(row[3])==Code(seat==1?input.Player1:input.Player2),"physical input");
        var before=BattleCheckpoint.Write(s);
        if(t==press-1)
        {
            // Release from an unmeasured two/four-step approach.
            Reject(()=>sim.Step(s,Keys(press,seat,press,walk) with{Frame=t}));
        }
        if(t==press)
        {
            Reject(()=>sim.Step(s,new(t,InputBits.LightPunch,InputBits.LightPunch)));
            Reject(()=>sim.Step(s,new(t,InputBits.Down,InputBits.Down)));
        }
        if(t==press+1 || t==press+33 || t==press+99 || t==759)
        {
            Reject(()=>sim.Step(s,new(t,InputBits.Left,0)));
            Reject(()=>sim.Step(s,new(t,0,InputBits.LightPunch)));
        }
        if(t==press+29)
        {
            void Corrupt(Func<SourceLaunch,SourceLaunch> edit)
            {
                Reject(()=>sim.Step(Alter(s,f=>f,c=>c with{Chain=c.Chain! with{
                    Sequence=c.Chain!.Sequence! with{Launch=edit(c.Chain!.Sequence!.Launch!)}}}),input));
            }
            Corrupt(q=>q with{First=q.First! with{Paid=false}});
            Corrupt(q=>q with{Second=q.Second! with{Paid=true}});
            Corrupt(q=>q with{Second=q.Second! with{Boundary=q.Second.Boundary with{OverlapY=0}}});
            Corrupt(q=>q with{Second=q.Second! with{Damage=q.Second.Damage+1}});
            Corrupt(q=>q with{Motion=q.Motion with{VelocityX=0}});
            Corrupt(q=>q with{First=null});
            Corrupt(q=>q with{Vy=q.Vy^1});
            Corrupt(q=>q with{Second=q.Second! with{AttackerY=q.Second.AttackerY^1}});
            Corrupt(q=>q with{DefenceScale=BitConverter.SingleToUInt32Bits(1.5f)});
            Reject(()=>sim.Step(Alter(s,f=>f.State==203?f with{
                Variables=f.Variables.Select((x,i)=>i==5?0:x).ToArray()}:f),input));
        }
        live.StepExact(1,_=>input);
        var result=live.LastCommittedStep!;
        Check(live.CurrentState==result.State && live.Scheduler.TotalSteps==t+1,"commit");
        var replay=frozen.Step(BattleCheckpoint.Read(before),input);
        var requests=result.PublicOpeningRequests!;
        var after=BattleCheckpoint.Write(result.State);
        Check(after.SequenceEqual(BattleCheckpoint.Write(replay.State)) &&
            result.Events.SequenceEqual(replay.Events) && requests.SequenceEqual(replay.PublicOpeningRequests!) &&
            BattleCheckpoint.Write(s).SequenceEqual(before),"replay");
        digest.AppendData(after);
        s=result.State;
        var data=s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!;
        var q=data.Chain!.Sequence!.Launch;
        int limit=128;
        while(rng.State.Seed!=int.Parse(row[4]) && limit-->0)rng.Next();
        Check(s.SourceRandom==rng.State,$"random {s.SourceRandom} native {rng.State}");
        Check(row[7]==(data.Helper==null?"2":"3"),"queue");
        Check((q!=null)==(t>=press),"launch entry");
        missing+=requests.Count(r=>r.Aux?.Kind=="missing-sprite");
        var cues=requests.Where(x=>x.Aux?.Kind is "afterimage" or "forcefeedback")
            .Select(x=>$"{x.Seat}/{x.Aux!.Value.Kind}/{x.Aux.Value.A}");
        Check(cues.SequenceEqual(direct[t]),"requests "+string.Join(',',cues)+" expected "+string.Join(',',direct[t]));
        for(int role=0;role<2;role++)
        {
            int id=role==0?seat:1-seat;
            var f=s.Fighter(id);
            var h=f.SourceActualNeutralHost!;
            var root=h.Root;
            var clock=h.PublicRound!;
            var parts=row[8+role].Split(':');
            var times=air[role][root.State==191?191:root.Animation];
            var view=$"{root.State}/{root.PreviousState}/{root.Time}/{root.Animation}/{Bool(clock.Countdown==0 && root.State is 0 or 20 or 120 or 130 or 140)}/{root.PositionX:x8}/{root.VelocityX:x8}/{f.Health}/{root.Power}/{f.HitstopRemainingFrames}/{root.Facing}/{Elem(times,root.AirTime)}/{Elem(times,root.AirTime-1)}";
            Check(view==parts[0],$"role {role} {view} native {parts[0]}");
            Check(parts[1]==string.Concat(root.Variables.Select((v,j)=>v==0?"":$"{j}={v},")),"variable bank");
            var effects=parts[2].Split(',',StringSplitOptions.RemoveEmptyEntries).ToList();
            if(clock.OverlayAge!=0)Check(effects.Remove($"191=0/{clock.OverlayAge}"),"overlay");
            if(role==0)for(var e=data.Effects;e!=null;e=e.Next)
                Check(effects.Remove($"{e.Animation}={e.Id}/{e.Age}"),"cast effect");
            if(clock.SparkAge!=0)Check(effects.Remove($"{(clock.BlockSparkDuration>0?7005:sparks[role])}=-1/{clock.SparkAge}"),"normal spark");
            Check(effects.Count==clock.MeterCount && effects.All(x=>x.StartsWith("6000=6000/")),"effects");
            if(q==null)continue;
            var c=q.Recovery;
            bool receiver=role==0;
            string vertical=receiver?$"{c?.PositionY??0:x8}/{c?.VelocityY??0:x8}":$"{q.Y:x8}/{q.Vy:x8}/3eb33333/c0900000";
            Check(motion[t][role+2]==vertical,$"role {role} motion {vertical} expected {motion[t][role+2]}");
            string Target(int target)=>target<0?"0/-1":$"1/{56+target}";
            var sig=root.Signals!;
            int move=root.State is >=5000 and <5120?65536:root.State is 202 or 203 or 204?131072:32768;
            int posture=root.State switch
            {
                203 or 5030 or 5035 or 5050=>4,>=5100=>8,
                5000 when q.Second!=null && root.Time>0=>4,_=>1
            };
            var last=q.Second??q.First;
            int pending=receiver && last is {Paid:false}?last.Damage:0;
            var line=$"{sig.MoveHit}/{sig.MoveHit+sig.MoveGuarded}/{sig.MoveGuarded}/{sig.Countered}/{Bool(sig.InGuardDistance)}/{Bool(sig.Guarded)}/{Target(sig.TargetSeat)}/{Target(sig.TargetedBySeat)}/{pending}/{sig.ReceivedHits}/{(receiver?q.Shake:0)}/{(receiver?q.Hit:-1)}/{posture}/{move}/{(receiver?c?.GroundSpeed??0:data.Recovery!.Cursor!.GroundSpeed)}";
            Check(line==flags[t][2+role],$"role {role} ledger {line} native {flags[t][2+role]}");
            if(!receiver)continue;
            bool falling=q.Second!=null && root.State is >=5000 and <5120;
            var ghv=$"{q.Shake}/{q.Hit}/{q.FallTime}/{c?.FallCount??0}/{Bool(falling)}/false/{c?.DownTime??50}/{c?.GroundSpeed??0}";
            var liftRow=lift[t][2].Split('/');
            Check(ghv==string.Join('/',liftRow.Take(8)),$"fall {ghv} native {lift[t][2]}");
            if(c!=null)
            {
                int thrown=int.Parse(liftRow[9])==9344?int.Parse(liftRow[8]):0;
                int immune=Math.Max(int.Parse(liftRow[9])==7?int.Parse(liftRow[8]):0,int.Parse(liftRow[10]));
                Check(c.ThrowImmune==thrown && c.AllImmune==immune,"immunity");
            }
            var def=lift[t][3].Split('/');
            float defence=float.Parse(def[5],System.Globalization.CultureInfo.InvariantCulture);
            Check(int.Parse(def[6])==q.Width && def[4]=="1" && q.DefenceScale==BitConverter.SingleToUInt32Bits(defence),
                "width/multipliers "+lift[t][3]);
            if(last!=null && !last.Paid)
            {
                var b=last.Boundary;
                string contact=$"{57-seat}/{56+seat}/{BitConverter.SingleToUInt32Bits(b.OverlapX):x8}/{BitConverter.SingleToUInt32Bits(b.OverlapY):x8}";
                Check(overlap[t].SequenceEqual([contact]),"geometry "+contact);
                Check(lift[t][3].StartsWith($"{last.Damage}/{last.AttackPower}/{last.ReceivePower}/4/"),"source payment");
            }
            else Check(!overlap[t].Any(),"extra contact");
        }
        string sounds=string.Concat(requests.Where(r=>r.Kind=="sound" || r.Aux?.Kind=="commonsound")
            .Select(r=>r.Aux is {} cue?$"{r.Seat}/{cue.A}/{cue.B}/{cue.C},":$"{r.Seat}/{r.Group}/{r.Sample}/{r.Channel},"));
        Check(row[10]==sounds+"-","sound "+sounds+" native "+row[10]);
        var payments=result.Events.Where(e=>e.Type==BattleEventType.Hit).ToArray();
        var writes=result.SourceContactWrites!;
        string Format(SourceContactWrite w)=>w.Kind=="touch"
            ?$"touch/{(w.Helper?w.ActorId:w.Seat+56)}/{w.Target+56}/{w.Priority}/{w.Value}"
            :$"{w.Kind}/{w.Seat+56}/{w.Value}";
        Check(writes.SequenceEqual(replay.SourceContactWrites!) && writes.Select(Format).SequenceEqual(order[t]),
            $"collision or payment order {string.Join(" ",writes.Select(Format))} native {string.Join(" ",order[t])}");
        Check(writes.Where(w=>w.Kind=="damage").Select(w=>(w.Seat,w.Value))
            .SequenceEqual(payments.Select(p=>(1-p.SourceFighterId,p.Amount))),"published damage order");
        if(q!=null && payments.Length>0)Check(payments.Single().MoveId=="source-state-"+(q.Second??q.First)!.State,"payment owner");
        paid+=payments.Length;
        steps++;
    }
    Reject(()=>sim.Step(s,FrameInput.Empty(760)));
    var final=s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!.Sequence!.Launch!;
    Check(paid==4 && final.Second is {Paid:true} && final.ReturnFrame>0 &&
        s.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0),"standing return");
    hits+=paid;draws+=rng.State.Draws;
    Console.WriteLine($"{name} seat={seat} steps={s.Frame} hits={paid} touches={final.First!.Boundary.Frame},{final.Second!.Boundary.Frame} return={final.ReturnFrame} draws={rng.State.Draws} checkpoints={Convert.ToHexString(digest.GetHashAndReset())}");
}
Check(missing==8,"unresolved spark frame");
Console.WriteLine($"Q174 steps={steps} restores={steps} payments={hits} missing={missing} draws={draws} negatives={refusals}");
