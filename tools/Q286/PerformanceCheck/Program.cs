using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

int N(string s)=>int.Parse(s,CultureInfo.InvariantCulture);
uint B(string s)=>BitConverter.SingleToUInt32Bits(float.Parse(s,CultureInfo.InvariantCulture));
void Check(bool b,string label){if(!b)throw new InvalidDataException(label);}
double Ms(long start)=>Stopwatch.GetElapsedTime(start).TotalMilliseconds;
string Format(double v)=>v.ToString("F6",CultureInfo.InvariantCulture);
var program=SourceAdmittedRouteProgram.Load(args[0]);
var samples=new List<double>();var restoreSamples=new List<double>();
var output=new List<string>{"case,frame,phase,step_ms,checkpoint_sha256"};
var inputs=args.Skip(2).ToArray();
Check(inputs.Length==10,"ten native physical cases required");

int Run(string path,bool measure)
{
 var rows=File.ReadLines(path).Where(l=>l.StartsWith("Q80 ")).Select(l=>l.Split(' ',StringSplitOptions.RemoveEmptyEntries).Skip(2).ToDictionary(x=>x.Split('=',2)[0],x=>x.Split('=',2)[1].Split('/'))).ToArray();
 int begin=Array.FindIndex(rows,r=>N(r["A"][0])==1550);
 var prior=rows[begin-1];string name=Path.GetFileName(Path.GetDirectoryName(path)!);
 int seat=N(name.Split('-')[^1]);
 var root=new SourceAdmittedRouteEntry(program.Archive,N(prior["A"][9]),B(prior["A"][5]),B(prior["D"][5]),N(prior["D"][1]),Convert.ToHexString(rows[(begin-8)..(begin+1)].Select(r=>checked((byte)N(r["input"][0]))).ToArray()),2,0,0,true,true,true,true,0,0,0);
 var sim=BattleSimulation.ForAdmittedRoute(program,root,seat);var state=sim.CreateAdmittedRouteStart();
 for(int i=begin;i<rows.Length;i++)
 {
  var r=rows[i];int raw=N(r["input"][0]),other=N(r["input"][1]),f=state.Frame;
  var input=seat==0?new FrameInput(f,(InputBits)raw,(InputBits)other):new FrameInput(f,(InputBits)other,(InputBits)raw);
  long start=Stopwatch.GetTimestamp();state=sim.Step(state,input).State;double ms=Ms(start);
  var receipt=state.SourceAdmittedRoute!.Receipt;
  var nativeA=r["A"];var nativeD=r["D"];var x=receipt.Tail==null||receipt.Tail.Ticks==0?receipt.Front.Attacker.X:receipt.Tail.Peer.X;
  var y=receipt.Tail==null||receipt.Tail.Ticks==0?receipt.Front.Receiver.X:receipt.Tail.Owned?.X??receipt.Tail.Pair.Receiver.X;
  Check(x==B(nativeA[5])&&y==B(nativeD[5])&&state.Frame==f+1,"native source pose/clock");
  byte[] bytes=BattleCheckpoint.Write(state);
  string digest=Convert.ToHexString(SHA256.HashData(bytes));
  if(measure)
  {
   samples.Add(ms);
   output.Add($"{name},{state.Frame},{(receipt.Tail==null||receipt.Tail.Ticks==0?"front":"tail")},{Format(ms)},{digest}");
  }
  if(state.Frame%15==0||receipt.Complete)
  {
   start=Stopwatch.GetTimestamp();var restored=sim.ReadAdmittedRouteCheckpoint(bytes);double restoreMs=Ms(start);
   Check(BattleCheckpoint.Write(restored).SequenceEqual(bytes),"cold checkpoint equality");
   if(measure)restoreSamples.Add(restoreMs);
  }
  if(receipt.Complete)return state.Frame;
 }
 throw new InvalidDataException("native session did not complete");
}
Run(inputs[0],false);
GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
foreach(var path in inputs)Run(path,true);
Check(samples.Count==1510,"native matrix count");
File.WriteAllLines(args[1],output);
void Stats(string label,List<double> vals)
{
 vals.Sort();
 double P(double q)=>vals[Math.Max(0,(int)Math.Ceiling(vals.Count*q)-1)];
 Console.WriteLine($"{label}: n={vals.Count}, median={Format(P(.5))} ms, p95={Format(P(.95))} ms, p99={Format(P(.99))} ms, max={Format(vals[^1])} ms, >16.667ms={vals.Count(x=>x>1000.0/60)}");
}
Stats("Step",samples);Stats("Checkpoint restore",restoreSamples);
