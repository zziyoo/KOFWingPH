using System.Text.Json;
using NewKOF.BattleCore.Combat;
static void Eq<T>(T a,T b,string label){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{label}: {a} != {b}");}
var d=args.Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOpeningProgram.Parse(d[0],d[1],d[2],d[3],d[4]);
int cases=0,ticks=0,births=0,retirements=0,pauses=0,requests=0,ownerTicks=0,sounds=0,returns=0,rejects=0;
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(ArgumentException){rejects++;}}
foreach(int seat in new[]{0,1})foreach(bool mirror in new[]{false,true})foreach(int pal in new[]{1,2,7,8})foreach(int wait in new[]{149,154})
{
 int seed=seat==0?1:191702,origin=mirror?50:0;
 var f=p.StartSpecial(seat,mirror,pal,seed,origin);
 for(int n=0;n<386;n++)
 {
  int phase=n<wait?0:n<385?1:2;
  string? cmd=n==385?"fwd":null;
  var a=p.Step(f,phase,cmd,cmd);
  var wire=JsonSerializer.Serialize(f);var copy=JsonSerializer.Deserialize<SourceRugalOpeningFrame>(wire)!;
  var b=p.Step(copy,phase,cmd,cmd);Eq(JsonSerializer.Serialize(a),JsonSerializer.Serialize(b),"strict restore");Eq(JsonSerializer.Serialize(f),wire,"old immutable");
  var g=a.After;
  Eq(g.Global.Command.Frame,n+1,"source frame");Eq(g.Global.LastGameTime,origin+n,"GameTime");
  Eq(g.Global.Random.Draws,3L*(n+1),"owner live RNG");
  Eq(g.SpecialPause!.Remaining,Math.Max(0,120-n),"single-owner pause ledger");
  if(n==0){
   Eq(g.Cursor.State,192,"actual special palette route");Eq(g.Cursor.Time,1,"special root live");
   var r=a.Requests.Where(x=>x.State==192).ToArray();
   Eq(r.Length,2,"first two authored requests");Eq(r[0].Kind,"explod","Explod before Pause");Eq(r[0].Value,"193","authored effect");
   Eq(r[1].Kind,"pause","real pause controller");Eq(r[1].Value,"120,120","time/movetime");requests++;pauses++;
  }
  if(n is >0 and <=120){Eq(g.Cursor.Time,n+1,"owner advances during its own pause");ownerTicks++;}
  if(n==60||n==164){var sound=a.Requests.Single(x=>x.Kind=="playsnd"&&x.State==192);Eq(sound.Value,n==60?"S10,7":"S0,1","source sound gate");sounds++;}
  if(n!=60&&n!=164)Eq(a.Requests.Count(x=>x.Kind=="playsnd"&&x.State==192),0,"no duplicate sound");
  if(n==wait){var pool=g.Global.Command.Pool;Eq(pool.Instances.Count,3,"actual children and AI companion");Eq(pool.Instances[2].Site,13,"special dynamic site");Eq(pool.Instances[2].SourceId,mirror&&seat==1?21251:21250,"AI id");Eq(g.Global.Command.AiSwitch!.Time,1,"newborn executes same tick");births++;}
  if(n==378){Eq(g.Cursor.State,0,"authored terminal");Eq(g.Cursor.PreviousState,192,"previous special intro");Eq(g.Cursor.Time,1,"same tick idle");returns++;}
  if(n==385){Eq(g.Global.Command.AiSwitch,null,"AI retired");Eq(g.Cursor.Control,true,"observed first Ctrl");Eq(g.Global.IntBank[30],origin+385,"exact control stamp");Eq(g.Global.Command.Pool.Instances.Count,2,"both command helpers retained");retirements++;}
  if(n==1||n==120||n==164||n==378)Reject(()=>p.Step(g with{SpecialPause=g.SpecialPause with{Remaining=999}},phase));
  if(n==1)Reject(()=>p.Step(g,2,"fwd","fwd"));
  f=g;ticks++;
 }
 cases++;
}
foreach(int pal in new[]{3,6,9,11,12})Reject(()=>p.StartSpecial(0,false,pal,1));
Reject(()=>p.Step(p.Start(0,false,1,1),0));
Console.WriteLine($"special {cases} cases {ticks} source steps/restores {pauses} pause requests {ownerTicks} owner-authorized ticks {requests} explods {sounds} sounds {births} special AI births {retirements} retirements {returns} returns {rejects} rejects");
