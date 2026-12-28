using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Take(12).Select(File.ReadAllBytes).ToArray();var stage=new StageDefinition(-500,500,0,0);
var old=SourceRugalOwnedSession.ParseWideContinuousNormals(d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7],d[8],d[9],d[10],d[11]);
var factory=typeof(SourceRugalOwnedSession).GetMethod("ParseWideRepeatMatrix")??throw new Exception("Missing source repeat matrix authority");
var p=(SourceRugalOwnedSession)factory.Invoke(null,d.Cast<object>().ToArray())!;
var host=BattleSimulation.ForRugalOwned(p,stage);var oldHost=BattleSimulation.ForRugalOwned(old,stage);
var geometry=SourceReactionGeometry.Parse(d[10]);var bytes=File.ReadAllBytes(args[12]);
if(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()!="fdfbe01f4eb9a2227e7684a9b2d99acf41e5cad3dd9c5d6f772bebe157ec8bdc")throw new Exception("wrong independent candidate file");
using var candidates=JsonDocument.Parse(bytes);int chosenSeat=args.Length>14?int.Parse(args[14]):-1,seed=args.Length>15?int.Parse(args[15]):1;
int filterFirst=args.Length>16?int.Parse(args[16]):-1,filterSecond=args.Length>17?int.Parse(args[17]):-1;
int cases=0,pre=0,steps=0,hits=0,refusals=0,failures=0;var receipts=new List<object>();var errors=new List<object>();
void Check(bool x,string label){if(!x)throw new Exception(label);}
void Reject(Action call){try{call();throw new Exception("unproved route accepted");}catch(Exception e)when(e is ArgumentException or JsonException){refusals++;}}
string Norm(BattleState s){var j=JsonNode.Parse(BattleCheckpoint.Write(s))!;j.AsObject().Remove("RootSchema");void Walk(JsonNode? n){if(n is JsonObject o){if(o["WideNormalSet"] is JsonObject w){w.Remove("RepeatOwned");w.Remove("RepeatMatrix");}foreach(var k in o.ToArray())Walk(k.Value);}else if(n is JsonArray a)foreach(var v in a)Walk(v);}Walk(j);return j.ToJsonString();}
foreach(var witness in candidates.RootElement.EnumerateArray()){
 int seat=witness.GetProperty("seat").GetInt32(),first=witness.GetProperty("first").GetInt32(),second=witness.GetProperty("second").GetInt32();
 if(chosenSeat>=0&&seat!=chosenSeat||filterFirst>=0&&first!=filterFirst||filterSecond>=0&&second!=filterSecond)continue;
 try{
 float gap=witness.GetProperty("gap").GetSingle();int face=seat==0?1:-1;float half=MathF.Floor(gap/2);bool down=first>=400;var neutral=down?InputBits.Down:InputBits.None;
 InputBits button=first switch{200 or 205 or 400=>InputBits.LightPunch,210 or 215 or 410=>InputBits.HeavyPunch,220 or 225 or 420=>InputBits.LightKick,_=>InputBits.HeavyKick};
 InputBits next=(InputBits)witness.GetProperty("raw").GetInt32();
 var s=host.CreateRugalOwnedStart(seat,-half*face,(gap-half)*face,false,seed,3,80);var oldState=oldHost.CreateRugalOwnedStart(seat,-half*face,(gap-half)*face,false,seed,3,80);
 var firstHits=new List<int>();bool done=false;FrameInput In(InputBits raw)=>new(s.Frame,seat==0?raw:0,seat==1?raw:0);
 void Before(InputBits raw){var i=In(raw);var a=host.Step(s,i);var b=host.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i);var c=oldHost.Step(oldState,i);Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&a.Events.SequenceEqual(b.Events)&&Norm(a.State)==Norm(c.State)&&a.Events.SequenceEqual(c.Events),"first episode exact restore");s=a.State;oldState=c.State;pre++;foreach(var evt in a.Events.Where(e=>e.Type==BattleEventType.Hit))firstHits.Add(evt.Amount);
 var t=s.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!;done=t.Cursor?.Returned==true&&(t.Trip?.Cursor.TerminalRequested==true||t.Second?.Clock.Reaction.TerminalRequested==true||t.Second==null&&t.Receiver?.Clock.Reaction.TerminalRequested==true);}
 for(int n=0;n<30;n++)Before(InputBits.None);if(down)for(int n=0;n<8;n++)Before(neutral);Before(button|neutral);for(int n=0;n<150&&!done;n++)Before(neutral);Check(done,"first terminal");
 for(int n=0;n<16;n++)Before(neutral);
 int beforeFrame=s.Frame;var entry=s.Fighter(seat).SourceRugalOwnedHost!;int beforeLife=s.Fighter(1-seat).Health,beforePower=s.Fighter(seat).Power,beforePeerPower=s.Fighter(1-seat).Power;
 Check(firstHits.Count==(first is 215 or 230 or 235?2:1)&&beforeLife==1200-firstHits.Sum(),"first payments");
 Reject(()=>oldHost.Step(oldState,In(next)));Reject(()=>oldHost.Step(s,In(next)));
 var latestHits=new List<int>();bool contact=false;int? actorReturn=null,receiverReturn=null;
 int ae=0,he=0,cf=0;uint ox=0,oy=0;int sourceDamage=0,newPower=0,newPeerPower=0;
 for(int n=0;n<90&&!(actorReturn.HasValue&&receiverReturn.HasValue);n++){
   var i=In(n==0?next:neutral);var a=host.Step(s,i);var b=host.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i);
   Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&a.Events.SequenceEqual(b.Events),"second epoch restore");
   s=a.State;steps++;
   var f=s.Fighter(seat).SourceRugalOwnedHost!;var r=JsonSerializer.SerializeToElement(f.WideNormalSet!).GetProperty("Repeat");var cursor=r.GetProperty("Cursor");
   Check(cursor.GetProperty("OriginalState").GetInt32()==second&&f.Global.Random.InitialSeed==entry.Global.Random.InitialSeed&&f.Global.Random.Draws>entry.Global.Random.Draws,"real source physical selection");
   foreach(var evt in a.Events.Where(e=>e.Type==BattleEventType.Hit)){Check(evt.MoveId==$"source-state-{second}","second event source");latestHits.Add(evt.Amount);hits++;}
   if(!contact&&r.TryGetProperty("Contact",out var c)&&c.ValueKind!=JsonValueKind.Null){
      contact=true;cf=c.GetProperty("Frame").GetInt32();ae=c.GetProperty("AttackElement").GetInt32();he=c.GetProperty("ReceiverElement").GetInt32();
      var g=c.GetProperty("Geometry");ox=g.GetProperty("OverlapX").GetUInt32();oy=g.GetProperty("OverlapY").GetUInt32();
      Check(cf==beforeFrame+witness.GetProperty("contactTick").GetInt32()-1&&ae==witness.GetProperty("ae").GetInt32()&&he==witness.GetProperty("he1").GetInt32()&&f.Global.FloatBank[20]==BitConverter.SingleToUInt32Bits(1f),"actual contact time, AIR and fresh factor");
      var overlap=geometry.Probe(second,ae,0,he,face,-face,BitConverter.UInt32BitsToSingle(f.Motion.PositionX),0,BitConverter.UInt32BitsToSingle(f.PeerX),0);
      Check(overlap.Hit&&overlap.OverlapX==ox&&overlap.OverlapY==oy,"actual displayed geometry");
      var h=c.GetProperty("Latch").GetProperty("Hit");sourceDamage=h.GetProperty("Damage").GetInt32();newPower=h.GetProperty("HitPower").GetInt32();newPeerPower=h.GetProperty("GivePower").GetInt32();
      var wire=BattleCheckpoint.Write(s);Check((string?)JsonNode.Parse(wire)!["RootSchema"]=="Q121/C/ActualRugalRepeatMatrix","matrix schema");
      foreach(var field in new[]{"RepeatMatrix","Entry","Clock","Cursor"}){
        var tree=JsonNode.Parse(wire)!;var tr=tree["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]!["WideNormalSet"]!;var q=tr["Repeat"]!;
        if(field=="RepeatMatrix")tr.AsObject().Remove("RepeatMatrix");else if(field=="Entry")q["Entry"]!["WideNormalSet"]!.AsObject().Remove("RepeatMatrix");else if(field=="Clock")q["Contact"]!["ReceiverElement"]=999;else q["Cursor"]!["Time"]=999;
        Reject(()=>{var bad=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree));host.Step(bad,In(neutral));});
      }
   }
   if(cursor.GetProperty("Returned").GetBoolean())actorReturn??=s.Frame;
   if(r.TryGetProperty("Idle",out var idle)&&idle.ValueKind!=JsonValueKind.Null)receiverReturn??=s.Frame;
 }
 Check(contact&&actorReturn!=null&&receiverReturn!=null&&latestHits.Count==1&&latestHits[0]==sourceDamage&&s.Fighter(1-seat).Health==beforeLife-sourceDamage&&s.Fighter(seat).Power==beforePower+newPower&&s.Fighter(1-seat).Power==beforePeerPower+newPeerPower,"actual cumulative return and payment");
 Reject(()=>host.Step(s,In(neutral)));cases++;
 receipts.Add(new{seat,seed,first,second,gap,beforeFrame,cf,ae,he,ox,oy,firstHits,latestHits,actorReturn,receiverReturn,life=s.Fighter(1-seat).Health,power=s.Fighter(seat).Power,peerPower=s.Fighter(1-seat).Power,actorX=s.Fighter(seat).SourceRugalOwnedHost!.Motion.PositionX,peerX=s.Fighter(seat).SourceRugalOwnedHost!.PeerX});
 Console.WriteLine($"OK seat={seat} seed={seed} {first}->{second} f{cf} hit={sourceDamage}, returns {actorReturn}/{receiverReturn}");
 }catch(Exception e){failures++;errors.Add(new{seat,seed,first,second,error=e.Message});Console.WriteLine($"FAIL seat={seat} seed={seed} {first}->{second}: {e.Message}\n{e.StackTrace}");}
}
File.WriteAllBytes(args[13],JsonSerializer.SerializeToUtf8Bytes(new{cases,pre,steps,hits,refusals,failures,receipts,errors}));
Console.WriteLine($"Matrix completed {cases} routes {pre} first restores {steps} new restores {hits} new payments {refusals} rejects, {failures} unresolved");
if(failures>0)Environment.ExitCode=1;
