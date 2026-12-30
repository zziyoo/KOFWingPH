using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

int N(string s)=>int.Parse(s,CultureInfo.InvariantCulture);
uint B(string s)=>BitConverter.SingleToUInt32Bits(float.Parse(s,CultureInfo.InvariantCulture));
void Check(bool b,string label){if(!b)throw new InvalidDataException(label);}
int rejects=0,comparisons=0,parallel=0,cases=0;
void Reject(Action a){try{a();throw new InvalidDataException("unsupported receipt accepted");}catch(ArgumentException){rejects++;}catch(JsonException){rejects++;}}
var program=SourceAdmittedRouteProgram.Load(args[0]);
foreach(var path in args.Skip(1))
{
 var rows=File.ReadLines(path).Where(l=>l.StartsWith("Q80 ")).Select(l=>l.Split(' ',StringSplitOptions.RemoveEmptyEntries).Skip(2).ToDictionary(x=>x.Split('=',2)[0],x=>x.Split('=',2)[1].Split('/'))).ToArray();
 int begin=Array.FindIndex(rows,r=>N(r["A"][0])==1550);
 var prior=rows[begin-1];int seat=N(Path.GetFileName(Path.GetDirectoryName(path)!).Split('-')[^1]);
 var root=new SourceAdmittedRouteEntry(program.Archive,N(prior["A"][9]),B(prior["A"][5]),B(prior["D"][5]),N(prior["D"][1]),Convert.ToHexString(rows[(begin-8)..(begin+1)].Select(r=>checked((byte)N(r["input"][0]))).ToArray()),2,0,0,true,true,true,true,0,0,0);
 var sim=BattleSimulation.ForAdmittedRoute(program,root,seat);
 var separate=BattleSimulation.ForAdmittedRoute(program,root,seat);
 var wrongRoot=BattleSimulation.ForAdmittedRoute(program,root with{ReceiverTime=root.ReceiverTime+1},seat);
 var wrongSeat=BattleSimulation.ForAdmittedRoute(program,root,1-seat);
 var s=sim.CreateAdmittedRouteStart();
 for(int i=begin;i<rows.Length;i++)
 {
  var r=rows[i];int f=s.Frame,raw=N(r["input"][0]),other=N(r["input"][1]);
  var input=seat==0?new FrameInput(f,(InputBits)raw,(InputBits)other):new FrameInput(f,(InputBits)other,(InputBits)raw);
  var next=sim.Step(s,input).State;
  var q=s.SourceAdmittedRoute!.Receipt;
  if(f%12==0||q.Tail?.Ticks==0)
  {
   var bytes=BattleCheckpoint.Write(next);
   Check(BattleCheckpoint.Write(sim.Step(s,input).State).SequenceEqual(bytes),"repeat");
   Check(BattleCheckpoint.Write(sim.Step(s with{},input).State).SequenceEqual(bytes),"reference copy");
   Check(BattleCheckpoint.Write(separate.Step(s,input).State).SequenceEqual(bytes),"same root different host revalidation");
   var restored=sim.ReadAdmittedRouteCheckpoint(BattleCheckpoint.Write(s));
   Check(BattleCheckpoint.Write(sim.Step(restored,input).State).SequenceEqual(bytes),"cold checkpoint continuation");
   Reject(()=>wrongRoot.Step(s,input));
   Reject(()=>wrongSeat.Step(s,input));
   var host=s.SourceAdmittedRoute!;
   var badHistory=s with{SourceAdmittedRoute=host with{Receipt=q with{History=q.History+"00"}}};
   Reject(()=>sim.Step(badHistory,input));
   var badRoot=s with{SourceAdmittedRoute=host with{Receipt=q with{RootIdentity="forged"}}};
   Reject(()=>sim.Step(badRoot,input));
   var alteredFighter=s.Fighters.ToArray();
   alteredFighter[seat]=alteredFighter[seat] with{PositionX=alteredFighter[seat].PositionX+FixedPoint.FromInt(1)};
   var badProjection=new BattleState(s.Frame,alteredFighter,s.StateVersion){SourceAdmittedRoute=host};
   Reject(()=>sim.Step(badProjection,input));
   if(q.Tail!=null)
   {
    var badTail=s with{SourceAdmittedRoute=host with{Receipt=q with{Tail=q.Tail with{Ticks=q.Tail.Ticks+1}}}};
    Reject(()=>sim.Step(badTail,input));
   }
   // Own-state receipt caches must remain thread safe and never keep a
   // mutable session across repeated calls to the same prior state.
   if(f==0||q.Tail?.Ticks==0)
   {
    System.Threading.Tasks.Parallel.For(0,8,_=>Check(BattleCheckpoint.Write(sim.Step(s,input).State).SequenceEqual(bytes),"parallel same snapshot"));
    parallel+=8;
   }
   comparisons++;
  }
  s=next;
  if(s.SourceAdmittedRoute!.Receipt.Complete)break;
 }
 Check(s.SourceAdmittedRoute!.Receipt.Complete,"incomplete source authentication route");cases++;
}
Console.WriteLine($"{cases} full native sessions; {comparisons} warm/cold/cross-host comparisons, {parallel} parallel repeats, {rejects} altered/foreign receipts refused");
