using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],farNormalSet:d[5],farGeometry:d[6],farPeer:d[7],farSettlement:true,farRecovery:true);
var stage=new StageDefinition(-500,500,0,40);
var host=BattleSimulation.ForRugalOwned(p,stage);
var oracle=SourceRugalFirstNormalContact.Parse(d[5],d[6],d[7]);
int cases=0,ticks=0,payments=0,returns=0,rejects=0,oldComparisons=0;
var oldLight=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],normal:d[8],contact:d[7],continueContact:true);
var lightHost=BattleSimulation.ForRugalOwned(oldLight,stage);
var frozenHost=BattleSimulation.ForRugalOwned(SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],farNormalSet:d[5],farGeometry:d[6],farPeer:d[7],farSettlement:true),stage);
void Check(bool b,string m){if(!b)throw new Exception(m);}
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(Exception e)when(e is ArgumentException or JsonException){rejects++;}}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})
foreach(var raw in new[]{InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick})
{
 int face=seat==0?1:-1;var state=host.CreateRugalOwnedStart(seat,-52*face,52*face,false,seed,3,80);
 BattleState? old=raw==InputBits.LightPunch?lightHost.CreateRugalOwnedStart(seat,-52*face,52*face,false,seed,3,80):null;
 void CompareOld(FrameInput input,BattleState current)
 {
  if(old==null)return;
  old=lightHost.Step(old,input).State;
  var o=old.Fighter(seat).SourceRugalOwnedHost!;var c=current.Fighter(seat).SourceRugalOwnedHost!;
  Check(JsonSerializer.Serialize(o.Global)==JsonSerializer.Serialize(c.Global)&&o.Motion==c.Motion&&o.PeerX==c.PeerX,"Q78 exact global and motion");
  Check(old.Fighter(1-seat).Health==current.Fighter(1-seat).Health&&old.Fighter(seat).Power==current.Fighter(seat).Power&&old.Fighter(1-seat).Power==current.Fighter(1-seat).Power,"Q78 payment match");
  if(o.Receiver!=null)
  {
   var rx=c.FarNormalSet!.Receiver!;
   Check(o.Receiver.Clock.Reaction==rx.Clock.Reaction&&o.Receiver.Clock.Shake==rx.Clock.Shake&&o.Receiver.Clock.Hit==rx.Clock.Hit&&o.Receiver.Clock.ActiveTicks==rx.Clock.ActiveTicks,"Q78 receiver clock");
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
 var contact=origin.FarNormalSet!.Pending??throw new Exception("actual hit");
 Reject(()=>frozenHost.Step(state,FrameInput.Empty(state.Frame)));
 var schema=JsonNode.Parse(BattleCheckpoint.Write(state))!;
 Check((string?)schema["RootSchema"]=="Q102/C/ActualRugalFarRecoveryHost","explicit recovery schema");
 schema["RootSchema"]="Q101/C/ActualRugalFarSettlementHost";Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(schema)));
 var observed=oracle.ObserveFirst(raw,104,face,seed,contact.Latch.Scale)!;
 var clock=oracle.OpenReceiver(observed);var expected=clock.Enter(false);
 uint x=origin.PeerX;
 int total=raw is InputBits.LightPunch or InputBits.LightKick?22:31;
 for(int n=1;n<=total;n++)
 {
  var step=clock.Step(expected,false);expected=step.After;
  float local=BitConverter.UInt32BitsToSingle(step.Reaction.LocalDisplacementX);
  x=BitConverter.SingleToUInt32Bits(BitConverter.UInt32BitsToSingle(x)+local*(-face));
  var input=FrameInput.Empty(state.Frame);var wire=BattleCheckpoint.Write(state);
  var a=host.Step(state,input);var b=host.Step(BattleCheckpoint.Read(wire),input);
  Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&wire.SequenceEqual(BattleCheckpoint.Write(state))&&a.Events.SequenceEqual(b.Events),"recovery restore");
  var f=a.State.Fighter(seat).SourceRugalOwnedHost!;
  var rx=f.FarNormalSet!.Receiver??throw new Exception("recovery receiver");
  Check(rx.Elapsed==n&&rx.Clock.Reaction==expected.Reaction&&rx.Clock.Shake==expected.Shake&&rx.Clock.Hit==expected.Hit&&rx.Clock.ActiveTicks==expected.ActiveTicks,"exact receiver clock");
  Check(f.PeerX==x&&rx.PositionX==x,"actual binary32 receiver displacement");
  Check(f.Motion.Time==origin.Motion.Time+Math.Max(0,n-10)&&f.Motion.AirTime==f.Motion.Time,"source body resume and clock");
  Check(a.State.Fighter(1-seat).Health==1200-contact.Latch.Hit.Damage&&a.State.Fighter(seat).Power==contact.Latch.Hit.HitPower&&a.State.Fighter(1-seat).Power==15,"one payment");
  Check(a.Events.Count==(n==1?1:0),"only one payment event");
  if(n==1)payments++;
  if(n==11)Reject(()=>p.Step(f with{FarNormalSet=f.FarNormalSet with{Receiver=rx with{MovedX=123}}},InputBits.None));
  if(n==total){Check(rx.Clock.Reaction.TerminalRequested&&rx.Clock.Reaction.Control,"receiver return request");returns++;}
  ticks++;state=a.State;CompareOld(input,state);
 }
 Reject(()=>host.Step(state,FrameInput.Empty(state.Frame)));cases++;
}
Console.WriteLine($"far recovery {cases} cases {ticks} steps/restores {payments} payments {returns} true receiver return requests {rejects} rejects {oldComparisons} old Q78 exact comparison ticks");
