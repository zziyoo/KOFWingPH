using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var doc=JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
var p=SourceActualNeutralProgram.Parse(doc);
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(p,new StageDefinition(-600,600,0,36));
int steps=0,restores=0,nearHits=0,farHits=0,returns=0,whiffs=0,rejects=0,nearStarts=0,farStarts=0;
void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}catch(InvalidOperationException){rejects++;return;}throw new Exception("unproved route accepted");}
foreach(float gap in new[]{37f,40f,54f,54.5f,55f,72f,85f,86f})for(int seat=0;seat<2;seat++)for(int seed=1;seed<=4;seed++)
{
 var sim=Make();var state=sim.CreateActualNeutralStart(-gap/2,gap/2,seed,new int[60],new int[60]);
 bool near=gap<55,got=gap<=85;int profile=near?201:200;float receiverX=seat==0?gap/2:-gap/2,localV=0;int terminal=near?28:31;
 for(int t=0;t<=(got?terminal+1:15);t++)
 {
  var input=new FrameInput(t,t==3&&seat==0?InputBits.LightPunch:0,t==3&&seat==1?InputBits.LightPunch:0);
  var bytes=BattleCheckpoint.Write(state);var step=sim.Step(state,input);var again=Make().Step(BattleCheckpoint.Read(bytes),input);
  Check(BattleCheckpoint.Write(step.State).SequenceEqual(BattleCheckpoint.Write(again.State))&&step.Events.SequenceEqual(again.Events),"near restore");
  Check(BattleCheckpoint.Write(state).SequenceEqual(bytes),"prior mutated");steps++;restores++;state=step.State;
  var a=state.Fighter(seat);var d=state.Fighter(1-seat);var ar=a.SourceActualNeutralHost!.Root;var dr=d.SourceActualNeutralHost!.Root;
  Check(JsonNode.Parse(BattleCheckpoint.Write(state))!["RootSchema"]!.GetValue<string>()=="Q49/C/ActualNearNormalSetSession","near tag");
  if(t==3){Check(ar.State==profile&&step.Events.Any(e=>e.Type==BattleEventType.MoveStarted&&e.MoveId=="source-state-"+profile),"real distance selection");if(near)nearStarts++;else farStarts++;}
  if(got&&t>=5)
  {
   Check(d.Health==(t==5?1200:1170)&&a.Power==(t==5?0:21)&&d.Power==(t==5?0:18),"near pay");
   if(t==5){Check(dr.Hit is {Paid:false}&&dr.Hit.Clock.Hit==(near?12:15),"near source effective hit clock");if(near)nearHits++;else farHits++;}
   if(t==6)Check(step.Events.Count(e=>e.Type==BattleEventType.Hit&&e.MoveId=="source-state-"+profile&&e.Amount==30)==1,"actual selected debit");
   else Check(step.Events.All(e=>e.Type!=BattleEventType.Hit),"duplicate debit");
   if(t>=16&&t<terminal){
      int bodyTime=t-16;if(bodyTime==0)localV=-5;if(bodyTime>=11)localV*=.6f;
      receiverX+=localV*dr.Facing;localV*=.85f;if(MathF.Abs(localV)<1)localV=0;
      Check(dr.VelocityX==BitConverter.SingleToUInt32Bits(localV),"near source friction");
   }
   Check(dr.PositionX==BitConverter.SingleToUInt32Bits(receiverX),"near exact displacement");
   if(t==terminal){Check(a.SourceActualNeutralHost!.Root.State==0&&dr.State==0&&dr.Hit is {Clock.Reaction.TerminalRequested:true},"actual near return");returns++;}
   if(t==terminal+1)Check(dr.Hit==null&&dr.Session is {Count:1},"near receipt retired");
  }
  else Check(d.Health==1200&&a.Power==0&&d.Power==0&&dr.Hit==null,"false debit");
 }
 if(!got)whiffs++;
}
// Size-box intersection still deliberately refuses; 231 is not a selected
// body and cannot become the far kick by substituting the profile.
Reject(()=>Make().CreateActualNeutralStart(-18,18,1,new int[60],new int[60]));
var close=Make().CreateActualNeutralStart(-20,20,1,new int[60],new int[60]);
Reject(()=>Make().Step(close,new(0,InputBits.LightKick,0)));
var size=JsonNode.Parse(doc.GetRawText())!;
size["profiles"]![2]!["normalAttack"]!["contactGeometry"]!["sizeDisjoint"]!["front"]=10;
Reject(()=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(size.ToJsonString()).RootElement));
var wrongOwner=JsonNode.Parse(doc.GetRawText())!;
wrongOwner["profiles"]![2]!["normalAttack"]!["contactGeometry"]!["sizeDisjoint"]!["ownerSha256"]=new string('0',64);
Reject(()=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(wrongOwner.ToJsonString()).RootElement));
if(args.Length>1)
{
 var prior=BattleSimulation.ForActualNeutral(SourceActualNeutralProgram.Parse(JsonDocument.Parse(File.ReadAllText(args[1])).RootElement),
    new StageDefinition(-600,600,0,60));
 Reject(()=>prior.CreateActualNeutralStart(-20,20,1,new int[60],new int[60]));
 var old=prior.CreateActualNeutralStart(-60,60,1,new int[60],new int[60]);
 Reject(()=>Make().Step(old,new(0,0,0)));
}
Check(nearStarts==32&&farStarts==32&&nearHits==32&&farHits==24&&returns==56&&whiffs==8,"coverage");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores,nearHits,farHits,returns,whiffs,rejects,nearStarts,farStarts}));
