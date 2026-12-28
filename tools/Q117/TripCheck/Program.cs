using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Take(11).Select(File.ReadAllBytes).ToArray();var stage=new StageDefinition(-500,500,0,0);
var factory=typeof(SourceRugalOwnedSession).GetMethod("ParseWideTrip")??throw new Exception("Missing actual 430 Trip settlement host");
var program=(SourceRugalOwnedSession)factory.Invoke(null,d.Cast<object>().ToArray())!;
var old=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],wideNormalSet:d[5],wideGeometry:d[6],widePeer:d[7],wideCrouch:d[8],wideSettlement:true,wideIdlePeer:d[9],wideEarlyReturn:true);
var host=BattleSimulation.ForRugalOwned(program,stage);var oldHost=BattleSimulation.ForRugalOwned(old,stage);
int cases=0,steps=0,payments=0,fences=0,rejects=0;var trace=new List<object>();void Check(bool b,string msg){if(!b)throw new Exception(msg);}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(float gap in new[]{40f,55.75f}){
 int face=seat==0?1:-1;float half=MathF.Floor(gap/2);var state=host.CreateRugalOwnedStart(seat,-half*face,(gap-half)*face,false,seed,3,80);
 var legacy=oldHost.CreateRugalOwnedStart(seat,-half*face,(gap-half)*face,false,seed,3,80);bool fenced=false;var hits=new List<int>();
 var phases=new List<int>();bool sawAir=false,sawDown=false,sawWake=false;int? actorReturn=null,receiverReturn=null;
 void Tick(InputBits raw){var input=new FrameInput(state.Frame,seat==0?raw:0,seat==1?raw:0);var wire=BattleCheckpoint.Write(state);var a=host.Step(state,input);var b=host.Step(BattleCheckpoint.Read(wire),input);Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&a.Events.SequenceEqual(b.Events),"Trip rollback");if(!fenced)try{legacy=oldHost.Step(legacy,input).State;}catch(ArgumentException e){Check(e.Message.Contains("continuation not linked"),"legacy fence");fenced=true;fences++;}
 foreach(var e in a.Events.Where(e=>e.Type==BattleEventType.Hit)){Check(e.MoveId=="source-state-430","Trip event identity");hits.Add(e.Amount);payments++;}state=a.State;steps++;
 var f=state.Fighter(seat).SourceRugalOwnedHost!;var receiver=state.Fighter(1-seat);var tr=f.WideNormalSet!;
 var j=JsonSerializer.SerializeToElement(tr);if(j.TryGetProperty("Trip",out var trip)){var rt=tr.Trip!;trace.Add(new {seat,seed,gap,rt.Elapsed,rt.Origin.PeerX,rt.Cursor,source9=f.Global.IntBank[9],source15=f.Global.IntBank[15],source17=f.Global.IntBank[17],source37=f.Global.IntBank[37]}); if(rt.Elapsed==20){var snap=BattleCheckpoint.Write(state);Check((string?)JsonNode.Parse(snap)!["RootSchema"]=="Q117/C/ActualRugalWideTrip","Trip schema");void Reject(Action fn){try{fn();throw new Exception("Trip tamper accepted");}catch(Exception ex) when(ex is ArgumentException or JsonException){rejects++;}} var nextInput=new FrameInput(state.Frame,seat==0?InputBits.Down:0,seat==1?InputBits.Down:0);Reject(()=>oldHost.Step(state,nextInput));foreach(string field in new[]{"PositionY","VelocityY","Shake","Elapsed","RootSchema"}){var tree=JsonNode.Parse(snap)!;var part=tree["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]!["WideNormalSet"]!["Trip"]!;if(field=="Elapsed")part["Elapsed"]=21;else if(field=="RootSchema")tree["RootSchema"]="Q110/C/ActualRugalWideEarlyReturn";else part["Cursor"]![field]=1;Reject(()=>{var bad=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree));host.Step(bad,nextInput);});}}var t=trip.GetProperty("Cursor");int phase=t.GetProperty("State").GetInt32();if(phases.Count==0||phases[^1]!=phase)phases.Add(phase);sawAir|=receiver.LogicState==FighterLogicState.AirHitstun;sawDown|=receiver.LogicState==FighterLogicState.Knockdown;sawWake|=receiver.LogicState==FighterLogicState.Wakeup;if(tr.Cursor!.Returned)actorReturn??=state.Frame;if(phase==0)receiverReturn??=state.Frame;}
 }
 for(int i=0;i<30;i++)Tick(InputBits.None);for(int i=0;i<8;i++)Tick(InputBits.Down);Tick(InputBits.Down|InputBits.HeavyKick);
 for(int i=0;i<150;i++){if(actorReturn!=null&&receiverReturn!=null)break;Tick(InputBits.Down);}
 Check(fenced&&hits.Count==1&&hits[0] is >=130 and <=144&&state.Fighter(1-seat).Health==1200-hits[0]&&state.Fighter(seat).Power==100&&state.Fighter(1-seat).Power==15,"once Trip payment");Check(phases.SequenceEqual(new[]{5070,5071,5110,5120,0})&&sawAir&&sawDown&&sawWake&&actorReturn<receiverReturn,"actual Trip phases and both returns");cases++;Console.WriteLine($"seat={seat} seed={seed} gap={gap}: hit={hits[0]}, actorReturn={actorReturn} receiverReturn={receiverReturn}, phases={string.Join(',',phases)}");
}
Check(cases==8&&payments==8&&fences==8&&rejects==48,"Trip coverage"); if(args.Length>11)File.WriteAllBytes(args[11],JsonSerializer.SerializeToUtf8Bytes(trace));Console.WriteLine($"actual Trip {cases} routes {steps} restores {payments} payments {fences} legacy refusals, {rejects} tamper/foreign-host refusals, {trace.Count} source-cursor samples");
