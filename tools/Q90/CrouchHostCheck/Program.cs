using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
static void Eq<T>(T a,T b,string label){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{label}: {a} != {b}");}
static float F(uint n)=>BitConverter.UInt32BitsToSingle(n);
var d=args.Select(File.ReadAllBytes).ToArray();
var crouch=SourceOwnedCrouchProgram.Parse(d[9],d[4]);
var p=SourceRugalOwnedSession.Parse(d[1],d[2],d[3],d[4],d[5],d[6],d[7],true,d[8],true,d[0],d[9]);
var legacyProgram=SourceRugalOwnedSession.Parse(d[1],d[2],d[3],d[4],d[5],d[6],d[7],true,d[8],true,d[0]);
var stage=new StageDefinition(-500,500,0,40);var host=BattleSimulation.ForRugalOwned(p,stage);
int sessions=0,steps=0,openingSteps=0,crouchSteps=0,starts=0,returns=0,contacts=0,payments=0,visits=0,rejects=0;
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(Exception e)when(e is ArgumentException or JsonException){rejects++;}}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(bool special in new[]{false,true})foreach(int waitIndex in new[]{0,1})
{
 int face=seat==0?1:-1,pal=special?1:3,wait=special?149+5*waitIndex:29+5*waitIndex,origin=seed==1?0:50,stamp=origin+(special?385:133);
 var state=special?host.CreateRugalOwnedFromSpecialOpening(seat,seed,pal,wait,origin):host.CreateRugalOwnedFromOpening(seat,seed,pal,wait,origin);
 var configuredWire=BattleCheckpoint.Write(state);
 var oldHost=BattleSimulation.ForRugalOwned(legacyProgram,stage);
 var oldState=special?oldHost.CreateRugalOwnedFromSpecialOpening(seat,seed,pal,wait,origin):oldHost.CreateRugalOwnedFromOpening(seat,seed,pal,wait,origin);
 Reject(()=>oldHost.Step(state,FrameInput.Empty(state.Frame)));Reject(()=>host.Step(oldState,FrameInput.Empty(oldState.Frame)));
 var badSchema=JsonNode.Parse(configuredWire)!;Eq((string?)badSchema["RootSchema"],"Q90/C/ActualRugalCrouchSession","new schema");
 badSchema["RootSchema"]=special?"Q88/C/ActualRugalSpecialOpeningHandoff":"Q83/C/ActualRugalOpeningHandoff";
 Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(badSchema)));
 if(waitIndex==0&&seed==1)
 {
  var active=special?host.CreateRugalSpecialOpeningStart(seat,seed,pal,wait,origin):host.CreateRugalOpeningStart(seat,seed,pal,wait,origin);
  int end=special?386:134;
  for(int t=0;t<end;t++)
  {
   var raw=t==end-1?(seat==0?InputBits.Right:InputBits.Left):InputBits.None;
   var input=new FrameInput(t,seat==0?raw:0,seat==1?raw:0);
   var wire=BattleCheckpoint.Write(active);var a=host.Step(active,input);var b=host.Step(BattleCheckpoint.Read(wire),input);
   if(!BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State)))throw new Exception("configured opening restore");
   Eq(a.RugalOpeningSchedule!.After.Global.Command.Frame,t+1,"configured opening receipt");
   active=a.State;openingSteps++;
  }
  if(!BattleCheckpoint.Write(active).SequenceEqual(configuredWire))throw new Exception("configured handoff differs");
  state=active;
 }
 var start=state.Fighter(seat).SourceRugalOwnedHost!;
 Eq(start.Motion.Var30,stamp,"opening stamp");
 var local=crouch.BeginFromStanding(start.Motion);
 var initialBank=JsonSerializer.Serialize(start.Global.Command.Pool.Instances);
 void Tick(InputBits raw,Action<BattleStepResult> check)
 {
  var input=new FrameInput(state.Frame,seat==0?raw:0,seat==1?raw:0);var wire=BattleCheckpoint.Write(state);
  var a=host.Step(state,input);var b=BattleSimulation.ForRugalOwned(p,stage).Step(BattleCheckpoint.Read(wire),input);
  if(!BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))||!wire.SequenceEqual(BattleCheckpoint.Write(state)))throw new Exception("state restore");
  Eq(JsonSerializer.Serialize(a.RugalOwnedSchedule),JsonSerializer.Serialize(b.RugalOwnedSchedule),"schedule restore");
  Eq(a.State.Frame,state.Frame+1,"continuous frame");Eq(a.RugalOwnedSchedule!.After.Global.IntBank[30],stamp,"retained stamp");
  Eq(JsonSerializer.Serialize(a.RugalOwnedSchedule.After.Global.Command.Pool.Instances),initialBank,"retained helper identity");
  check(a);state=a.State;steps++;
 }
 for(int cycle=0;cycle<2;cycle++)
 {
  local=crouch.BeginFromStanding(state.Fighter(seat).SourceRugalOwnedHost!.Motion);
  int hold=cycle==0?1:12;
  for(int t=0;;t++)
  {
   var raw=t<hold?InputBits.Down:InputBits.None;
   var before=local;
   var expected=crouch.Step(local,raw);
   Tick(raw,a=>{
    var step=a.RugalOwnedSchedule!;
    var receipt=step.Crouch??throw new Exception("missing crouch receipt");
    Eq(receipt.Prepared.Posture,before.Posture,"negative pre-header posture");
    int newState=raw==InputBits.Down&&before.Posture=="S"?10:raw==InputBits.None&&before.Posture=="C"?12:before.Motion.State;
    Eq(receipt.Prepared.State,newState,"negative prepared StateNo");Eq(receipt.Prepared.Time,newState==before.Motion.State?before.Motion.Time:0,"negative time");Eq(receipt.Prepared.PreviousState,newState==before.Motion.State?before.PreviousState:before.Motion.State,"negative previous state");
    Eq(receipt.Body.After.Motion,expected.After.Motion,"positive source state/clock");
    Eq(step.After.Motion,expected.After.Motion,"committed source motion");
    Eq(a.State.Fighter(seat).LogicState,expected.After.Posture=="C"?FighterLogicState.Crouching:FighterLogicState.Standing,"carrier posture");
    Eq(step.After.PreviousState,expected.After.PreviousState,"previous source state");
    Eq(a.State.Fighter(1-seat).Health,1200,"no damage in crouch");
    Eq(step.Global.Visited,472,"all negatives");visits+=step.Global.Visited;
    Eq(step.After.Global.Random.Draws,state.SourceRandom!.Value.Draws+3,"global RNG");
    if(t==0){starts++;Eq(receipt.Prepared.Posture,"S","state10 before header");}
    if(raw==InputBits.None&&before.Posture=="C"){Eq(receipt.Prepared.Posture,"C","state12 before header");}
    if(t==0){var bad=step.After;Reject(()=>p.Step(bad,InputBits.LightPunch));Reject(()=>p.Step(bad with{CrouchCursor=bad.CrouchCursor! with{Posture="S"}},InputBits.None));}
   });
   local=expected.After;crouchSteps++;
   if(t>=hold&&local.Motion.State==0){returns++;break;}
  }
 }
 int done=0,hitCount=0,hp=1200,ap=0,rp=0,last=-1;
 for(int t=0;t<150&&done<2;t++)
 {
  var f=state.Fighter(seat).SourceRugalOwnedHost!;float gap=(F(f.PeerX)-F(f.Motion.PositionX))*face;
  var raw=InputBits.None;
  if(f.Motion.State is 0 or 20&&done<2)
    if(gap>110)raw=face==1?InputBits.Right:InputBits.Left;
    else if(f.Motion.State==0)raw=InputBits.LightPunch;
  Tick(raw,a=>{
   var next=a.RugalOwnedSchedule!.After;
   if(next.PendingContact is {} c&&c.Frame==state.Frame){hitCount++;contacts++;last=state.Frame;}
   if(a.Events.Count>0){Eq(a.Events.Count,1,"payment only");Eq(state.Frame,last+1,"payment tick");hp-=next.PendingContact!.Hit.Damage;ap+=59;rp+=15;payments++;}
   Eq(a.State.Fighter(1-seat).Health,hp,"actual life");Eq(a.State.Fighter(seat).Power,ap,"actual power");Eq(a.State.Fighter(1-seat).Power,rp,"peer power");
   if(next.Normal!.Completed>done){done++;Eq(next.Motion.State,0,"real attack return");}
  });
 }
 Eq(done,2,"two complete hits");Eq(hitCount,2,"two contacts");sessions++;
}
Console.WriteLine($"crouch host {sessions} sessions {steps} actual host steps/restores + {openingSteps} configured live opening steps/restores {crouchSteps} crouch steps {starts} starts {returns} returns {visits} negative sites {contacts} contacts {payments} payments {rejects} rejects");
