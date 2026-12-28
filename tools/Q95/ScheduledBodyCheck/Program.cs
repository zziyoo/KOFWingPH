using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
var p=SourceRugalNormalSetProgram.Parse(File.ReadAllBytes(args[0]));
int ticks=0,cases=0,hits=0,rejects=0;
void Check(bool ok,string label){if(!ok)throw new Exception(label);}
void Reject(Action a){try{a();throw new Exception("invalid scheduled body accepted");}catch(ArgumentException){rejects++;}}
foreach(var button in new[]{InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick})
foreach(var route in new[]{"far","near","crouch"})
foreach(int face in new[]{-1,1})foreach(int seed in new[]{1,191702})
{
 var raw=button|(route=="crouch"?InputBits.Down:0);
 float gap=route=="near"?22.75f:40f;
 var stream=new SourceRandomFrame(SourceRandomState.Begin(seed));
 for(int n=0;n<39;n++)stream.Next();
 var f=p.StartScheduled(raw,gap,face,stream.State);
 long bodyDraws=0;
 while(!f.Returned)
 {
  var random=new SourceRandomFrame(f.Random);
  random.Next();int scale=random.NextRange(95,105);random.Next();
  var wire=JsonSerializer.Serialize(f);
  var a=p.StepScheduled(f,random.State,scale);
  var b=p.StepScheduled(JsonSerializer.Deserialize<SourceRugalNormalSetFrame>(wire)!,random.State,scale);
  Check(JsonSerializer.Serialize(a)==JsonSerializer.Serialize(b),"shared body restore");
  long extra=a.After.Random.Draws-random.State.Draws;
  bool light=f.OriginalState is 200 or 205 or 220 or 225 or 400 or 420;
  Check(extra==(light?1:0)+a.HitDefs.Count,"same global stream exact draws");
  if(f.Time==0)
  {
    Reject(()=>p.StepScheduled(f,f.Random,scale));
    Reject(()=>p.StepScheduled(f,random.State with{Seed=123},scale));
    Reject(()=>p.StepScheduled(f,random.State,94));
  }
  bodyDraws+=extra;hits+=a.HitDefs.Count;ticks++;f=a.After;
 }
 Check(bodyDraws>0,"actual body RNG");cases++;
}
Console.WriteLine($"scheduled body {cases} cases {ticks} restore steps {hits} HitDef requests {rejects} rejects");
