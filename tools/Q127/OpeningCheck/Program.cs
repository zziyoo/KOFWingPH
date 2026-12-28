using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length!=3)throw new ArgumentException("OpeningCheck OPENING SESSION NATIVE");
static void Check(bool ok,string why) { if(!ok)throw new InvalidDataException(why); }
var entry=File.ReadAllBytes(args[0]);
var session=File.ReadAllBytes(args[1]);
var stage=new StageDefinition(-600,600,0,30);
using var doc=JsonDocument.Parse(entry);
var meta=doc.RootElement;
var intros=meta.GetProperty("bodies").EnumerateArray().ToDictionary(b=>b.GetProperty("state").GetInt32(),
    b=>b.GetProperty("durations").EnumerateArray().Select(i=>i.GetInt32()).ToArray());
SourceActualNeutralProgram Load()=>SourceActualNeutralProgram.ParsePublicOpening(entry,session);
var program=Load();
BattleSimulation Make(bool fresh=false)=>BattleSimulation.ForActualNeutral(fresh?Load():program,stage);
int steps=0,hits=0,rejects=0,overlays=0,sounds=0,starts=0,walks=0;
long draws=0;
void Reject(Action test)
{
    try {test();}
    catch(Exception e)when(e is ArgumentException or JsonException){rejects++;return;}
    throw new InvalidDataException("Expected rejection");
}
var prior=BattleSimulation.ForActualNeutral(SourceActualNeutralProgram.Parse(JsonDocument.Parse(session).RootElement),stage);
Reject(()=>SourceActualNeutralProgram.ParsePublicOpening([..entry,32],session));
Reject(()=>SourceActualNeutralProgram.ParsePublicOpening(entry,[..session,32]));
Reject(()=>Make().CreateActualNeutralStart(-35,35,1,new int[60],new int[60]));
Reject(()=>prior.CreatePublicOpeningStart(-35,35,1));
Reject(()=>Make().Step(prior.CreateActualNeutralStart(-35,35,1,new int[60],new int[60]),FrameInput.Empty(0)));

foreach(int gap in new[]{120,70,44})
foreach(int seat in new[]{0,1})
{
    int other=1-seat;
    var sim=Make();
    var s=sim.CreatePublicOpeningStart(-gap/2f,gap/2f,1);
    Reject(()=>prior.Step(s,FrameInput.Empty(0)));
    var file=File.ReadAllLines(Path.Combine(args[2],$"{gap}-{seat}.log"));
    var rgba=meta.GetProperty("palette").GetProperty("rgbaSha256").GetString();
    Check(file.Contains($"BIRTH 0 1 {rgba}")&&file.Contains($"BIRTH 1 1 {rgba}")&&file.Contains("PASS"),"palette");
    var rows=file.Where(x=>x.StartsWith("STEP ")).ToArray();
    Check(rows.Length==208,"native length");
    var cursor=new SourceRandomFrame(SourceRandomState.Begin(1));
    var paid=0;
    for(int t=0;t<rows.Length;t++)
    {
        var row=rows[t].Split(' ');
        var bytes=BattleCheckpoint.Write(s);
        if(t is 0 or 1 or 37 or 79 or 116 or 119)Reject(()=>sim.Step(s,new(t,InputBits.LightPunch,0)));
        if(t is 1 or 38 or 116 or 121 or 128)
        {
            var tree=JsonNode.Parse(bytes)!;
            Check(tree["RootSchema"]!.GetValue<string>()=="Q127/C/PublicOpeningSession","wrong schema");
            tree["Fighters"]![seat]!["State"]!["SourceActualNeutralHost"]!["PublicRound"]!["Countdown"]=1;
            Reject(()=>sim.Step(BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)),FrameInput.Empty(t)));
        }
        var key=t==124?InputBits.LightPunch:t is >=182 and <185?(seat==0?InputBits.Left:InputBits.Right):0;
        int code=t==124?128:t is >=182 and <185?(seat==0?4:8):0;
        var input=new FrameInput(t,seat==0?key:0,seat==1?key:0);
        BattleStepResult result;
        try { result=sim.Step(s,input); }
        catch(Exception e){throw new Exception($"{gap} seat{seat} t{t} draws {s.SourceRandom}",e);}
        var replay=Make(t is 0 or 38 or 79 or 116 or 120 or 124 or 126 or 128 or 182)
            .Step(BattleCheckpoint.Read(bytes),input);
        Check(BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&
              result.Events.SequenceEqual(replay.Events)&&(result.PublicOpeningRequests??[]).SequenceEqual(replay.PublicOpeningRequests??[])&&bytes.SequenceEqual(BattleCheckpoint.Write(s)),"replay");
        s=result.State;
        int limit=256;
        while(cursor.State.Seed!=int.Parse(row[4])&&limit-->0)cursor.Next();
        string label=$"{gap} seat{seat} t{t}";
        Check(s.SourceRandom==cursor.State,$"rng {label} got {s.SourceRandom} expected {cursor.State}");
        Check(row[1]==t.ToString()&&row[2]==code.ToString()&&row[3]=="0"&&row[7]=="2","tick/input/helpers");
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
            if(intros.TryGetValue(r.State,out var ticks))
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
            if(r.State==20)walks++;
        }
        Verify(seat,row[8]);
        Verify(other,row[9]);
        var snd=string.Concat(result.Events.Where(e=>e.ActualSound!=null).Select(e=>
            $"{e.SourceFighterId}/{e.ActualSound!.Value.Group}/{e.ActualSound.Value.Sample}/{e.ActualSound.Value.Channel},"));
        Check(row[10]==snd+"-","sound "+label+" "+snd);
        sounds+=result.Events.Count(e=>e.ActualSound!=null);
        starts+=result.Events.Count(e=>e.Type==BattleEventType.MoveStarted);
        var payment=result.Events.Where(e=>e.Type==BattleEventType.Hit).ToArray();
        Check(payment.Length==(t==127&&gap!=120?1:0)&&
            payment.All(e=>e.SourceFighterId==seat&&e.Amount==23&&e.MoveId=="source-state-"+(gap==44?205:200)),
            "payment timing/identity "+label);
        paid+=payment.Length;
        steps++;
    }
    Check(paid==(gap==120?0:1),"payment");
    Check(s.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0),"return to standing");
    hits+=paid;
    draws+=s.SourceRandom!.Value.Draws;
}
Check(steps==1248&&walks==18&&overlays==708&&sounds==41&&starts==6&&hits==4&&draws==59641,"coverage");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores=steps,hits,starts,rejects,walks,overlays,sounds,draws}));
