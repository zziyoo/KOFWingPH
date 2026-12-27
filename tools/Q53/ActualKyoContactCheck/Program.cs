using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var doc=JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
var program=SourceActualNeutralProgram.Parse(doc);
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(program,new StageDefinition(-600,600,0,30));
int contacts=0,whiffs=0,steps=0,restores=0,rejects=0;
foreach(float gap in new[]{50f,60f,70f,70.5f,71f,71.5f,72f,100f,240f})for(int seat=0;seat<2;seat++)for(int seed=1;seed<=4;seed++)
{
 var sim=Make();var state=sim.CreateActualNeutralStart(-gap/2f,gap/2f,seed,new int[60],new int[60]);
 for(int t=0;t<15;t++)
 {
    var input=new FrameInput(t,t==3&&seat==0?InputBits.LightPunch:0,t==3&&seat==1?InputBits.LightPunch:0);
    byte[] bytes=BattleCheckpoint.Write(state);
    Check(JsonNode.Parse(bytes)!["RootSchema"]!.GetValue<string>()=="Q53/C/ActualQuietContactSource","wrong checkpoint tag");
    try
    {
        var result=sim.Step(state,input);
        Check(gap>71||t<5,"missed authored overlap");
        var restored=Make().Step(BattleCheckpoint.Read(bytes),input);
        Check(BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(restored.State))&&result.Events.SequenceEqual(restored.Events),"prefix/whiff restore");
        Check(result.State.Fighters.All(f=>f.Health==f.MaxHealth),"unexpected payment");
        steps++;restores++;state=result.State;
    }
    catch(SourceActualContactBoundaryException ex)
    {
        Check(gap<=71&&t==5&&ex.Receipt.Attacker==seat&&ex.Receipt.Frame==t&&ex.Receipt.AttackElement==2&&ex.Receipt.OverlapX==Math.Min(55,gap+20)-Math.Max(0,gap-16)&&ex.Receipt.OverlapY==18&&state.Fighter(seat).SourceActualNeutralHost!.Root.Attack!.ActivatedFrame==3,"actual mirrored contact");
        Check(BattleCheckpoint.Write(state).SequenceEqual(bytes),"boundary mutated prior");
        try{Make().Step(BattleCheckpoint.Read(bytes),input);throw new Exception("restored boundary went through");}
        catch(SourceActualContactBoundaryException other){Check(ex.Receipt==other.Receipt,"boundary restore");restores++;}
        contacts++;break;
    }
 }
 if(gap>71){Check(state.Frame==15,"whiff didn't complete");whiffs++;}
}
var baseState=Make().CreateActualNeutralStart(-37.5f,37.5f,1,new int[60],new int[60]);
void Reject(Action f){try{f();}catch(ArgumentException){rejects++;return;}throw new Exception("unsupported contact route accepted");}
Reject(()=>Make().CreateActualNeutralStart(-16,16,1,new int[60],new int[60]));
Reject(()=>Make().Step(baseState,new(0,InputBits.Right,0)));
Reject(()=>Make().Step(baseState,new(0,InputBits.LightPunch,InputBits.LightPunch)));
foreach(float gap in new[]{33f,49.5f})for(int seat=0;seat<2;seat++){
 var sim=Make();var state=sim.CreateActualNeutralStart(-gap/2f,gap/2f,1,new int[60],new int[60]);
 for(int t=0;t<3;t++)state=sim.Step(state,new(t,0,0)).State;
 var before=BattleCheckpoint.Write(state);
 try{sim.Step(state,new(3,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0));throw new Exception("near source route accepted");}
 catch(ArgumentException e){Check(e.Message.Contains("205"),"wrong near source rejection "+e.Message);rejects++;}
 Check(BattleCheckpoint.Write(state).SequenceEqual(before),"near rejection mutated input");
}
var initialized=baseState;for(int t=0;t<3;t++)initialized=Make().Step(initialized,new(t,0,0)).State;
Reject(()=>Make().Step(initialized,new(3,InputBits.LightPunch,InputBits.LightPunch)));
Reject(()=>Make().Step(initialized,new(3,InputBits.Right,0)));
Reject(()=>Make().Step(initialized,new(3,InputBits.LightPunch,InputBits.Left)));
var wrong=JsonNode.Parse(BattleCheckpoint.Write(baseState))!;
wrong["Fighters"]![0]!["State"]!["SourceActualNeutralHost"]!["ContactGeometry"]=false;
Reject(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(wrong.ToJsonString())));
var old=JsonNode.Parse(doc.GetRawText())!;old["normalAttack"]!.AsObject().Remove("contactGeometry");old["quietInput"]!["scope"]="human-horizontal-normal-public-stand-walk-v1";
var oldProgram=SourceActualNeutralProgram.Parse(JsonDocument.Parse(old.ToJsonString()).RootElement);
Reject(()=>BattleSimulation.ForActualNeutral(oldProgram,new StageDefinition(-600,600,0,30)).Step(baseState,new(0,0,0)));
var bad=JsonNode.Parse(doc.GetRawText())!;bad["normalAttack"]!["contactGeometry"]!["systemSha256"]=new string('0',64);
Reject(()=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(bad.ToJsonString()).RootElement));
Check(contacts==40&&whiffs==32&&rejects==13,"matrix");
Console.WriteLine(JsonSerializer.Serialize(new{contacts,whiffs,steps,restores,rejects}));
