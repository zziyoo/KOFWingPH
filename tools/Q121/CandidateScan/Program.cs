using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Take(12).Select(File.ReadAllBytes).ToArray();var stage=new StageDefinition(-500,500,0,0);
var p=SourceRugalOwnedSession.ParseWideContinuousNormals(d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7],d[8],d[9],d[10],d[11]);
var host=BattleSimulation.ForRugalOwned(p,stage);var program=SourceRugalNormalSetProgram.Parse(d[5]);var geometry=SourceReactionGeometry.Parse(d[10]);
using var doc=JsonDocument.Parse(d[10]);
var attackTimes=doc.RootElement.GetProperty("attack").EnumerateArray().ToDictionary(x=>x.GetProperty("action").GetInt32(),x=>x.GetProperty("durations").EnumerateArray().Select(y=>y.GetInt32()).ToArray());
var idleTimes=doc.RootElement.GetProperty("reaction").EnumerateArray().Single(x=>x.GetProperty("action").GetInt32()==0).GetProperty("durations").EnumerateArray().Select(y=>y.GetInt32()).ToArray();
int Element(int[] t,int tick,bool loop=false){int x=tick-1;if(loop)x%=t.Sum();for(int n=0;n<t.Length;n++){if(t[n]<0||x<t[n])return n+1;x-=t[n];}throw new Exception("AIR overflow");}
var pairs=new List<object>();int anchors=0;
foreach(int seat in new[]{0,1})foreach(var route in new[]{(200,70f),(205,40f),(210,70f),(215,40f),(220,70f),(225,40f),(230,60f),(235,40f),(400,40f),(410,40f),(420,40f),(430,40f)}){
 var (action,gap)=route;int face=seat==0?1:-1;float left=MathF.Floor(gap/2);bool down=action>=400;
 InputBits button=action switch{200 or 205 or 400=>InputBits.LightPunch,210 or 215 or 410=>InputBits.HeavyPunch,220 or 225 or 420=>InputBits.LightKick,_=>InputBits.HeavyKick};
 var neutral=down?InputBits.Down:InputBits.None;var s=host.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,1,3,80);bool done=false;
 void Tick(InputBits raw){s=host.Step(s,new FrameInput(s.Frame,seat==0?raw:0,seat==1?raw:0)).State;var t=s.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!;done=t.Cursor?.Returned==true&&(t.Trip?.Cursor.TerminalRequested==true||t.Second?.Clock.Reaction.TerminalRequested==true||t.Second==null&&t.Receiver?.Clock.Reaction.TerminalRequested==true);}
 for(int n=0;n<30;n++)Tick(InputBits.None);if(down)for(int n=0;n<8;n++)Tick(neutral);Tick(button|neutral);for(int n=0;n<150&&!done;n++)Tick(neutral);if(!done)throw new Exception("first return");
 for(int n=0;n<16;n++)Tick(neutral);anchors++;
 var f=s.Fighter(seat).SourceRugalOwnedHost!;var peer=f.WideNormalSet!.Tail!.Peer;
 float x=BitConverter.UInt32BitsToSingle(f.Motion.PositionX),px=BitConverter.UInt32BitsToSingle(f.PeerX),actual=(px-x)*face;
 foreach(var b in new[]{InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick}){
  if(actual<40||actual>380)continue;
  var cursor=program.Start(b|neutral,actual-33,face,1,100);
  int next=cursor.OriginalState;if(next is 215 or 230 or 235 or 430)continue;
  int elapsed=0;SourceRugalNormalSetHit? latch=null;bool hit=false;
  while(!cursor.Returned){
   var step=program.Step(cursor);elapsed++;
   if(step.HitDefs.Count==1)latch=step.HitDefs[0];
   if(!step.After.Returned&&latch!=null){
    int ae=Element(attackTimes[next],step.After.AirTime);
    float ax=x+step.After.Position;
    if((px-ax)*face<40)break;
    int he0=Element(idleTimes,peer.AirTime+elapsed-1,true),he1=Element(idleTimes,peer.AirTime+elapsed,true);
    var a=geometry.Probe(next,ae,0,he0,face,-face,ax,0,px,0);var q=geometry.Probe(next,ae,0,he1,face,-face,ax,0,px,0);
    if(a.Hit!=q.Hit)break;
    if(a.Hit&&q.Hit){hit=true;pairs.Add(new{seat,first=action,gap,actual,peerAIR=peer.AirTime,second=next,raw=b|neutral,contactTick=elapsed,ae,he0,he1,site=latch.Site,overlap=a});break;}
   }
   cursor=step.After;
  }
  if(hit)Console.WriteLine($"seat={seat} first={action} final={actual:F4} next={next} tick={elapsed}");
 }
}
File.WriteAllBytes(args[12],JsonSerializer.SerializeToUtf8Bytes(pairs));Console.WriteLine($"Actual first anchors {anchors}; prospective source-normal pairs {pairs.Count}; no new second attack");
