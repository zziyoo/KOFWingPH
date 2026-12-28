using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Skip(1).Select(File.ReadAllBytes).ToArray();
byte[] Read(string n)=>File.ReadAllBytes(Path.Combine(args[0],n+".json"));
var p=SourceRugalOwnedSession.Parse(d[1],d[2],d[3],d[4],d[5],d[6],d[7],true,d[8],true,d[0],d[9]);
var common=new[]{"battle","root","motion","mixed","peer","session","roll","match","knockout","victory","jump","air","owned_ko","peer_victory"}.Select(Read).ToArray();
SourceActualNeutralProgram Air()=>SourceActualNeutralProgram.ParseAirContactSession(common[0],common[1],common[2],common[3],common[4],common[5],common[6],common[7],common[8],common[9],common[10],common[11]);
SourceActualNeutralProgram Both()=>SourceActualNeutralProgram.ParsePeerVictorySession(common[0],common[1],common[2],common[3],common[4],common[5],common[6],common[7],common[8],common[9],common[10],common[11],common[12],common[13]);
int rejects=0,passes=0;
void Reject(Action a){try{a();}catch(Exception e)when(e is ArgumentException or JsonException or InvalidOperationException){rejects++;return;}throw new Exception("ambiguous host accepted");}
foreach(int owner in new[]{0,1})foreach(bool special in new[]{false,true})foreach(bool victory in new[]{false,true})
{
 var rugal=BattleSimulation.ForRugalOwned(p,new(-500,500,0,40));
 var mixed=BattleSimulation.ForMixedOwnedBattle(victory?Both():Air(),owner,new(-160,160,0,0));
 var r=special?rugal.CreateRugalSpecialOpeningStart(owner,1,1,149):rugal.CreateRugalOpeningStart(owner,1,3,29);
 var m=mixed.CreateOwnedBattleStart(-45,45,1);
 var rw=BattleCheckpoint.Write(r);var mw=BattleCheckpoint.Write(m);
 var rs=(string?)JsonNode.Parse(rw)!["RootSchema"];var ms=(string?)JsonNode.Parse(mw)!["RootSchema"];
 if(rs!="Q90/C/ActualRugalCrouchSession"||ms!=(victory?"Q86/C/MixedPeerVictory":"Q86/C/MixedAirContact"))
  throw new Exception("wrong configured schema");
 var foreignMode=BattleSimulation.ForMixedOwnedBattle(victory?Air():Both(),owner,new(-160,160,0,0));
 Reject(()=>foreignMode.Step(m,FrameInput.Empty(0)));
 var wrong=JsonNode.Parse(mw)!;wrong["RootSchema"]=victory?"Q86/C/MixedAirContact":"Q86/C/MixedPeerVictory";
 Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wrong)));
 foreach(var candidate in new[]{r,m})
 {
  var wire=BattleCheckpoint.Write(candidate);var restored=BattleCheckpoint.Read(wire);
  if(!wire.SequenceEqual(BattleCheckpoint.Write(restored)))throw new Exception("source schema roundtrip");
  passes++;
 }
 Reject(()=>mixed.Step(r,FrameInput.Empty(0)));
 Reject(()=>rugal.Step(m,FrameInput.Empty(0)));
 // Both host markers on either root must reject irrespective of claimed root schema.
 foreach(int seat in new[]{0,1})
 {
  var mixedNode=JsonNode.Parse(mw)!;var rNode=JsonNode.Parse(rw)!;
  var rState=rNode["Fighters"]![owner]!["State"]!;
  mixedNode["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]=rState["SourceRugalOwnedHost"]!.DeepClone();
  Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(mixedNode)));
  mixedNode["RootSchema"]="Q90/C/ActualRugalCrouchSession";
  Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(mixedNode)));
  var mState=JsonNode.Parse(mw)!["Fighters"]![seat]!["State"]!;
  rNode["Fighters"]![seat]!["State"]!["SourceActualNeutralHost"]=mState["SourceActualNeutralHost"]!.DeepClone();
  Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(rNode)));
 }
 var nextR=rugal.Step(BattleCheckpoint.Read(rw),FrameInput.Empty(0)).State;
 var nextM=mixed.Step(BattleCheckpoint.Read(mw),FrameInput.Empty(0)).State;
 if(nextR.Frame!=1||nextM.Frame!=1)throw new Exception("independent hosts did not progress");
 passes+=2;
}
Console.WriteLine($"isolation {passes} normal roundtrips or steps, {rejects} cross host or hybrid schema rejections");
