using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
if(args.Length!=1)throw new ArgumentException("CommonJumpStartCheck <products>");
string Read(string label)=>File.ReadAllText(Path.Combine(args[0],label+".json"));
int traces=0,steps=0,restores=0,departures=0,runDepartures=0,rejects=0;
foreach(var label in new[]{"Amber","Slate"})
{
    var doc=JsonDocument.Parse(Read(label)).RootElement;
    Check(!doc.GetProperty("finalLinked").GetBoolean(),"source-only product overclaim");
    var model=SourceCommonJumpStartProgram.Parse(doc.GetProperty("program"));
    int duration=label=="Amber"?3:4;
    int forward=label=="Amber"?6:3,back=label=="Amber"?-4:-7,run=label=="Amber"?10:8,up=label=="Amber"?-6:-5;
    Check(model.Duration==duration,"AIR duration");
    // Exhaust every combination of forward/back/neither/both on every
    // controller tick, including the transition tick.
    int scenarios=1<<(2*(duration+1));
    foreach(int previousState in new[]{0,100})
    for(int packed=0;packed<scenarios;packed++)
    {
        var state=new SourceCommonJumpStartFrame(0,123,previousState);int remembered=0;
        for(int tick=0;tick<=duration;tick++)
        {
            int chord=(packed>>(tick*2))&3;
            bool holdBack=(chord&1)!=0,holdForward=(chord&2)!=0;
            if(holdBack)remembered=-1;else if(holdForward)remembered=1;
            var result=model.Execute(state,holdBack,holdForward);
            var resumed=JsonSerializer.Deserialize<SourceCommonJumpStartFrame>(JsonSerializer.Serialize(state));
            Check(model.Execute(resumed,holdBack,holdForward)==result,"local checkpoint drift");
            steps++;restores++;
            Check(result.Direction==remembered,"direction memory");
            if(tick<duration)
            {
                Check(result.RequestedState==null&&!result.Control&&result.Time==tick+1&&result.VelocityX==0&&result.VelocityY==0,"premature departure");
                state=new(result.Time,result.Direction,previousState);
            }
            else
            {
                int x=remembered<0?back:remembered==0?0:previousState==100?run:forward;
                Check(result.RequestedState==50&&result.Control&&result.Time==tick,"missing departure");
                Check(result.VelocityX==SourceFloat32.FromFixed(FixedPoint.FromFraction(x,2))&&
                    result.VelocityY==SourceFloat32.FromFixed(FixedPoint.FromInt(up)),"wrong const branch velocity");
                departures++;if(previousState==100&&remembered==1)runDepartures++;
            }
        }
        traces++;
    }
}
void Reject(Action<JsonNode> edit)
{
    var j=JsonNode.Parse(Read("Amber"))!["program"]!;edit(j);
    try{SourceCommonJumpStartProgram.Parse(JsonDocument.Parse(j.ToJsonString()).RootElement);}
    catch(ArgumentException){rejects++;return;}
    throw new InvalidOperationException("tampered isolated program admitted");
}
Reject(j=>j["state"]=50);
Reject(j=>j["sourceSha256"]="invalid");
Reject(j=>j["faceP2"]=false);
Reject(j=>j["durations"]![0]=-1);
Reject(j=>j["constants"]!["velocity.jump.y"]=0);
Reject(j=>j["instructions"]![1]![3]![0]![3]![0]="number");
Reject(j=>j["instructions"]![2]![3]![2]![2]![0]![1]![1]="0");
var check=SourceCommonJumpStartProgram.Parse(JsonDocument.Parse(Read("Amber")).RootElement.GetProperty("program"));
foreach(var bad in new[]{new SourceCommonJumpStartFrame(-1,0,0),new SourceCommonJumpStartFrame(4,0,0),new SourceCommonJumpStartFrame(1,2,0)})
{
    try{check.Execute(bad,false,false);}
    catch(ArgumentException){rejects++;continue;}
    throw new InvalidOperationException("bad source cursor");
}
Check(traces==2560&&departures==2560&&steps==12288&&restores==steps&&rejects==10&&runDepartures>0,"incomplete probe matrix");
Console.WriteLine(JsonSerializer.Serialize(new{traces,steps,restores,departures,runDepartures,rejects}));
