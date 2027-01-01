using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir,int anim,string? field=null,string? shape=null,bool reflect=false,bool reflective=false){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");var act=F("source-action-bank.json");
 if(field!=null||reflect||reflective){
  var doc=JsonNode.Parse(act)!;var man=JsonNode.Parse(m)!;
  foreach(var frame in doc["animations"]!.AsArray().Single(x=>x!["id"]!.GetValue<int>()==anim)!["elements"]!.AsArray()){
   if(field!=null)frame![field]=JsonNode.Parse(shape!);
   if(reflect)frame!["projectileReflect"]=true;
   if(reflective)frame!["projectileReflectable"]=true;
  }
  act=JsonSerializer.SerializeToUtf8Bytes(doc);man["products"]!["source-action-bank.json"]=Hash(act);m=JsonSerializer.SerializeToUtf8Bytes(man);
 }
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),act);
}
var root=args[0];var rd=Path.Combine(root,"2");var kd=Path.Combine(root,"1");
var rugal=Read(rd,8110);var kyo=Read(kd,1601);
var wide=Read(kd,1601,"projectileCancel","[[-90,-100,160,0]]");
var empty=Read(kd,1601,"projectileCancel","[]");
var waveWide=Read(rd,8110,"projectileCancelHurt","[[-130,-100,130,0]]");
var waveEmpty=Read(rd,8110,"projectileCancelHurt","[]");
var reflecting=Read(kd,1601,"projectileCancel","[[-90,-100,160,0]]",reflect:true);
var reflectable=Read(rd,8110,"projectileCancelHurt","[[-130,-100,130,0]]",reflective:true);
var kr=Read(Path.Combine(root,"0"),0);
K[] right=[K.Down,K.Down|K.Right,K.Right,K.X],left=[K.Down,K.Down|K.Left,K.Left,K.X];
K At(K[] seq,int i)=>i>=0&&i<seq.Length?seq[i]:K.None;
int ticks=0;
int Cancel(SourceUnifiedRootProgram wave,SourceUnifiedRootProgram counter,bool swap,bool expectCancel,bool reflect=false,int cutoff=180){
 var p=new SourceImportedRoundProgram(swap?counter:wave,swap?wave:counter,new(-160,160));var c=p.Begin(-110,110,1);
 int owner=swap?1:0,seen=-1;
 for(int i=0;i<cutoff;i++){
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?At(right,i-14):At(right,i),swap?At(left,i):At(left,i-14));
  var r=p.StepAirCombat(c,input);
  var again=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(r.Status==SourceImportedRoundStatus.Advanced,$"{i}: {r.Status} {r.Reason}");
  Need(SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(again.After)),"rollback");
  c=r.After;ticks++;
  if(c.Projectiles?.RootCancels?.Count==1){
   Need(expectCancel&&!reflect&&c.Continuity?.Paid.Count==0,"unexpected or paid cancel");
   if(seen<0){
    seen=i;var cancel=c.Projectiles!.RootCancels!.Single();Need(cancel.Geometry!=null&&cancel.Geometry.DefinitionSeat==owner,"missing source cancellation geometry");
    var fresh=new SourceImportedRoundProgram(swap?counter:wave,swap?wave:counter,new(-160,160));
    var ni=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
    var restored=fresh.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),ni);
    Need(restored.Status==SourceImportedRoundStatus.Advanced,"fresh cancellation checkpoint");
    var forged=c with{Projectiles=c.Projectiles with{RootCancels=[cancel with{Geometry=cancel.Geometry! with{WaveX=100000}}]}};
    bool rejected=false;try{fresh.StepAirCombat(forged,ni);}catch(ArgumentException){rejected=true;}Need(rejected,"forged wave position accepted");
    forged=c with{Projectiles=c.Projectiles with{RootCancels=[cancel with{Geometry=null}]}};
    rejected=false;try{SourceImportedRoundCheckpoint.Capture(forged);}catch(ArgumentException){rejected=true;}Need(rejected,"stripped geometry accepted");
    Console.WriteLine($"cancel swap={swap} tick={i}");
   }
  }
  if(c.Projectiles?.Reflections?.Count==1){
   Need(reflect&&c.Projectiles.RootCancels==null,"incorrect reflect disposition");
   if(seen<0){
    seen=i;var reflection=c.Projectiles!.Reflections!.Single();
    var fresh=new SourceImportedRoundProgram(swap?counter:wave,swap?wave:counter,new(-160,160));
    var ni=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
    Need(fresh.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),ni).Status==SourceImportedRoundStatus.Advanced,"fresh reflection source proof");
    var forged=c with{Projectiles=c.Projectiles with{Reflections=[reflection with{WaveX=100000}]}};
    bool rejected=false;try{fresh.StepAirCombat(forged,ni);}catch(ArgumentException){rejected=true;}Need(rejected,"forged reflection accepted");
    Console.WriteLine($"reflect swap={swap} tick={i}");
   }
  }
  if(expectCancel&&i>80&&c.Projectiles?.Instances.Count==0&&c.Left.Action.State==0&&c.Right.Action.State==0)break;
 }
 if(expectCancel){Need(seen>=0,"missing cancellation/reflect");if(reflect)Need(c.Continuity?.Paid.Count==1&&c.Continuity.Paid[0].Receipt.AttackerSeat==1-owner,"reflected actual payoff");}
 else Need(seen<0&&c.Projectiles?.Instances.Any(x=>x.Phase==SourceImportedProjectilePhase.Active)==true,"explicit empty cancel window");
 return seen;
}
foreach(bool swap in new[]{false,true}){
 int native=Cancel(rugal,kyo,swap,true);
 Need(Cancel(rugal,wide,swap,true)<native,"wide independent root field did not cause earlier cancellation");
 Need(Cancel(waveWide,kyo,swap,true)<=native,"wide target field did not cause cancellation");
 Cancel(rugal,empty,swap,false,cutoff:native+1);
 Cancel(waveEmpty,kyo,swap,false,cutoff:native+1);
 Need(Cancel(reflectable,reflecting,swap,true,true)<native,"independent reflection fields not used");
}
(int,int) Ordinary(SourceUnifiedRootProgram actor,bool swap){
 var p=new SourceImportedRoundProgram(swap?kr:actor,swap?actor:kr,new(-160,160));var c=p.Begin(-30,30,1);int frame=-1,damage=0;
 for(int i=0;i<100;i++){
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:At(right,i-14),swap?At(left,i-14):K.None);
  var r=p.StepAirCombat(c,input);Need(r.Status==SourceImportedRoundStatus.Advanced,$"ordinary {i}: {r.Reason}");
  var q=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(q.After)),"ordinary rollback");
  c=r.After;ticks++;
  if(c.Continuity?.Paid.Count==1&&frame<0){frame=i;damage=c.Continuity.Paid[0].Receipt.Damage;Need(c.Continuity.Paid[0].Receipt.ProjectileInstance==null&&c.Continuity.Paid[0].Receipt.AttackerState==1605,$"not actual P HitDef ordinary hit: {c.Continuity.Paid[0].Receipt.AttackerState}");}
  if(frame>=0&&c.Left.Action.State==0&&c.Right.Action.State==0)break;
 }
 Need(frame==32&&damage==36&&c.Continuity?.Paid.Count==1,"ordinary P HitDef lost independent body");
 Console.WriteLine($"ordinary swap={swap} frame={frame} damage={damage}");return(frame,damage);
}
int Clash(SourceUnifiedRootProgram l,SourceUnifiedRootProgram r){
 var p=new SourceImportedRoundProgram(l,r,new(-160,160));var c=p.Begin(-90,90,1);
 for(int i=0;i<50;i++){
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,At(right,i),At(left,i));
  var s=p.StepAirCombat(c,input);Need(s.Status==SourceImportedRoundStatus.Advanced,$"clash {i}: {s.Reason}");
  var q=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(SourceImportedRoundCheckpoint.Capture(s.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(q.After)),"clash rollback");
  c=s.After;ticks++;
  if(c.Projectiles?.Left.Kind==SourceProjectileContactKind.Cancelled&&c.Projectiles.Right.Kind==SourceProjectileContactKind.Cancelled)return i;
 }
 throw new Exception("native wave vs wave clash disappeared");
}
foreach(bool swap in new[]{false,true}){
 var baseline=Ordinary(kyo,swap);
 Need(Ordinary(wide,swap)==baseline&&Ordinary(empty,swap)==baseline,"root cancel overlay changed ordinary Clsn1 attack");
}
int originalClash=Clash(rugal,rugal);
Need(Clash(waveWide,rugal)==originalClash&&Clash(rugal,waveEmpty)==originalClash,"root cancel hurt affected wave mutual clash");
Console.WriteLine($"clash unchanged={originalClash} PASS ticks={ticks}");
