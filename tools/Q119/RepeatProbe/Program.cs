using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
// This probe proposes a next-action geometry from the actual live terminal
// idle clock. It does not call or claim a new source attack/settlement.
var d=args.Take(12).Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOwnedSession.ParseWideContinuousNormals(d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7],d[8],d[9],d[10],d[11]);
var host=BattleSimulation.ForRugalOwned(p,new StageDefinition(-500,500,0,0));
var oracle=SourceRugalFirstNormalContact.Parse(d[5],d[6],d[7]);
var geom=SourceReactionGeometry.Parse(d[10]);using var doc=JsonDocument.Parse(d[10]);
int[] Durations(int n)=>doc.RootElement.GetProperty("reaction").EnumerateArray().Single(r=>r.GetProperty("action").GetInt32()==n).GetProperty("durations").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
var idleDur=Durations(0);int total=idleDur.Sum();
int Elem(int tick){int t=(tick-1)%total;for(int k=0;k<idleDur.Length;k++){if(t<idleDur[k])return k+1;t-=idleDur[k];}throw new Exception("AIR");}
var rows=new List<object>();int candidate=0;
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(float gap in new[]{70f,85f,104f}){
 int face=seat==0?1:-1;float left=MathF.Floor(gap/2);var s=host.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80);
 void Tick(InputBits raw){s=host.Step(s,new FrameInput(s.Frame,seat==0?raw:0,seat==1?raw:0)).State;}
 for(int i=0;i<30;i++)Tick(InputBits.None);Tick(InputBits.LightPunch);
 for(int i=0;i<100;i++){var t=s.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!;if(t.Cursor?.Returned==true&&t.Idle!=null)break;Tick(InputBits.None);}
 for(int i=0;i<16;i++)Tick(InputBits.None);
 var f=s.Fighter(seat).SourceRugalOwnedHost!;var t0=f.WideNormalSet!.Tail!;
 float x=BitConverter.UInt32BitsToSingle(f.Motion.PositionX),px=BitConverter.UInt32BitsToSingle(f.PeerX),g=(px-x)*face;
 var w=oracle.ObserveFirst(InputBits.LightPunch,g,face,seed,100);
 var choices=new List<object>();bool admitted=false;
 if(w!=null&&w.State==200){
   // Bracket the two actual native scheduler display orders. A later host
   // must still prove its precise contact tick and actual negative writes.
   for(int off=0;off<=1;off++){
     int he=Elem(t0.Peer.AirTime+w.ContactTime+off);
     var overlap=geom.Probe(w.State,w.Element,0,he,face,-face,x,0,px,0);
     choices.Add(new{off,he,overlap});
   }
   admitted=choices.All(v=>JsonSerializer.SerializeToElement(v).GetProperty("overlap").GetProperty("Hit").GetBoolean());
 }
 if(admitted)candidate++;
 var frameAt16=s.Frame;int lifeAt16=s.Fighter(1-seat).Health,powerAt16=s.Fighter(seat).Power;
 for(int k=0;k<8;k++)Tick(InputBits.None);
 if(s.Frame!=frameAt16+8||s.Fighter(1-seat).Health!=lifeAt16||s.Fighter(seat).Power!=powerAt16||s.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!.Tail!.Ticks!=24)throw new Exception("quiet limit continuity");
 try{Tick(InputBits.None);throw new Exception("out-of-scope 25th tick accepted");}catch(ArgumentException){}
 rows.Add(new{seat,seed,gap,finalGap=g,frame=frameAt16,life=lifeAt16,power=powerAt16,capFrame=s.Frame,peerAir=t0.Peer.AirTime,first=w?.State,contactTime=w?.ContactTime,choices,admitted});
 Console.WriteLine($"seat={seat} seed={seed} initial={gap} now={g} idle={t0.Peer.AirTime} provisional state={w?.State} both display offsets hit={admitted}");
}
File.WriteAllBytes(args[12],JsonSerializer.SerializeToUtf8Bytes(rows));
if(rows.Count!=12||candidate!=4)throw new Exception("prospective geometry gates");
Console.WriteLine($"Actual post-return anchors {rows.Count}; prospective second-contact geometry candidates {candidate}; 24-tick cap verified in 12 routes; no second attack executed");
