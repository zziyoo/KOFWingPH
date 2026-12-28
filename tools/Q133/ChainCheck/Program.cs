using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length!=5)throw new ArgumentException("ChainCheck PAIR SUBJECT PEER CAST NATIVE");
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
BattleSimulation Load(int seat,int power)
{
    var (a,b)=SourceActualNeutralProgram.ParseParentCast(pair,subject,peer,product,power);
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
static int Elem(int[] durations,int time)
{
    for(int i=0;i<durations.Length;i++)if((time-=durations[i])<0)return i+1;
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
    Check(rows.Length==400 && extra.Length==400 && file.Contains("PASS"),"native");
    var sim=Load(seat,power);
    var s=sim.CreatePublicOpeningStart(-gap/2f,gap/2f,1);
    var cursor=new SourceRandomFrame(SourceRandomState.Begin(1));
    int payment=0,binds=0,birth=0,death=0,frozen=0;
    bool hit=gap==120 && power!=0;
    for(int t=0;t<400;t++)
    {
        label=key+" t"+t;
        var row=rows[t].Split(' ');
        var aux=extra[t].Split(' ');
        bool x=t>turn && t<=turn+held;
        bool forward=t==184 || t==turn;
        var dir=seat==0?InputBits.Right:InputBits.Left;
        var raw=x?InputBits.LightPunch:forward?dir:t>184 && t<turn?(seat==1?InputBits.Right:InputBits.Left):0;
        var input=new FrameInput(t,seat==0?raw:0,seat==1?raw:0);
        var bytes=BattleCheckpoint.Write(s);
        if(t is 0 or 181 or 189 or 202 or 249)
        {
            Reject(()=>sim.Step(s,new(t,InputBits.LightPunch,InputBits.LightPunch)));
            Reject(()=>sim.Step(s,new(t,InputBits.Down,InputBits.Down)));
            Reject(()=>Load(seat,1000-power).Step(s,input));
            var node=JsonNode.Parse(bytes)!;
            Check(node["RootSchema"]!.GetValue<string>()=="Q133/C/ParentHelperCast","schema");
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
        if(hit && row[9].StartsWith("5030/"))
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
        var replay=(t is 0 or 184 or 198 or 246 or 249 or 250 or 280?Load(seat,power):sim)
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
        Check(row[1]==t.ToString()&&row[2]==code.ToString()&&row[3]=="0"&&row[7]==(c.Helper==null?"2":"3"),"input or queue");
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
                expectedHit=FormattableString.Invariant($"{57-seat}/{hitData.Damage}/{hitData.GivePower}/{hitData.Shake}/{hitData.VelocityX}/{hitData.VelocityY}/{(hitData.Paid?0:hitData.Damage)}/{hitData.Shake-victim.Time}/{hitData.HitTime}/3/1/{victim.Facing*hitData.VelocityX}/{hitData.VelocityY}");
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
    Check(payment==(hit?1:0)&&birth==(power!=0?1:0)&&death==(gap==300?1:0)&&
        binds==(hit?13:power==0?0:21)&&frozen==(hit?10:0),"counts");
    if(!hit)Check(s.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0),"handoff");
    retired+=death;hits+=payment;
    Console.WriteLine($"{key} steps={s.Frame} draws={cursor.State.Draws} bind={binds} paid={payment} frozen={frozen}");
}
Console.WriteLine($"PASS steps={steps} slots={slots} boundaries={boundaries} hits={hits} retired={retired} blocked={blocked} refusals={rejects}");
