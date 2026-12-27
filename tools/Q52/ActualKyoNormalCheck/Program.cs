using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using System.Text.Json;
using System.Text.Json.Nodes;
static void Check(bool x,string message){if(!x)throw new Exception(message);}
var p=SourceActualNeutralProgram.Parse(JsonDocument.Parse(File.ReadAllText(args[0])).RootElement);
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(p,new StageDefinition(-600,600,0,60));
int steps=0,starts=0,hits=0,sounds=0,voices=0,returns=0,aux=0,draws=0,rejects=0;
for(int seed=1;seed<=4;seed++)for(int seat=0;seat<2;seat++){
 var sim=Make();var s=sim.CreateActualNeutralStart(-220,220,seed,new int[60],new int[60]);
 for(int t=0;t<80;t++){
  bool press=t is 3 or 4 or 48 or 49;var raw=press?InputBits.LightPunch:0;
  var input=new FrameInput(t,seat==0?raw:0,seat==1?raw:0);var before=BattleCheckpoint.Write(s);
  var r=sim.Step(s,input);var replay=Make().Step(BattleCheckpoint.Read(before),input);
  Check(BattleCheckpoint.Write(r.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&r.Events.SequenceEqual(replay.Events),"restore "+t);
  Check(BattleCheckpoint.Write(s).SequenceEqual(before),"prior mutation");
  int local=t>=48?t-48:t-3;var f=r.State.Fighter(seat).SourceActualNeutralHost!.Root;
  bool active=local>=0&&local<8;
  Check(f.State==(active?200:0)&&f.Animation==(active?200:0),"state "+t);
  if(active)Check(f.Time==local+1&&f.AirTime==local+1&&f.Attack!.HitDefActive&&f.Attack.ActivatedFrame==t-local,"hitdef clock "+t);
  if(local==8){Check(f.Time==1&&f.AirTime==1,"return clock");returns++;}
  Check(r.State.Fighters.All(x=>x.Health==1000&&x.Power==0&&x.HitstopRemainingFrames==0),"whiff payment");
  Check(r.Events.Count(e=>e.Type.ToString()=="MoveStarted")== (local==0?1:0)&&r.Events.Count(e=>e.Type.ToString()=="AttackActive")== (local==0?1:0)&&!r.Events.Any(e=>e.Type.ToString()=="Hit"),"activation event frame");
  Check(r.Events.Where(e=>e.ActualAux!=null).Count()==(t%2==0?14:12),"source aux clock");
  if(local==2)Check(r.Events.Where(e=>e.ActualSound!=null).All(e=>e.SourceFighterId==seat),"sound owner");
  Check(JsonNode.Parse(BattleCheckpoint.Write(r.State))!["RootSchema"]!.GetValue<string>()=="Q52/C/ActualQuietAttackSource","schema");
  var snd=r.Events.Where(e=>e.ActualSound!=null).Select(e=>e.ActualSound!.Value).ToArray();
  Check(snd.Count(c=>c.Group==0&&c.Sample==0&&c.Channel==-1)==(local==2?1:0),"default sound "+t);
  Check(snd.All(c=>local==2&&(c.Group==0&&c.Channel==-1||c.Group==10&&c.Channel==4)),"unexpected sound");
  sounds+=snd.Length;voices+=snd.Count(c=>c.Group==10);aux+=r.Events.Count(e=>e.ActualAux!=null);
  starts+=r.Events.Count(e=>e.Type.ToString()=="MoveStarted");hits+=r.Events.Count(e=>e.Type.ToString()=="AttackActive");
  draws+=(int)(r.State.SourceRandom!.Value.Draws-s.SourceRandom!.Value.Draws);
  void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}throw new Exception("unproved input accepted");}
  FrameInput Raw(InputBits x)=>new(t,seat==0?x:0,seat==1?x:0);
  if(t==0)Reject(()=>sim.Step(s,Raw(InputBits.LightPunch)));
  if(t==3){var bad=JsonNode.Parse(File.ReadAllText(args[0]))!;bad["normalAttack"]!["ownSoundProof"]!["src/sound.go"]="bad";
   Reject(()=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(bad.ToJsonString()).RootElement));
   Reject(()=>sim.Step(s,Raw(InputBits.LightKick)));Reject(()=>sim.Step(s,Raw(InputBits.LightPunch|InputBits.Right)));
   var tamper=JsonNode.Parse(before)!;tamper["Fighters"]![seat]!["State"]!["SourceActualNeutralHost"]!["QuietAttack"]=false;
   Reject(()=>sim.Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(tamper.ToJsonString())),input));
   var near=sim.CreateActualNeutralStart(-100,100,seed,new int[60],new int[60]);
   for(int n=0;n<t;n++)near=sim.Step(near,new(n,0,0)).State;
   Reject(()=>sim.Step(near,input));
  }
  if(t==6||t==12)Reject(()=>sim.Step(s,Raw(InputBits.LightPunch)));
  if(t==12)Reject(()=>sim.Step(s,Raw(InputBits.Right)));
  s=r.State;steps++;
 }
}
Check(steps==640&&starts==16&&hits==16&&returns==16&&sounds==16+voices&&rejects==72&&draws==35008,"coverage");
Console.WriteLine(JsonSerializer.Serialize(new{steps,starts,hits,returns,sounds,voices,aux,draws,rejects}));
