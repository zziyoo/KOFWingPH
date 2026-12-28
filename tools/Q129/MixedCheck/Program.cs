using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length!=4)throw new ArgumentException("MixedCheck PAIR SUBJECT PEER NATIVE");
static void Check(bool ok,string why) { if(!ok)throw new InvalidDataException(why); }
var pair=File.ReadAllBytes(args[0]);
var subject=File.ReadAllBytes(args[1]);
var peer=File.ReadAllBytes(args[2]);
var stage=new StageDefinition(-600,600,0,60);
using var doc=JsonDocument.Parse(pair);
var roots=doc.RootElement.GetProperty("roots");
var intros=roots.EnumerateArray().Select(root=>root.GetProperty("bodies").EnumerateArray()
    .ToDictionary(b=>b.GetProperty("state").GetInt32(),
        b=>b.GetProperty("durations").EnumerateArray().Select(i=>i.GetInt32()).ToArray())).ToArray();
int steps=0,hits=0,rejects=0,overlays=0,sparks=0,sounds=0,missing=0,starts=0,walks=0,high=0,paidBySubject=0;
long draws=0;
int capRejects=0;
void Reject(Action test)
{
    try {test();}
    catch(Exception e)when(e is ArgumentException or JsonException){rejects++;return;}
    throw new InvalidDataException("Expected rejection");
}
SourceActualNeutralProgram[] Load(int slot)
{
    var (a,b)=SourceActualNeutralProgram.ParsePublicPair(pair,subject,peer,slot,1);
    return [a,b];
}
BattleSimulation Start(SourceActualNeutralProgram[] p,int seat) =>
    BattleSimulation.ForActualMixedSession(p[seat],p[1-seat],stage);
using var a0=JsonDocument.Parse(subject);
using var b0=JsonDocument.Parse(peer);
var legacy=new[]{SourceActualNeutralProgram.Parse(a0.RootElement),SourceActualNeutralProgram.Parse(b0.RootElement)};
var q=Load(1);
Reject(()=>Load(0));
Reject(()=>Load(13));
Reject(()=>SourceActualNeutralProgram.ParsePublicPair(pair,subject,peer,1,2));
Reject(()=>SourceActualNeutralProgram.ParsePublicPair(pair,peer,subject,1,1));
Reject(()=>SourceActualNeutralProgram.ParsePublicPair([..pair,32],subject,peer,1,1));
Reject(()=>SourceActualNeutralProgram.ParsePublicPair(pair,[..subject,32],peer,1,1));
Reject(()=>Start([q[0],legacy[1]],0));
Reject(()=>Start([q[0],q[0]],0));
Reject(()=>BattleSimulation.ForActualNeutral(q[0],stage));
Reject(()=>BattleSimulation.ForActualMixedSession(q[0],q[1],new StageDefinition(-599,600,0,60)));
Reject(()=>Start(q,0).CreatePublicOpeningStart(-34,34,1));
Reject(()=>Start(q,0).CreatePublicOpeningStart(-35,35,0));
Reject(()=>Start(q,0).CreateActualNeutralStart(-35,35,1,new int[60],new int[60]));

for(int slot=1;slot<=12;slot++)
for(int seat=0;seat<2;seat++)
{
    int other=1-seat;
    int gap=new[]{120,70,76,78}[slot%4];
    int first=gap is 76 or 78?other:seat;
    var sim=Start(Load(slot),seat);
    var s=sim.CreatePublicOpeningStart(-gap/2f,gap/2f,1);
    Reject(()=>Start(legacy,seat).Step(s,FrameInput.Empty(0)));
    Reject(()=>Start(Load(slot),other).Step(s,FrameInput.Empty(0)));
    Reject(()=>Start(Load(slot==1?10:1),seat).Step(s,FrameInput.Empty(0)));
    var file=File.ReadAllLines(Path.Combine(args[3],$"{slot}-{seat}.log"));
    var rows=file.Where(x=>x.StartsWith("STEP ")).ToArray();
    bool extended=slot is 1 or 10;
    Check(rows.Length==(extended?580:320)&&file.Contains("PASS"),$"native length at slot{slot} seat{seat}, got {rows.Length}");
    foreach(int i in new[]{seat,other})
    {
        var birth=s.Fighter(i).SourceActualNeutralHost!.PublicRound!.Birth!;
        Check(birth.Slot==(i==seat?slot:1)&&file.Count(x=>x==$"BIRTH {i} {birth.Slot} {birth.RgbaSha256}")==2,"root ACT");
    }
    var cursor=new SourceRandomFrame(SourceRandomState.Begin(1));
    int paid=0;
    for(int t=0;t<(extended?578:320);t++)
    {
        var row=rows[t].Split(' ');
        string label=$"slot{slot} gap{gap} seat{seat} t{t}";
        var bytes=BattleCheckpoint.Write(s);
        if(t is 0 or 116 or 124 or 176 or 179)
            Reject(()=>sim.Step(s,new(t,InputBits.LightPunch,0)));
        if(t is 1 or 38 or 117 or 177 or 181 or 187 or 286)
        {
            var tree=JsonNode.Parse(bytes)!;
            Check(tree["RootSchema"]!.GetValue<string>()=="Q129/C/PublicPairSession","wrong schema");
            var clock=tree["Fighters"]![seat]!["State"]!["SourceActualNeutralHost"]!["PublicRound"]!;
            if(t==181)clock["Birth"]!["Slot"]=0;
            else if(t>=187)clock["SparkAge"]=31;
            else clock["Countdown"]=1;
            Reject(()=>sim.Step(BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)),FrameInput.Empty(t)));
        }
        if(t==181)
        {
            Reject(()=>sim.Step(s,new(t,InputBits.Down,0)));
            Reject(()=>sim.Step(s,new(t,InputBits.LightPunch,InputBits.LightPunch)));
            var a=s.Fighter(seat).SourceActualNeutralHost!.Root;
            var b=s.Fighter(other).SourceActualNeutralHost!.Root;
            Reject(()=>Load(slot)[0].Step(new(a,b,s.SourceRandom!.Value,t),[],[]));
        }
        // Physical inputs only. Keep the two 12-step approach cases on
        // opposite sides of the contact boundary without any position edits.
        bool lead=first==seat;
        int pressing=t switch
        {
            <227=>first, <325=>1-first, <423=>first, <521=>1-first, _=>other
        };
        bool walking=t>=227&&t<(lead?230:239) || t>=325&&t<(lead?340:332) ||
                     t>=423&&t<(lead?429:433) || t>=521&&t<(lead?530:527);
        bool attack=t is 184 or 282 or 380 or 478 or 576;
        var key=attack?InputBits.LightPunch:walking?(pressing==0?InputBits.Right:InputBits.Left):0;
        int code=attack?128:walking?(pressing==0?8:4):0;
        var input=new FrameInput(t,pressing==0?key:0,pressing==1?key:0);
        BattleStepResult result;
        try { result=sim.Step(s,input); }
        catch(Exception e){throw new Exception(label,e);}
        var replay=(t is 0 or 38 or 117 or 180 or 187 or 286 or 383 or 481 or 577?Start(Load(slot),seat):sim)
            .Step(BattleCheckpoint.Read(bytes),input);
        var requests=result.PublicOpeningRequests!;
        Check(BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&
              result.Events.SequenceEqual(replay.Events)&&requests.SequenceEqual(replay.PublicOpeningRequests!)&&
              bytes.SequenceEqual(BattleCheckpoint.Write(s)),"replay "+label);
        if(t==0)
        {
            foreach(int i in new[]{seat,other})
            {
                var all=requests.Where(r=>r.Seat==i).ToList();
                int write=all.FindIndex(r=>r.Aux?.Kind=="pre-reset-var");
                int reset=all.FindIndex(r=>r.Aux?.Kind=="varrangeset");
                var remap=all.Single(r=>r.Aux?.Kind=="remappal");
                Check(reset>=0&&reset<all.IndexOf(remap)&&remap.Aux!.Value.D==(i==seat?slot:1),"remap "+label);
                int prior=write<0?0:all[write].Aux!.Value.B;
                Check(write<reset && (write<0 || all[write].State==-2 && all[write].Aux!.Value.A==5) &&
                    file.Contains($"RESET {i} 0 59 0 {prior}")&&prior==(i==seat&&slot>6?1:0),"mode "+label);
                high+=prior;
            }
        }
        s=result.State;
        int limit=256;
        while(cursor.State.Seed!=int.Parse(row[4])&&limit-->0)cursor.Next();
        if(t==180)Check(cursor.State.Draws==4175 && cursor.State.Seed==275161122,"control stream");
        Check(s.SourceRandom==cursor.State,$"rng {label} got {s.SourceRandom} expected {cursor.State}");
        Check(row[1]==t.ToString()&&row[2]==(pressing==seat?code:0).ToString()&&
            row[3]==(pressing==other?code:0).ToString()&&row[7]=="2","tick/input/helpers "+label);
        void Verify(int i,string data)
        {
            var parts=data.Split(':');
            var f=s.Fighter(i);
            var h=f.SourceActualNeutralHost!;
            var r=h.Root;
            var clock=h.PublicRound!;
            bool ctrl=clock.Countdown==0&&r.State is 0 or 20;
            string root=$"{r.State}/{r.PreviousState}/{r.Time}/{r.Animation}/{(ctrl?"true":"false")}/{r.PositionX:x8}/{r.VelocityX:x8}/{f.Health}/{r.Power}/{f.HitstopRemainingFrames}/{r.Facing}";
            var expected=parts[0].Split('/');
            Check(string.Join('/',expected.Take(11))==root,$"actor {label} p{i} got {root} native {parts[0]}");
            var vars=string.Concat(r.Variables.Select((v,j)=>v==0?"":$"{j}={v},"));
            Check(vars==parts[1],$"vars {label} got {vars} want {parts[1]}");
            int phase=clock.Countdown>3?0:clock.Countdown>0?1:2;
            Check(row[5]==clock.Countdown.ToString()&&row[6]==phase.ToString(),"round "+label);
            if(intros[i==seat?0:1].TryGetValue(r.State,out var ticks))
            {
                int Element(int elapsed)
                {
                    for(int j=0;j<ticks.Length;j++)if((elapsed-=ticks[j])<0)return j+1;
                    return 1;
                }
                Check(Element(r.AirTime)==int.Parse(expected[11])&&Element(r.AirTime-1)==int.Parse(expected[12]),"AIR "+label);
            }
            var effects=parts[2].Split(',',StringSplitOptions.RemoveEmptyEntries);
            Check(effects.Count(e=>e.StartsWith("6000="))==clock.MeterCount,"meter "+label);
            var overlay=effects.SingleOrDefault(e=>e.StartsWith("191="));
            Check(overlay==(clock.OverlayAge==0?null:$"191=0/{clock.OverlayAge}"),"effect "+label);
            if(overlay!=null)overlays++;
            var spark=roots[i==seat?0:1].GetProperty("spark").GetProperty("animation").GetInt32();
            if(clock.SparkAge>0){Check(effects.Contains($"{spark}=-1/{clock.SparkAge}"),"spark "+label);sparks++;}
            Check(effects.Length==clock.MeterCount+(overlay==null?0:1)+(clock.SparkAge>0?1:0),"unknown effect "+label);
            if(r.State==20)walks++;
        }
        Verify(seat,row[8]);
        Verify(other,row[9]);
        var snd=string.Concat(result.Events.Where(e=>e.ActualSound!=null).Select(e=>
            $"{e.SourceFighterId}/{e.ActualSound!.Value.Group}/{e.ActualSound.Value.Sample}/{e.ActualSound.Value.Channel},"));
        Check(row[10]==snd+"-","sound "+label+" "+snd);
        sounds+=result.Events.Count(e=>e.ActualSound!=null);
        int absent=requests.Count(r=>r.Aux?.Kind=="missing-sample");
        Check(absent==requests.Count(r=>r.Seat==seat && r.Kind=="sound" && r.Group==0 && r.Sample==99),"absent cue");
        missing+=absent;
        starts+=result.Events.Count(e=>e.Type==BattleEventType.MoveStarted);
        var payment=result.Events.Where(e=>e.Type==BattleEventType.Hit).ToArray();
        bool due=t switch{187=>gap!=120,285=>gap is 70 or 76,383 or 481=>true,_=>false};
        int striker=t is 187 or 383?first:1-first;
        Check(payment.Length==(due?1:0)&&payment.All(e=>e.SourceFighterId==striker &&
            e.Amount==(striker==seat?23:30)&&e.MoveId=="source-state-200"),"receipt "+label);
        if(due&&striker==seat)paidBySubject++;
        paid+=payment.Length;
        if(t==319 || t==520)
            Check(s.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0&&
                (f.SourceActualNeutralHost.Root.Session?.Count??0)==paid),"return and single retirement");
        steps++;
    }
    if(extended)
    {
        var bytes=BattleCheckpoint.Write(s);
        Check(paid==4 && rows[578].Split(' ')[8].StartsWith("5000/0/0/") &&
            rows[579].Split(' ')[8].Split('/')[7]=="910","native fifth hit");
        foreach(var state in new[]{s,BattleCheckpoint.Read(bytes)})
        {
            try{sim.Step(state,FrameInput.Empty(578));throw new InvalidDataException("accepted fifth overlap");}
            catch(ArgumentException ex)when(ex.Message=="Actual mixed contact session limit reached."){capRejects++;}
            Check(bytes.SequenceEqual(BattleCheckpoint.Write(state)),"mutated on rejection");
        }
    }
    hits+=paid;
    draws+=s.SourceRandom!.Value.Draws;
    Console.Error.WriteLine($"slot{slot} seat{seat} passed, draws {s.SourceRandom.Value.Draws}");
}
Check(steps==8712 && starts==60 && hits==38 && paidBySubject==16 && capRejects==8 && high==12 && overlays==24*59 &&
    sparks==16*18+22*12 && walks==286 && sounds==295 && missing==9 &&
    draws==220781 && rejects==445,"coverage");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores=steps,hits,paidBySubject,starts,rejects,capRejects,walks,
    overlays,sparks,sounds,missing,draws,high}));
