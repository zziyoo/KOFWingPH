using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],wideNormalSet:d[5],wideGeometry:d[6],widePeer:d[7],wideCrouch:d[8],wideSettlement:true,wideIdlePeer:d[9],wideEarlyReturn:true);
var oracle=SourceRugalFirstNormalContact.Parse(d[5],d[6],d[7]);
var host=BattleSimulation.ForRugalOwned(p,new StageDefinition(-500,500,0,0));
var old=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],farNormalSet:d[5],farGeometry:d[6],farPeer:d[7],farSettlement:true,farRecovery:true,farIdlePeer:d[9]);
var oldHost=BattleSimulation.ForRugalOwned(old,new StageDefinition(-500,500,0,0));
int cases=0,ticks=0,paid=0,receivers=0,returns=0,nonEarly=0,later=0,rejects=0,oldChecks=0,neutralTicks=0;HashSet<int> states=[];
void Check(bool b,string m){if(!b)throw new Exception(m);}
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(ArgumentException){rejects++;}}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})
foreach(var button in new[]{InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick})foreach(bool crouch in new[]{false,true})
foreach(float gap in new[]{40f,55.75f,70f,85f,104f,115f,140f})
{
 int face=seat==0?1:-1;var raw=button|(crouch?InputBits.Down:0);
 var witness=oracle.ObserveFirst(raw,gap,face,seed,100);
 if(witness==null||witness.State==430)continue;
 int duration=witness.State switch{200=>20,205=>15,210=>52,215=>34,220=>25,225=>13,230=>46,235=>50,400=>14,410=>36,420=>13,_=>0};
 if(witness.ActivationTime!=(witness.State switch{215=>9,230=>15,235=>24,_=>witness.ActivationTime})){later++;continue;}
 bool light=witness.State is 200 or 205 or 220 or 225 or 400 or 420;
 int receiverEnd=light?22:31;
 int actorEnd=10+duration-witness.ContactTime;
 if(actorEnd>=receiverEnd){nonEarly++;continue;}
 float left=MathF.Floor(gap/2);var state=host.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80);
 BattleState? legacy=!crouch&&gap>=104&&witness.State%10==0?oldHost.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80):null;
 FrameInput Input(InputBits bits)=>new(state.Frame,seat==0?bits:0,seat==1?bits:0);
 void Compare(FrameInput input,BattleState current)
 {
     if(legacy==null)return;
     legacy=oldHost.Step(legacy,input).State;
     var a=current.Fighter(seat).SourceRugalOwnedHost!;var b=legacy.Fighter(seat).SourceRugalOwnedHost!;
     Check(JsonSerializer.Serialize(a.Global)==JsonSerializer.Serialize(b.Global)&&a.Motion==b.Motion&&a.PeerX==b.PeerX,"Q103 exact global/motion/peer");
     Check(current.Fighter(seat).Power==legacy.Fighter(seat).Power&&current.Fighter(1-seat).Power==legacy.Fighter(1-seat).Power&&current.Fighter(1-seat).Health==legacy.Fighter(1-seat).Health,"Q103 payment");
     Check(a.WideNormalSet!.Idle==b.FarNormalSet!.Idle,"Q103 peer idle");
     oldChecks++;
 }
 for(int n=0;n<30;n++){var input=Input(InputBits.None);state=host.Step(state,input).State;Compare(input,state);}
 if(crouch)for(int n=0;n<8;n++)state=host.Step(state,Input(InputBits.Down)).State;
 for(int n=0;n<70;n++){
   var input=Input(n==0?raw:crouch?InputBits.Down:InputBits.None);state=host.Step(state,input).State;Compare(input,state);
   if(state.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!.Pending!=null)break;
 }
 var origin=state.Fighter(seat).SourceRugalOwnedHost!;var contact=origin.WideNormalSet!.Pending!;
 Check(contact.State==witness.State&&contact.ContactTime==witness.ContactTime,"source entry");
 var sourceClock=oracle.OpenReceiver(witness);var expected=sourceClock.Enter(false);
 for(int n=1;n<=receiverEnd;n++){
   var input=Input(crouch?InputBits.Down:InputBits.None);var wire=BattleCheckpoint.Write(state);
   var a=host.Step(state,input);var b=host.Step(BattleCheckpoint.Read(wire),input);
   Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&wire.SequenceEqual(BattleCheckpoint.Write(state))&&a.Events.SequenceEqual(b.Events),"actual recovery restore");
   var f=a.State.Fighter(seat).SourceRugalOwnedHost!;var rx=f.WideNormalSet!.Receiver!;
   if(n<=receiverEnd)expected=sourceClock.Step(expected,false).After;
   Check(rx.Clock.Reaction==expected.Reaction&&rx.Clock.Shake==expected.Shake&&rx.Clock.Hit==expected.Hit&&rx.Clock.ActiveTicks==expected.ActiveTicks,"actual original receiver body");
   if(n<actorEnd)Check(f.Motion.State==contact.State&&f.Motion.Time==origin.Motion.Time+Math.Max(0,n-10),"actual actor body");
   else{Check(f.Motion.State==(crouch?11:0)&&f.Motion.Animation==f.Motion.State&&f.Motion.Time==n-actorEnd+1&&f.PreviousState==contact.State,"actual early actor return");if(n==actorEnd)returns++;else neutralTicks++;}
   Check(rx.Clock.Reaction.TerminalRequested==(n>=receiverEnd),"exact receiver return");
   if(n==receiverEnd)receivers++;
   Check(a.State.Fighter(1-seat).Health==1200-contact.Latch.Hit.Damage&&a.State.Fighter(seat).Power==contact.Latch.Hit.HitPower&&a.State.Fighter(1-seat).Power==contact.Latch.Hit.GivePower,"source once payment");
   Check(a.Events.Count==(n==1?1:0),"no repeat hit");
   if(n==1)paid++;
   state=a.State;ticks++;Compare(input,state);
 }
 var final=state.Fighter(seat).SourceRugalOwnedHost!;
 Check(final.WideNormalSet!.Idle!=null&&final.WideNormalSet.Cursor?.Returned==true,"terminal actual source bodies");
 Reject(()=>p.Step(final,InputBits.None));
 var bytes=BattleCheckpoint.Write(state);
 Check(bytes.SequenceEqual(BattleCheckpoint.Write(BattleCheckpoint.Read(bytes))),"final checkpoint");
 var schema=JsonNode.Parse(bytes)!;
 Check((string?)schema["RootSchema"]=="Q110/C/ActualRugalWideEarlyReturn","wide recovery schema");
 schema["RootSchema"]="Q108/C/ActualRugalWideSettlement";
 try{BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(schema));throw new Exception("foreign schema accepted");}catch(JsonException){rejects++;}
 foreach(var field in new[]{"Time","PositionX"})
 {
   var damage=JsonNode.Parse(bytes)!;
   damage["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]!["WideNormalSet"]!["Idle"]![field]=999;
   try{BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(damage));throw new Exception("tampered peer cursor accepted");}catch(ArgumentException){rejects++;}
 }
 states.Add(contact.State);cases++;
}
Check(cases>0&&returns==cases&&receivers==cases&&paid==cases,"both bodies return all admitted cases");
Console.WriteLine($"wide early recovery {cases} scenarios {ticks} post-contact steps/restores {paid} payments {receivers} receiver returns {returns} attacker returns; non-early {nonEarly}, later hitdef {later} excluded, {neutralTicks} neutral overlap ticks, {rejects} rejects; states {string.Join(',',states.Order())}");
