using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var docs=args.Take(2).Select(f=>JsonDocument.Parse(File.ReadAllText(f)).RootElement).ToArray();
var p=docs.Select(SourceActualNeutralProgram.Parse).ToArray();
int steps=0,starts=0,active=0,returns=0,sounds=0,draws=0,rejects=0;
int[] Bank(int i){var a=new int[60];if(i==1){a[5]=6;a[7]=9;a[8]=a[9]=a[11]=a[12]=1;}return a;}
for(int swap=0;swap<2;swap++)for(int seed=1;seed<=4;seed++){
 int Owner(int seat)=>seat^swap;
 BattleSimulation Make()=>BattleSimulation.ForActualMixedWhiff(p[swap],p[1-swap],new StageDefinition(-600,600,0,60));
 var sim=Make();var state=sim.CreateActualNeutralStart(-220,220,seed,Bank(swap),Bank(1-swap));
 for(int t=0;t<90;t++){
  int start0=3,start1=24;
  bool Press(int seat)=>t==(seat==0?start0:start1)||t==(seat==0?48:69);
  var input=new FrameInput(t,Press(0)?InputBits.LightPunch:0,Press(1)?InputBits.LightPunch:0);
  var before=BattleCheckpoint.Write(state);var step=sim.Step(state,input);var replay=Make().Step(BattleCheckpoint.Read(before),input);
  Check(BattleCheckpoint.Write(step.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&step.Events.SequenceEqual(replay.Events),"mixed whiff restore");
  Check(BattleCheckpoint.Write(state).SequenceEqual(before),"prior mutation");
  Check(JsonNode.Parse(BattleCheckpoint.Write(step.State))!["RootSchema"]!.GetValue<string>()=="Q59/C/ActualMixedWhiff","schema");
  void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}catch(InvalidOperationException){rejects++;return;}throw new Exception("unproved mixed whiff accepted");}
  if(t==3){Reject(()=>sim.Step(state,new(t,InputBits.LightPunch,InputBits.LightPunch)));Reject(()=>sim.Step(state,new(t,InputBits.LightPunch,InputBits.Left)));}
  if(t==5)Reject(()=>sim.Step(state,new(t,0,InputBits.LightPunch)));
  for(int i=0;i<2;i++){
   var f=step.State.Fighter(i);var r=f.SourceActualNeutralHost!.Root;var prev=state.Fighter(i).SourceActualNeutralHost!.Root;
   int own=Owner(i);Check(f.Health==(own==0?1000:1200)&&f.Power==0&&f.HitstopRemainingFrames==0,"whiff payment");
   int entry=t>=(i==0?48:69)?(i==0?48:69):(i==0?3:24);
   int age=t-entry,duration=own==0?8:10,activation=own==0?0:2;
   bool attacking=age>=0&&age<duration;
   Check(r.State==(attacking?200:0),"owner body timeline");
   if(attacking)Check(r.Time==age+1&&r.AirTime==age+1&&r.Attack!.HitDefActive==(age>=activation)&&r.Attack.ActivatedFrame==(age>=activation?entry+activation:null),"owner activation clock");
   if(age==duration)Check(r.Time==1&&r.Animation==0,"owner return body");
   if(Press(i)){Check(r.State==200&&r.Attack?.EntryFrame==t,"owned start");starts++;}
   if(r.Attack?.HitDefActive==true&&prev.Attack?.HitDefActive!=true)active++;
   if(prev.State==200&&r.State==0)returns++;
   Check(r.PositionX==prev.PositionX,"stationary whiff");
  }
  Check(!step.Events.Any(e=>e.Type==BattleEventType.Hit),"false hit");
  sounds+=step.Events.Count(e=>e.ActualSound!=null);
  draws+=(int)(step.State.SourceRandom!.Value.Draws-state.SourceRandom!.Value.Draws);
  state=step.State;steps++;
 }
}
Check(steps==720&&starts==32&&active==32&&returns==32&&rejects==24&&sounds==50&&draws==20776,"coverage");
Console.WriteLine(JsonSerializer.Serialize(new{steps,starts,active,returns,sounds,draws,rejects}));
