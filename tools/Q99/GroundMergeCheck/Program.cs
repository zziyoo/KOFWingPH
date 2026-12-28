using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
string[] names=["battle","root","motion","mixed","peer","session","roll","match","knockout","victory",
 "jump","air","owned_ko","peer_victory","commands","normals","crouch"];
var files=names.Select(n=>File.ReadAllBytes(Path.Combine(args[0],n+".json"))).ToArray();
SourceActualNeutralProgram Load()=>SourceActualNeutralProgram.ParseGroundNormalSession(
 files[0],files[1],files[2],files[3],files[4],files[5],files[6],files[7],files[8],files[9],files[10],files[11],files[12],files[13],files[14],files[15],files[16]);
BattleSimulation Host(int z)=>BattleSimulation.ForMixedOwnedBattle(Load(),z,new StageDefinition(-160,160,0,0));
static void Check(bool b,string m){if(!b)throw new Exception(m);}
if(args.Length==9&&args[2]=="--isolation")
{
 var d=args.Skip(3).Select(File.ReadAllBytes).ToArray();
 var far=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],farNormalSet:d[5]);
 int rejected=0,passed=0;
 void Reject(Action a){try{a();}catch(Exception e)when(e is ArgumentException or JsonException or InvalidOperationException){rejected++;return;}throw new Exception("cross ownership accepted");}
 foreach(int z in new[]{0,1})
 {
   var r=BattleSimulation.ForRugalOwned(far,new(-500,500,0,40));var m=Host(z);
   var old=BattleSimulation.ForMixedOwnedBattle(SourceActualNeutralProgram.ParsePeerVictorySession(
     files[0],files[1],files[2],files[3],files[4],files[5],files[6],files[7],files[8],files[9],files[10],files[11],files[12],files[13]),z,new(-160,160,0,0));
   var rs=r.CreateRugalOwnedStart(z,-170*(z==0?1:-1),170*(z==0?1:-1),false,1,1);
   var ms=m.CreateOwnedBattleStart(-35,35,1);
   var os=old.CreateOwnedBattleStart(-35,35,1);
   var rw=BattleCheckpoint.Write(rs);var mw=BattleCheckpoint.Write(ms);
   Check((string?)JsonNode.Parse(rw)!["RootSchema"]=="Q96/C/ActualRugalFarNormalHost"&&(string?)JsonNode.Parse(mw)!["RootSchema"]=="Q92/C/MixedGroundNormals","distinct exact markers");
   Reject(()=>r.Step(ms,FrameInput.Empty(0)));Reject(()=>m.Step(rs,FrameInput.Empty(0)));
   Reject(()=>m.Step(os,FrameInput.Empty(0)));Reject(()=>old.Step(ms,FrameInput.Empty(0)));
   foreach(int seat in new[]{0,1})
   {
    var mr=JsonNode.Parse(mw)!;var rr=JsonNode.Parse(rw)!;
    mr["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]=rr["Fighters"]![z]!["State"]!["SourceRugalOwnedHost"]!.DeepClone();
    Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(mr)));
    mr["RootSchema"]="Q96/C/ActualRugalFarNormalHost";Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(mr)));
    rr["Fighters"]![seat]!["State"]!["SourceActualNeutralHost"]=JsonNode.Parse(mw)!["Fighters"]![seat]!["State"]!["SourceActualNeutralHost"]!.DeepClone();
    Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(rr)));
   }
   foreach(var (sim,state) in new[]{(r,rs),(m,ms),(old,os)})
   {
    var wire=BattleCheckpoint.Write(state);var restore=BattleCheckpoint.Read(wire);
    Check(wire.SequenceEqual(BattleCheckpoint.Write(restore))&&sim.Step(restore,FrameInput.Empty(0)).State.Frame==1,"host independent roundtrip");passed++;
   }
 }
 Console.WriteLine($"Q99 cross authority {passed} roundtrip/steps {rejected} rejects");
 return;
}
if(args.Length==3&&args[2]=="--series-only")
{
 int count=0;
 for(int z=0;z<2;z++)
 {
  var sim=Host(z);var replay=Host(z);var state=sim.CreateOwnedBattleStart(-20,20,1);
  for(int t=0;t<497;t++)
  {
   var a=t switch{209=>InputBits.LightKick,361=>InputBits.Down|InputBits.LightPunch,>=353 and <=393=>InputBits.Down,_=>InputBits.None};
   var b=t switch{281=>InputBits.LightKick,433=>InputBits.Down|InputBits.LightKick,>=425 and <=465=>InputBits.Down,_=>InputBits.None};
   var input=new FrameInput(t,z==0?a:b,z==0?b:a);
   var wire=BattleCheckpoint.Write(state);
   var result=sim.Step(state,input);var again=replay.Step(BattleCheckpoint.Read(wire),input);
   Check(BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(again.State))&&result.Events.SequenceEqual(again.Events)&&wire.SequenceEqual(BattleCheckpoint.Write(state)),"Q92 series restore");
   state=result.State;count++;
  }
  Check(state.Fighter(z).Health==1465&&state.Fighter(1-z).Health==1144&&state.Fighter(z).Power==83&&state.Fighter(1-z).Power==44&&
   state.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0&&f.SourceActualNeutralHost.OwnedRound!.Control),"Q92 series result");
 }
 Console.WriteLine($"Q92 merged Core-only series {count} full restores; native comparator not run.");
 return;
}
using var matrix=JsonDocument.Parse(File.ReadAllBytes(args[1]));
int restores=0,steps=0,pass=0,hits=0,blocks=0,miss=0,rejects=0;
var moves=new HashSet<(bool,int)>();
var prefixes=new Dictionary<(int,int),BattleState>();
foreach(int z in new[]{0,1})
{
 var sim=Host(z);var replay=Host(z);
 foreach(var row in matrix.RootElement.EnumerateArray().Where(r=>r[1].GetInt32()==z))
 {
  bool own=row[0].GetString()=="zero";string key=row[2].GetString()!,guard=row[4].GetString()!;
  int gap=row[3].GetInt32(),seat=own?z:1-z,press=key.StartsWith('d')?217:209;
  bool reject=own?key=="b"&&gap>=61:key=="a"&&gap<52||
    key is "y" or "b"&&(gap>=52||gap==50&&guard!="none"&&z==0);
  string label=$"{z}/{own}/{key}/{gap}/{guard}";
  if(!prefixes.TryGetValue((z,gap),out var state))
  {
   state=sim.CreateOwnedBattleStart(-(gap/2),gap-gap/2,1);
   while(state.Frame<209)state=sim.Step(state,FrameInput.Empty(state.Frame)).State;
   prefixes[(z,gap)]=state;
  }
  int id=0;
  bool rejected=false;
  for(int tick=209;tick<320;tick++)
  {
   InputBits move=tick<250&&press==217?InputBits.Down:0,back=0;
   if(tick==press)move|=key.Last() switch{'a'=>InputBits.LightKick,'b'=>InputBits.HeavyKick,'y'=>InputBits.HeavyPunch,'x'=>InputBits.LightPunch,_=>throw new Exception(key)};
   if(tick>=press&&tick<press+24&&guard!="none")
   {back=seat==0?InputBits.Right:InputBits.Left;if(guard=="low"&&tick>press)back|=InputBits.Down;}
   var input=new FrameInput(state.Frame,seat==0?move:back,seat==0?back:move);
   if(reject&&tick==press)
   {
    try{sim.Step(state,input);}
    catch(ArgumentException ex)when(ex.Message.StartsWith("Unlinked ground command at ")){rejects++;rejected=true;break;}
    throw new Exception("missing source rejection "+label);
   }
   var result=sim.Step(state,input);
   if(tick==press||tick%17==0||tick==319)
   {
    var wire=BattleCheckpoint.Write(state);
    var again=replay.Step(BattleCheckpoint.Read(wire),input);
    Check(BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(again.State))&&result.Events.SequenceEqual(again.Events)&&wire.SequenceEqual(BattleCheckpoint.Write(state)),label+" replay");
    restores++;
   }
   state=result.State;steps++;
   if(tick==press)id=state.Fighter(seat).SourceActualNeutralHost!.Root.State;
  }
  if(reject){Check(rejected,label+" reject");continue;}
  Check(id!=0&&state.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0&&f.SourceActualNeutralHost.OwnedRound!.Control),label+" return");
  var contacts=state.Fighter(seat).SourceActualNeutralHost!.OwnedRound!.Match!.Normals!.Contacts;
  Check(contacts.Count<=1,label+" one contact");
  if(contacts.Count==0)miss++;else if(contacts[0].Guarded)blocks++;else hits++;
  moves.Add((own,id));pass++;
 }
}
Check((pass,hits,blocks,miss,rejects,moves.Count)==(170,97,43,30,24,14),"frozen Q92 aggregate mismatch");
Console.WriteLine($"Q92 merged Core only: {pass} sessions {steps} continuation steps {restores} restores, {hits} hits {blocks} guards {miss} whiffs {rejects} source rejects {moves.Count} moves. Native comparator not run.");
