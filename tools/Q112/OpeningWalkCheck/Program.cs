using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
if(args.Length is not(12 or 14))throw new ArgumentException("Provide the twelve base products, optionally reaction geometry and output path.");
var d=args.Take(12).Select(File.ReadAllBytes).ToArray();
var reaction=args.Length==14?SourceReactionGeometry.Parse(File.ReadAllBytes(args[12])):null;
var samples=new List<SourceRugalReactionObservation>();
var program=SourceRugalOwnedSession.Parse(d[1],d[2],d[3],d[4],d[5],opening:d[0],wideNormalSet:d[6],wideGeometry:d[7],widePeer:d[8],wideCrouch:d[9],wideSettlement:true,wideIdlePeer:d[10],wideEarlyReturn:true);
var legacy=SourceRugalOwnedSession.Parse(d[1],d[2],d[3],d[4],d[5],d[11],d[8],true,d[10],true,d[0],d[9]);
var stage=new StageDefinition(-500,500,0,40);
var host=BattleSimulation.ForRugalOwned(program,stage,reaction);
var old=BattleSimulation.ForRugalOwned(legacy,stage);
var oracle=SourceRugalFirstNormalContact.Parse(d[6],d[7],d[8]);
int cases=0,openingTicks=0,walkTicks=0,combatTicks=0,oldComparisons=0,payments=0,returns=0,rejects=0;
void Check(bool b,string msg){if(!b)throw new Exception(msg);}
void Reject(Action a){try{a();}catch(Exception e)when(e is ArgumentException or JsonException or InvalidOperationException){rejects++;return;}throw new Exception("invalid accepted");}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(bool special in new[]{false,true})foreach(bool crouch in new[]{false,true})
{
 int wait=special?149:29,palette=special?1:3,origin=seed==1?0:50,first=special?386:134,face=seat==0?1:-1;
 var rawForward=face==1?InputBits.Right:InputBits.Left;
 var state=special?host.CreateRugalSpecialOpeningStart(seat,seed,palette,wait,origin):host.CreateRugalOpeningStart(seat,seed,palette,wait,origin);
 var oldState=special?old.CreateRugalSpecialOpeningStart(seat,seed,palette,wait,origin):old.CreateRugalOpeningStart(seat,seed,palette,wait,origin);
 var factory=special?host.CreateRugalOwnedFromSpecialOpening(seat,seed,palette,wait,origin):host.CreateRugalOwnedFromOpening(seat,seed,palette,wait,origin);
 Reject(()=>host.CreateRugalOwnedStart(seat,-100*face,100*face,false,seed,palette,1));
 Reject(()=>old.Step(state,FrameInput.Empty(0)));Reject(()=>host.Step(oldState,FrameInput.Empty(0)));
 void Tick(InputBits raw,bool compare,bool opening=false)
 {
   var input=new FrameInput(state.Frame,seat==0?raw:0,seat==1?raw:0);
   var bytes=BattleCheckpoint.Write(state);
   var a=host.Step(state,input);var b=host.Step(BattleCheckpoint.Read(bytes),input);
   Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&a.Events.SequenceEqual(b.Events)&&bytes.SequenceEqual(BattleCheckpoint.Write(state)),"exact restoration");
   if(reaction!=null)
   {
      var live=a.State.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet;
      bool expected=live is {Cursor:{Returned:false},Receiver:not null};
      Check((a.RugalReactionGeometry!=null)==expected&&a.RugalReactionGeometry==b.RugalReactionGeometry,"composed live reaction observation");
      if(a.RugalReactionGeometry is {} observed)samples.Add(observed);
   }
   state=a.State;
   if(compare)
   {
      oldState=old.Step(oldState,input).State;
      var x=state.Fighter(seat).SourceRugalOwnedHost!;var y=oldState.Fighter(seat).SourceRugalOwnedHost!;
      Check(JsonSerializer.Serialize(x.Global)==JsonSerializer.Serialize(y.Global)&&x.Motion==y.Motion&&x.PeerX==y.PeerX&&x.PreviousState==y.PreviousState,"legacy exact opening/motion");
      oldComparisons++;
   }
   if(opening)openingTicks++;else if(compare)walkTicks++;else {combatTicks++;payments+=a.Events.Count(e=>e.Type==BattleEventType.Hit);}
 }
 for(int n=0;n<first;n++)Tick(n==first-1?rawForward:InputBits.None,true,true);
 Check(BattleCheckpoint.Write(state).SequenceEqual(BattleCheckpoint.Write(factory)),"factory opening equals continuous");
 Check((string?)JsonNode.Parse(BattleCheckpoint.Write(state))!["RootSchema"]=="Q112/C/ActualRugalWideOpening","composed schema");
 Reject(()=>old.Step(state,new FrameInput(state.Frame,0,0)));
 Tick(InputBits.None,true);
 for(int i=0;i<(crouch?48:37);i++)Tick(rawForward,true);
 Tick(InputBits.None,true);Tick(InputBits.None,true);
 var stopped=state.Fighter(seat).SourceRugalOwnedHost!;
 var stoppedWire=BattleCheckpoint.Write(state);
 foreach(var field in new[]{"Walk","AnchorX","PeerX","OpeningHandoff"})
 {
   var tree=JsonNode.Parse(stoppedWire)!;var f=tree["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]!;
   if(field=="Walk")f["WideNormalSet"]!["Walk"]!["Ticks"]=999;
   else if(field=="AnchorX")f["WideNormalSet"]!["AnchorX"]=0;
   else if(field=="PeerX")f["PeerX"]=0;
   else f["OpeningHandoff"]!["FirstControlFrame"]=999;
   Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)));
 }
 var wrongSchema=JsonNode.Parse(stoppedWire)!;wrongSchema["RootSchema"]="Q110/C/ActualRugalWideEarlyReturn";
 Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wrongSchema)));
 Check(stopped.Motion.State==0&&stopped.Motion.VelocityX==0&&stopped.Motion.Var30==origin+first-1,"actual stable release and control stamp");
 float gap=(BitConverter.UInt32BitsToSingle(stopped.PeerX)-BitConverter.UInt32BitsToSingle(stopped.Motion.PositionX))*face;
 Check(crouch?gap>75&&gap<90:gap>100&&gap<115,"walk to actual attack range");
 var witness=oracle.ObserveFirst(crouch?InputBits.Down|InputBits.HeavyPunch:InputBits.LightPunch,gap,face,seed,100);
 Check(witness?.State==(crouch?410:200),"independent source contact geometry at measured travel "+gap);
 if(crouch)for(int i=0;i<8;i++)Tick(InputBits.Down,true);
 Tick(crouch?InputBits.Down|InputBits.HeavyPunch:InputBits.LightPunch,false);
 for(int i=0;i<80;i++)
 {
   var f=state.Fighter(seat).SourceRugalOwnedHost!;
   if(f.WideNormalSet?.Cursor?.Returned==true&&(f.WideNormalSet.Receiver==null||f.WideNormalSet.Receiver?.Clock.Reaction.TerminalRequested==true))break;
   Tick(crouch?InputBits.Down:InputBits.None,false);
 }
 var final=state.Fighter(seat).SourceRugalOwnedHost!;var tr=final.WideNormalSet!;
 Check(tr.Cursor?.Returned==true&&tr.Receiver?.Clock.Reaction.TerminalRequested==true&&tr.Pending!.State==(crouch?410:200),"both source bodies return");
 Check(state.Fighter(1-seat).Health==1200-tr.Pending!.Latch.Hit.Damage,"one source payment");
 Reject(()=>host.Step(state,new FrameInput(state.Frame,0,0)));
 cases++;returns++;
}
Check(cases==16&&payments==16&&returns==16,"complete composed routes");
Console.WriteLine($"composed opening/walk {cases} cases {openingTicks} opening restores {walkTicks} motion restores {combatTicks} combat restores {oldComparisons} exact Q90 comparisons {payments} payments {returns} dual returns {rejects} rejects");

if(reaction!=null){Check(samples.Count>0,"composed source reaction coverage");File.WriteAllBytes(args[13],JsonSerializer.SerializeToUtf8Bytes(samples));Console.WriteLine($"composed actual reaction observations {samples.Count}");}
