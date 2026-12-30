using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

void Check(bool condition,string reason){if(!condition)throw new InvalidDataException(reason);}
int N(string s)=>int.Parse(s,CultureInfo.InvariantCulture);
uint B(string s)=>BitConverter.SingleToUInt32Bits(float.Parse(s,CultureInfo.InvariantCulture));
var wire=File.ReadAllBytes(args[0]);const string sha="c0baf84e56cc897328c35771fa916ec3d6751ac3fc2655eedaa562717fa4b982";
Check(Convert.ToHexString(SHA256.HashData(wire)).Equals(sha,StringComparison.OrdinalIgnoreCase),"product digest");
var program=SourceFollowupProgram.Parse(wire,sha);
var binding=File.ReadAllBytes(args[1]);var pair=File.ReadAllBytes(args[2]);var gateWire=File.ReadAllBytes(args[3]);
const string gateHash="962518a393e54270ff91174465bd912aa28bfdb99382192764e50356ff7d7d74";
var gate=SourceBorrowedContactGate.Parse(gateWire,gateHash,pair,binding);
using var product=JsonDocument.Parse(wire);
Check(Convert.ToHexString(SHA256.HashData(binding)).Equals(product.RootElement.GetProperty("contactSha256").GetString(),StringComparison.OrdinalIgnoreCase),"unlinked source chain to borrow contact");
var archive=product.RootElement.GetProperty("archive").GetString()!;
var corrupt=wire.ToArray();corrupt[0]^=1;
try{SourceFollowupProgram.Parse(corrupt,sha);throw new InvalidDataException("accepted altered product");}catch(ArgumentException){}
int linked=0;
int cases=0,frames=0,positionVerified=0,positionRefused=0,negative=0,transitions=0;
foreach(var file in args.Skip(4).Where(f=>!f.Contains("root-no-a")&&!f.Contains("follow-no-a")&&!f.Contains("follow-late-a"))){
 var rows=File.ReadLines(file).Where(l=>l.StartsWith("Q80 ")).Select(l=>l.Split(' ',StringSplitOptions.RemoveEmptyEntries).Skip(2).ToDictionary(x=>x.Split('=',2)[0],x=>x.Split('=',2)[1].Split('/'))).ToArray();
 int begin=Array.FindIndex(rows,x=>N(x["A"][0])==1550);
 Check(begin>10,"missing root route");
 var end=Array.FindIndex(rows,begin,x=>N(x["D"][0])==5620);
 Check(end>begin,"missing third contact");
 int firstInput=begin-6;
 var facing=N(rows[begin-1]["A"][9]);var clock=program.Empty(facing);
 for(int i=firstInput-2;i<begin;i++){
  clock=program.Scan(clock,N(rows[i]["input"][0]));
  Check(!clock.RootActive,"premature root command");
 }
 var start=program.Scan(clock,N(rows[begin]["input"][0]));
 Check(start.RootActive,"root physical command not recognized: "+file);
 var prefix=rows[(begin-8)..(begin+1)].Select(r=>N(r["input"][0])).ToArray();
 var rootX=B(rows[begin-1]["A"][5]);
 var cursor=program.EnterFromPhysical(facing,prefix,rootX,true,2);var history=new List<SourceFollowupSample>();
 bool position=true;
 int priorState=1550;
 for(int i=begin;i<=end;i++){
  var a=rows[i]["A"];var row=rows[i];var previous=rows[i-1];
  int hit=N(row["pause"][0])>0&&N(previous["pause"][0])==0?N(row["hitdef"][0]):0;
  if(i==end&&position){
   // The third HitDef enters through Q278 from calculated actor position; receiver pose/eligibility still caller-owned.
   var pending=program.Step(cursor,N(row["input"][0]),0);var d=row["D"];var da=previous["D"];
   var candidate=new SourceBorrowedContactCandidate(archive,archive,pending.State,pending.Animation,cursor.Time,pending.DrawElement,hit,
       pending.X,0,facing,N(row["mode"][0]),N(da[0]),N(d[2]),N(d[11]),N(d[4]),B(d[5]),B(d[7]),N(d[9]),true,true,false,false,false,0,0,0);
   var e=gate.Admit(candidate);
   Check(e.PeerX==pending.X&&e.PeerVX==pending.VX&&e.PeerTime==pending.Time&&e.PeerPause==N(row["pause"][0]),"source-predicted contact handoff");
   linked++;
  }
  if(i==begin)cursor=program.AdvanceEntered(cursor,hit);
  else {var restored=JsonSerializer.Deserialize<SourceFollowupCursor>(JsonSerializer.Serialize(cursor))!;
   var next=program.Step(cursor,N(row["input"][0]),hit);
   Check(next==program.Step(restored,N(row["input"][0]),hit),"deterministic restored step");cursor=next;}
  var label=file+":"+i;
  Check(cursor.State==N(a[0])&&cursor.Animation==N(a[2])&&B(a[7])==0&&cursor.Time==N(a[1])&&cursor.Element==N(a[10])&&cursor.DrawElement==N(a[11]),"source state/AIR clock "+label);
  Check(cursor.VX==B(a[6])&&cursor.Follow==N(row["follow"][0])&&cursor.Pause==N(row["pause"][0]),"source motion/latch/pause "+label);
  Check(cursor.Attacking==(N(a[12])==131072),"source move type "+label);
  Check(cursor==JsonSerializer.Deserialize<SourceFollowupCursor>(JsonSerializer.Serialize(cursor)),"cursor restore "+label);
  history.Add(new(N(row["input"][0]),hit));
  Check(program.VerifyReplay(facing,prefix,rootX,true,2,history,cursor)==cursor,"independently replay-authenticated receipt");
  if(cursor.X!=B(a[5]))position=false;
  if(cursor.State!=priorState){transitions++;priorState=cursor.State;}
  frames++;
 }
 Check(cursor.State==1552&&cursor.Time==14,"third contact boundary");
 bool near=file.Contains("gap-50-")||file.Contains("physical-");
 Check(position!=near,"incorrect free-motion position certification "+file);
 if(position)positionVerified++;else positionRefused++;
 cases++;
 // Mutation: remove the A edge in root command. It must not authorize entry.
 var broken=program.Scan(clock,N(rows[begin]["input"][0])&~16);
 Check(!broken.RootActive,"root accepted missing button");
 var brokenPrefix=prefix.ToArray();brokenPrefix[^1]&=~16;
 try{program.EnterFromPhysical(facing,brokenPrefix,rootX,true,2);throw new InvalidDataException("entered without command");}catch(ArgumentException){negative++;}
 try{program.EnterFromPhysical(facing,prefix,rootX,false,2);throw new InvalidDataException("entered without root authority");}catch(ArgumentException){negative++;}
 try{program.AdvanceEntered(program.EnterFromPhysical(facing,prefix,rootX,true,2),30);throw new InvalidDataException("accepted early contact");}catch(ArgumentException){negative++;}
 try{program.VerifyReplay(facing,prefix,rootX,true,2,history,cursor with{Follow=0});throw new InvalidDataException("accepted forged latch");}catch(ArgumentException){negative++;}
 try{program.VerifyReplay(facing,prefix,rootX,true,2,history,cursor with{X=0});throw new InvalidDataException("accepted forged position");}catch(ArgumentException){negative++;}
}
Check(linked==positionVerified,"position-admitted host count");
Console.WriteLine($"{linked} computed actor-to-existing contact handoffs; {cases} physical chains, {frames} independent actor clocks/velocities/restores, {transitions} ordered follow-ups, {positionVerified} exact free-motion positions, {positionRefused} external push paths refused, {negative} invalid gates rejected");

int negativeTapes=0,negativeTicks=0;
foreach(var file in args.Skip(4).Where(f=>f.Contains("root-no-a")||f.Contains("follow-no-a")||f.Contains("follow-late-a"))){
 var rows=File.ReadLines(file).Where(l=>l.StartsWith("Q80 ")).Select(l=>l.Split(' ',StringSplitOptions.RemoveEmptyEntries).Skip(2).ToDictionary(x=>x.Split('=',2)[0],x=>x.Split('=',2)[1].Split('/'))).ToArray();
 if(file.Contains("root-no-a")){
  var clock=program.Empty(N(rows[311]["A"][9]));
  for(int i=310;i<=318;i++)clock=program.Scan(clock,N(rows[i]["input"][0]));
  Check(!clock.RootActive&&rows.All(r=>N(r["A"][0])!=1550),"root mutation admitted");
 }else{
  int begin=Array.FindIndex(rows,r=>N(r["A"][0])==1550);
  Check(begin>10,"missing genuine root");
  var clock=program.Empty(N(rows[begin-1]["A"][9]));
  for(int i=begin-8;i<=begin;i++)clock=program.Scan(clock,N(rows[i]["input"][0]));
  var cursor=program.EnterFromPhysical(N(rows[begin-1]["A"][9]),rows[(begin-8)..(begin+1)].Select(r=>N(r["input"][0])).ToArray(),B(rows[begin-1]["A"][5]),true,2);
  for(int i=begin;i<rows.Length&&rows[i]["A"][0]=="1550";i++){
   var r=rows[i];var a=r["A"];int hit=N(r["pause"][0])>0&&N(rows[i-1]["pause"][0])==0?N(r["hitdef"][0]):0;
   cursor=i==begin?program.AdvanceEntered(cursor,hit):program.Step(cursor,N(r["input"][0]),hit);
   Check(cursor.State==1550&&cursor.Animation==N(a[2])&&B(a[7])==0&&cursor.Time==N(a[1])&&cursor.Element==N(a[10])&&cursor.DrawElement==N(a[11])&&cursor.VX==B(a[6])&&cursor.Follow==N(r["follow"][0])&&cursor.Pause==N(r["pause"][0]),"negative chain state diverged "+file+":"+i);
   negativeTicks++;
  }
  Check(rows.All(r=>N(r["A"][0])!=1551&&N(r["A"][0])!=1552),"negative sequence transitioned");
 }
 negativeTapes++;
}
Console.WriteLine($"{negativeTapes} negative physical tapes, {negativeTicks} rejected-follow-up actor ticks");
