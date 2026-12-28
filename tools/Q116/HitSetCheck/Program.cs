using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var argsBytes=args.Take(11).Select(File.ReadAllBytes).ToArray();
var d=argsBytes;var stage=new StageDefinition(-500,500,0,0);
var program=SourceRugalOwnedSession.ParseWideTwoHitSet(d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7],d[8],d[9],d[10]);
var narrow=SourceRugalOwnedSession.ParseWideTwoHit(d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7],d[8],d[9],d[10]);
var old=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],wideNormalSet:d[5],wideGeometry:d[6],widePeer:d[7],wideCrouch:d[8],wideSettlement:true,wideIdlePeer:d[9],wideEarlyReturn:true);
var narrowHost=BattleSimulation.ForRugalOwned(narrow,stage);
var host=BattleSimulation.ForRugalOwned(program,stage);var oldHost=BattleSimulation.ForRugalOwned(old,stage);
var samples=new List<JsonElement>();var freezeBanks=new Dictionary<int,HashSet<int>>();int cases=0,steps=0,payments=0,rejects=0;void Check(bool b,string label){if(!b)throw new Exception(label);}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(var route in new[]{(215,40f),(215,55.75f),(235,40f),(235,55.75f),(230,60f),(230,65f)}){
 var (action,gap)=route;int baseDamage=action==215?93:action==235?98:142,firstElapsed=action==235?28:13;
 int face=seat==0?1:-1;float half=MathF.Floor(gap/2);
 var state=host.CreateRugalOwnedStart(seat,-half*face,(gap-half)*face,false,seed,3,80);
 var legacy=oldHost.CreateRugalOwnedStart(seat,-half*face,(gap-half)*face,false,seed,3,80);
 var hits=new List<int>();bool checkedBoundary=false,checkedComboBank=false;bool reachedSecond=false;int payBefore=payments;bool oldFenced=false;
 void Tick(InputBits raw){var input=new FrameInput(state.Frame,seat==0?raw:0,seat==1?raw:0);var bytes=BattleCheckpoint.Write(state);var a=host.Step(state,input);var b=host.Step(BattleCheckpoint.Read(bytes),input);Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&a.Events.SequenceEqual(b.Events),"later source restore");if(!oldFenced)try{legacy=oldHost.Step(legacy,input).State;}catch(ArgumentException e){Check(e.Message.Contains("later HitDef"),"wrong legacy fence");oldFenced=true;}foreach(var evt in a.Events.Where(e=>e.Type==BattleEventType.Hit)){Check(evt.MoveId==$"source-state-{action}","wrong source move on emitted payment");hits.Add(evt.Amount);payments++;}state=a.State;steps++;
 var f=state.Fighter(seat).SourceRugalOwnedHost!;var tr=f.WideNormalSet!;
 if(tr.Second is {Elapsed:0} second){
   Check(!checkedBoundary&&tr.Pending!.ContactTime==(action==230?12:6)&&second.Latch.Before.Time==(action==230?15:action==235?24:9)&&second.Latch.DamageFactor==BitConverter.SingleToUInt32Bits(.5f)&&second.Latch.Hit.Damage==(int)MathF.Ceiling((baseDamage*second.Latch.Scale/100)*.5f)&&tr.Receiver!.Elapsed==firstElapsed&&second.Geometry.Hit,"actual later source bank and independent receipt");checkedBoundary=true;
   var first=tr.Receiver!;samples.Add(JsonSerializer.SerializeToElement(new{AttackAction=action,AttackTick=tr.Cursor!.AirTime,AttackElement=second.AttackElement,ReceiverAction=first.Clock.Reaction.Animation,ReceiverTick=first.Clock.Reaction.ControlTick,ReceiverElement=second.ReceiverElement,AttackerFacing=face,ReceiverFacing=-face,AttackerX=f.Motion.PositionX,ReceiverX=first.PositionX,Probe=second.Geometry}));
   var wire=BattleCheckpoint.Write(state);Check((string?)JsonNode.Parse(wire)!["RootSchema"]=="Q116/C/ActualRugalWideTwoHitSet","two-hit schema");
   void Reject(Action fn){try{fn();throw new Exception("tampered or wrong host accepted");}catch(Exception ex) when(ex is ArgumentException or JsonException){rejects++;}}
   Reject(()=>oldHost.Step(state,new FrameInput(state.Frame,0,0)));
   Reject(()=>narrowHost.Step(state,new FrameInput(state.Frame,0,0)));
   foreach(string field in new[]{"DamageFactor","Elapsed","Geometry","ContactFrame","RootSchema"}){
      var tree=JsonNode.Parse(wire)!;var st=tree["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]!["WideNormalSet"]!["Second"]!;
      if(field=="DamageFactor")st["Latch"]!["DamageFactor"]=BitConverter.SingleToUInt32Bits(1f);
      else if(field=="Elapsed")st["Elapsed"]=2;
      else if(field=="Geometry")st["Geometry"]!["OverlapX"]=12345;
      else if(field=="ContactFrame")st["ContactFrame"]=999;
      else tree["RootSchema"]="Q110/C/ActualRugalWideEarlyReturn";
      Reject(()=>{var bad=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree));host.Step(bad,new FrameInput(bad.Frame,0,0));});
   }
 }
 if(tr.Second is {Elapsed:>=0 and <10}){if(!freezeBanks.TryGetValue(action,out var values))freezeBanks[action]=values=[];values.Add(f.Global.IntBank[36]);}
 if(tr.Second is {Elapsed:>=1,Idle:null}&&f.Global.FloatBank[20]==BitConverter.SingleToUInt32Bits(1f/3f))checkedComboBank=true;
 if(tr.Pending!=null&&tr.Receiver!=null&&state.Fighter(1-seat).Health<1200-tr.Pending.Latch.Hit.Damage)reachedSecond=true;
 }
 for(int i=0;i<30;i++)Tick(InputBits.None);Tick(action==215?InputBits.HeavyPunch:InputBits.HeavyKick);
 for(int i=0;i<100;i++){var track=state.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!;if(track.Cursor?.Returned==true&&state.Fighter(1-seat).LogicState==FighterLogicState.Standing)break;Tick(InputBits.None);}
 Check(checkedBoundary&&checkedComboBank&&oldFenced&&reachedSecond&&hits.Count==2&&payments==payBefore+2,"two actual payments or old fence missing");Check(state.Fighter(1-seat).Health==1200-hits.Sum()&&state.Fighter(seat).Power==200&&state.Fighter(1-seat).Power==30,"cumulative source payment");Check(hits[0]>=baseDamage*95/100&&hits[0]<=baseDamage*105/100&&hits[1]>0&&hits[1]<=MathF.Ceiling(baseDamage*105/100*.5f),"shared damage factor");
 Check(state.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!.Cursor!.Returned&&state.Fighter(1-seat).LogicState==FighterLogicState.Standing,"both source returns");cases++;Console.WriteLine($"state={action} seat={seat} seed={seed} gap={gap} damages={string.Join(',',hits)}");
}
foreach(var (action,values) in freezeBanks)Console.WriteLine($"state={action} second freeze bank36: {string.Join(',',values.Order())}");
Check(cases==24&&payments==48&&rejects==168&&samples.Count==24,"later scope");File.WriteAllBytes(args[11],JsonSerializer.SerializeToUtf8Bytes(samples));Console.WriteLine($"actual two HitDefs {cases} scenarios {steps} restores {payments} payments {rejects} rejects, {samples.Count} actual second contacts");
