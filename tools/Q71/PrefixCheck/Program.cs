using System.Text.Json;
using NewKOF.BattleCore.Combat;
static void Eq<T>(T a,T b,string name){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{name}: {a} != {b}");}
var p=SourceRugalGlobalPrefix.Parse(File.ReadAllBytes(args[0]),File.ReadAllBytes(args[1]),File.ReadAllBytes(args[2]));
int steps=0,visits=0,births=0,draws=0,explods=0,requests=0,rejects=0;
foreach(int seat in new[]{0,1})
foreach(int seed in new[]{1,7,191702})
foreach(bool mirror in new[]{false,true})
{
 var f=p.Start(seat,seat==0?100:200,seat==0?200:100,mirror?"RUGAL":"other",mirror?"fxm508":"different",seed);
 long rng=seed;
 for(int t=0;t<40;t++)
 {
  int phase=t<3?0:t<6?1:2;bool pause=t==3||t==8;
  string[] cmd=t>=10&&t<22?["reppux"]:[];
  var input=new SourceCommandSliceInput(phase,pause,t<10,"S",1,3,0,cmd);
  var a=p.Step(f,input,t%2==0?0:20);
  var old=JsonSerializer.Serialize(f);var b=p.Step(JsonSerializer.Deserialize<SourceRugalPrefixFrame>(old)!,input,t%2==0?0:20);
  Eq(JsonSerializer.Serialize(a),JsonSerializer.Serialize(b),"snapshot replay");Eq(JsonSerializer.Serialize(f),old,"input immutable");
  Eq(a.Visited,153,"contiguous sites");Eq(a.After.Random.Draws-f.Random.Draws,2L,"random consumption");
  rng=rng*16807%int.MaxValue;Eq(a.After.IntBank[50],95+(int)(rng/(int.MaxValue/11+1)),"native inclusive range");
  rng=rng*16807%int.MaxValue;Eq(a.After.Random.Seed,(int)rng,"independent Park-Miller oracle");
  Eq(a.After.IntBank[2],0,"enemy slot");if(!pause){Eq(a.After.FloatBank[30],BitConverter.SingleToUInt32Bits(1),"fvar30");Eq(a.After.FloatBank[35],BitConverter.SingleToUInt32Bits(100),"fvar35");}
  if(t==0)Eq(a.After.Command.Pool.Instances.Count,1,"phase0 child");
  if(t==4)Eq(a.After.Command.Pool.Instances.Count,2,"phase1 child");
  if(t>=6)Eq(string.Join(",",a.After.Hud.Select(h=>h.Id).Order()),seat==0?"4500,4524,4530,4550":"4510,4524,4530,4550","actual HUD collection");
  if(t<6)Eq(a.After.Hud.Count,0,"intro HUD");
  steps++;visits+=a.Visited;draws+=(int)(a.After.Random.Draws-f.Random.Draws);births+=a.Command.Births;
  explods+=a.Requests.Count(r=>r.Kind=="explod");requests+=a.Requests.Count;
  f=a.After;
 }
 void Reject(Action test){try{test();throw new Exception("invalid accepted");}catch(ArgumentException){rejects++;}}
 Reject(()=>p.Step(f,new(2,false,true,"S",12,3,0,[]),0));
 Reject(()=>p.Step(f,new(2,false,true,"S",1,3,0,[]),5120));
 Reject(()=>p.Step(f with{IntBank=new int[1]},new(2,false,true,"S",1,3,0,[]),0));
 var bad=f.IntBank.ToArray();bad[53]=1;
 Reject(()=>p.Step(f with{IntBank=bad},new(2,false,true,"S",1,3,0,[]),0));
 var wrong=f.Hud.ToArray();wrong[0]=wrong[0] with{X=999};
 Reject(()=>p.Step(f with{Hud=wrong},new(2,false,true,"S",1,3,0,[]),0));
 Reject(()=>p.Step(f,new(1,false,true,"S",1,3,0,[]),0));
}
Console.WriteLine($"prefix steps {steps}, visits {visits}, RNG {draws}, births {births}, HUD create {explods}, requests {requests}, rejects {rejects}");
