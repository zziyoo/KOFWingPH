using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
var d=args.Select(File.ReadAllBytes).ToArray();
var owner=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4]);
var prefix=SourceRugalGlobalPrefix.Parse(d[0],d[1],d[2]);
var motion=SourceOwnedCommonMotionProgram.Parse(d[3]);
var normal=SourceRugalNormalSetProgram.Parse(d[5]);
int ticks=0,sessions=0,hits=0,returns=0,rejects=0;
void Reject(Action a){try{a();throw new Exception("invalid far schedule accepted");}catch(ArgumentException){rejects++;}}
static uint B(float f)=>BitConverter.SingleToUInt32Bits(f);
static float F(uint f)=>BitConverter.UInt32BitsToSingle(f);
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})
foreach(var (raw,cmd,source) in new[]{(InputBits.LightPunch,"x",200),(InputBits.HeavyPunch,"y",210),(InputBits.LightKick,"a",220),(InputBits.HeavyKick,"b",230)})
{
 int face=seat==0?1:-1;float peer=140*face;
 var f=owner.Start(seat,-140*face,peer,false,seed,3,80);
 for(int i=0;i<39;i++)f=owner.Step(f,InputBits.None).After;
 var global=f.Global;var m=f.Motion;
 var body=normal.StartScheduled(raw,247,face,global.Random);
 bool first=true;int done=0;
 while(!body.Returned)
 {
  float gap=(peer-F(m.PositionX))*face;
  var obs=new SourceRugalQuietGeometry((int)gap,0,global.LastGameTime+1,m.Time,first?0:0,0,B(gap));
  var input=new SourceCommandSliceInput(2,false,first,"S",3,0,0,first?new[]{cmd,"hold"+cmd}:Array.Empty<string>());
  if(first)
  {
    Reject(()=>prefix.StepFarNormalSet(global,input with{Commands=new[]{"x","holdx","a"}},obs,motion,m,normal,body,first));
    Reject(()=>prefix.StepFarNormalSet(global,input,obs with{Gap=200,PreciseGap=B(200)},motion,m,normal,body,first));
    Reject(()=>prefix.StepFarNormalSet(global,input,obs,motion,m with{VelocityX=B(2)},normal,body,first));
  }
  var a=prefix.StepFarNormalSet(global,input,obs,motion,m,normal,body,first);
  var restored=JsonSerializer.Deserialize<SourceRugalPrefixFrame>(JsonSerializer.Serialize(global))!;
  var b=prefix.StepFarNormalSet(restored,input,obs,motion,m,normal,JsonSerializer.Deserialize<SourceRugalNormalSetFrame>(JsonSerializer.Serialize(body))!,first);
  if(JsonSerializer.Serialize(a.Global)!=JsonSerializer.Serialize(b.Global)||a.Motion!=b.Motion||JsonSerializer.Serialize(a.Body)!=JsonSerializer.Serialize(b.Body))throw new Exception("schedule restore");
  if(a.Body.After.OriginalState!=source||a.Global.After.Random!=a.Body.After.Random||a.Global.After.IntBank[50]!=a.Body.After.Var50)throw new Exception("source bank/clock");
  if(a.Motion.After.State!=(a.Body.After.Returned?0:source))throw new Exception("source motion");
  hits+=a.Body.HitDefs.Count;ticks++;global=a.Global.After;m=a.Motion.After;body=a.Body.After;first=false;done++;
  if(done>80)throw new Exception("clock");
 }
 if(F(m.PositionX)!=(-140+(source==210?24:0))*face)throw new Exception("authored displacement");
 returns++;sessions++;
}
Console.WriteLine($"far scheduler {sessions} sessions {ticks} steps/restores {hits} HitDefs {returns} actual state 0 returns {rejects} rejects");
