using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length is not (5 or 6))throw new ArgumentException("ChainCheck PAIR SUBJECT PEER CAST NATIVE [FALL]");
var recovery=args.Length==6?File.ReadAllBytes(args[5]):null;
var pair=File.ReadAllBytes(args[0]);
var subject=File.ReadAllBytes(args[1]);
var peer=File.ReadAllBytes(args[2]);
var product=File.ReadAllBytes(args[3]);
var stage=new StageDefinition(-600,600,0,60);
string label="";
int rejects=0,steps=0,boundaries=0,hits=0,retired=0,slots=0,blocked=0;
void Check(bool ok,string why){if(!ok)throw new InvalidDataException(label+" "+why);}
void Reject(Action fn)
{
    try{fn();}
    catch(Exception e)when(e is ArgumentException or JsonException){rejects++;return;}
    throw new InvalidDataException("Expected refusal "+label);
}
// Make both copies agree and re-seal the pair. A structurally valid
// snapshot must still fail the source replay if its sysVar(1) is impossible.
static BattleState WrongImpactSpeed(BattleState s)
{
    var hosts=s.Fighters.Select(f=>{
        var h=f.SourceActualNeutralHost!;
        var round=h.PublicRound!;
        var cast=round.Cast!;
        var recovery=cast.Recovery!;
        var cursor=recovery.Cursor!;
        var altered=recovery with{Cursor=cursor with{GroundSpeed=cursor.GroundSpeed+1}};
        return h with{PublicRound=round with{PairDigest="",Cast=cast with{Recovery=altered}}};
    }).ToArray();
    var data=new{a=hosts[0],b=hosts[1],random=s.SourceRandom!.Value};
    var digest=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(data)));
    var fighters=s.Fighters.Select((f,i)=>f with{SourceActualNeutralHost=hosts[i] with{
        PublicRound=hosts[i].PublicRound! with{PairDigest=digest}}}).ToArray();
    var changed=new BattleState(s.Frame,fighters,s.StateVersion){SourceRandom=s.SourceRandom};
    return BattleCheckpoint.Read(BattleCheckpoint.Write(changed));
}
BattleSimulation Load(int seat,int power)
{
    var (a,b)=recovery==null?SourceActualNeutralProgram.ParseParentCast(pair,subject,peer,product,power):
        SourceActualNeutralProgram.ParseParentCastRecovery(pair,subject,peer,product,recovery,power);
    return seat==0?BattleSimulation.ForActualMixedSession(a,b,stage):BattleSimulation.ForActualMixedSession(b,a,stage);
}
var normal=SourceActualNeutralProgram.ParsePublicPair(pair,subject,peer,1,1);
var old=BattleSimulation.ForActualMixedSession(normal.Subject,normal.Peer,stage);
var cast=Load(0,1000);
Reject(()=>Load(0,999));
Reject(()=>SourceActualNeutralProgram.ParseParentCast(pair,subject,peer,[..product,32],1000));
Reject(()=>SourceActualNeutralProgram.ParseParentCast(pair,peer,subject,product,1000));
Reject(()=>BattleSimulation.ForActualMixedSession(SourceActualNeutralProgram.ParseParentCast(
    pair,subject,peer,product,1000).Subject,normal.Peer,stage));
Reject(()=>cast.CreatePublicOpeningStart(-35,35,1));
Reject(()=>cast.CreatePublicOpeningStart(-60,60,2));
Reject(()=>old.CreatePublicOpeningStart(-150,150,1));
Reject(()=>cast.Step(old.CreatePublicOpeningStart(-60,60,1),FrameInput.Empty(0)));
Reject(()=>old.Step(cast.CreatePublicOpeningStart(-60,60,1),FrameInput.Empty(0)));

using var body=JsonDocument.Parse(product);
using var intro=JsonDocument.Parse(pair);
static int[] Times(JsonElement a)=>a.GetProperty("durations").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
var air=new Dictionary<int,int[]>[2];
for(int i=0;i<2;i++)
{
    using var actor=JsonDocument.Parse(i==0?subject:peer);
    air[i]=actor.RootElement.GetProperty("walk").GetProperty("animations").EnumerateArray()
        .ToDictionary(a=>a.GetProperty("action").GetInt32(),Times);
    foreach(var a in intro.RootElement.GetProperty("roots")[i].GetProperty("bodies").EnumerateArray())
        air[i][a.GetProperty("state").GetInt32()]=Times(a);
    air[i][200]=Times(actor.RootElement.GetProperty("normalAttack"));
}
foreach(var a in body.RootElement.GetProperty("air").EnumerateArray())air[0][a.GetProperty("action").GetInt32()]=Times(a);
air[1][5030]=Times(body.RootElement.GetProperty("shake"));
if(recovery!=null)
{
    using var fall=JsonDocument.Parse(recovery);
    foreach(var a in fall.RootElement.GetProperty("animations").EnumerateArray())air[1][a.GetProperty("action").GetInt32()]=Times(a);
    var prior=SourceActualNeutralProgram.ParseParentCast(pair,subject,peer,product,1000);
    var previous=BattleSimulation.ForActualMixedSession(prior.Subject,prior.Peer,stage);
    Reject(()=>cast.Step(previous.CreatePublicOpeningStart(-60,60,1),FrameInput.Empty(0)));
    Reject(()=>previous.Step(cast.CreatePublicOpeningStart(-60,60,1),FrameInput.Empty(0)));
    Reject(()=>SourceActualNeutralProgram.ParseParentCastRecovery(pair,subject,peer,product,[..recovery,32],1000));
    Reject(()=>BattleSimulation.ForActualMixedSession(prior.Subject,
        SourceActualNeutralProgram.ParseParentCastRecovery(pair,subject,peer,product,recovery,1000).Peer,stage));
}
static int Elem(int[] durations,int time)
{
    for(int i=0;i<durations.Length;i++)if(durations[i]==-1 || (time-=durations[i])<0)return i+1;
    return 1;
}
static string Flag(bool v)=>v?"true":"false";

foreach(var (gap,power,turn,held) in new[]{(120,1000,197,1),(300,1000,197,1),(120,0,197,1),(120,1000,199,38),(300,1000,199,38)})
for(int seat=0;seat<2;seat++)
{
    string key=$"{gap}-{power}-{turn}-{held}-{seat}";
    var file=File.ReadAllLines(Path.Combine(args[4],key+".log"));
    var rows=file.Where(x=>x.StartsWith("STEP ")).ToArray();
    var extra=file.Where(x=>x.StartsWith("AUX ")).ToArray();
    var bindings=file.Where(x=>x.StartsWith("BIND ")).Select(x=>x.Split(' ')).ToDictionary(x=>int.Parse(x[1]),x=>x[2]);
    var receipts=file.Where(x=>x.StartsWith("HIT ")).Select(x=>x.Split(' ')).ToDictionary(x=>int.Parse(x[1]),x=>x[2]);
    var operands=file.Where(x=>x.StartsWith("OPERAND ")).ToLookup(x=>int.Parse(x.Split(' ')[1]));
    var vertical=file.Where(x=>x.StartsWith("FALL ")).ToArray();
    int length=recovery!=null && gap==120 && power>0?490:400;
    Check(rows.Length==length && extra.Length==length && (recovery==null || vertical.Length==length) && file.Contains("PASS"),"native");
    var sim=Load(seat,power);
    var s=sim.CreatePublicOpeningStart(-gap/2f,gap/2f,1);
    var cursor=new SourceRandomFrame(SourceRandomState.Begin(1));
    int payment=0,binds=0,birth=0,death=0,frozen=0;
    bool hit=gap==120 && power!=0;
    for(int t=0;t<length;t++)
    {
        label=key+" t"+t;
        var row=rows[t].Split(' ');
        var aux=extra[t].Split(' ');
        bool x=t>turn && t<=turn+held;
        bool forward=t==184 || t==turn;
        var dir=seat==0?InputBits.Right:InputBits.Left;
        var raw=x?InputBits.LightPunch:forward?dir:t>184 && t<turn?(seat==1?InputBits.Right:InputBits.Left):0;
        var peerKey=t is >=400 and <412?(seat==0?InputBits.Left:InputBits.Right):t==464?InputBits.LightPunch:0;
        var input=new FrameInput(t,seat==0?raw:peerKey,seat==1?raw:peerKey);
        var bytes=BattleCheckpoint.Write(s);
        if(t is 0 or 181 or 189 or 202 or 249)
        {
            Reject(()=>sim.Step(s,new(t,InputBits.LightPunch,InputBits.LightPunch)));
            Reject(()=>sim.Step(s,new(t,InputBits.Down,InputBits.Down)));
            Reject(()=>Load(seat,1000-power).Step(s,input));
            var node=JsonNode.Parse(bytes)!;
            Check(node["RootSchema"]!.GetValue<string>()==(recovery==null?"Q133/C/ParentHelperCast":"Q137/C/ParentHelperFall"),"schema");
            var clock=node["Fighters"]![seat]!["State"]!["SourceActualNeutralHost"]!["PublicRound"]!["Cast"]!;
            if(clock["Helper"] is {} helper)helper["X"]=5;
            else clock["Pause"]=3;
            Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(node)));
        }
        FrameInput Subject(InputBits bits)=>new(t,seat==0?bits:0,seat==1?bits:0);
        if(t==184 || t==185)Reject(()=>sim.Step(s,Subject(InputBits.LightPunch)));
        if(t==190)Reject(()=>sim.Step(s,Subject(dir))); // would alias FF
        if(t==turn+1)Reject(()=>sim.Step(s,Subject(InputBits.None)));
        if(t==turn+held+2)Reject(()=>sim.Step(s,Subject(InputBits.LightPunch)));
        if(recovery!=null && hit && t is 276 or 300 or 320 or 332 or 356 or 380 or 394 or 411 or 465)
        {
            var tree=JsonNode.Parse(bytes)!;
            var live=tree["Fighters"]![1-seat]!["State"]!["SourceActualNeutralHost"]!["PublicRound"]!["Cast"]!["Recovery"]!;
            if(t<380)live["Cursor"]!["VelocityY"]=9;
            else live["ReturnFrame"]=4;
            Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)));
            Reject(()=>sim.Step(s,new(t,seat==0?0:InputBits.LightPunch,seat==0?InputBits.LightPunch:0)));
        }
        if(recovery!=null && hit && t is 300 or 320 or 332 or 356 or 380)
        {
            var altered=WrongImpactSpeed(s);
            Reject(()=>sim.Step(altered,input));
        }
        if(recovery!=null && hit && t==412)
        {
            var forwardKey=seat==0?InputBits.Left:InputBits.Right;
            Reject(()=>sim.Step(s,new(t,seat==0?0:forwardKey,seat==0?forwardKey:0)));
        }
        if(recovery==null && hit && row[9].StartsWith("5030/"))
        {
            Check(s.Fighter(1-seat).SourceActualNeutralHost!.Root.Time==10,"shake exit");
            Reject(()=>sim.Step(s,input));
            Reject(()=>sim.Step(BattleCheckpoint.Read(bytes),input));
            Check(BattleCheckpoint.Write(s).SequenceEqual(bytes),"failed handoff mutated state");
            blocked++;break;
        }
        BattleStepResult result;
        try{result=sim.Step(s,input);}
        catch(Exception e){throw new Exception(label,e);}
        var replay=(t is 0 or 184 or 198 or 246 or 249 or 250 or 280 or 287 or 314 or 338 or 368 or 385 or 400 or 464?Load(seat,power):sim)
            .Step(BattleCheckpoint.Read(bytes),input);
        Check(BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(replay.State)) &&
            result.Events.SequenceEqual(replay.Events) && result.PublicOpeningRequests!.SequenceEqual(replay.PublicOpeningRequests!) &&
            BattleCheckpoint.Write(s).SequenceEqual(bytes),"replay");
        s=result.State;
        var c=s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!;
        int limit=128;
        while(cursor.State.Seed!=int.Parse(row[4])&&limit-->0)cursor.Next();
        Check(s.SourceRandom==cursor.State,$"random got {s.SourceRandom} want {cursor.State}");
        int code=raw switch{InputBits.LightPunch=>128,InputBits.Right=>8,InputBits.Left=>4,_=>0};
        int peerCode=peerKey switch{InputBits.LightPunch=>128,InputBits.Right=>8,InputBits.Left=>4,_=>0};
        Check(row[1]==t.ToString()&&row[2]==code.ToString()&&row[3]==peerCode.ToString()&&row[7]==(c.Helper==null?"2":"3"),"input or queue");
        string pause=$"{c.Pause}/{c.Buffer}/{c.MoveTime}/{Flag(c.Pause==1&&c.Buffer==1)}/{Flag(c.Pause>0)}/{c.Flash}";
        Check(aux[2]==pause,$"pause {pause} want {aux[2]}");
        Check(aux[3]==$"{Flag(c.Press==t)}/false/{Flag(c.Press>=0&&!c.Released)}","command "+aux[3]);
        if(c.Helper is {} o)
        {
            var durations=air[0][o.State];
            string expectedHit="-1/250/150/10/-5/-5.5/0/0/-1/0/0/0/0";
            if(c.Contact is {} hitData)
            {
                var victim=s.Fighter(1-seat).SourceActualNeutralHost!.Root;
                expectedHit=FormattableString.Invariant($"{57-seat}/{hitData.Damage}/{hitData.GivePower}/{hitData.Shake}/{hitData.VelocityX}/{hitData.VelocityY}/{(hitData.Paid?0:hitData.Damage)}/{(victim.State==5000?hitData.Shake-victim.Time:0)}/{hitData.HitTime}/3/1/{victim.Facing*hitData.VelocityX}/{hitData.VelocityY}");
            }
            Check(receipts[t]==expectedHit,$"target {receipts[t]} want {expectedHit}");
            string helper=$"58/{o.Id}/{o.State}/{o.Time}/{o.State}/{Elem(durations,o.Time)}/{o.X:x8}/00000000/{Elem(durations,o.Time-1)}/0/-1/16388/{(c.Contact==null?0:1)}/{Flag(c.Pause>0)}/{(seat==0?1:-1)}/false/{seat}/0";
            Check(aux[5]==helper,$"object {helper} native {aux[5]}");slots++;
        }
        else Check(aux.Length==5 && !receipts.ContainsKey(t),"extra helper");
        for(int i=0;i<2;i++)
        {
            var parts=row[8+i].Split(':');
            var f=s.Fighter(i==0?seat:1-seat);
            var h=f.SourceActualNeutralHost!;
            var r=h.Root;
            var clock=h.PublicRound!;
            bool ctrl=clock.Countdown==0&&r.State is 0 or 20;
            string root=$"{r.State}/{r.PreviousState}/{r.Time}/{r.Animation}/{Flag(ctrl)}/{r.PositionX:x8}/{r.VelocityX:x8}/{f.Health}/{r.Power}/{f.HitstopRemainingFrames}/{r.Facing}";
            var times=air[i][r.State==191?191:r.Animation];
            root+=$"/{Elem(times,r.AirTime)}/{Elem(times,r.AirTime-1)}";
            Check(root==parts[0],$"actor {i} {root} native {parts[0]}");
            var vars=string.Concat(r.Variables.Select((v,j)=>v==0?"":$"{j}={v},"));
            Check(vars==parts[1] && row[5]==clock.Countdown.ToString(),"vars/intro "+i);
            var effects=parts[2].Split(',',StringSplitOptions.RemoveEmptyEntries).ToList();
            if(clock.OverlayAge!=0)Check(effects.Remove($"191=0/{clock.OverlayAge}"),"overlay");
            if(i==0)for(var e=c.Effects;e!=null;e=e.Next)
                Check(effects.Remove($"{e.Animation}={e.Id}/{e.Age}"),$"effect {e.Animation} age {e.Age} native {parts[2]}");
            Check(effects.Count==clock.MeterCount && effects.All(e=>e.StartsWith("6000=6000/")),"extra effects "+parts[2]);
        }
        var snd=string.Concat(result.Events.Where(e=>e.ActualSound!=null).Select(e=>
            $"{e.SourceFighterId}/{e.ActualSound!.Value.Group}/{e.ActualSound.Value.Sample}/{e.ActualSound.Value.Channel},"));
        if(recovery!=null)
        {
            var actual=result.PublicOpeningRequests!.Where(r=>r.Aux?.Kind=="debug")
                .SelectMany(r=>new[]{r.Aux!.Value.A,r.Aux.Value.B,r.Aux.Value.C}
                    .Select((v,i)=>$"OPERAND {t} {r.Seat}/{i}/{v}")).ToArray();
            Check(operands[t].SequenceEqual(actual),"globals "+string.Join(',',actual)+" native "+string.Join(',',operands[t]));
            var receiver=s.Fighter(1-seat).SourceActualNeutralHost!.Root;
            var live=c.Recovery!;
            var cursorY=live.Cursor;
            var contact=c.Contact;
            int shake=receiver.State==5000?contact!.Shake-receiver.Time:0;
            bool fallen=receiver.State is 5000 or 5030 or 5050 or 5100 or 5101 or 5110;
            int posture=receiver.State switch{5000 when receiver.Time>0=>4,5030 or 5050=>4,5100 or 5101 or 5110 or 5120=>8,_=>1};
            int move=fallen?65536:receiver.State==200?131072:32768;
            int protect=cursorY?.AllImmune??0,throws=cursorY?.ThrowImmune??0;
            int first=receiver.State==5120?protect:throws,second=receiver.State==5120?0:protect;
            var motion=$"{cursorY?.PositionY??0:x8}/{cursorY?.VelocityY??0:x8}/3eb33333/c0900000";
            var clocks=$"{shake}/{contact?.HitTime??-1}/{live.FallTime}/{cursorY?.FallCount??0}/{Flag(fallen)}/false/{cursorY?.DownTime??30}/{cursorY?.GroundSpeed??0}";
            var mask=$"{posture}/{move}/{first}/{(first==0?0:throws>0?9344:7)}/{second}/{(second==0?0:7)}";
            var expected=$"FALL {t} 00000000/00000000 {motion} {clocks} {mask} {(contact is {Paid:false}?contact.Damage:0)}/{(contact==null?0:1)}";
            Check(vertical[t]==expected,$"fall got {expected} native {vertical[t]}");
            foreach(var req in result.PublicOpeningRequests!.Where(r=>r.Aux?.Kind=="commonsound"))
            {
                var sound=req.Aux!.Value;
                Check(file.Contains($"BANK {t} {req.Seat}/f/{sound.A}/{sound.B}"),"foreign bank");
                snd+=$"{req.Seat}/{sound.A}/{sound.B}/{sound.C},";
            }
        }
        Check(row[10]==snd+"-","sound "+snd+" native "+row[10]);
        int Count(string name)=>result.PublicOpeningRequests!.Count(r=>r.Aux?.Kind==name);
        if(bindings.TryGetValue(t,out var bound))
        {
            Check(Count("bindtoparent")==1 && c.Helper!=null &&
                bound==$"58/{56+seat}/{c.Helper.Time-1}/1/60/0/0","native parent write "+bound);
        }
        else Check(Count("bindtoparent")==0,"extra parent write");
        binds+=Count("bindtoparent");birth+=Count("helper");death+=Count("destroyself");
        if(c.Contact is {Paid:false})boundaries++;
        if(c.Pause==1&&c.Buffer==1)frozen++;
        payment+=result.Events.Count(e=>e.Type==BattleEventType.Hit);
        steps++;
    }
    Check(payment==(hit?1:0)&&birth==(power!=0?1:0)&&death==(gap==300 || hit && recovery!=null?1:0)&&
        binds==(hit && recovery==null?13:power==0?0:21)&&frozen==(hit?(recovery==null?10:18):0),"counts");
    if(hit && recovery!=null)
    {
        var h=s.Fighter(1-seat).SourceActualNeutralHost!;
        Check(h.PublicRound!.Cast!.Recovery is {ReturnFrame:>=0,Punch:464,WalkStart:400,LastWalk:411} &&
              h.Root.PreviousState==200 && h.Root.Power==150 && s.Fighter(1-seat).Health==950,"live control");
    }
    if(!hit || recovery!=null)Check(s.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0),"handoff");
    retired+=death;hits+=payment;
    Console.WriteLine($"{key} steps={s.Frame} draws={cursor.State.Draws} bind={binds} paid={payment} frozen={frozen}");
}
Console.WriteLine($"PASS steps={steps} slots={slots} boundaries={boundaries} hits={hits} retired={retired} blocked={blocked} refusals={rejects}");
