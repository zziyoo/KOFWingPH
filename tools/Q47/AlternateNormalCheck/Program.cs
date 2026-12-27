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
int steps=0,restores=0,hits=0,pays=0,returns=0,whiffs=0,rejects=0,motion=0,freeze=0,voice=0;
float friction=BitConverter.UInt32BitsToSingle(doc.GetProperty("normalAttack").GetProperty("settlement").GetProperty("standFriction").GetUInt32());
foreach(int gap in new[]{110,120,130,131,135,240})for(int seat=0;seat<2;seat++)for(int seed=1;seed<=4;seed++)
{
 var sim=Make();var state=sim.CreateActualNeutralStart(-gap/2f,gap/2f,seed,new int[60],new int[60]);
 bool got=gap<=130;float receiverX=seat==0?gap/2f:-gap/2f,localV=0;
 int last=got?34:22;
 void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}catch(InvalidOperationException){rejects++;return;}throw new Exception("unsupported route accepted");}
 Reject(()=>sim.Step(state,new(0,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0)));
 for(int t=0;t<=last;t++)
 {
  var inp=new FrameInput(t,t==3&&seat==0?InputBits.LightKick:0,t==3&&seat==1?InputBits.LightKick:0);
  var bytes=BattleCheckpoint.Write(state);var result=sim.Step(state,inp);var replay=Make().Step(BattleCheckpoint.Read(bytes),inp);
  Check(BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&result.Events.SequenceEqual(replay.Events),"source profile restore");
  Check(BattleCheckpoint.Write(state).SequenceEqual(bytes),"prior mutated");
  steps++;restores++;
  state=result.State;
  var a=state.Fighter(seat);var d=state.Fighter(1-seat);var ar=a.SourceActualNeutralHost!.Root;var dr=d.SourceActualNeutralHost!.Root;
  Check(JsonNode.Parse(BattleCheckpoint.Write(state))!["RootSchema"]!.GetValue<string>()=="Q47/C/ActualAlternateNormalSession","profile tag");
  if(t==3)Check(ar.State==230&&ar.Time==1&&result.Events.Count(e=>e.Type==BattleEventType.MoveStarted&&e.MoveId=="source-state-230")==1,"actual alternate command");
  if(t==7)Check(result.Events.Count(e=>e.Type==BattleEventType.AttackActive&&e.MoveId=="source-state-230")==1,"actual alternate activation");
  if(got&&t>=7)
  {
    Check(d.Health==(t==7?1200:1165)&&a.Power==(t==7?0:24)&&d.Power==(t==7?0:21),"alternate literal settlement");
    if(t==7){Check(dr.Hit is {Paid:false,Clock.Reaction.State:5000,Clock.Shake:10,Clock.Hit:15}&&ar.ContactFreeze==9,"alternate pending");hits++;}
    if(t==8){Check(result.Events.Count(e=>e.Type==BattleEventType.Hit&&e.Amount==35&&e.MoveId=="source-state-230")==1&&dr.Animation==5011,"alternate low medium shake");pays++;}
    else Check(result.Events.All(e=>e.Type!=BattleEventType.Hit),"duplicate debit");
    if(t>=8&&t<=16){Check(ar.ContactFreeze==16-t&&ar.Time==5,"alternate pause");freeze++;}
    if(t>=18&&t<33){
      if(t==18)localV=-6;if(t-18>=12)localV*=0.6f;receiverX+=localV*dr.Facing;if(localV!=0)motion++;
      localV*=friction;if(MathF.Abs(localV)<1)localV=0;
      Check(dr.VelocityX==BitConverter.SingleToUInt32Bits(localV),"alternate friction");
    }
    Check(dr.PositionX==BitConverter.SingleToUInt32Bits(receiverX),"alternate position");
    if(t==28)Check(ar.State==0&&ar.Time==1,"alternate attacker return");
    if(t==33){Check(dr.State==0&&dr.Time==1&&dr.Hit is {Clock.Reaction.TerminalRequested:true},"alternate receiver return");returns++;}
    if(t==34)Check(dr.Hit==null&&dr.Session is {Count:1}&&ar.Session is {Count:1},"alternate receipt retired");
    voice+=result.Events.Count(e=>e.Type==BattleEventType.SourceActualSoundRequested&&e.ActualSound?.Group==10);
  }
  else Check(d.Health==1200&&a.Power==0&&d.Power==0&&dr.Hit==null,"alternate whiff");
 }
 if(!got){Check(state.Fighter(seat).SourceActualNeutralHost!.Root.State==0,"whiff return");whiffs++;}
}
void RejectProfile(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}throw new Exception("foreign profile accepted");}
var badButton=JsonNode.Parse(doc.GetRawText())!;badButton["normalAttack"]!["attackButton"]="x";
RejectProfile(()=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(badButton.ToJsonString()).RootElement));
if(args.Length>1)
{
 var old=SourceActualNeutralProgram.Parse(JsonDocument.Parse(File.ReadAllText(args[1])).RootElement);
 var oldSim=BattleSimulation.ForActualNeutral(old,new StageDefinition(-600,600,0,60));
 var oldState=oldSim.CreateActualNeutralStart(-60,60,1,new int[60],new int[60]);
 var kickState=Make().CreateActualNeutralStart(-60,60,1,new int[60],new int[60]);
 RejectProfile(()=>Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(oldState)),new(0,0,0)));
 RejectProfile(()=>oldSim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(kickState)),new(0,0,0)));
}
Check(hits==24&&pays==24&&returns==24&&whiffs==24&&freeze==216,"alternate coverage");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores,hits,pays,returns,whiffs,rejects,motion,freeze,voice}));
