using System.Text.Json;
using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
if(args.Length!=10)throw new ArgumentException("detector, command, body, physical, prep, flight, push, opening, idle, posture plus native via env");
var b=args.Select(File.ReadAllBytes).ToArray();
var native=File.ReadAllBytes(Environment.GetEnvironmentVariable("Q268_NATIVE")!);
string J<T>(T x)=>JsonSerializer.Serialize(x);
T Restore<T>(T x)=>JsonSerializer.Deserialize<T>(J(x))!;
int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
void Eq<T>(T a,T e,string at){if(!EqualityComparer<T>.Default.Equals(a,e))throw new Exception(at+": "+a+" != "+e);}
int refuse=0,ticks=0,roots=0,writes=0,turns=0,bridges=0;
void Refuse(Action action){try{action();}catch(ArgumentException){refuse++;return;}throw new Exception("unexpected admission");}
SourceTerryJumpPose Pose(JsonElement e){var v=e.GetProperty("xyvvBits").EnumerateArray().Select(n=>BitConverter.UInt32BitsToSingle(n.GetUInt32())).ToArray();return new(N(e,"state"),N(e,"prev"),N(e,"time"),N(e,"anim"),N(e,"animTime"),N(e,"face"),e.GetProperty("ctrl").GetBoolean(),S(e,"typeText"),S(e,"physicsText"),S(e,"moveText"),v[0],v[1],v[2],v[3],N(e,"life"),N(e,"power"));}
void Observe(SourceTerryJumpPose a,JsonElement e,string at){Eq(a,Pose(e),at+" pose");Eq(string.Join(',',new[]{Bits(a.X),Bits(a.Y),Bits(a.Vx),Bits(a.Vy)}),string.Join(',',e.GetProperty("xyvvBits").EnumerateArray().Select(x=>x.GetUInt32())),at+" bits");}
Eq(Convert.ToHexString(SHA256.HashData(native)).ToLowerInvariant(),"5656b70b5c0497248ed03e6b230070d99cdb7f90a24c1feee9a42361ee800e64","native evidence identity");
using var n=JsonDocument.Parse(native);
var host=SourceTerryCrossedPhysicalProgram.Parse(b[0],b[1],b[2],b[3],b[4],b[5],b[6],b[7],b[8],b[9]);
foreach(var c in n.RootElement.GetProperty("cases").EnumerateArray()){
 string route=S(c,"route");int peer=N(c,"subject");var phys=c.GetProperty("physical");var rr=c.GetProperty("roots");var ini=c.GetProperty("initial");
 var cursor=host.Begin(peer,Pose(ini.GetProperty("0").GetProperty("pose")),Pose(ini.GetProperty("1").GetProperty("pose")));
 for(int t=0;t<309;t++)Eq(phys[t][0].GetInt32()|phys[t][1].GetInt32(),0,"neutral intro");
 for(int t=309;t<phys.GetArrayLength();t++){
  int k0=phys[t][peer].GetInt32(),k1=phys[t][1-peer].GetInt32();string at=route+":"+t;var s=host.Step(cursor,k0,k1);
  Eq(J(host.Step(Restore(cursor),k0,k1)),J(s),at+" restore");
  Refuse(()=>host.Step(cursor,128,k1));Refuse(()=>host.Step(cursor with{PeerSeat=1-peer},k0,k1));
  for(int i=0;i<2;i++){
   var r=rr[2*(t-309)+i];var m=s.Seats[i];string tag=at+":"+i;
   Observe(m.Prepared,r.GetProperty("pre"),tag+" prepared");
   Observe(m.End,r.GetProperty("end").GetProperty("pose"),tag+" end");
   var actualPeer=r.GetProperty("peer");
   Observe(i==0?s.Seats[1].Prior:s.Seats[0].Action,actualPeer,tag+" chronological other");
   var d=s.Detector[i];Eq(string.Join(',',d.Commands.Order(StringComparer.Ordinal)),string.Join(',',r.GetProperty("commands").EnumerateArray().Select(x=>x.GetString()).Order(StringComparer.Ordinal)),tag+" names");
   Eq(d.PriorHuman,r.GetProperty("pre1").GetProperty("vars")[59].GetInt32(),tag+" before human");Eq(d.Human,r.GetProperty("end").GetProperty("vars")[59].GetInt32(),tag+" after human");
   Eq(d.Write.HasValue,r.GetProperty("sites1").EnumerateArray().Any(x=>x.GetInt32()==95),tag+" detector copy");
   Eq(r.GetProperty("helper").EnumerateArray().All(x=>x.GetInt32()==0),true,tag+" native selector helper observations");
   if(d.Write.HasValue)writes++;
   if(m.Prior.Facing!=m.End.Facing)turns++;
   roots++;
  }
  if(s.Next==null)Eq(t,490,"finite route");else{if(s.Next.Phase!=cursor.Phase)bridges++;cursor=s.Next;}
  ticks++;
 }
}
Eq(ticks,728,"actual pair frames");Eq(roots,1456,"ordered roots");Eq(writes,8,"actual detector writes");Eq(turns,8,"two turns per pair");Eq(bridges,16,"four stage handoffs per route");
Console.WriteLine($"Q268 CROSSED PHYSICAL PASS: {ticks} pairs/restores, {roots} roots, {writes} source detector writes, {turns} owner turns, {bridges} stage handoffs, {refuse} refusals.");
