using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
static void Eq<T>(T a,T b,string key){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{key}: {a} != {b}");}
static uint B(float x)=>BitConverter.SingleToUInt32Bits(x);
static float F(uint x)=>BitConverter.UInt32BitsToSingle(x);
var data=args.Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOwnedSession.Parse(data[0],data[1],data[2],data[3],data[4],data[5],data[6],true,data[7]);
var stage=new StageDefinition(-500,500,0,40);
var host=BattleSimulation.ForRugalOwned(p,stage);
int sessions=0,ticks=0,contacts=0,payments=0,returns=0,peerReturns=0,walks=0,rejects=0;
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(ArgumentException){rejects++;}}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(float gap in new[]{90f,114.75f,115f})foreach(int pal in new[]{1,11})
{
 int facing=seat==0?1:-1;var s=host.CreateRugalOwnedStart(seat,-gap/2*facing,gap/2*facing,false,seed,pal,50);
 SourceRugalOwnedFrame? origin=null;long rng=seed;float x=F(s.Fighter(seat).SourceRugalOwnedHost!.Motion.PositionX),vel=0;
 for(int n=0;n<66;n++)
 {
  var raw=n==0?InputBits.LightPunch:n is >=33 and <=41?(seat==0?InputBits.Right:InputBits.Left):n is >=48 and <=56?(seat==0?InputBits.Left:InputBits.Right):InputBits.None;
  var i=new FrameInput(n,seat==0?raw:InputBits.None,seat==1?raw:InputBits.None);
  var wire=BattleCheckpoint.Write(s);var a=host.Step(s,i);var b=BattleSimulation.ForRugalOwned(p,stage).Step(BattleCheckpoint.Read(wire),i);
  if(!BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))||!wire.SequenceEqual(BattleCheckpoint.Write(s)))throw new Exception("checkpoint");
  Eq(JsonSerializer.Serialize(a.RugalOwnedSchedule),JsonSerializer.Serialize(b.RugalOwnedSchedule),"source receipt");
  var f=a.RugalOwnedSchedule!.After;
  if(n==6){origin=f;contacts++;rng=f.Global.Random.Seed;}
  if(n>=7)
  {
   for(int k=0;k<(n is >=17 and <=30?4:3);k++)rng=rng*16807%int.MaxValue;
   Eq(f.Global.Random.Seed,(int)rng,"post hit source RNG");
   Eq(a.State.Fighter(1-seat).Health,1200-origin!.PendingContact!.Hit.Damage,"persistent life");
   Eq(a.State.Fighter(seat).Power,59,"persistent attacker power");Eq(a.State.Fighter(1-seat).Power,15,"persistent receiver power");
   Eq(a.Events.Count,n==7?1:0,"once-only payment");if(n==7)payments++;
  }
  if(n==28){Eq(f.Receiver!.Clock.Reaction.TerminalRequested,true,"receiver actual return");Eq(f.PeerIdle!.Value.Time,1,"same tick actual State 0");peerReturns++;}
  if(n>=28){Eq(f.PeerIdle!.Value.Time,n-27,"receiver actual idle clock");Eq(f.PeerIdle.Value.Animation,0,"receiver idle animation");}
  if(n>=29){Eq(f.Global.FloatBank[20],B(1),"target released source reset");Eq(f.Global.IntBank[36],-1,"receiver hit clock released");}
  if(n==30){Eq(f.Motion.State,0,"attacker source final transition");Eq(f.Motion.Time,1,"same tick positive body");Eq(f.Motion.Animation,0,"attacker idle AIR");Eq(f.Normal!.Completed,1,"one complete move");returns++;}
  if(n>=31)
  {
   int d=raw==InputBits.None?0:(raw==InputBits.Right?1:-1)*facing;
   if(d!=0){vel=2.4140625f*d;walks++;}
   else if(MathF.Abs(vel)<2||f.Motion.Time==5)vel=0;
   x+=vel*facing;vel*=.85f;if(MathF.Abs(vel)<1)vel=0;
   Eq(f.Motion.PositionX,B(x),"actual post-return motion");
   Eq(f.Motion.VelocityX,B(vel),"actual post-return friction");
  }
  ticks++;s=a.State;
 }
 Reject(()=>host.Step(s,new(s.Frame,seat==0?InputBits.LightPunch:InputBits.None,seat==1?InputBits.LightPunch:InputBits.None)));
 var f2=s.Fighter(seat).SourceRugalOwnedHost!;
 Reject(()=>p.Step(f2 with{PeerIdle=f2.PeerIdle!.Value with{Time=0}},InputBits.None));
 sessions++;
}
Console.WriteLine($"return: {sessions} sessions, {ticks} host steps/restores, {contacts} contacts, {payments} payments, {peerReturns} peer returns, {returns} root returns, {walks} walks, {rejects} rejects");
