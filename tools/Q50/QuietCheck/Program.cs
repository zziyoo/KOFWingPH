using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var doc=JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
var p=SourceActualNeutralProgram.Parse(doc);
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(p,new StageDefinition(-600,600,0,60));
int steps=0,restores=0,debug=0,explods=0,stops=0,shadow=0,rejects=0,draws=0;
for(int seed=1;seed<=4;seed++)
{
 var sim=Make();var state=sim.CreateActualNeutralStart(-220,220,seed,new int[60],new int[60]);
 for(int t=0;t<30;t++)
 {
  var input=new FrameInput(t,0,0);var before=BattleCheckpoint.Write(state);var result=sim.Step(state,input);
  var replay=Make().Step(BattleCheckpoint.Read(before),input);
  Check(BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&result.Events.SequenceEqual(replay.Events),"quiet replay");
  Check(BattleCheckpoint.Write(state).SequenceEqual(before),"quiet prior mutated");
  int count=t==1?56:54;
  var independent=new SourceRandomFrame(state.SourceRandom!.Value);for(int i=0;i<count;i++)independent.Next();
  Check(result.State.SourceRandom==independent.State,"actual global RNG draws");
  draws+=count;
  Check(JsonNode.Parse(BattleCheckpoint.Write(result.State))!["RootSchema"]!.GetValue<string>()=="Q50/C/ActualQuietSource","quiet tag");
  foreach(var f in result.State.Fighters){Check(f.Health==1000&&f.Power==0&&f.SourceActualNeutralHost!.Root.State==0&&f.SourceActualNeutralHost.Root.Time==t+1,"actual quiet projection");}
  foreach(var f in result.State.Fighters)
  {
    Check(f.SourceActualNeutralHost!.Root.Variables[22]==(t>=1?1000:0),"actual source life variable");
    var cues=result.Events.Where(e=>e.SourceFighterId==f.Id).Select(e=>e.ActualAux!.Value).ToArray();
    Check(cues.Select(a=>a.Kind).SequenceEqual(t%2==0?new[]{"debug","explod","noshadow","stopsnd","stopsnd","stopsnd","stopsnd"}:new[]{"debug","explod","stopsnd","stopsnd","stopsnd","stopsnd"}),"ordered source requests");
    Check(cues[0].A==408&&cues[0].B==0&&cues[0].C==0,"debug source values");
    Check(cues[1].A==6000&&cues[1].B==6000&&cues[1].C==(f.Id==0?10:277)&&cues[1].D==220,"effect source request");
    Check(cues.Where(a=>a.Kind=="stopsnd").Select(a=>a.A).SequenceEqual(new[]{11,12,13,6}),"stop channels");
  }
  foreach(var e in result.Events){if(e.ActualAux is {} a)switch(a.Kind){case "debug":debug++;break;case "explod":explods++;break;case "stopsnd":stops++;break;case "noshadow":shadow++;break;}}
  steps++;restores++;state=result.State;
 }
 void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}throw new Exception("unproved quiet input accepted");}
 var start=sim.CreateActualNeutralStart(-220,220,seed,new int[60],new int[60]);
 Reject(()=>sim.Step(start,new(0,InputBits.LightPunch,0)));
 Reject(()=>sim.Step(start,new(0,InputBits.Right,0)));
 var forged=JsonNode.Parse(BattleCheckpoint.Write(start))!;
 forged["Fighters"]![0]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Variables"]![59]=1;
 Reject(()=>sim.Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forged.ToJsonString())),new(0,0,0)));
 try{sim.Step(state,new(30,0,0));throw new Exception("quiet bound ignored");}catch(ArgumentException){rejects++;}
}
Check(steps==120&&restores==120&&debug==240&&explods==240&&stops==960&&shadow==120&&draws==6488&&rejects==16,"quiet matrix");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores,debug,explods,stops,shadow,rejects,draws}));
