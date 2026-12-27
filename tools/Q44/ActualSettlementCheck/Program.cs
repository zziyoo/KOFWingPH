using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var p=SourceActualNeutralProgram.Parse(JsonDocument.Parse(File.ReadAllText(args[0])).RootElement);
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(p,new StageDefinition(-600,600,0,60));
int hits=0,pays=0,whiffs=0,steps=0,restores=0,rejects=0,voices=0;
foreach(int gap in new[]{72,84,85,86,100,240})for(int seat=0;seat<2;seat++)for(int seed=1;seed<=4;seed++)
{
 var sim=Make();var state=sim.CreateActualNeutralStart(-gap/2f,gap/2f,seed,new int[60],new int[60]);
 for(int t=0;t<(gap<=85?7:15);t++)
 {
  var inp=new FrameInput(t,t==3&&seat==0?InputBits.LightPunch:0,t==3&&seat==1?InputBits.LightPunch:0);
  var bytes=BattleCheckpoint.Write(state);var result=sim.Step(state,inp);var again=Make().Step(BattleCheckpoint.Read(bytes),inp);
  Check(BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(again.State))&&result.Events.SequenceEqual(again.Events),"step restore");
  Check(BattleCheckpoint.Write(state).SequenceEqual(bytes),"prior mutated");steps++;restores++;state=result.State;
  var a=state.Fighter(seat);var d=state.Fighter(1-seat);
  if(gap<=85&&t==5)
  {
   Check(d.Health==1200&&a.Power==0&&d.Power==0&&a.HitstopRemainingFrames==9&&d.HitstopRemainingFrames==0,"deferred native payment");
   Check(d.SourceActualNeutralHost!.Root.Hit is {Paid:false,Clock.Reaction.State:5000,Clock.Reaction.Time:0,Clock.Shake:10,Clock.Hit:15},"pending state");
   Check(result.Events.All(x=>x.Type!=BattleEventType.Hit),"early debit");hits++;
   var node=JsonNode.Parse(BattleCheckpoint.Write(state))!;
   Check(node["RootSchema"]!.GetValue<string>()=="Q44/C/ActualContactSettlement","wrong domain tag");
   void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}catch(InvalidOperationException){rejects++;return;}throw new Exception("unproved payment accepted");}
   Reject(()=>sim.Step(state,new(6,InputBits.Right,0)));
   var forged=node.DeepClone();forged["Fighters"]![1-seat]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Hit"]!["Boundary"]!["SourceSite"]=1;
   Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forged.ToJsonString())),new(6,0,0)));
   var forgedPay=node.DeepClone();forgedPay["Fighters"]![1-seat]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Hit"]!["Damage"]=1;
   Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forgedPay.ToJsonString())),new(6,0,0)));
  }
  else if(gap<=85&&t==6)
  {
   Check(d.Health==1170&&a.Power==21&&d.Power==18&&a.HitstopRemainingFrames==8&&d.HitstopRemainingFrames==0,"first active debit");
   Check(d.SourceActualNeutralHost!.Root.Hit is {Paid:true,Clock.Reaction.State:5000,Clock.Reaction.Time:1,Clock.Shake:9,Clock.Hit:15},"reaction body");
   Check(result.Events.Count(x=>x.Type==BattleEventType.Hit&&x.Amount==30)==1,"single debit event");
   int v=result.Events.Count(x=>x.Type==BattleEventType.SourceActualSoundRequested);
   Check(state.SourceRandom!.Value.Draws-BattleCheckpoint.Read(bytes).SourceRandom!.Value.Draws==1+v,"paused attacker and receiver RNG clock");
   voices+=v;pays++;
   try{sim.Step(state,new(7,0,0));throw new Exception("unproved aftermath accepted");}catch(ArgumentException){rejects++;}
  }
  else Check(d.Health==1200&&a.Power==0&&d.Power==0,"early or false hit");
 }
 if(gap>85)whiffs++;
}
Check(hits==24&&pays==24&&whiffs==24&&voices>0,"matrix");
Console.WriteLine(JsonSerializer.Serialize(new{hits,pays,whiffs,steps,restores,rejects,voices}));
