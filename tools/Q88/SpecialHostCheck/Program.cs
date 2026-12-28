using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
static void Eq<T>(T a,T b,string label){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{label}: {a} != {b}");}
static float F(uint x)=>BitConverter.UInt32BitsToSingle(x);
var d=args.Select(File.ReadAllBytes).ToArray();
var opening=SourceRugalOpeningProgram.Parse(d[0],d[1],d[2],d[3],d[4]);
var p=SourceRugalOwnedSession.Parse(d[1],d[2],d[3],d[4],d[5],d[6],d[7],true,d[8],true,d[0]);
var stage=new StageDefinition(-500,500,0,40);var host=BattleSimulation.ForRugalOwned(p,stage);
int sessions=0,ticks=0,contacts=0,payments=0,walks=0,rejects=0,sourceTicks=0;
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(ArgumentException){rejects++;}}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(int pal in new[]{1,8})foreach(int wait in new[]{149,154})
{
 int facing=seat==0?1:-1,origin=seed==1?0:50;
 var intro=opening.StartSpecial(seat,false,pal,seed,origin);
 var state=host.CreateRugalSpecialOpeningStart(seat,seed,pal,wait,origin);
 Eq(state.Frame,0,"entry frame");
 for(int n=0;n<386;n++)
 {
  var cmd=n==385?"fwd":null;
  var expected=opening.Step(intro,n<wait?0:n<385?1:2,cmd,cmd);
  var raw=n==385?(seat==0?InputBits.Right:InputBits.Left):InputBits.None;
  var input=new FrameInput(n,seat==0?raw:InputBits.None,seat==1?raw:InputBits.None);
  var before=state.Fighter(seat).SourceRugalOwnedHost!;
  Eq(before.OpeningCursor,intro.Cursor,"stored opening cursor");
  Eq(before.OpeningSpecialPause,intro.SpecialPause,"stored special pause ledger");
  if(n is 0 or 60 or 120 or 378 or 385)
  {
   var bad=n==385?InputBits.None:InputBits.LightPunch;
   Reject(()=>host.Step(state,new(n,seat==0?bad:InputBits.None,seat==1?bad:InputBits.None)));
   Reject(()=>host.Step(state,new(n,seat==0?raw:InputBits.LightPunch,seat==1?raw:InputBits.LightPunch)));
   Reject(()=>p.StepOpeningHost(before with{OpeningCursor=before.OpeningCursor! with{AirTime=999}},raw));
   Reject(()=>p.StepOpeningHost(before with{Global=before.Global with{Random=before.Global.Random with{Seed=123}}},raw));
   Reject(()=>p.StepOpeningHost(before with{OpeningSpecialPause=before.OpeningSpecialPause! with{Remaining=999}},raw));
  }
  var wire=BattleCheckpoint.Write(state);
  BattleStepResult a;try{a=host.Step(state,input);}catch{Console.Error.WriteLine($"n={n} expected={JsonSerializer.Serialize(expected.After.Global.Command)}");throw;}
  var b=BattleSimulation.ForRugalOwned(p,stage).Step(BattleCheckpoint.Read(wire),input);
  Eq(JsonSerializer.Serialize(a.RugalOpeningSchedule),JsonSerializer.Serialize(expected),"actual opening receipt");
  Eq(JsonSerializer.Serialize(a.RugalOpeningSchedule),JsonSerializer.Serialize(b.RugalOpeningSchedule),"restored opening receipt");
  if(!BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))||!wire.SequenceEqual(BattleCheckpoint.Write(state)))throw new Exception("opening checkpoint");
  Eq(a.Events.Count,0,"opening no damage payments");
  Eq(a.State.Fighter(seat).SourceRugalOwnedHost!.OpeningSpecialPause,expected.After.SpecialPause,"special owner allowance");
  Eq(a.State.Frame,n+1,"continuous host frame");
  Eq(a.State.Fighter(seat).Health,1000,"opening life");
  Eq(a.State.Fighter(1-seat).Health,1200,"quiet peer life");
  Eq(JsonSerializer.Serialize(a.State.Fighter(seat).SourceRugalOwnedHost!.Global),JsonSerializer.Serialize(expected.After.Global),"authored source bank");
  intro=expected.After;state=a.State;sourceTicks++;
 }
 if(!BattleCheckpoint.Write(state).SequenceEqual(BattleCheckpoint.Write(host.CreateRugalOwnedFromSpecialOpening(seat,seed,pal,wait,origin))))throw new Exception("Q88 exact special handoff mismatch");
 var f=state.Fighter(seat).SourceRugalOwnedHost!;
 Eq(JsonSerializer.Serialize(f.Global),JsonSerializer.Serialize(intro.Global),"exact scheduler handoff");
 Eq(f.Motion.Time,intro.Cursor.Time,"standing clock");Eq(f.Motion.AirTime,intro.Cursor.AirTime,"AIR clock");
 Eq(f.PreviousState,192,"intro prior");Eq(state.Frame,386,"absolute frame");Eq(F(f.PeerX)-F(f.Motion.PositionX),200f*facing,"opening gap");
 Reject(()=>p.Step(f with{Global=f.Global with{Random=f.Global.Random with{Seed=123}}},InputBits.None));
 Reject(()=>p.Step(f with{OpeningHandoff=f.OpeningHandoff! with{WaitPhase1=wait==149?154:149}},InputBits.None));
 Reject(()=>p.Step(f with{Motion=f.Motion with{AirTime=7}},InputBits.None));
 int hp=1200,ap=0,rp=0,done=0,hitTick=-1,hitCount=0,local=0;
 while(done<2&&local<200)
 {
  f=state.Fighter(seat).SourceRugalOwnedHost!;
  float gap=(F(f.PeerX)-F(f.Motion.PositionX))*facing;
  bool free=f.Motion.State is 0 or 20;
  var raw=InputBits.None;
  if(local>0&&free&&done<2){
   if(gap>110)raw=seat==0?InputBits.Right:InputBits.Left;
   else if(f.Motion.State==0)raw=InputBits.LightPunch;
  }
  var i=new FrameInput(state.Frame,seat==0?raw:InputBits.None,seat==1?raw:InputBits.None);
  var wire=BattleCheckpoint.Write(state);var a=host.Step(state,i);var b=BattleSimulation.ForRugalOwned(p,stage).Step(BattleCheckpoint.Read(wire),i);
  Eq(JsonSerializer.Serialize(a.RugalOwnedSchedule),JsonSerializer.Serialize(b.RugalOwnedSchedule),"handoff restore receipt");
  if(!BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))||!wire.SequenceEqual(BattleCheckpoint.Write(state)))throw new Exception("checkpoint");
  var next=a.RugalOwnedSchedule!.After;
  Eq(next.Global.Command.Frame,state.Frame+1,"absolute step");
  Eq(next.Global.LastGameTime,origin+state.Frame,"GameTime");
  Eq(next.Global.IntBank[30],origin+385,"retained Ctrl stamp");
  Eq(next.Global.Command.Pool.NextInstanceId,4,"retired companion id not reused");
  Eq(next.Global.IntBank[27],intro.Global.IntBank[27],"opening bank");
  if(next.PendingContact is {} c&&c.Frame==state.Frame){hitCount++;contacts++;hitTick=state.Frame;}
  if(a.Events.Count!=0){Eq(a.Events.Count,1,"only payment");Eq(state.Frame,hitTick+1,"payment clock");hp-=next.PendingContact!.Hit.Damage;ap+=59;rp+=15;payments++;}
  Eq(a.State.Fighter(1-seat).Health,hp,"cumulative life");Eq(a.State.Fighter(seat).Power,ap,"cumulative power");Eq(a.State.Fighter(1-seat).Power,rp,"recipient power");
  if(next.Normal!.Completed>done){done++;Eq(next.Motion.State,0,"source return");}
  if(next.Motion.State==20)walks++;
  state=a.State;local++;ticks++;
 }
 Eq(done,2,"two complete attacks");Eq(hitCount,2,"two actual contacts");
 sessions++;
}
Console.WriteLine($"continuous special opening host {sessions} sessions {sourceTicks} live opening steps/restores {ticks} subsequent host steps/restores {contacts} contacts {payments} payments {walks} walk ticks {rejects} rejects");
