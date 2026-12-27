using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var p=SourceActualNeutralProgram.Parse(JsonDocument.Parse(File.ReadAllText(args[0])).RootElement);
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(p,new StageDefinition(-600,600,0,30));
int hits=0,pays=0,whiffs=0,steps=0,restores=0,rejects=0,voices=0,afterimages=0,draws=0;
foreach(float gap in new[]{50,60,71,71.5f,100,240})for(int seat=0;seat<2;seat++)for(int seed=1;seed<=4;seed++)
{
 var sim=Make();var state=sim.CreateActualNeutralStart(-gap/2f,gap/2f,seed,new int[60],new int[60]);
 for(int t=0;t<(gap<=71?7:15);t++)
 {
  var inp=new FrameInput(t,t==3&&seat==0?InputBits.LightPunch:0,t==3&&seat==1?InputBits.LightPunch:0);
  var bytes=BattleCheckpoint.Write(state);var result=sim.Step(state,inp);var again=Make().Step(BattleCheckpoint.Read(bytes),inp);
  Check(BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(again.State))&&result.Events.SequenceEqual(again.Events),"step restore");
  Check(BattleCheckpoint.Write(state).SequenceEqual(bytes),"prior mutated");steps++;restores++;state=result.State;
  var a=state.Fighter(seat);var d=state.Fighter(1-seat);
  if(gap<=71&&t==5)
  {
   Check(d.Health==1000&&a.Power==0&&d.Power==0&&a.HitstopRemainingFrames==8&&d.HitstopRemainingFrames==0,"deferred native payment");
   Check(a.SourceActualNeutralHost!.Root.Attack!.ActivatedFrame==3&&a.SourceActualNeutralHost.Root.Time==3,"separate activation/contact clocks");
   Check(d.SourceActualNeutralHost!.Root.Hit is {Paid:false,Clock.Reaction.State:5000,Clock.Reaction.Time:0,Clock.Shake:10,Clock.Hit:11},"pending state");
   Check(result.Events.All(x=>x.Type!=BattleEventType.Hit),"early debit");hits++;
   var node=JsonNode.Parse(BattleCheckpoint.Write(state))!;
   Check(node["RootSchema"]!.GetValue<string>()=="Q54/C/ActualQuietSettlementSource","wrong domain tag");
   void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}catch(InvalidOperationException){rejects++;return;}throw new Exception("unproved payment accepted");}
   Reject(()=>sim.Step(state,new(6,InputBits.Right,0)));
   var forged=node.DeepClone();forged["Fighters"]![1-seat]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Hit"]!["Boundary"]!["SourceSite"]=1;
   Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forged.ToJsonString())),new(6,0,0)));
   var forgedPay=node.DeepClone();forgedPay["Fighters"]![1-seat]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Hit"]!["Damage"]=1;
   Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forgedPay.ToJsonString())),new(6,0,0)));
  }
  else if(gap<=71&&t==6)
  {
   Check(d.Health==977&&a.Power==16&&d.Power==13&&a.HitstopRemainingFrames==7&&d.HitstopRemainingFrames==0,"first active debit");
   Check(d.SourceActualNeutralHost!.Root.Hit is {Paid:true,Clock.Reaction.State:5000,Clock.Reaction.Time:1,Clock.Shake:9,Clock.Hit:11},"reaction body");
   Check(result.Events.Count(x=>x.Type==BattleEventType.Hit&&x.Amount==23)==1,"single debit event");
   int v=result.Events.Count(x=>x.Type==BattleEventType.SourceActualSoundRequested);
   int n=(int)(state.SourceRandom!.Value.Draws-BattleCheckpoint.Read(bytes).SourceRandom!.Value.Draws);draws+=n;
   var trail=result.Events.Where(e=>e.ActualAux?.Kind=="afterimage").ToArray();
   Check(trail.Length==1&&trail[0].SourceFighterId==1-seat&&trail[0].ActualAux?.A==1,"receiver afterimage request");
   afterimages+=trail.Length;
   voices+=v;pays++;
   try{sim.Step(state,new(7,0,0));throw new Exception("unproved aftermath accepted");}catch(ArgumentException){rejects++;}
  }
  else Check(d.Health==1000&&a.Power==0&&d.Power==0,"early or false hit");
 }
 if(gap>71)whiffs++;
}
Check(hits==24&&pays==24&&whiffs==24&&afterimages==24&&draws==720,"matrix");
Console.WriteLine(JsonSerializer.Serialize(new{hits,pays,whiffs,steps,restores,rejects,voices,afterimages,draws}));
