using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
static void Eq<T>(T a,T b,string label){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{label}: {a} != {b}");}
static uint B(float x)=>BitConverter.SingleToUInt32Bits(x);
var data=args.Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOwnedSession.Parse(data[0],data[1],data[2],data[3],data[4],data[5],data[6],true);
var stage=new StageDefinition(-500,500,0,40);
var host=BattleSimulation.ForRugalOwned(p,stage);
var receiver=SourceRugalContactProgram.Parse(data[5],data[6]);
int sessions=0,steps=0,contacts=0,payments=0,frozen=0,active=0,returns=0,visits=0,rejected=0;
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(ArgumentException){rejected++;}}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(float gap in new[]{90f,114.75f,115f})foreach(int pal in new[]{1,11})
{
 int facing=seat==0?1:-1;var s=host.CreateRugalOwnedStart(seat,-gap/2*facing,gap/2*facing,false,seed,pal,50);
 SourceRugalOwnedFrame? origin=null;SourceRugalReceiverFrame? expectedReceiver=null;long rng=seed;
 for(int n=0;n<29;n++)
 {
  var raw=n==0?InputBits.LightPunch:InputBits.None;var i=new FrameInput(n,seat==0?raw:InputBits.None,seat==1?raw:InputBits.None);
  var wire=BattleCheckpoint.Write(s);var a=host.Step(s,i);var b=BattleSimulation.ForRugalOwned(p,stage).Step(BattleCheckpoint.Read(wire),i);
  if(!BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))||!wire.SequenceEqual(BattleCheckpoint.Write(s)))throw new Exception("checkpoint drift");
  Eq(JsonSerializer.Serialize(a.RugalOwnedSchedule),JsonSerializer.Serialize(b.RugalOwnedSchedule),"receipt restore");
  var f=a.RugalOwnedSchedule!.After;
  steps++;
  if(n<7)
  {
   Eq(a.State.Fighter(1-seat).Health,1200,"pending unpaid");
   if(n==6){origin=f;expectedReceiver=receiver.Open(f);contacts++;Eq(f.PendingContact!.AttackerFreeze,10,"initial freeze");rng=f.Global.Random.Seed;}
  }
  else
  {
   var rx=f.Receiver!;
   expectedReceiver=receiver.StepReceiver(expectedReceiver!).After;
   Eq(JsonSerializer.Serialize(rx),JsonSerializer.Serialize(expectedReceiver),"actual host receiver body");
   Eq(a.State.Fighter(1-seat).PositionX,NewKOF.BattleCore.Numerics.SourceFloat32.Project(rx.PositionX),"receiver position projection");
   Eq(rx.Elapsed,n-6,"receiver phase");Eq(rx.AttackerFreeze,Math.Max(0,16-n),"attacker freeze");
   Eq(f.Motion,origin!.Motion with{Time=7+Math.Max(0,n-16),AirTime=7+Math.Max(0,n-16)},"pause then actual positive body");
   Eq(a.State.Fighter(seat).HitstopRemainingFrames,Math.Max(0,16-n),"freeze projection");
   Eq(a.State.Fighter(1-seat).Health,1200-origin.PendingContact!.Hit.Damage,"one damage");
   Eq(a.State.Fighter(seat).Power,59,"attacker power");Eq(a.State.Fighter(1-seat).Power,15,"receiver power");
   Eq(f.Global.FloatBank[20],B(.5f),"actual source target scale");
   if(n<=16)Eq(f.Global.IntBank[36],10,"actual peer hittime");
   Eq(f.Global.Hud.Single(x=>x.Id==4530).ScaleX,B(n==7?0:.059f),"native power HUD order");
   Eq(a.RugalOwnedSchedule.Global.Visited,472,"all gated negative controllers");
   if(n<=16)Eq(a.RugalOwnedSchedule.Global.Normal,null,"positive body paused");
   else {if(a.RugalOwnedSchedule.Global.Normal is not {Entered:false,Returned:false,Hit:null})throw new Exception("positive body recovery");active++;}
   for(int k=0;k<(n<=16?3:4);k++)rng=rng*16807%int.MaxValue;
   Eq(f.Global.Random.Seed,(int)rng,"frozen global RNG");
   Eq(a.Events.Count,n==7?1:0,"exactly one host hit event");
   if(n==7){Eq(a.Events[0].Type,BattleEventType.Hit,"payment event");payments++;}
   if(n<=16)frozen++;if(rx.Clock.Reaction.TerminalRequested){Eq(n,28,"receiver terminal");Eq(a.State.Fighter(1-seat).LogicState,FighterLogicState.Standing,"receiver release projection");returns++;}visits+=a.RugalOwnedSchedule.Global.Visited;
  }
  s=a.State;
 }
 Reject(()=>host.Step(s,FrameInput.Empty(s.Frame)));
 Reject(()=>p.Step(s.Fighter(seat).SourceRugalOwnedHost! with{Receiver=s.Fighter(seat).SourceRugalOwnedHost!.Receiver! with{Elapsed=0}},InputBits.None));
 Reject(()=>new BattleSimulation().Step(s,FrameInput.Empty(s.Frame)));
 sessions++;
}
Console.WriteLine($"freeze: {sessions} sessions, {steps} host steps/restores, {contacts} contacts, {payments} paid, {frozen} frozen ticks, {active} active continuation ticks, {returns} receiver returns, {visits} sites, {rejected} rejects");
