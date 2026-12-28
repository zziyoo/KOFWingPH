using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Skip(1).Select(File.ReadAllBytes).ToArray();
byte[] Read(string n)=>File.ReadAllBytes(Path.Combine(args[0],n+".json"));
var p=SourceRugalOwnedSession.Parse(d[1],d[2],d[3],d[4],d[5],d[6],d[7],true,d[8],true,d[0]);
var q=SourceActualNeutralProgram.ParseMatchSession(Read("battle"),Read("root"),Read("motion"),Read("mixed"),Read("peer"),Read("session"),Read("roll"),Read("match"),Read("knockout"),Read("victory"),Read("jump"),Read("air"));
int rejects=0,passes=0;
void Reject(Action a){try{a();}catch(Exception e)when(e is ArgumentException or JsonException or InvalidOperationException){rejects++;return;}throw new Exception("ambiguous host accepted");}
foreach(int owner in new[]{0,1})
{
 var rugal=BattleSimulation.ForRugalOwned(p,new(-500,500,0,40));
 var mixed=BattleSimulation.ForMixedOwnedBattle(q,owner,new(-160,160,0,0));
 var r=rugal.CreateRugalOpeningStart(owner,1,3,29);
 var m=mixed.CreateOwnedBattleStart(-45,45,1);
 var rw=BattleCheckpoint.Write(r);var mw=BattleCheckpoint.Write(m);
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
  mixedNode["RootSchema"]="Q84/C/ActualRugalOpeningActive";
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
