using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Take(12).Select(File.ReadAllBytes).ToArray();var stage=new StageDefinition(-500,500,0,0);
var old=SourceRugalOwnedSession.ParseWideUnifiedNormals(d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7],d[8],d[9],d[10],d[11]);
var factory=typeof(SourceRugalOwnedSession).GetMethod("ParseWideContinuousNormals")??throw new Exception("Missing actual continuous source authority");
var program=(SourceRugalOwnedSession)factory.Invoke(null,d.Cast<object>().ToArray())!;
var host=BattleSimulation.ForRugalOwned(program,stage);var oldHost=BattleSimulation.ForRugalOwned(old,stage);
int cases=0,pre=0,tail=0,refusals=0,payments=0;var samples=new List<object>();
void Check(bool b,string msg){if(!b)throw new Exception(msg);}
void Reject(Action cb){try{cb();throw new Exception("unproved continued input/snapshot accepted");}catch(Exception ex)when(ex is ArgumentException or JsonException){refusals++;}}
string Norm(BattleState s){var j=JsonNode.Parse(BattleCheckpoint.Write(s))!;j.AsObject().Remove("RootSchema");void Visit(JsonNode? n){if(n is JsonObject o){if(o["WideNormalSet"] is JsonObject w)w.Remove("Continuous");foreach(var k in o.ToArray())Visit(k.Value);}else if(n is JsonArray a)foreach(var v in a)Visit(v);}Visit(j);return j.ToJsonString();}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(var route in new[]{(200,70f),(205,40f),(210,70f),(215,40f),(220,70f),(225,40f),(230,60f),(235,40f),(400,40f),(410,40f),(420,40f),(430,40f)}){
 var (action,gap)=route;int face=seat==0?1:-1;float left=MathF.Floor(gap/2);bool crouch=action>=400;
 var button=action switch{200 or 205 or 400=>InputBits.LightPunch,210 or 215 or 410=>InputBits.HeavyPunch,220 or 225 or 420=>InputBits.LightKick,_=>InputBits.HeavyKick};
 var neutral=crouch?InputBits.Down:InputBits.None;var command=button|neutral;
 var s=host.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80);var oldState=oldHost.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80);
 var hits=new List<int>();bool done=false;
 FrameInput In(InputBits raw)=>new(s.Frame,seat==0?raw:0,seat==1?raw:0);
 void Tick(InputBits raw){var i=In(raw);var a=host.Step(s,i);var b=host.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i);var c=oldHost.Step(oldState,i);
  Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&a.Events.SequenceEqual(b.Events),"pre-return restore");Check(Norm(a.State)==Norm(c.State)&&a.Events.SequenceEqual(c.Events),"pre-return legacy unchanged");s=a.State;oldState=c.State;pre++;
  foreach(var e in a.Events.Where(e=>e.Type==BattleEventType.Hit)){hits.Add(e.Amount);payments++;}
  var t=s.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!;
  done=t.Cursor?.Returned==true&&(t.Trip?.Cursor.TerminalRequested==true||t.Second?.Clock.Reaction.TerminalRequested==true||t.Second==null&&t.Receiver?.Clock.Reaction.TerminalRequested==true);
 }
 for(int i=0;i<30;i++)Tick(InputBits.None);if(crouch)for(int i=0;i<8;i++)Tick(InputBits.Down);Tick(command);
 for(int i=0;i<150&&!done;i++)Tick(neutral);Check(done&&hits.Count==(action is 215 or 230 or 235?2:1),"terminal source coverage");
 Reject(()=>oldHost.Step(oldState,In(neutral)));Reject(()=>oldHost.Step(s,In(neutral)));
 var start=s.Fighter(seat).SourceRugalOwnedHost!;int first=s.Frame;
 int life=s.Fighter(1-seat).Health,power=s.Fighter(seat).Power,otherPower=s.Fighter(1-seat).Power;
 int idle= (start.WideNormalSet!.Trip?.Idle??start.WideNormalSet.Second?.Idle??start.WideNormalSet.Idle)!.Value.Time;
 for(int tick=1;tick<=16;tick++){
  var i=In(neutral);var wire=BattleCheckpoint.Write(s);var a=host.Step(s,i);var b=host.Step(BattleCheckpoint.Read(wire),i);
  Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&a.Events.Count==0&&b.Events.Count==0,"continued restore or payment");
  s=a.State;tail++;var f=s.Fighter(seat).SourceRugalOwnedHost!;var t=JsonSerializer.SerializeToElement(f.WideNormalSet!);var x=t.GetProperty("Tail");
  Check(s.Frame==first+tick&&f.Global.Random.Draws==start.Global.Random.Draws+3*tick&&f.Global.ExtraDraws==start.Global.ExtraDraws&&f.Motion.State==(crouch?11:0)&&f.Motion.Time==start.Motion.Time+tick&&f.Motion.PositionX==start.Motion.PositionX&&f.PeerX==start.PeerX,"source clock/position continuity");
  Check(s.Fighter(1-seat).Health==life&&s.Fighter(seat).Power==power&&s.Fighter(1-seat).Power==otherPower&&s.Fighter(1-seat).LogicState==FighterLogicState.Standing&&s.Fighter(1-seat).LogicStateTicks==idle+tick,"continuous projection");
  Check(x.GetProperty("Ticks").GetInt32()==tick&&x.GetProperty("Peer").GetProperty("Time").GetInt32()==idle+tick,"owned quiet source cursor");
  if(action==430){Check(x.GetProperty("WakeBody").GetInt32()==Math.Max(0,3-tick)&&x.GetProperty("WakeThrow").GetInt32()==Math.Max(0,12-tick),"native wake timer aging");}
  if(tick==8){
    var snapshot=BattleCheckpoint.Write(s);var next=In(neutral);
    Check((string?)JsonNode.Parse(snapshot)!["RootSchema"]=="Q119/C/ActualRugalContinuousNormals","continuous authority schema");
    foreach(var field in new[]{"Ticks","WakeBody","Origin","Peer","RootSchema"}){
      var tree=JsonNode.Parse(snapshot)!;var t0=tree["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]!["WideNormalSet"]!["Tail"]!;
      if(field=="Ticks")t0["Ticks"]=10;else if(field=="WakeBody")t0["WakeBody"]=99;else if(field=="Origin")t0["Origin"]!["WideNormalSet"]!.AsObject().Remove("Continuous");else if(field=="Peer")t0["Peer"]!["Time"]=99;else tree["RootSchema"]="Q118/C/ActualRugalUnifiedNormals";
      Reject(()=>{var bad=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree));host.Step(bad,next);});
    }
    Reject(()=>host.Step(s,In(command)));
  }
 }
 samples.Add(new{seat,seed,action,gap,first,final=s.Frame,life,power,otherPower,idle,bank=s.Fighter(seat).SourceRugalOwnedHost!.Global.IntBank.ToArray(),random=s.SourceRandom});cases++;
 Console.WriteLine($"seat={seat} seed={seed} state={action} neutral=16, frame={s.Frame}, life={life}, power={power}/{otherPower}");
}
Check(cases==48&&tail==768&&refusals==384,"continuous route coverage");File.WriteAllBytes(args[12],JsonSerializer.SerializeToUtf8Bytes(samples));
Console.WriteLine($"Actual continuous {cases} routes {pre} pre-terminal differential restores {tail} post-terminal restores {payments} original payments {refusals} rejects");
