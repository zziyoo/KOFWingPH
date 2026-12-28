using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],farNormalSet:d[5],farGeometry:d[6],farPeer:d[7],farSettlement:true,farRecovery:true,farIdlePeer:d[9]);
var stage=new StageDefinition(-500,500,0,40);
var oracle=SourceRugalFirstNormalContact.Parse(d[5],d[6],d[7]);
var host=BattleSimulation.ForRugalOwned(p,stage);
var oldLight=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],normal:d[8],contact:d[7],continueContact:true,peerIdle:d[9]);
var lightHost=BattleSimulation.ForRugalOwned(oldLight,stage);
var stopHost=BattleSimulation.ForRugalOwned(SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],farNormalSet:d[5],farGeometry:d[6],farPeer:d[7],farSettlement:true,farRecovery:true),stage);
int cases=0,ticks=0,payments=0,returns=0,peerReturns=0,rejects=0,oldComparisons=0,skippedWhiffs=0;
void Check(bool b,string m){if(!b)throw new Exception(m);}
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(Exception e)when(e is ArgumentException or JsonException){rejects++;}}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})
foreach(var raw in new[]{InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick})
foreach(float gap in new[]{104f,110f,115f,116f,125f,140f,180f,220f,280f})
{
 int face=seat==0?1:-1;
 if(oracle.ObserveFirst(raw,gap,face,seed,100)==null){skippedWhiffs++;continue;}
 float left=MathF.Floor(gap/2);
 var state=host.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80);
 BattleState? old=raw==InputBits.LightPunch?lightHost.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80):null;
 void CompareOld(FrameInput input,BattleState current)
 {
  if(old==null)return;
  old=lightHost.Step(old,input).State;
  var o=old.Fighter(seat).SourceRugalOwnedHost!;var c=current.Fighter(seat).SourceRugalOwnedHost!;
  Check(JsonSerializer.Serialize(o.Global)==JsonSerializer.Serialize(c.Global)&&o.Motion==c.Motion&&o.PeerX==c.PeerX,"Q79 exact global and motion");
  Check(old.Fighter(1-seat).Health==current.Fighter(1-seat).Health&&old.Fighter(seat).Power==current.Fighter(seat).Power&&old.Fighter(1-seat).Power==current.Fighter(1-seat).Power,"Q79 payment match");
  Check(o.PeerIdle==c.FarNormalSet!.Idle,"Q79 exact peer idle clock");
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
 Reject(()=>stopHost.Step(state,FrameInput.Empty(state.Frame)));
 var schema=JsonNode.Parse(BattleCheckpoint.Write(state))!;Check((string?)schema["RootSchema"]=="Q103/C/ActualRugalFarReturnHost","explicit return schema");
 schema["RootSchema"]="Q102/C/ActualRugalFarRecoveryHost";Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(schema)));
 int duration=raw switch{InputBits.LightPunch=>20,InputBits.HeavyPunch=>52,InputBits.LightKick=>25,_=>46};
 int receiverEnd=raw is InputBits.LightPunch or InputBits.LightKick?22:31;
 int actorEnd=10+duration-contact.ContactTime;
 for(int n=1;n<=actorEnd+12;n++)
 {
  var input=FrameInput.Empty(state.Frame);var wire=BattleCheckpoint.Write(state);
  var a=host.Step(state,input);var b=host.Step(BattleCheckpoint.Read(wire),input);
  Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&wire.SequenceEqual(BattleCheckpoint.Write(state))&&a.Events.SequenceEqual(b.Events),"return restore");
  var f=a.State.Fighter(seat).SourceRugalOwnedHost!;
  Check((f.FarNormalSet!.Idle!=null)==(n>=receiverEnd),"peer state0 entry");
  if(n>=receiverEnd)
  {
   var idle=f.FarNormalSet.Idle!.Value;
   Check(idle.Time==n-receiverEnd+1&&idle.Animation==0&&idle.PositionX==f.PeerX,"actual peer state0 body and clock");
   if(n==receiverEnd)peerReturns++;
  }
  if(n<actorEnd)Check(f.Motion.State==contact.State&&f.Motion.Time==origin.Motion.Time+Math.Max(0,n-10),"actual active body");
  else
  {
   Check(f.Motion.State==0&&f.Motion.Time==n-actorEnd+1&&f.FarNormalSet.Cursor==null&&f.FarNormalSet.Completed==1,"actual owner state0 body and clock");
   if(n==actorEnd)returns++;
  }
  Check(a.State.Fighter(1-seat).Health==1200-contact.Latch.Hit.Damage&&a.State.Fighter(seat).Power==contact.Latch.Hit.HitPower&&a.State.Fighter(1-seat).Power==15,"once payment");
  Check(a.Events.Count==(n==1?1:0),"one payment event");
  if(n==1)payments++;
  if(n==actorEnd)
  {
   Reject(()=>p.Step(f,InputBits.LightPunch));
   Reject(()=>p.Step(f with{FarNormalSet=f.FarNormalSet with{Idle=f.FarNormalSet.Idle!.Value with{Time=999}}},InputBits.None));
  }
  ticks++;state=a.State;CompareOld(input,state);
 }
 cases++;
}
Check(cases==60&&skippedWhiffs==84,"all Q100 hit scopes");
Console.WriteLine($"far return {cases} cases {ticks} full steps/restores {payments} once-only payments {peerReturns}+{returns} real state0 returns {rejects} rejects {oldComparisons} Q79 comparison ticks; {skippedWhiffs} known whiffs excluded");
