using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Eq<T>(T a,T b,string label){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{label}: {a} != {b}");}
var p=SourceRugalOwnedSession.Parse(File.ReadAllBytes(args[0]),File.ReadAllBytes(args[1]),File.ReadAllBytes(args[2]),File.ReadAllBytes(args[3]),File.ReadAllBytes(args[4]),File.ReadAllBytes(args[5]));
var stage=new StageDefinition(-500,500,0,40);
var host=BattleSimulation.ForRugalOwned(p,stage);
int ticks=0,starts=0,returns=0,hits=0,voices=0,reads=0,rejects=0,walks=0;
void Reject(Action action){try{action();throw new Exception("invalid route accepted");}catch(ArgumentException){rejects++;}}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(bool mirror in new[]{false,true})foreach(int pal in new[]{1,11})
{
 int facing=seat==0?1:-1;var state=host.CreateRugalOwnedStart(seat,-100*facing,100*facing,mirror,seed,pal,80);
 long rng=seed;int cursor=-1,completed=0;
 for(int n=0;n<80;n++)
 {
  bool press=n is 2 or 3 or 4 or 35; bool entry=n is 2 or 35;
  var raw=press?InputBits.LightPunch:n is >=24 and <=29?(seat==0?InputBits.Right:InputBits.Left):InputBits.None;
  var input=new FrameInput(n,seat==0?raw:InputBits.None,seat==1?raw:InputBits.None);
  var before=BattleCheckpoint.Write(state);var got=host.Step(state,input);
  var replay=BattleSimulation.ForRugalOwned(p,stage).Step(BattleCheckpoint.Read(before),input);
  if(!BattleCheckpoint.Write(got.State).SequenceEqual(BattleCheckpoint.Write(replay.State))||!before.SequenceEqual(BattleCheckpoint.Write(state)))throw new Exception("snapshot");
  Eq(JsonSerializer.Serialize(got.RugalOwnedSchedule),JsonSerializer.Serialize(replay.RugalOwnedSchedule),"receipts");
  var s=got.RugalOwnedSchedule!;var root=s.After;var receipt=s.Global.Normal;
  if(root.Motion.State==20){walks++;if(receipt is not null)throw new Exception("normal while walking");}
  for(int k=0;k<3;k++)rng=rng*16807%int.MaxValue;
  int var50=root.Global.IntBank[50];
  if(entry){cursor=0;starts++;Eq(receipt!.Entered,true,"entry");Eq(s.Global.Visited,452,"route order before break");}
  else Eq(s.Global.Visited,472,"global order");
  if(cursor>=0)
  {
   rng=rng*16807%int.MaxValue;int voice=(int)(rng/(int.MaxValue/1000+1))%2;
   if(cursor==0){Eq(receipt!.Sounds.Count,1+voice,"sound gate");voices+=receipt.Sounds.Count;}
   else Eq(receipt!.Sounds.Count,0,"no repeated sound");
   if(cursor==6)
   {
    rng=rng*16807%int.MaxValue;
    Eq(receipt.Hit!.Damage,78*var50/100,"source damage");Eq(receipt.Hit.SoundSample,(int)(rng/(int.MaxValue/1000+1))%2==1?0:10,"source hit sound");
    Eq(receipt.Hit.HitPower,59,"source power request");Eq(receipt.Hit.GivePower,15,"source give power");hits++;
   }
   else Eq(receipt.Hit,null,"one activation");
   if(cursor==20){Eq(receipt.Returned,true,"return");Eq(root.Motion.State,0,"release");completed++;returns++;cursor=-1;}
   else{cursor++;Eq(root.Motion.State,200,"positive state");Eq(root.Motion.Time,cursor,"state clock");Eq(root.Motion.AirTime,cursor,"AIR clock");}
  }
  if(cursor==7)
  {
   Reject(()=>p.Step(root with{Normal=root.Normal! with{ActiveHit=root.Normal.ActiveHit! with{Damage=999}}},InputBits.None));
   Reject(()=>p.Step(root with{Global=root.Global with{ExtraDraws=root.Global.ExtraDraws+1}},InputBits.None));
   Reject(()=>p.Step(root,InputBits.LightPunch));
  }
  Eq(root.Global.Random.Seed,(int)rng,"positive plus negative RNG");Eq(root.Normal!.Completed,completed,"completed");
  Eq(got.State.Fighter(1-seat).Health,mirror?1000:1200,"no false damage");
  if(got.Contacts.Count!=0||got.Events.Count!=0)throw new Exception("unproved contact");
  ticks++;reads+=s.Global.Visited;state=got.State;
 }
 var near=host.CreateRugalOwnedStart(seat,-45*facing,45*facing,mirror,seed,pal);
 try{host.Step(near,new(0,seat==0?InputBits.LightPunch:InputBits.None,seat==1?InputBits.LightPunch:InputBits.None));throw new Exception("contact scope accepted");}
 catch(ArgumentException e){if(!e.Message.Contains("contact envelope"))throw;rejects++;}
}
Console.WriteLine($"normal {ticks} steps/restores, {starts} starts, {returns} returns, {hits} HitDefs, {voices} sounds, {reads} visits, {walks} walks, {rejects} rejects");
