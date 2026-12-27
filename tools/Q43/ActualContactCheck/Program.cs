using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var doc=JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
var program=SourceActualNeutralProgram.Parse(doc);
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(program,new StageDefinition(-600,600,0,60));
int contacts=0,whiffs=0,steps=0,restores=0,rejects=0;
foreach(int gap in new[]{72,84,85,86,100,240})for(int seat=0;seat<2;seat++)for(int seed=1;seed<=4;seed++)
{
 var sim=Make();var state=sim.CreateActualNeutralStart(-gap/2f,gap/2f,seed,new int[60],new int[60]);
 for(int t=0;t<15;t++)
 {
    var input=new FrameInput(t,t==3&&seat==0?InputBits.LightPunch:0,t==3&&seat==1?InputBits.LightPunch:0);
    byte[] bytes=BattleCheckpoint.Write(state);
    Check(JsonNode.Parse(bytes)!["RootSchema"]!.GetValue<string>()=="Q43/C/ActualContactGeometry","wrong checkpoint tag");
    try
    {
        var result=sim.Step(state,input);
        Check(gap>85||t<5,"missed authored overlap");
        var restored=Make().Step(BattleCheckpoint.Read(bytes),input);
        Check(BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(restored.State))&&result.Events.SequenceEqual(restored.Events),"prefix/whiff restore");
        Check(result.State.Fighters.All(f=>f.Health==f.MaxHealth),"unexpected payment");
        steps++;restores++;state=result.State;
    }
    catch(SourceActualContactBoundaryException ex)
    {
        Check(gap<=85&&t==5&&ex.Receipt.Attacker==seat&&ex.Receipt.Frame==t&&ex.Receipt.AttackElement==2&&ex.Receipt.OverlapX==85-gap,"actual mirrored contact");
        Check(BattleCheckpoint.Write(state).SequenceEqual(bytes),"boundary mutated prior");
        try{Make().Step(BattleCheckpoint.Read(bytes),input);throw new Exception("restored boundary went through");}
        catch(SourceActualContactBoundaryException other){Check(ex.Receipt==other.Receipt,"boundary restore");restores++;}
        contacts++;break;
    }
 }
 if(gap>85){Check(state.Frame==15,"whiff didn't complete");whiffs++;}
}
var baseState=Make().CreateActualNeutralStart(-36,36,1,new int[60],new int[60]);
void Reject(Action f){try{f();}catch(ArgumentException){rejects++;return;}throw new Exception("unsupported contact route accepted");}
Reject(()=>Make().CreateActualNeutralStart(-30,30,1,new int[60],new int[60]));
Reject(()=>Make().Step(baseState,new(0,InputBits.Right,0)));
Reject(()=>Make().Step(baseState,new(0,InputBits.LightPunch,InputBits.LightPunch)));
var wrong=JsonNode.Parse(BattleCheckpoint.Write(baseState))!;
wrong["Fighters"]![0]!["State"]!["SourceActualNeutralHost"]!["ContactGeometry"]=false;
Reject(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(wrong.ToJsonString())));
var old=JsonNode.Parse(doc.GetRawText())!;old["normalAttack"]!.AsObject().Remove("contactGeometry");
var oldProgram=SourceActualNeutralProgram.Parse(JsonDocument.Parse(old.ToJsonString()).RootElement);
Reject(()=>BattleSimulation.ForActualNeutral(oldProgram,new StageDefinition(-600,600,0,60)).Step(baseState,new(0,0,0)));
var bad=JsonNode.Parse(doc.GetRawText())!;bad["normalAttack"]!["contactGeometry"]!["systemSha256"]=new string('0',64);
Reject(()=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(bad.ToJsonString()).RootElement));
Check(contacts==24&&whiffs==24,"matrix");
Console.WriteLine(JsonSerializer.Serialize(new{contacts,whiffs,steps,restores,rejects}));
