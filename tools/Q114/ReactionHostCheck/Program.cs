using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Take(11).Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],wideNormalSet:d[5],wideGeometry:d[6],widePeer:d[7],wideCrouch:d[8],wideSettlement:true,wideIdlePeer:d[9],wideEarlyReturn:true);
var sourceGeometry=SourceReactionGeometry.Parse(d[10]);
var stage=new StageDefinition(-500,500,0,0);
var host=BattleSimulation.ForRugalOwned(p,stage,sourceGeometry);
var old=BattleSimulation.ForRugalOwned(p,stage);
var plain=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4]);
try{BattleSimulation.ForRugalOwned(plain,stage,sourceGeometry);throw new Exception("Unproved host accepted geometry");}catch(ArgumentException){}
var oracle=SourceRugalFirstNormalContact.Parse(d[5],d[6],d[7]);
var samples=new List<JsonElement>();
int cases=0,steps=0,payments=0,returns=0,laterFences=0,freeze=0,active=0,peerReturn=0,noProbe=0,restored=0,standingDifferences=0;
void Check(bool b,string msg){if(!b)throw new Exception(msg);}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})
foreach(var button in new[]{InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick})foreach(bool crouch in new[]{false,true})
foreach(float gap in new[]{40f,55.75f,70f,85f,104f,115f,140f})
{
 int face=seat==0?1:-1;var raw=button|(crouch?InputBits.Down:0);
 var w=oracle.ObserveFirst(raw,gap,face,seed,100);if(w==null||w.State==430)continue;
 int duration=w.State switch{200=>20,205=>15,210=>52,215=>34,220=>25,225=>13,230=>46,235=>50,400=>14,410=>36,420=>13,_=>throw new Exception("unknown body")};
 bool later=w.ActivationTime!=(w.State switch{215=>9,230=>15,235=>24,_=>w.ActivationTime});
 float left=MathF.Floor(gap/2);
 var state=host.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80);
 var oldState=old.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80);
 bool Step(InputBits bits,bool fence=false)
 {
  var input=new FrameInput(state.Frame,seat==0?bits:0,seat==1?bits:0);var wire=BattleCheckpoint.Write(state);
  if(fence){foreach(var h in new[]{host,old}){try{h.Step(state,input);throw new Exception("later unproved HitDef accepted");}catch(ArgumentException ex){Check(ex.Message.Contains("later HitDef"),"wrong later rejection");}}laterFences++;return false;}
  var a=host.Step(state,input);var b=host.Step(BattleCheckpoint.Read(wire),input);var c=old.Step(oldState,input);
  Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(c.State))&&a.Events.SequenceEqual(b.Events)&&a.Events.SequenceEqual(c.Events),"optional geometry changes state/payment or restore");
  Check(c.RugalReactionGeometry==null,"disabled host exposed observation");
  var f=a.State.Fighter(seat).SourceRugalOwnedHost!;var track=f.WideNormalSet!;
  var obs=a.RugalReactionGeometry;var replay=b.RugalReactionGeometry;
  var rx=track.Receiver;var cursor=track.Cursor;
  bool expected=rx!=null&&cursor is {Returned:false};
  Check((obs!=null)==expected,"actual host observation presence");
  if(obs!=null){
   Check(obs.Equals(replay),"geometry restore divergence");restored++;
   var r=rx??throw new Exception("Missing actual receiver");var body=cursor??throw new Exception("Missing actual attacker");
   var j=JsonSerializer.SerializeToElement(obs);samples.Add(j);
   int N(string k)=>j.GetProperty(k).GetInt32();uint U(string k)=>j.GetProperty(k).GetUInt32();
   Check(N("Frame")==a.State.Frame&&N("AttackerSeat")==seat&&N("AttackAction")==body.OriginalState&&N("AttackTick")==body.AirTime&&N("ReceiverAction")== (track.Idle?.Animation??r.Clock.Reaction.Animation)&&N("ReceiverTick")== (track.Idle?.AirTime??r.Clock.Reaction.ControlTick)&&U("AttackerX")==f.Motion.PositionX&&U("ReceiverX")==r.PositionX&&N("PaidHitSite")==track.Pending!.Latch.Hit.Site,"actual source cursor/position/receipt mismatch");
   Check(j.GetProperty("PaymentAlreadyRecorded").GetBoolean()&&r.Elapsed>=1,"geometry confused with unpaid hit");
   if(r.AttackerFreeze>0)freeze++;else active++;
   if(track.Idle!=null)peerReturn++;
   var actual=j.GetProperty("Probe").GetProperty("Hit").GetBoolean();
   var standing=sourceGeometry.Probe(N("AttackAction"),N("AttackElement"),0,1,face,-face,BitConverter.UInt32BitsToSingle(U("AttackerX")),0,BitConverter.UInt32BitsToSingle(U("ReceiverX")),0).Hit;
   if(actual!=standing)standingDifferences++;
  }else{Check(replay==null,"unexpected replay observation");noProbe++;}
  payments+=a.Events.Count;state=a.State;oldState=c.State;steps++;return true;
 }
 for(int n=0;n<30;n++)Step(InputBits.None);
 if(crouch)for(int n=0;n<8;n++)Step(InputBits.Down);
 for(int n=0;n<70;n++){Step(n==0?raw:crouch?InputBits.Down:InputBits.None);if(state.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!.Pending!=null)break;}
 var origin=state.Fighter(seat).SourceRugalOwnedHost!;var contact=origin.WideNormalSet!.Pending!;Check(contact.State==w.State&&contact.ContactTime==w.ContactTime,"source first hit mismatch");
 int before=payments;
 if(later){for(int n=0;n<10;n++)Step(crouch?InputBits.Down:InputBits.None);Step(crouch?InputBits.Down:InputBits.None,true);}
 else{
  bool light=w.State is 200 or 205 or 220 or 225 or 400 or 420;
  int end=Math.Max(light?22:31,10+duration-w.ContactTime);
  for(int n=0;n<end;n++)Step(crouch?InputBits.Down:InputBits.None);
  var t=state.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!;Check(t.Cursor!.Returned&&t.Idle!=null,"both original returns");returns++;
 }
 Check(payments==before+1,"only first actual source hit paid");cases++;
}
Check(cases==136&&returns==120&&laterFences==16&&payments==136&&restored>0&&freeze>0&&active>0&&peerReturn>0,"wide source coverage");
File.WriteAllBytes(args[11],JsonSerializer.SerializeToUtf8Bytes(samples));
Console.WriteLine($"Q114 {cases} actual host routes, {steps} deterministic steps, {payments} payments, {returns} dual returns, {laterFences} existing later fences, {restored} geometry observations, {freeze} frozen, {active} active, {peerReturn} idle peer, {standingDifferences} standing disagreements, {noProbe} empty observations");
