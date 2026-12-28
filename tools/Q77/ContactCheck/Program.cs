using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
static void Eq<T>(T a,T b,string key){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{key}: {a} != {b}");}
static uint B(float x)=>BitConverter.SingleToUInt32Bits(x);

var data=args.Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOwnedSession.Parse(data[0],data[1],data[2],data[3],data[4],data[5],data[6]);
var receiver=SourceRugalContactProgram.Parse(data[5],data[6]);
var stage=new StageDefinition(-500,500,0,40);
var host=BattleSimulation.ForRugalOwned(p,stage);
int sessions=0,steps=0,contacts=0,misses=0,rxTicks=0,paid=0,returns=0,rejects=0;
void Reject(Action act){try{act();throw new Exception("invalid accepted");}catch(ArgumentException){rejects++;}}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(float gap in new[]{90f,114.75f,115f,115.25f,116f,200f})
{
 int facing=seat==0?1:-1;float ax=-gap/2*facing,px=gap/2*facing;
 var state=host.CreateRugalOwnedStart(seat,ax,px,false,seed,1,50);
 SourceRugalOwnedFrame? pending=null;
 for(int n=0;n<30;n++)
 {
  var raw=n==0?InputBits.LightPunch:InputBits.None;
  var i=new FrameInput(n,seat==0?raw:InputBits.None,seat==1?raw:InputBits.None);
  var prior=BattleCheckpoint.Write(state);
  var a=host.Step(state,i);
  var b=BattleSimulation.ForRugalOwned(p,stage).Step(BattleCheckpoint.Read(prior),i);
  if(!BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))||!prior.SequenceEqual(BattleCheckpoint.Write(state)))throw new Exception("state checkpoint");
  Eq(JsonSerializer.Serialize(a.RugalOwnedSchedule),JsonSerializer.Serialize(b.RugalOwnedSchedule),"receipt");
  steps++;state=a.State;
  var af=a.RugalOwnedSchedule!.After;
  Eq(state.Fighter(1-seat).Health,1200,"no early payment");
  if(af.PendingContact!=null)
  {
   if(gap>115)throw new Exception("false contact");
   Eq(n,6,"source activation contact");Eq(af.Motion.AirTime,7,"AIR cursor");
   var c=af.PendingContact;
   Eq(c.AttackElement,4,"attack element");Eq(c.ReceiverElement,1,"receiver element");Eq(c.HurtBox,1,"standing torso");
   Eq(c.OverlapX,B(115-gap),"true edge overlap");Eq(c.OverlapY,B(31f),"height overlap");
   Eq(state.Fighter(seat).HitstopRemainingFrames,10,"actual attacker freeze projection");
   Eq(c.InitialClock.Reaction.State,5000,"first pending state");Eq(c.InitialClock.Shake,11,"hit pause");Eq(c.InitialClock.Hit,10,"native hittime");
   pending=af;contacts++;break;
  }
 }
 if(gap<=115)
 {
  if(pending==null)throw new Exception("missing contact");
  var f=receiver.Open(pending);Eq(f.Life,1200,"unpaid");
  Reject(()=>host.Step(state,FrameInput.Empty(state.Frame)));
  Reject(()=>receiver.Open(pending with{PendingContact=pending.PendingContact! with{OverlapX=B(999)}}));
  var h=pending.PendingContact!.Hit with{Damage=pending.PendingContact.Hit.Damage==80?79:80};
  Reject(()=>receiver.Open(pending with{Normal=pending.Normal! with{ActiveHit=h},PendingContact=pending.PendingContact with{Hit=h}}));
  Reject(()=>receiver.StepReceiver(f with{Contact=f.Contact with{Hit=h}}));
  float x=px,velocity=0;
  bool transferred=false;int terminal=0;
  for(int n=0;n<90;n++)
  {
   var a=receiver.StepReceiver(f);
   var b=receiver.StepReceiver(JsonSerializer.Deserialize<SourceRugalReceiverFrame>(JsonSerializer.Serialize(f))!);
   Eq(JsonSerializer.Serialize(a),JsonSerializer.Serialize(b),"receiver deterministic restore");
   Eq(a.After.Life,1200-pending.PendingContact!.Hit.Damage,"once-only damage");Eq(a.After.AttackerPower,59,"once-only get power");Eq(a.After.ReceiverPower,15,"once-only give power");
   Eq(a.After.AttackerFreeze,Math.Max(0,10-(n+1)),"attacker freeze");
   if(!f.Paid)paid++;
   if(a.Reaction.KnockbackState!=null)
   {
     Eq(n,11,"native shaking length");Eq(a.Reaction.KnockbackState,5001,"actual receiver transfer");
     transferred=true;velocity=5f/.85f*facing;
   }
   if(transferred&&a.Reaction.ReturnState==null)
   {
     if(n-11>=9)velocity*=.6f;x+=velocity;velocity*=.85f;if(MathF.Abs(velocity)<1)velocity=0;
     Eq(a.After.PositionX,B(x),"receiver displacement");
   }
   else if(!transferred)Eq(a.After.PositionX,B(px),"no shaking displacement");
   rxTicks++;f=a.After;
   if(a.Reaction.ReturnState!=null){Eq(a.Reaction.ReturnState,0,"public body return");terminal=n+1;returns++;break;}
  }
  if(!transferred||terminal==0)throw new Exception("incomplete receiver");
  Reject(()=>receiver.StepReceiver(f));
 }
 else
 {
  if(pending!=null)throw new Exception("false contact");
  Eq(state.Fighter(seat).SourceRugalOwnedHost!.Motion.State,0,"whiff recovers");misses++;
 }
 sessions++;
}
Console.WriteLine($"contact {sessions} sessions {steps} host steps/restores {contacts} contacts {misses} misses {rxTicks} receiver steps/restores {paid} payments {returns} returns {rejects} rejects");
