using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],farNormalSet:d[5],farGeometry:d[6],farPeer:d[7],farSettlement:true);
var old=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],farNormalSet:d[5],farGeometry:d[6],farPeer:d[7]);
var stage=new StageDefinition(-500,500,0,40);
var host=BattleSimulation.ForRugalOwned(p,stage);
var legacy=BattleSimulation.ForRugalOwned(old,stage);
int cases=0,ticks=0,payments=0,rejects=0,oldComparisons=0;
var oldLight=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],normal:d[8],contact:d[7],continueContact:true);
var lightHost=BattleSimulation.ForRugalOwned(oldLight,stage);
void Check(bool b,string m){if(!b)throw new Exception(m);}
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(Exception e)when(e is ArgumentException or JsonException){rejects++;}}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})
foreach(var raw in new[]{InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick})
{
 int face=seat==0?1:-1;var state=host.CreateRugalOwnedStart(seat,-52*face,52*face,false,seed,3,80);
 BattleState? oldState=raw==InputBits.LightPunch?lightHost.CreateRugalOwnedStart(seat,-52*face,52*face,false,seed,3,80):null;
 void CompareOld(FrameInput input,BattleState current)
 {
  if(oldState==null)return;
  oldState=lightHost.Step(oldState,input).State;
  var o=oldState.Fighter(seat).SourceRugalOwnedHost!;var c=current.Fighter(seat).SourceRugalOwnedHost!;
  Check(JsonSerializer.Serialize(o.Global)==JsonSerializer.Serialize(c.Global)&&o.Motion==c.Motion&&o.PeerX==c.PeerX,"Q78 exact global and motion");
  Check(oldState.Fighter(1-seat).Health==current.Fighter(1-seat).Health&&oldState.Fighter(seat).Power==current.Fighter(seat).Power&&oldState.Fighter(1-seat).Power==current.Fighter(1-seat).Power,"Q78 payment match");
  if(o.Receiver!=null)
  {
   var rx=c.FarNormalSet!.Receiver!;
   Check(o.Receiver.Clock.Reaction==rx.Clock.Reaction&&o.Receiver.Clock.Shake==rx.Clock.Shake&&o.Receiver.Clock.Hit==rx.Clock.Hit&&o.Receiver.Clock.ActiveTicks==rx.Clock.ActiveTicks,"Q78 actual reaction clock");
  }
  oldComparisons++;
 }
 for(int n=0;n<30;n++){var input=FrameInput.Empty(state.Frame);state=host.Step(state,input).State;CompareOld(input,state);}
 for(int n=0;n<60;n++)
 {
  var bits=n==0?raw:InputBits.None;
  var input=new FrameInput(state.Frame,seat==0?bits:0,seat==1?bits:0);state=host.Step(state,input).State;CompareOld(input,state);
  if(state.Fighter(seat).SourceRugalOwnedHost!.FarNormalSet!.Pending!=null)break;
 }
 var origin=state.Fighter(seat).SourceRugalOwnedHost!;
 var contact=origin.FarNormalSet!.Pending??throw new Exception("expected actual hit");
 Reject(()=>legacy.Step(state,FrameInput.Empty(state.Frame)));
 var schema=JsonNode.Parse(BattleCheckpoint.Write(state))!;
 Check((string?)schema["RootSchema"]=="Q101/C/ActualRugalFarSettlementHost","explicit settlement marker");
 schema["RootSchema"]="Q100/C/ActualRugalFarContactHost";Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(schema)));
 
 for(int n=1;n<=10;n++)
 {
  var input=FrameInput.Empty(state.Frame);
  var wire=BattleCheckpoint.Write(state);var a=host.Step(state,input);var b=host.Step(BattleCheckpoint.Read(wire),input);
  Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&wire.SequenceEqual(BattleCheckpoint.Write(state))&&a.Events.SequenceEqual(b.Events),"freeze restore");
  var f=a.State.Fighter(seat).SourceRugalOwnedHost!;
  var receiver=f.FarNormalSet!.Receiver??throw new Exception("receiver missing");
  Check(f.Motion.State==origin.Motion.State&&f.Motion.Time==origin.Motion.Time&&f.Motion.AirTime==origin.Motion.AirTime&&f.Motion.PositionX==origin.Motion.PositionX,"attacker freeze");
  Check(receiver.Elapsed==n&&receiver.Clock.ActiveTicks==n&&receiver.Clock.Shake==contact.InitialClock.Shake-n&&receiver.Clock.Hit==contact.InitialClock.Hit,"actual receiver clock");
  Check(a.State.Fighter(1-seat).Health==1200-contact.Latch.Hit.Damage&&a.State.Fighter(seat).Power==contact.Latch.Hit.HitPower&&a.State.Fighter(1-seat).Power==15,"payment exactly once");
  Check(a.State.Fighter(seat).HitstopRemainingFrames==10-n,"attacker freeze projection");
  Check(a.Events.Count==(n==1?1:0),"one payment event");
  if(n==1)
  {
   payments++;
   Reject(()=>p.Step(f with{FarNormalSet=f.FarNormalSet with{Receiver=receiver with{Life=999}}},InputBits.None));
   Reject(()=>p.Step(f with{FarNormalSet=f.FarNormalSet with{Receiver=receiver with{Origin=receiver.Origin with{Palette=4}}}},InputBits.None));
  }
  ticks++;state=a.State;CompareOld(input,state);
 }
 Reject(()=>host.Step(state,FrameInput.Empty(state.Frame)));cases++;
}
Console.WriteLine($"far contact payment {cases} cases {ticks} freeze steps/restores {payments} once-only payments {rejects} rejects {oldComparisons} Q78 source-equivalence ticks");
