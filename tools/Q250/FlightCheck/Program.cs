using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using System.Security.Cryptography;
using System.Text.Json;

if(args.Length is not (11 or 13 or 15 or 16 or 17 or 18 or 19))throw new ArgumentException("flight source, push source, native flight, native push, prep source, native prep, detector, command, body, physical, opening geometry; optional idle source and native idle bank pair; optional posture source and paired native peer; optional paired preparation projection; optional paired crouch projection; optional paired walk projection; optional paired release projection");
var bytes=args.Select(File.ReadAllBytes).ToArray();
var landingSuite=args.Length>=13?new Q252LandingSuite(bytes[0],bytes[2],bytes[11],bytes[12]):null;
var crossingSuite=args.Length>=15?new Q254CrossingSuite(bytes):null;
var pairPrepSuite=args.Length>=16?new Q256PairPrepSuite(bytes):null;
var pairCrouchSuite=args.Length>=17?new Q258CrouchSuite(bytes):null;
var pairWalkSuite=args.Length>=18?new Q260WalkSuite(bytes):null;
var pairReleaseSuite=args.Length==19?new Q262ReleaseSuite(bytes):null;
int checks=0,rejections=0,restores=0,ticks=0,floors=0,pushes=0,normal=0,shorts=0,prepTicks=0;
string Hash(byte[] x)=>Convert.ToHexString(SHA256.HashData(x)).ToLowerInvariant();
int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
float F(uint x)=>BitConverter.UInt32BitsToSingle(x);uint U(float x)=>BitConverter.SingleToUInt32Bits(x);
string J<T>(T x)=>JsonSerializer.Serialize(x);
T Rest<T>(T x)=>JsonSerializer.Deserialize<T>(J(x))!;
string L<T>(IEnumerable<T> x)=>string.Join(',',x);
void Eq<T>(T a,T b,string tag){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{tag}: expected {b}, got {a}");checks++;}
void Refuse(Action a,string tag){try{a();}catch(ArgumentException){rejections++;return;}throw new Exception(tag+" unexpectedly admitted");}
SourceTerryJumpPose Pose(JsonElement e){var v=e.GetProperty("xyvvBits").EnumerateArray().Select(x=>F(x.GetUInt32())).ToArray();return new(N(e,"state"),N(e,"prev"),N(e,"time"),N(e,"anim"),N(e,"animTime"),N(e,"face"),B(e,"ctrl"),S(e,"typeText"),S(e,"physicsText"),S(e,"moveText"),v[0],v[1],v[2],v[3],N(e,"life"),N(e,"power"));}
void Observe(SourceTerryJumpPose a,JsonElement e,string tag){
 var b=Pose(e);Eq((a.State,a.Previous,a.Time,a.Animation,a.AnimTime,a.Facing,a.Control,a.Type,a.Physics,a.Move,a.Life,a.Power),(b.State,b.Previous,b.Time,b.Animation,b.AnimTime,b.Facing,b.Control,b.Type,b.Physics,b.Move,b.Life,b.Power),tag+" pose");
 Eq(L(new[]{U(a.X),U(a.Y),U(a.Vx),U(a.Vy)}),L(new[]{U(b.X),U(b.Y),U(b.Vx),U(b.Vy)}),tag+" binary32");
 Eq(B(e,"frozen"),false,tag+" no freeze");Eq(N(e,"hitPause"),0,tag+" no hitpause");
}
Eq(Hash(bytes[2]),"f1ffc7ac2c1e6f68184fc434189e1314f0f12a1f10f08d37bc8b2bca28ab1b74","exact paired native flight");
Eq(Hash(bytes[3]),"d60a797258a373aabc28642d057664b13ec5b7423e7b66f28068b2dc17230e4f","exact paired collision projection");
Eq(Hash(bytes[5]),"12e2a5f6833630603947d9e327cd3676c26af0b0cf7a15c6899d0b5815f4e4ed","exact paired native preparation");
var prep=SourceTerryForwardJumpPrepProgram.Parse(bytes[4]);
var det=SourceOrderedDetectorProgram.Parse(bytes[6],Hash(bytes[6]),bytes[7]);
var opening=SourceOrderedOpeningBodyProgram.Parse(bytes[8],Hash(bytes[8]),det);
var clock=SourceOpeningPhysicalCommandClock.Parse(bytes[9],Hash(bytes[9]),det,opening);
var flight=SourceTerryForwardFlightProgram.Parse(bytes[0],bytes[1],bytes[10]);
for(int i=0;i<3;i++){var x=(byte[])bytes[i==2?10:i].Clone();x[0]^=1;
 if(i==0)Refuse(()=>SourceTerryForwardFlightProgram.Parse(x,bytes[1],bytes[10]),"unreviewed flight source");
 if(i==1)Refuse(()=>SourceTerryForwardFlightProgram.Parse(bytes[0],x,bytes[10]),"unreviewed push source");
 if(i==2)Refuse(()=>SourceTerryForwardFlightProgram.Parse(bytes[0],bytes[1],x),"unreviewed prior opening geometry");}
using var native=JsonDocument.Parse(bytes[2]);using var pushesDoc=JsonDocument.Parse(bytes[3]);using var prior=JsonDocument.Parse(bytes[5]);
Eq(N(native.RootElement,"rounds"),2,"two prior captures");Eq(N(pushesDoc.RootElement,"rounds"),2,"two collision captures");Eq(S(native.RootElement,"nativeManifest"),S(pushesDoc.RootElement,"nativeManifest"),"same native manifest");
foreach(var c in native.RootElement.GetProperty("cases").EnumerateArray()){
 string route=S(c,"route");var old=prior.RootElement.GetProperty("cases").EnumerateArray().Single(x=>S(x,"route")==route);
 var push=pushesDoc.RootElement.GetProperty("cases").EnumerateArray().Single(x=>S(x,"route")==route).GetProperty("ticks").EnumerateArray().ToDictionary(x=>N(x,"tick"));
 int seat=N(c,"jumper");Eq(seat,N(old,"jumper"),route+" same physical seat");
 var frontier=Pose(old.GetProperty("frontier"));var physical=c.GetProperty("physical").EnumerateArray().Select(x=>(InputBits)x.GetInt32()).ToArray();
 Eq(L(physical.Take(372)),L(old.GetProperty("physical").EnumerateArray().Select(x=>(InputBits)x.GetInt32())),route+" actual same physical prefix");
 var inputClock=clock.Empty(seat);var active=new Dictionary<int,string[]>();
 for(int i=0;i<=N(c,"landing");i++){
  Eq((physical[i]&~(InputBits.Up|InputBits.Left|InputBits.Right))==0,true,route+" no attack/down in admitted input");
  inputClock=clock.Sample(inputClock,new(physical[i],frontier.Facing));var names=clock.Active(inputClock).ToArray();Eq(names.Contains("jump"),false,route+" no superjump");
  if(i>=366)active.Add(i,names);
 }
 SourceTerryJumpPrepCursor? jc=null;SourceTerryJumpPrepStep? launch=null;
 foreach(var t in old.GetProperty("ticks").EnumerateArray()){
  int ti=N(t,"tick");var names=active[ti];var peer=Pose(t.GetProperty("peer"));
  var f=new SourceTerryJumpPrepInput(names.Contains("holdfwd"),names.Contains("holdback"),names.Contains("holdup"),names.Contains("holddown"),names.Contains("jump"),true,N(t,"human"),peer.X,peer.Facing);
  jc??=prep.Begin(frontier,f);launch=prep.Step(jc,f);Observe(launch.End,t.GetProperty("end"),route+" prep "+ti);jc=launch.Next;prepTicks++;
 }
 if(pairPrepSuite!=null){var earlier=pairWalkSuite?.Run(route,seat,physical);var initial=pairCrouchSuite?.Run(route,seat,physical,earlier);var pair=pairPrepSuite.Run(route,seat,physical,active,launch!,initial);var landed=crossingSuite!.Run(c,pair.Launch,physical,pair.Peer);pairReleaseSuite?.Run(route,seat,physical,landed);}
 else crossingSuite?.Run(c,launch!,physical);
 var cursor=flight.Begin(launch!);Observe(cursor.Pose,c.GetProperty("frontier"),route+" computed F371 launch");
 Refuse(()=>flight.Begin(launch! with{SystemDirection=1}),route+" unproved launch bank");
 Refuse(()=>flight.Begin(launch! with{End=launch!.End with{Vx=0}}),route+" corrupt launch speed");
 foreach(var t in c.GetProperty("ticks").EnumerateArray()){
  int tick=N(t,"tick");if(tick>N(c,"landing"))break;string tag=route+":"+tick;
  var names=active[tick];var nativeNames=t.GetProperty("names").EnumerateArray().Select(x=>x.GetString()!).ToArray();
  foreach(string n in new[]{"holdfwd","holdback","holdup","holddown","jump"})Eq(names.Contains(n),nativeNames.Contains(n),tag+" physical "+n);
  Observe(cursor.Pose,t.GetProperty("pre"),tag+" carried pre-body");
  var b=t.GetProperty("bodies")[0];Observe(cursor.Pose,b,tag+" no header rerun");
  var hasPush=push.TryGetValue(tick,out var q);SourceTerryJumpPose? peerInput=hasPush?Pose(q.GetProperty("peerpreCollision").GetProperty("pose")):null;
  var input=new SourceTerryFlightInput((int)physical[tick],N(t,"human"),peerInput);
  var s=flight.Step(cursor,input);Observe(s.Body,b,tag+" executed positive body");Eq(J(flight.Step(Rest(cursor),Rest(input))),J(s),tag+" deterministic restore");restores++;ticks++;
  Refuse(()=>flight.Step(cursor,input with{Physical=2}),tag+" unsupported down");
  Refuse(()=>flight.Step(cursor,input with{Human=1}),tag+" external AI");
  Refuse(()=>flight.Step(cursor with{Pose=cursor.Pose with{Time=cursor.Pose.Time+1}},input),tag+" clock corruption");
  Refuse(()=>flight.Step(cursor with{Pose=cursor.Pose with{Vy=cursor.Pose.Vy+0.25f}},input),tag+" gravity corruption");
  Refuse(()=>flight.Step(cursor with{Pose=cursor.Pose with{X=cursor.Pose.X+1}},input),tag+" horizontal carry corruption");
  if(hasPush){
   Eq(s.FloorEntry==null,true,tag+" no early floor");Eq(s.Next!=null,true,tag+" continued cursor");
   Observe(s.Action!,t.GetProperty("action"),tag+" integrated action");Observe(s.Action!,q.GetProperty("jumppreCollision").GetProperty("pose"),tag+" collision pre");
   foreach(string row in new[]{"jumppreCollision","peerpreCollision","jumppostCollision","peerpostCollision"}){var x=q.GetProperty(row);Eq(x.GetProperty("scale").GetUInt32(),1065353216u,tag+" unit scale");Eq(B(x,"noContact"),true,tag+" no hit");}
   Eq(s.Draw,N(q.GetProperty("jumppreCollision"),"draw"),tag+" AIR display selected");
   Eq(J(s.JumpClsn),q.GetProperty("jumppreCollision").GetProperty("clsn2").GetRawText(),tag+" original jumper Clsn2");
   Eq(J(s.PeerClsn),q.GetProperty("peerpreCollision").GetProperty("clsn2").GetRawText(),tag+" original peer Clsn2");
   Observe(s.PostCollision!,q.GetProperty("jumppostCollision").GetProperty("pose"),tag+" both-side push");
   Observe(s.PeerPostCollision!,q.GetProperty("peerpostCollision").GetProperty("pose"),tag+" peer post collision");
   Observe(s.Next!.Pose,t.GetProperty("end"),tag+" end after animation tick");Eq(t.GetProperty("sites").GetArrayLength(),0,tag+" no reached positive site");
   Eq(N(t.GetProperty("action"),"rng"),N(b,"rng"),tag+" no local positive RNG draw");
   if(s.PushOverlap>0)pushes++;
   Refuse(()=>flight.Step(cursor,input with{Peer=null}),tag+" no peer collision frontier");
   Refuse(()=>flight.Step(cursor,input with{Peer=peerInput! with{Y=-1}}),tag+" unsupported airborne peer");
   cursor=s.Next!;
  }else{
   Eq(tick,N(c,"landing"),tag+" genuine floor event");Eq(s.Next==null&&s.Action==null&&s.PostCollision==null,true,tag+" no fabricated landing body");
   Eq(s.FloorEntry!=null,true,tag+" floor generated");
   Observe(s.FloorEntry!,t.GetProperty("transitions")[0],tag+" physics before state52 header");
   Eq(N(t.GetProperty("transitions")[0],"rng"),N(b,"rng"),tag+" no local RNG");Eq(s.FloorEntry!.State,52,tag+" floor transition state");floors++;
   if(route.EndsWith("shortjump"))shorts++;else normal++;
   Refuse(()=>flight.Step(cursor,input with{Peer=frontier}),tag+" no after-floor collision authority");
   landingSuite?.Run(c,s,physical);
  }
 }
}
Eq(prepTicks,24,"actual prior preparation integration");Eq(ticks,130,"actual flight updates");Eq(restores,130,"actual restores");Eq(pushes,14,"seven push frames mirrored");Eq(floors,4,"all floor entries");Eq(normal,2,"normal route mirrors");Eq(shorts,2,"short route mirrors");
Console.WriteLine($"Q250 FLIGHT PASS: {prepTicks} preparation ticks, {ticks} actual flight ticks/{restores} restores, {pushes} original air-ground push updates, {floors} floor entries, {normal} held and {shorts} tap routes; {checks} checks, {rejections} refusals. Landing body, peer body and full negative-state scheduler remain outside scope.");

landingSuite?.Finish();

crossingSuite?.Finish();
pairPrepSuite?.Finish();
pairCrouchSuite?.Finish();
pairWalkSuite?.Finish();
pairReleaseSuite?.Finish();
