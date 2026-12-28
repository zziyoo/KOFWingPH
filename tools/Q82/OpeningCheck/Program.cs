using System.Text.Json;
using NewKOF.BattleCore.Combat;
static void Eq<T>(T a,T b,string label){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{label}: {a} != {b}");}
var data=args.Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOpeningProgram.Parse(data[0],data[1],data[2],data[3],data[4]);
int ticks=0,starts=0,returns=0,switches=0,retired=0,voices=0,explods=0,rejects=0,aiVeto=0;
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(ArgumentException){rejects++;}}
foreach(int seat in new[]{0,1})foreach(bool mirror in new[]{false,true})foreach(int pal in new[]{3,11})foreach(int wait in new[]{29,34})
{
 var f=p.Start(seat,mirror,pal,191702);
 int solo=mirror&&seat==1?21251:21250;
 // Native screenpack phases are explicitly observed, not reproduced here.
 for(int n=0;n<134;n++)
 {
  int phase=n<wait?0:n<133?1:2;string? cmd=n==133?"fwd":null;
  var a=p.Step(f,phase,cmd,cmd);
  var snap=JsonSerializer.Serialize(f);var b=p.Step(JsonSerializer.Deserialize<SourceRugalOpeningFrame>(snap)!,phase,cmd,cmd);
  Eq(JsonSerializer.Serialize(a),JsonSerializer.Serialize(b),"opening restore");Eq(JsonSerializer.Serialize(f),snap,"immutable");
  var next=a.After;var pool=next.Global.Command.Pool;
  Eq(next.Global.Random.Draws,3L*(n+1),"negative RNG clock");
  if(n==0){Eq(next.Cursor.State,191,"nested source open");Eq(next.Cursor.Time,1,"opening first body");Eq(next.Global.IntBank[50],0,"source first bank reset");
   Eq(pool.Instances.Count,1,"first command birth");Eq(pool.Instances[0].SourceId,10000,"first ID");starts++;}
  if(n==wait){Eq(next.Global.IntBank[27],solo,"second bank");Eq(pool.Instances.Count,3,"both command helpers plus AI switch");
   Eq(pool.Instances[1].SourceId,10000+solo,"second command");Eq(pool.Instances[2].SourceId,solo,"AI switch source ID");Eq(next.Global.Command.AiSwitch!.Time,1,"newborn switch same tick");switches++;}
  if(n==28){Eq(a.Requests.Count(x=>x.Kind=="explod"),1,"authored intro Explod");Eq(a.Requests.Count(x=>x.Kind=="playsnd"),1,"authored intro sound");explods++;voices++;}
  if(n==126){Eq(next.Cursor.State,0,"actual intro return");Eq(next.Cursor.Time,1,"same tick standing body");returns++;}
  if(n==133){var unmatched=p.Step(f,phase,"fwd",null);Eq(unmatched.After.Global.Command.AiSwitch!.Var59,1,"unmatched command sets actual AI switch");
   Reject(()=>p.Step(unmatched.After,phase));aiVeto++;
   Eq(next.Cursor.Control,true,"observed first control");Eq(next.Global.Command.AiSwitch,null,"matched human input destroys switch");Eq(pool.Instances.Count,2,"command helpers survive");retired++;}
  f=next;ticks++;
 }
 Reject(()=>p.Step(f,1));
 Reject(()=>p.Step(f with{Cursor=f.Cursor with{AirTime=9999}},2));
}
Reject(()=>p.Step(p.Start(0,false,1,1),0)); // special pause route explicitly fenced
Console.WriteLine($"opening {ticks} steps/restores {starts} starts {returns} returns {switches} switch births {retired} retirements {explods} explods {voices} sounds {aiVeto} AI vetoes {rejects} rejects");
