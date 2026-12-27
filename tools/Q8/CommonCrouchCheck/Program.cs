using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;

static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
if(args.Length!=1)throw new ArgumentException("CommonCrouchCheck <products>");
string Read(string label)=>File.ReadAllText(Path.Combine(args[0],label+".json"));
int traces=0,steps=0,restores=0,entries=0,returns=0,carryChecks=0,guardTurns=0,rejects=0;
uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
foreach(var label in new[]{"Amber","Slate"})
foreach(bool guard in new[]{false,true})
{
    var doc=JsonDocument.Parse(Read(label+(guard?"Guard":""))).RootElement;
    Check(!doc.GetProperty("finalLinked").GetBoolean(),"unlinked source product overclaim");
    var model=SourceCommonCrouchProgram.Parse(doc.GetProperty("program"));
    int duration=label=="Amber"?3:4;
    float friction=label=="Amber"?.75f:.5f,threshold=label=="Amber"?.5f:.25f;
    Check(model.Duration(10)==duration&&model.Duration(12)==duration&&model.HasAnimation(6)==guard,"owned AIR inventory");
    foreach(float initial in new[]{-8f,-2f,-.75f,-.5f,-.25f,0f,.25f,.5f,.75f,2f,8f})
    foreach(bool ctrl in new[]{false,true})
    {
        var cursor=model.Enter(10,Bits(initial),ctrl);
        float vx=initial;
        SourceCommonCrouchTick result=default;
        for(int t=0;t<=duration;t++)
        {
            if(t==0)vx*=.75f;
            if(Math.Abs(vx)<threshold)vx=0;
            result=model.Execute(cursor);
            Check(result.After.VelocityX==Bits(vx)&&result.After.Control==ctrl,"source multiplier threshold/ctrl drift");
            Check(model.Execute(JsonSerializer.Deserialize<SourceCommonCrouchFrame>(JsonSerializer.Serialize(cursor)))==result,"crouch controller restore");
            steps++;restores++;carryChecks++;
            if(t==duration){Check(result.RequestedState==11,"no 10 -> 11");entries++;break;}
            Check(result.RequestedState==null,"early 10 transfer");
            cursor=model.AdvanceClock(result);vx*=friction;
            Check(cursor.VelocityX==Bits(vx)&&cursor.AnimTime==t+1-duration,"crouch friction or clock drift");
        }
        cursor=model.Enter(11,result.After.VelocityX,ctrl);
        for(int t=0;t<8;t++)
        {
            if(Math.Abs(vx)<threshold)vx=0;
            result=model.Execute(cursor);
            Check(result.After.VelocityX==Bits(vx)&&result.RequestedState==null&&result.After.Control==ctrl,"crouch held state drift");
            Check(model.Execute(JsonSerializer.Deserialize<SourceCommonCrouchFrame>(JsonSerializer.Serialize(cursor)))==result,"held crouch restore");
            steps++;restores++;carryChecks++;
            cursor=model.AdvanceClock(result);vx*=friction;Check(cursor.VelocityX==Bits(vx),"held friction drift");
        }
        // State 12 host entry is only certified for a stationary root. Do
        // not use a synthetic stand-friction approximation for nonzero X.
        cursor=model.Enter(12,0,ctrl);
        for(int t=0;t<=duration;t++)
        {
            result=model.Execute(cursor);
            Check(result.After.Control==ctrl&&result.After.VelocityX==0,"ctrl inheritance lost");
            Check(model.Execute(JsonSerializer.Deserialize<SourceCommonCrouchFrame>(JsonSerializer.Serialize(cursor)))==result,"return restore");
            steps++;restores++;
            if(t==duration){Check(result.RequestedState==0,"no 12 -> 0");returns++;break;}
            Check(result.RequestedState==null,"early stand return");
            cursor=model.AdvanceClock(result);
        }
        traces++;
    }
    if(guard)
    {
        foreach(bool ctrl in new[]{false,true})
        {
            var cursor=model.Enter(11,0,ctrl) with{Animation=6,AnimTime=-model.Duration(6)};
            for(int t=0;t<=model.Duration(6);t++)
            {
                var result=model.Execute(cursor);
                Check(result.After.Control==ctrl&&result.RequestedState==null,"guard return ctrl drift");
                Check(model.Execute(JsonSerializer.Deserialize<SourceCommonCrouchFrame>(JsonSerializer.Serialize(cursor)))==result,"guard restore");
                steps++;restores++;
                if(t==model.Duration(6)){Check(result.After.Animation==11&&result.After.AnimTime==1,"guard AIR did not restore 11");guardTurns++;break;}
                Check(result.After.Animation==6,"early guard AIR restore");cursor=model.AdvanceClock(result);
            }
        }
    }
}
void Reject(Action<JsonNode> edit)
{
    var j=JsonNode.Parse(Read("AmberGuard"))!["program"]!;edit(j);
    try{SourceCommonCrouchProgram.Parse(JsonDocument.Parse(j.ToJsonString()).RootElement);}
    catch(ArgumentException){rejects++;return;}
    throw new InvalidOperationException("tampered source product accepted");
}
Reject(j=>j["states"]![0]!["state"]=11);
Reject(j=>j["states"]![0]!["control"]=true);
Reject(j=>j["states"]![0]!["instructions"]![0]![0]=43);
Reject(j=>j["states"]![1]!["instructions"]![0]![3]![0]![2]![0]![1]![1]="10");
Reject(j=>j["movement"]!["crouch.friction"]=0);
Reject(j=>j["animations"]![2]!["durations"]![1]=2);
var m=SourceCommonCrouchProgram.Parse(JsonDocument.Parse(Read("Amber")).RootElement.GetProperty("program"));
foreach(var bad in new[]{m.Enter(10,0,true) with{Time=1,AnimTime=0},m.Enter(11,0,true) with{Animation=6,AnimTime=0},m.Enter(12,0,true) with{Time=-1}})
{
    try{m.Execute(bad);}
    catch(ArgumentException){rejects++;continue;}
    throw new InvalidOperationException("bad source cursor accepted");
}
foreach(var bad in new[]{
    m.Execute(m.Enter(12,Bits(1),true)),
    m.Execute(m.Enter(10,0,true) with{Time=m.Duration(10),AnimTime=0}),
    new SourceCommonCrouchTick(m.Enter(12,0,true) with {Time=m.Duration(12),AnimTime=0},null)})
{
    try{m.AdvanceClock(bad);}
    catch(ArgumentException){rejects++;continue;}
    throw new InvalidOperationException("unproved clock advanced");
}
Check(traces==88&&entries==88&&returns==88&&guardTurns==4&&steps==1512&&restores==steps&&rejects==12,"incomplete crouch coverage");
Console.WriteLine(JsonSerializer.Serialize(new{traces,steps,restores,entries,returns,guardTurns,carryChecks,rejects}));
