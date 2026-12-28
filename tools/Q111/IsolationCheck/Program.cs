using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
string[] names=["battle","root","motion","mixed","peer","session","roll","match","knockout","victory",
 "jump","air","owned_ko","peer_victory","commands","normals","crouch","special","grapple","recovery","throw","flight","landing"];
var f=names.Select(n=>File.ReadAllBytes(Path.Combine(args[0],n+".json"))).ToArray();
var d=args.Skip(1).Select(File.ReadAllBytes).ToArray();
var rugal=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],wideNormalSet:d[5],wideGeometry:d[6],widePeer:d[7],wideCrouch:d[8],wideSettlement:true,wideIdlePeer:d[9]);
var special=SourceActualNeutralProgram.ParsePauseSession(f[0],f[1],f[2],f[3],f[4],f[5],f[6],f[7],f[8],f[9],f[10],f[11],f[12],f[13],f[14],f[15],f[16],f[17],f[18],f[19],f[20],f[21],f[22]);
void Check(bool b,string m){if(!b)throw new Exception(m);}
int rejected=0,passed=0;
void Reject(Action a){try{a();}catch(Exception e)when(e is ArgumentException or JsonException or InvalidOperationException){rejected++;return;}throw new Exception("cross ownership accepted");}
foreach(int z in new[]{0,1})
{
 var r=BattleSimulation.ForRugalOwned(rugal,new(-500,500,0,0));
 var m=BattleSimulation.ForMixedOwnedBattle(special,z,new(-160,160,0,0));
 var rs=r.CreateRugalOwnedStart(z,-52*(z==0?1:-1),52*(z==0?1:-1),false,1,3);
 var ms=m.CreateOwnedBattleStart(-35,35,1);
 var rw=BattleCheckpoint.Write(rs);var mw=BattleCheckpoint.Write(ms);
 Check((string?)JsonNode.Parse(rw)!["RootSchema"]=="Q109/C/ActualRugalWideRecovery"&&(string?)JsonNode.Parse(mw)!["RootSchema"]=="Q105/C/MixedPause","distinct authority");
 Reject(()=>r.Step(ms,FrameInput.Empty(0)));Reject(()=>m.Step(rs,FrameInput.Empty(0)));
 foreach(int seat in new[]{0,1})
 {
    var mr=JsonNode.Parse(mw)!;var rr=JsonNode.Parse(rw)!;
    mr["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]=rr["Fighters"]![z]!["State"]!["SourceRugalOwnedHost"]!.DeepClone();
    Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(mr)));
    mr["RootSchema"]="Q109/C/ActualRugalWideRecovery";Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(mr)));
    rr["Fighters"]![seat]!["State"]!["SourceActualNeutralHost"]=JsonNode.Parse(mw)!["Fighters"]![seat]!["State"]!["SourceActualNeutralHost"]!.DeepClone();
    Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(rr)));
 }
 foreach(var (sim,state) in new[]{(r,rs),(m,ms)})
 {
   var wire=BattleCheckpoint.Write(state);var restore=BattleCheckpoint.Read(wire);
   Check(wire.SequenceEqual(BattleCheckpoint.Write(restore))&&sim.Step(restore,FrameInput.Empty(0)).State.Frame==1,"host independent roundtrip");passed++;
 }
}
Console.WriteLine($"Q111 isolation {passed} independent restores/steps {rejected} cross-authority rejects");
