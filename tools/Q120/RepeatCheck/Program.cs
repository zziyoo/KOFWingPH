using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Take(12).Select(File.ReadAllBytes).ToArray();var stage=new StageDefinition(-500,500,0,0);
var old=SourceRugalOwnedSession.ParseWideContinuousNormals(d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7],d[8],d[9],d[10],d[11]);
var factory=typeof(SourceRugalOwnedSession).GetMethod("ParseWideRepeatedNormal")??throw new Exception("Missing actual repeated original normal authority");
var p=(SourceRugalOwnedSession)factory.Invoke(null,d.Cast<object>().ToArray())!;
var host=BattleSimulation.ForRugalOwned(p,stage);var oldHost=BattleSimulation.ForRugalOwned(old,stage);
int routes=0,pre=0,steps=0,refusals=0,events=0,far=0,contacts=0;var receipt=new List<object>();
void Check(bool yes,string msg){if(!yes)throw new Exception(msg);}
void Refuse(Action cb){try{cb();throw new Exception("unproved repeat accepted");}catch(Exception ex)when(ex is ArgumentException or JsonException){refusals++;}}
string Norm(BattleState s){var j=JsonNode.Parse(BattleCheckpoint.Write(s))!;j.AsObject().Remove("RootSchema");void Visit(JsonNode? n){if(n is JsonObject o){if(o["WideNormalSet"] is JsonObject w)w.Remove("RepeatOwned");foreach(var k in o.ToArray())Visit(k.Value);}else if(n is JsonArray a)foreach(var v in a)Visit(v);}Visit(j);return j.ToJsonString();}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(float gap in new[]{70f,85f,104f}){
 int face=seat==0?1:-1;float left=MathF.Floor(gap/2);var s=host.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80);var oldState=oldHost.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80);var hits=new List<int>();
 FrameInput In(InputBits raw)=>new(s.Frame,seat==0?raw:0,seat==1?raw:0);
 void Before(InputBits raw){var i=In(raw);var a=host.Step(s,i);var b=host.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i);var c=oldHost.Step(oldState,i);Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&a.Events.SequenceEqual(b.Events)&&Norm(a.State)==Norm(c.State)&&a.Events.SequenceEqual(c.Events),"pre-repeat exact state");s=a.State;oldState=c.State;pre++;foreach(var e in a.Events.Where(x=>x.Type==BattleEventType.Hit)){hits.Add(e.Amount);events++;}}
 for(int i=0;i<30;i++)Before(InputBits.None);Before(InputBits.LightPunch);
 for(int i=0;i<100;i++){var t=s.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!;if(t.Cursor?.Returned==true&&t.Idle!=null)break;Before(InputBits.None);}
 for(int i=0;i<16;i++)Before(InputBits.None);
 int firstLife=s.Fighter(1-seat).Health,firstPower=s.Fighter(seat).Power,firstOther=s.Fighter(1-seat).Power;var entry=s.Fighter(seat).SourceRugalOwnedHost!;var entryFrame=s.Frame;
 Check(hits.Count==1&&firstLife==1200-hits[0]&&firstPower==59&&firstOther==15,"first paid epoch");var next=In(InputBits.LightPunch);
 Refuse(()=>oldHost.Step(oldState,next));Refuse(()=>oldHost.Step(s,next));
 if(gap!=70){Refuse(()=>host.Step(s,next));far++;continue;}
 bool done=false,proved=false;int? actorReturn=null,peerReturn=null;int contactFrame=-1,ae=0,he=0;uint? ox=null,oy=null;
 for(int t=0;t<80&&!done;t++){
   var i=In(t==0?InputBits.LightPunch:InputBits.None);var a=host.Step(s,i);var b=host.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i);
   Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&a.Events.SequenceEqual(b.Events),"second episode restore");s=a.State;steps++;
   var f=s.Fighter(seat).SourceRugalOwnedHost!;var w=JsonSerializer.SerializeToElement(f.WideNormalSet!);var r=w.GetProperty("Repeat");var cursor=r.GetProperty("Cursor");
   Check(cursor.GetProperty("OriginalState").GetInt32()==200&&f.Global.Random.InitialSeed==entry.Global.Random.InitialSeed&&f.Global.Random.Draws>entry.Global.Random.Draws&&f.Motion.PositionX==entry.Motion.PositionX,"source ownership/position/RNG");
   foreach(var evt in a.Events.Where(x=>x.Type==BattleEventType.Hit)){Check(evt.MoveId=="source-state-200","repeat event identity");hits.Add(evt.Amount);events++;}
   if(!proved&&r.TryGetProperty("Contact",out var c)&&c.ValueKind!=JsonValueKind.Null){
     proved=true;contacts++;contactFrame=c.GetProperty("Frame").GetInt32();ae=c.GetProperty("AttackElement").GetInt32();he=c.GetProperty("ReceiverElement").GetInt32();
     var g=c.GetProperty("Geometry");Check(g.GetProperty("Hit").GetBoolean()&&contactFrame==entryFrame+6&&ae==4&&he==3&&f.Global.FloatBank[20]==BitConverter.SingleToUInt32Bits(1f),"actual new contact clock, source AIR and reset damage factor");ox=g.GetProperty("OverlapX").GetUInt32();oy=g.GetProperty("OverlapY").GetUInt32();Check(ox==1096862776u&&oy==1106771968u,"actual overlap matches prior independent geometry witness");
     var wire=BattleCheckpoint.Write(s);Check((string?)JsonNode.Parse(wire)!["RootSchema"]=="Q120/C/ActualRugalRepeatedNormal","repeat root schema");
     foreach(var field in new[]{"Steps","Entry","Contact","Cursor","RootSchema"}){
       var tree=JsonNode.Parse(wire)!;var q=tree["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]!["WideNormalSet"]!["Repeat"]!;
       if(field=="Steps")q["Steps"]=999;else if(field=="Entry")q["Entry"]!["WideNormalSet"]!.AsObject().Remove("RepeatOwned");else if(field=="Contact")q["Contact"]!["ReceiverElement"]=99;else if(field=="Cursor")q["Cursor"]!["Time"]=99;else tree["RootSchema"]="Q119/C/ActualRugalContinuousNormals";
       Refuse(()=>{var bad=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree));host.Step(bad,In(InputBits.None));});
     }
   }
   if(cursor.GetProperty("Returned").GetBoolean())actorReturn??=s.Frame;
   if(r.TryGetProperty("Idle",out var idle)&&idle.ValueKind!=JsonValueKind.Null)peerReturn??=s.Frame;
   done=actorReturn!=null&&peerReturn!=null;
 }
 Check(proved&&done&&hits.Count==2&&s.Fighter(1-seat).Health==firstLife-hits[1]&&s.Fighter(seat).Power==118&&s.Fighter(1-seat).Power==30,"two genuine payments and returns");
 Refuse(()=>host.Step(s,In(InputBits.None)));routes++;
 receipt.Add(new{seat,seed,gap,entryFrame,contactFrame,ae,he,ox,oy,hits,actorReturn,peerReturn,life=s.Fighter(1-seat).Health,power=s.Fighter(seat).Power,other=s.Fighter(1-seat).Power});
 Console.WriteLine($"seat={seat} seed={seed} repeated damage={string.Join(',',hits)} contact={contactFrame} elements={ae}/{he} returns={actorReturn}/{peerReturn} life={s.Fighter(1-seat).Health}");
}
Check(routes==4&&far==8&&contacts==4&&events==16&&refusals==56,"repeat scenario coverage");
File.WriteAllBytes(args[12],JsonSerializer.SerializeToUtf8Bytes(receipt));Console.WriteLine($"Actual repeat {routes} complete routes, {pre} pre-repeat differential restores, {steps} second restores, {events} source events including first-only controls, {refusals} refusals, {far} far repeats refused");
