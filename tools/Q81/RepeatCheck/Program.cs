using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
static void Eq<T>(T a,T b,string label){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{label}: {a} != {b}");}
static uint B(float x)=>BitConverter.SingleToUInt32Bits(x);
var data=args.Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOwnedSession.Parse(data[0],data[1],data[2],data[3],data[4],data[5],data[6],true,data[7],true);
var stage=new StageDefinition(-500,500,0,40);var host=BattleSimulation.ForRugalOwned(p,stage);
int sessions=0,ticks=0,contacts=0,payments=0,returns=0,walks=0,rejected=0;
void Reject(Action act){try{act();throw new Exception("invalid accepted");}catch(ArgumentException){rejected++;}}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(float gap in new[]{90f,114.75f,115f})foreach(int pal in new[]{1,11})
{
 int facing=seat==0?1:-1;var state=host.CreateRugalOwnedStart(seat,-gap/2*facing,gap/2*facing,false,seed,pal,50);
 int hp=1200,ap=0,rp=0,contactCount=0,paidCount=0,returnedCount=0;int lastContact=-1;long rng=seed;
 for(int n=0;n<100;n++)
 {
  int walkEnd=gap==90?37:48;
  var raw=n is 0 or 58?InputBits.LightPunch:n>=33&&n<walkEnd?(seat==0?InputBits.Right:InputBits.Left):InputBits.None;
  var i=new FrameInput(n,seat==0?raw:InputBits.None,seat==1?raw:InputBits.None);
  var wire=BattleCheckpoint.Write(state);var a=host.Step(state,i);var b=BattleSimulation.ForRugalOwned(p,stage).Step(BattleCheckpoint.Read(wire),i);
  if(!BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))||!wire.SequenceEqual(BattleCheckpoint.Write(state)))throw new Exception("checkpoint");
  Eq(JsonSerializer.Serialize(a.RugalOwnedSchedule),JsonSerializer.Serialize(b.RugalOwnedSchedule),"receipt");
  var f=a.RugalOwnedSchedule!.After;
  if(f.PendingContact is {} c&&c.Frame==n)
  {
   contactCount++;contacts++;lastContact=n;Eq(n,contactCount==1?6:64,"actual source second contact");
   if(contactCount==2){Eq(f.PriorReceiver!.Life,hp,"prior original payment");Eq(c.ReceiverElement,Enumerable.Range(0,15).First(k=>f.PeerIdle!.Value.AirTime-1<new[]{10,20,31,44,57,68,78,94,104,114,124,134,144,154,164}[k])+1,"actual restarted peer AIR");}
  }
  if(a.Events.Count!=0)
  {
   Eq(a.Events.Count,1,"one payment event");Eq(n,lastContact+1,"payment tick");
   hp-=f.PendingContact!.Hit.Damage;ap+=59;rp+=15;paidCount++;payments++;
  }
  Eq(a.State.Fighter(1-seat).Health,hp,"cumulative life");Eq(a.State.Fighter(seat).Power,ap,"cumulative attacker power");Eq(a.State.Fighter(1-seat).Power,rp,"cumulative receiver power");
  if(n is 30 or 88){Eq(f.Motion.State,0,"actual attack return");Eq(f.Normal!.Completed,++returnedCount,"completed");returns++;}
  if(f.Motion.State==20)walks++;
  if(n>=31&&n<58)Eq(f.Global.FloatBank[20],B(1),"target released");
  if(n==58){Eq(f.Global.FloatBank[20],B(1),"second unscaled start");Eq(f.Global.Hud.Single(x=>x.Id==4530).ScaleX,B(.059f),"first power carried");}
  if(n==66)Eq(f.Global.Hud.Single(x=>x.Id==4530).ScaleX,B(.118f),"second power committed");
  if(n==65)Eq(f.Global.FloatBank[20],B(.5f),"second target scale");
  int draws=3+(n is >=0 and <=6 or >=17 and <=30 or >=58 and <=64 or >=75 and <=88?1:0)+(n is 6 or 64?1:0);
  for(int k=0;k<draws;k++)rng=rng*16807%int.MaxValue;
  Eq(f.Global.Random.Seed,(int)rng,"source RNG");
  ticks++;state=a.State;
 }
 Eq(contactCount,2,"two contacts");Eq(paidCount,2,"two payments");Eq(returnedCount,2,"two returns");
 Reject(()=>host.Step(state,new(state.Frame,seat==0?InputBits.LightPunch:InputBits.None,seat==1?InputBits.LightPunch:InputBits.None)));
 var terminal=state.Fighter(seat).SourceRugalOwnedHost!;
 Reject(()=>p.Step(terminal with{PriorReceiver=terminal.PriorReceiver! with{Life=1200}},InputBits.None));
 Reject(()=>p.Step(terminal with{Receiver=terminal.Receiver! with{AttackerPower=59}},InputBits.None));
 Reject(()=>p.Step(terminal with{RepeatContact=false},InputBits.None));
 sessions++;
}
Console.WriteLine($"repeat: {sessions} sessions, {ticks} host steps/restores, {contacts} contacts, {payments} payments, {returns} returns, {walks} walk ticks, {rejected} rejects");
