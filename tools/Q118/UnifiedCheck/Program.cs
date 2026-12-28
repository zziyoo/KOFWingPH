using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Take(12).Select(File.ReadAllBytes).ToArray();
var stage=new StageDefinition(-500,500,0,0);
var factory=typeof(SourceRugalOwnedSession).GetMethod("ParseWideUnifiedNormals")??throw new Exception("Missing unified original normal host");
var unified=(SourceRugalOwnedSession)factory.Invoke(null,d.Cast<object>().ToArray())!;
var single=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],wideNormalSet:d[5],wideGeometry:d[6],widePeer:d[7],wideCrouch:d[8],wideSettlement:true,wideIdlePeer:d[9],wideEarlyReturn:true);
var doubleHit=SourceRugalOwnedSession.ParseWideTwoHitSet(d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7],d[8],d[9],d[10]);
var trip=SourceRugalOwnedSession.ParseWideTrip(d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7],d[8],d[9],d[11]);
var oracle=SourceRugalFirstNormalContact.Parse(d[5],d[6],d[7]);
var geometry=SourceReactionGeometry.Parse(d[10]);
var host=BattleSimulation.ForRugalOwned(unified,stage);
var hosts=new[]{BattleSimulation.ForRugalOwned(single,stage),BattleSimulation.ForRugalOwned(doubleHit,stage),BattleSimulation.ForRugalOwned(trip,stage)};
int steps=0, cases=0, payments=0, returns=0, rejects=0, firstChecks=0, secondChecks=0;
var coverage=new Dictionary<int,int>();var receipts=new List<object>();
void Check(bool b,string label){if(!b)throw new Exception(label);}
string Normalize(BattleState state){
 var j=JsonNode.Parse(BattleCheckpoint.Write(state))!;j.AsObject().Remove("RootSchema");
 void Visit(JsonNode? n){if(n is JsonObject o){if(o.TryGetPropertyValue("WideNormalSet",out var w)&&w is JsonObject t){foreach(string k in new[]{"Unified","TripProduct","TwoHit","TwoHitSet"})t.Remove(k);} foreach(var entry in o.ToArray())Visit(entry.Value);}
 else if(n is JsonArray a){foreach(var x in a)Visit(x);}}
 Visit(j);return j.ToJsonString();
}
void Refuse(Action attempt){try{attempt();throw new Exception("accepted wrong unified authority");}catch(Exception e) when(e is ArgumentException or JsonException){rejects++;}}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})
foreach(int action in new[]{200,205,210,215,220,225,230,235,400,410,420,430}){
 int face=seat==0?1:-1;bool down=action>=400;
 InputBits button=action switch{200 or 205 or 400=>InputBits.LightPunch,210 or 215 or 410=>InputBits.HeavyPunch,220 or 225 or 420=>InputBits.LightKick,_=>InputBits.HeavyKick};
 var command=button|(down?InputBits.Down:0);var neutral=down?InputBits.Down:InputBits.None;
 var available=action switch{215 or 235 or 430=>new[]{40f,55.75f},230=>new[]{60f,65f},_=>new[]{40f,55.75f,70f,85f,104f,115f,140f}};
 var gaps=available.Where(g=>oracle.ObserveFirst(command,g,face,seed,100)?.State==action).Take(2).ToArray();
 Check(gaps.Length>0,"no source-backed candidate "+action);
 foreach(float gap in gaps){
   var w=oracle.ObserveFirst(command,gap,face,seed,100)!;var route=action==430?2:action is 215 or 230 or 235?1:0;var old=hosts[route];float left=MathF.Floor(gap/2);
   var state=host.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80);
   var legacy=old.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80);
   var hits=new List<int>();bool checkedFirst=false,checkedSecond=false,checkedOrigin=false;int? actorReturn=null,peerReturn=null;
   void Tick(InputBits raw){
      var input=new FrameInput(state.Frame,seat==0?raw:0,seat==1?raw:0);
      var wire=BattleCheckpoint.Write(state);var a=host.Step(state,input);var b=host.Step(BattleCheckpoint.Read(wire),input);var c=old.Step(legacy,input);
      Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&a.Events.SequenceEqual(b.Events),"unified restore");
      Check(Normalize(a.State)==Normalize(c.State)&&a.Events.SequenceEqual(c.Events),$"authority-only difference {action}/{gap}/{a.State.Frame}");
      state=a.State;legacy=c.State;steps++;
      var own=state.Fighter(seat).SourceRugalOwnedHost!;var t=own.WideNormalSet!;
      foreach(var e in a.Events.Where(e=>e.Type==BattleEventType.Hit)){Check(e.MoveId==$"source-state-{action}","payment id");hits.Add(e.Amount);payments++;}
      if(!checkedFirst&&t.Pending is {} pending){
        Check(pending.State==action&&pending.ContactTime==w.ContactTime&&pending.Element==w.Element,"first source contact");
        checkedFirst=true;firstChecks++;
        var snap=BattleCheckpoint.Write(state);
        Check((string?)JsonNode.Parse(snap)!["RootSchema"]=="Q118/C/ActualRugalUnifiedNormals","unified schema");
        var next=new FrameInput(state.Frame,seat==0?neutral:0,seat==1?neutral:0);
        Refuse(()=>old.Step(state,next));
        Refuse(()=>host.Step(legacy,next));
        foreach(var field in new[]{"Unified","RootSchema","TripProduct","TwoHit"}){
          var tree=JsonNode.Parse(snap)!;var wt=tree["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]!["WideNormalSet"]!.AsObject();
          if(field=="Unified")wt.Remove("Unified");
          else if(field=="RootSchema")tree["RootSchema"]="Q110/C/ActualRugalWideEarlyReturn";
          else if(field=="TripProduct"){if(wt.ContainsKey("TripProduct"))wt.Remove("TripProduct");else wt["TripProduct"]="foreign";}
          else {if(wt.ContainsKey("TwoHit"))wt.Remove("TwoHit");else wt["TwoHit"]=true;}
          Refuse(()=>{var bad=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree));host.Step(bad,next);});
        }
      }
      if(!checkedOrigin&&(t.Receiver!=null||t.Trip!=null)){
        checkedOrigin=true;var tree=JsonNode.Parse(BattleCheckpoint.Write(state))!;var wt=tree["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]!["WideNormalSet"]!;
        var origin=wt[t.Trip!=null?"Trip":"Receiver"]!["Origin"]!["WideNormalSet"]!.AsObject();origin.Remove("Unified");
        var next=new FrameInput(state.Frame,seat==0?neutral:0,seat==1?neutral:0);
        Refuse(()=>{var bad=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree));host.Step(bad,next);});
      }
      if(!checkedSecond&&t.Second is {Elapsed:0} second){
        var first=t.Receiver!;int ae=action==215?6:action==230?7:11,he=action==235?2:1;
        Check(second.AttackElement==ae&&second.ReceiverElement==he&&second.Geometry==geometry.Probe(action,ae,first.Clock.Reaction.Animation,he,face,-face,BitConverter.UInt32BitsToSingle(own.Motion.PositionX),0,BitConverter.UInt32BitsToSingle(first.PositionX),0)&&second.Geometry.Hit,"actual second source overlap");
        checkedSecond=true;secondChecks++;
      }
      if(t.Cursor?.Returned==true)actorReturn??=state.Frame;
      if(t.Trip?.Cursor.TerminalRequested==true||t.Second?.Clock.Reaction.TerminalRequested==true||t.Receiver?.Clock.Reaction.TerminalRequested==true&&route==0)peerReturn??=state.Frame;
   }
   for(int i=0;i<30;i++)Tick(InputBits.None);if(down)for(int i=0;i<8;i++)Tick(InputBits.Down);
   Tick(command);for(int i=0;i<150&&!(actorReturn.HasValue&&peerReturn.HasValue);i++)Tick(neutral);
   Check(checkedOrigin&&checkedFirst&&checkedSecond==(route==1)&&actorReturn!=null&&peerReturn!=null&&hits.Count==(route==1?2:1),"missing actual route completion "+action);
   var final=state.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!;
   var firstPay=final.Pending!.Latch.Hit;var secondPay=final.Second?.Latch.Hit;
   Check(state.Fighter(1-seat).Health==1200-hits.Sum()&&state.Fighter(seat).Power==firstPay.HitPower+(secondPay?.HitPower??0)&&state.Fighter(1-seat).Power==firstPay.GivePower+(secondPay?.GivePower??0),"payment conservation");
   Check(final.Cursor!.Returned&&state.Fighter(1-seat).LogicState==FighterLogicState.Standing,"both source bodies returned");
   Refuse(()=>host.Step(state,new FrameInput(state.Frame,seat==0?neutral:0,seat==1?neutral:0)));
   receipts.Add(new{seat,seed,action,gap,hits,actorReturn,peerReturn,route});coverage[action]=coverage.GetValueOrDefault(action)+1;returns++;cases++;
   Console.WriteLine($"seat={seat} seed={seed} state={action} gap={gap} hits={string.Join(',',hits)} owner={actorReturn} peer={peerReturn}");
 }
}
Check(coverage.Count==12&&cases==returns&&firstChecks==cases&&rejects==8*cases,"coverage/differential gates");
File.WriteAllBytes(args[12],JsonSerializer.SerializeToUtf8Bytes(receipts));
Console.WriteLine($"Unified {coverage.Count} actual actions {cases} routes {steps} identical legacy comparisons and restores {payments} payments {returns} dual returns {rejects} refusals {firstChecks} first contacts {secondChecks} second contacts");
