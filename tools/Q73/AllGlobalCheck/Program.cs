using System.Text.Json;
using NewKOF.BattleCore.Combat;
static void Eq<T>(T a,T b,string name){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{name}: {a} != {b}");}
var p=SourceRugalGlobalPrefix.Parse(File.ReadAllBytes(args[0]),File.ReadAllBytes(args[1]),File.ReadAllBytes(args[2]));
int steps=0,draws=0,births=0,diagnostics=0,visits=0,rejects=0;
foreach(int seat in new[]{0,1})
foreach(int seed in new[]{1,191702})
foreach(bool mirror in new[]{false,true})
foreach(int gap in new[]{80,200})
{
 var f=p.Start(seat,seat==0?100:200,seat==0?200:100,mirror?"RUGAL":"Krizalid",mirror?"fxm508":"Nyankoro",seed);
 long rng=seed;
 for(int t=0;t<40;t++)
 {
  int phase=t<3?0:t<6?1:2;bool hit=t==3||t==8;
  string[] cmd=[];
  var input=new SourceCommandSliceInput(phase,hit,t%2==0,"S",seat==0?1:11,3,0,cmd);
  int currentGap=t%3==1?gap+16:gap;
  int previousGap=t==0?0:(t-1)%3==1?gap+16:gap;
  var geometry=new SourceRugalQuietGeometry(currentGap,t%2==0?0:2,100+t);
  var a=p.Step(f,input,t%2==0?0:20,geometry);
  string snap=JsonSerializer.Serialize(f);var b=p.Step(JsonSerializer.Deserialize<SourceRugalPrefixFrame>(snap)!,input,t%2==0?0:20,geometry);
  Eq(JsonSerializer.Serialize(a),JsonSerializer.Serialize(b),"all globals restore");Eq(JsonSerializer.Serialize(f),snap,"immutable");
  Eq(a.Visited,472,"all actual -3/-2/-1 controllers");Eq(a.After.Random.Draws-f.Random.Draws,3L,"three shared draws");
  rng=rng*16807%int.MaxValue;Eq(a.After.IntBank[50],95+(int)(rng/(int.MaxValue/11+1)),"varrandom first");
  rng=rng*16807%int.MaxValue;rng=rng*16807%int.MaxValue;Eq(a.After.IntBank[35],1+(int)(rng/(int.MaxValue/10+1)),"varrandom tail");Eq(a.After.Random.Seed,(int)rng,"shared stream tail");
  Eq(a.After.IntBank[58],0,"actual source computes zero-power mode");Eq(a.After.Command.Parent12,null,"no action route reached");
  int est=t==0?10:Math.Max(10,10+(int)MathF.Floor((previousGap-127f)/16f));
  Eq(a.After.FloatBank[1],BitConverter.SingleToUInt32Bits(est),"previous distance estimate");Eq(a.After.FloatBank[2],BitConverter.SingleToUInt32Bits(currentGap-8),"actual gap calculation");
  float yaccel=mirror?.65f:.46f;float height=.5f*yaccel*est*(est-1);
  Eq(a.After.FloatBank[14],BitConverter.SingleToUInt32Bits(height),"peer source gravity");
  Eq(a.After.IntBank[36],-1,"no hit clock");Eq(a.After.IntBank[33],0,"peer helper increase cannot imply a threat");Eq(a.Requests.Count(x=>x.Kind=="displaytoclipboard"),1,"actual diagnostic");
  if(t>=6)Eq(a.After.Hud.Count,4,"persistent HUD");
  Eq(a.After.IntBank[59],0,"human mode");foreach(int cell in new[]{5,6,39})Eq(a.After.FloatBank[cell],0u,"quiet source bank");
  steps++;visits+=a.Visited;draws+=(int)(a.After.Random.Draws-f.Random.Draws);births+=a.Command.Births;diagnostics++;
  f=a.After;
 }
 void Reject(Action action,string? expected=null){try{action();throw new Exception("invalid accepted");}catch(ArgumentException e){if(expected is not null&&!e.Message.Contains(expected))throw;rejects++;}}
 Reject(()=>p.Step(f,new(2,false,true,"S",1,0,0,[]),0));
 Reject(()=>p.Step(f,new(2,false,true,"S",1,0,0,[]),0,new(800,0,140)));
 Reject(()=>p.Step(f,new(2,false,true,"S",1,0,0,[]),0,new(gap,0,100)));
 Reject(()=>p.Step(f with{Command=f.Command with{EnemyAuthor="wrong"}},new(2,false,true,"S",1,0,0,[]),0,new(gap,0,140)));
 Reject(()=>p.Step(f,new(2,false,true,"S",1,0,0,["FF"]),0,new(gap,0,140)),"-1:28");
 Reject(()=>p.Step(f,new(2,false,true,"S",1,0,0,["AI0"]),0,new(gap,0,140)),"nonquiet AI");
 Reject(()=>p.Step(f,new(2,false,true,"S",1,0,0,[]),0,new(gap,0,140,EnemyVar11:2)),"peer identity");
 Reject(()=>p.Step(f with{LastGameTime=100},new(2,false,true,"S",1,0,0,[]),0,new(gap,0,140)));
}
Console.WriteLine($"all negative states: steps {steps}, visits {visits}, RNG {draws}, births {births}, diagnostics {diagnostics}, rejects {rejects}");
