using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
static void Eq<T>(T a,T b,string label){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{label}: {a} != {b}");}
var p=SourceRugalNormalSetProgram.Parse(File.ReadAllBytes(args[0]));
int cases=0,ticks=0,hitdefs=0,returns=0,shifts=0,rejected=0,geometryFences=0;
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(ArgumentException){rejected++;}}
var moves=new[]{
 (InputBits.LightPunch,false,23f,200,20,78,1,59,false),
 (InputBits.LightPunch,false,22.75f,205,15,78,1,59,false),
 (InputBits.HeavyPunch,false,23f,210,52,142,1,100,false),
 (InputBits.HeavyPunch,false,22.75f,215,34,93,2,100,true),
 (InputBits.LightKick,false,23f,220,25,58,1,59,false),
 (InputBits.LightKick,false,22.75f,225,13,68,1,59,false),
 (InputBits.HeavyKick,false,23f,230,46,142,2,100,false),
 (InputBits.HeavyKick,false,22.75f,235,50,98,2,100,false),
 (InputBits.LightPunch,true,40f,400,14,49,1,59,false),
 (InputBits.HeavyPunch,true,40f,410,36,88,1,100,false),
 (InputBits.LightKick,true,40f,420,13,58,1,59,false),
 (InputBits.HeavyKick,true,40f,430,40,137,1,100,false)};
foreach(var (button,down,gap,state,duration,damage,count,power,blockedGeometry) in moves)
foreach(int facing in new[]{-1,1})foreach(int seed in new[]{1,191702})foreach(int scale in new[]{95,100,105})
{
 var raw=button|(down?InputBits.Down:0);
 var f=p.Start(raw,gap,facing,seed,scale);
 Eq(f.State,state,"actual raw route");Eq(f.GeometryProven,!blockedGeometry,"geometry fence");if(blockedGeometry)geometryFences++;
 int seen=0,shift=0;long rng=seed;
 int Sample(){rng=rng*16807%int.MaxValue;return (int)(rng/(int.MaxValue/1000+1));}
 bool light=state is 200 or 205 or 220 or 225 or 400 or 420;
 int sampleBase=button switch{InputBits.LightPunch=>0,InputBits.HeavyPunch=>1,InputBits.LightKick=>2,_=>3};
 int[] active=state switch{200=>[6],205=>[3],210=>[17],215=>[6,9],220=>[7],225=>[4],230=>[12,15],235=>[6,24],400=>[3],410=>[9],420=>[4],430=>[12],_=>[]};
 for(int n=0;n<=duration;n++){
  var a=p.Step(f);var wire=JsonSerializer.Serialize(f);var b=p.Step(JsonSerializer.Deserialize<SourceRugalNormalSetFrame>(wire)!);
  Eq(JsonSerializer.Serialize(a),JsonSerializer.Serialize(b),"source body restore");Eq(JsonSerializer.Serialize(f),wire,"immutable cursor");
  int voice=light?Sample():1;
  Eq(a.Sounds.Count,n==0?(voice%2==1?2:1):0,"ordered voice and swing");
  Eq(a.HitDefs.Count,active.Contains(n)?1:0,"source activation time");
  foreach(var h in a.HitDefs)
  {
   // The first division has two integer operands, before fvar factors;
   // pinned BytecodeExp.div truncates in that domain (Q76 confirms 78*var50/100).
   Eq(h.Damage,damage*scale/100,"source damage");Eq(h.HitPower,power,"source power");Eq(h.GuardPower,power,"source guard power");
   Eq(h.GivePower,15,"source give power");Eq(h.GiveGuardPower,15,"source give guard power");Eq(h.SoundGroup,5,"source hit sound");
   Eq(h.SoundSample,Sample()%2==1?sampleBase:sampleBase+10,"actual source Random sample");
   Eq(h.Attribute,down?"C,NA":"S,NA","authored source posture");seen++;hitdefs++;
  }
  Eq(a.After.Random.Seed,(int)rng,"exact source RNG progression");
  Eq(a.PositionDelta,state==210&&n is 12 or 14 or 16?8*facing:0,"source PosAdd time");
  shift+=a.PositionDelta;f=a.After;ticks++;
  if(n<duration){Eq(f.State,state,"source body state");Eq(f.Time,n+1,"source body clock");Eq(f.AirTime,n+1,"source AIR clock");}
  else{Eq(f.Returned,true,"source return request");Eq(f.State,down?11:0,"source return target");returns++;}
  if(n==0){Reject(()=>p.Step(f with{AirTime=9999}));Reject(()=>p.Step(f with{Position=999}));Reject(()=>p.Step(f with{Random=f.Random with{Seed=123}}));}
 }
 Eq(seen,count,"all HitDef requests");Eq(shift,state==210?24*facing:0,"source PosAdd");if(shift!=0)shifts++;
 long want=count+(state is 200 or 205 or 220 or 225 or 400 or 420?duration+1:0);
 Eq(f.Random.Draws,want,"ordered source RNG");Reject(()=>p.Step(f));cases++;
}
Reject(()=>p.Start(InputBits.LightPunch|InputBits.HeavyPunch,23,1,1,100));
Reject(()=>p.Start(InputBits.Down,23,1,1,100));
Console.WriteLine($"normal set {cases} cases {ticks} body steps/restores {hitdefs} HitDef requests {returns} return requests {shifts} PosAdd routes {geometryFences} geometry-fenced cases {rejected} rejects");
