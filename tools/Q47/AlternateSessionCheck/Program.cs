using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var p=SourceActualNeutralProgram.Parse(JsonDocument.Parse(File.ReadAllText(args[0])).RootElement);
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(p,new StageDefinition(-600,600,0,60));
int steps=0,restores=0,hits=0,returns=0,walks=0,rejects=0,sessions=0,limitRejects=0;
for(int initial=0;initial<2;initial++)for(int seed=1;seed<=4;seed++)for(int alternate=0;alternate<2;alternate++)
{
 var sim=Make();var state=sim.CreateActualNeutralStart(-60,60,seed,new int[60],new int[60]);
 var inflicted=new int[2];var received=new int[2];int nextStart=3,attacker=initial,phase=0,walkEnd=-1,walkStart=-1,count=0;
 void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}catch(InvalidOperationException){rejects++;return;}throw new Exception("bad ledger accepted");}
 for(int t=0;t<450;t++)
 {
  InputBits Input(int seat)=>seat!=attacker?0:phase==0&&t==nextStart?InputBits.LightKick:phase==2&&t<walkEnd?(seat==0?InputBits.Right:InputBits.Left):0;
  var input=new FrameInput(t,Input(0),Input(1));var bytes=BattleCheckpoint.Write(state);
  var step=sim.Step(state,input);var again=Make().Step(BattleCheckpoint.Read(bytes),input);
  Check(BattleCheckpoint.Write(step.State).SequenceEqual(BattleCheckpoint.Write(again.State))&&step.Events.SequenceEqual(again.Events),"restore");
  Check(BattleCheckpoint.Write(state).SequenceEqual(bytes),"prior mutated");steps++;restores++;
  int expectedRandom=state.Fighters.Sum(f=>{
      var root=f.SourceActualNeutralHost!.Root;var raw=input.ForPlayer(f.Id);
      bool direction=raw is InputBits.Right or InputBits.Left;
      int clock=root.State is 0 or 20 && (direction!=(root.State==20))?0:root.Time;
      return f.HitstopRemainingFrames>0?0:clock==1?3:1;
  })+
      step.Events.Count(e=>e.Type==BattleEventType.SourceActualSoundRequested&&e.ActualSound?.Group==10);
  Check(step.State.SourceRandom!.Value.Draws-state.SourceRandom!.Value.Draws==expectedRandom,"session random clock "+t);
  state=step.State;
  foreach(var hit in step.Events.Where(e=>e.Type==BattleEventType.Hit))
  {
   Check(hit.Amount==35&&hit.SourceFighterId==attacker,"payment owner");inflicted[attacker]++;received[1-attacker]++;hits++;
  }
  for(int i=0;i<2;i++){
   var f=state.Fighter(i);Check(f.Health==1200-35*received[i]&&f.Power==24*inflicted[i]+21*received[i],"accumulated payment");
   if(f.SourceActualNeutralHost!.Root.State==20)walks++;
  }
  var a=state.Fighter(attacker).SourceActualNeutralHost!.Root;var d=state.Fighter(1-attacker).SourceActualNeutralHost!.Root;
  if(phase==0&&t==nextStart)phase=1;
  if(phase==1&&d.Hit is {Clock.Reaction.TerminalRequested:true})
  {
    count++;returns++;
    Check(d.State==0&&a.State==0,"full return");
    if(count==4){phase=3;nextStart=t+1;}
    else{
       if(alternate==1)attacker=1-attacker;
       phase=2;walkStart=t+1;walkEnd=walkStart+12;
       nextStart=walkEnd+40;
    }
  }
  if(phase==2&&t==walkEnd+39)
  {
    float gap=BitConverter.UInt32BitsToSingle(state.Fighter(1).SourceActualNeutralHost!.Root.PositionX)-BitConverter.UInt32BitsToSingle(state.Fighter(0).SourceActualNeutralHost!.Root.PositionX);
    Check(gap>=110&&gap<=130,"approach gap "+gap);
    phase=0;
  }
  if(phase==3&&t==nextStart)
  {
    var n=JsonNode.Parse(BattleCheckpoint.Write(state))!;
    Check(n["RootSchema"]!.GetValue<string>()=="Q47/C/ActualAlternateNormalSession","session tag");
    Check(state.Fighters.All(f=>f.SourceActualNeutralHost!.Root.Session is {Count:4}&&f.SourceActualNeutralHost.Root.Hit==null),"ledger did not retire");
    var forged=n.DeepClone();forged["Fighters"]![0]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Session"]![0]!["Damage"]=1;
    Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forged.ToJsonString())),new(t+1,0,0)));
    var forgedBoth=n.DeepClone();for(int i=0;i<2;i++)forgedBoth["Fighters"]![i]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Session"]![0]!["Boundary"]!["SourceSite"]=1;
    Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forgedBoth.ToJsonString())),new(t+1,0,0)));
    var cap=state;
    for(int i=0;i<52;i++)
    {
       InputBits dir=i<12?(attacker==0?InputBits.Right:InputBits.Left):0;
       var inp=new FrameInput(cap.Frame,attacker==0?dir:0,attacker==1?dir:0);
       var before=BattleCheckpoint.Write(cap);var tail=sim.Step(cap,inp);var rewind=Make().Step(BattleCheckpoint.Read(before),inp);
       Check(BattleCheckpoint.Write(tail.State).SequenceEqual(BattleCheckpoint.Write(rewind.State))&&tail.Events.SequenceEqual(rewind.Events),"cap approach restore");
       cap=tail.State;steps++;restores++;
    }
    var punch=new FrameInput(cap.Frame,attacker==0?InputBits.LightKick:0,attacker==1?InputBits.LightKick:0);
    for(int i=0;i<4;i++)
    {
       var inp=i==0?punch:new FrameInput(cap.Frame,0,0);
       var before=BattleCheckpoint.Write(cap);var next=sim.Step(cap,inp);var replay=Make().Step(BattleCheckpoint.Read(before),inp);
       Check(BattleCheckpoint.Write(next.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&next.Events.SequenceEqual(replay.Events),"cap attack restore");
       cap=next.State;steps++;restores++;
    }
    var last=BattleCheckpoint.Write(cap);
    try{sim.Step(cap,new(cap.Frame,0,0));throw new Exception("fifth contact accepted");}
    catch(ArgumentException ex){Check(ex.Message=="Actual contact session limit reached.","wrong fifth-contact rejection");rejects++;}
    Check(BattleCheckpoint.Write(cap).SequenceEqual(last),"fifth collision changed state");
    limitRejects++;sessions++;break;
  }
 }
 Check(count==4&&received.Sum()==4,"four contacts");
}
Check(sessions==16&&hits==64&&returns==64&&walks==576,"session coverage");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores,hits,returns,walks,rejects,sessions,limitRejects}));
