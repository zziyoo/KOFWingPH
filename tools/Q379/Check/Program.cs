using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;

static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var bank=Path.Combine(args[0],"banks");var ze=Read(Path.Combine(bank,"3"));var te=Read(Path.Combine(bank,"4"));
foreach(bool swap in new[]{false,true})foreach(float space in new[]{34f,112f}){
 var p=new SourceImportedRoundProgram(swap?te:ze,swap?ze:te,new(-160,160));var c=p.Begin(-space,space,1);
 K f=swap?K.Left:K.Right;bool recovered=false;int observed=0;int state=0;bool borrowed=false;
 for(int t=0;t<300;t++){
  K held=t switch{12=>K.Down,13=>K.Down|f,14=>f,15=>K.X,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var r=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(r.Status==replay.Status&&r.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"exact rollback");
  if(r.Status!=SourceImportedRoundStatus.Advanced){
   Need(wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)),"atomic refusal");
   throw new Exception($"{swap}/{space}/{t}: {r.Reason}");
  }
  c=r.After;
  var a=swap?c.Right.Action:c.Left.Action;var b=swap?c.Left.Action:c.Right.Action;state=a.State;borrowed|=b.BorrowedStateOwner==a.Identity;
  foreach(var h in c.Pair.Helpers!.Instances.Where(h=>h.Cursor.State==9000)){
   Need(h.HitOverride is {Time:2} o&&o.Source.Values["stateno"].AsInt==9001&&o.Source.Values["attr"].Text=="SCA,AP"&&h.HitBy?.Count==1,"real source register");
   observed++;
  }
  if(t>20&&a.Control&&a.State==0&&b.Control&&b.State==0&&!c.Pair.Helpers!.Instances.Any(h=>h.Birth.EntryState==9000)){recovered=true;break;}
 }
 Need(observed>0&&(space==112?recovered&&!borrowed&&c.Continuity!.Paid.Count==0:recovered&&borrowed&&c.Continuity!.Paid.Count==6),$"actual recovery/boundary {state} {observed} recovered={recovered} paid={c.Continuity!.Paid.Count} helpers={string.Join(",",c.Pair.Helpers!.Instances.Select(h=>h.Cursor.State))}");

 Console.WriteLine($"PASS {swap}/{space} frames={c.Left.Action.Frame} override={observed} recovered={recovered} payments={c.Continuity!.Paid.Count} borrowed={borrowed}");
}
// Actual Rugal QCF X projectile against Zero's catcher; vary only
// input start offsets, never inject a contact or a projectile.
if(args.Contains("--wave-scan")){
 var ru=Read(Path.Combine(bank,"2"));
 foreach(bool swap in new[]{false,true}){
  bool touch=false;
  foreach(int delay in new[]{0,-8,8,-16,16}){
   var p=new SourceImportedRoundProgram(swap?ru:ze,swap?ze:ru,new(-200,200));var c=p.Begin(-112,112,1);
   K forward=swap?K.Left:K.Right,other=swap?K.Right:K.Left;
   K Motion(int t,K f)=>t switch{0=>K.Down,1=>K.Down|f,2=>f,3=>K.X,_=>K.None};
   int zeroStart=24,otherStart=zeroStart+delay;
   for(int t=0;t<160;t++){
    var z=Motion(t-zeroStart,forward);var r=Motion(t-otherStart,other);
    var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?r:z,swap?z:r);
    var step=p.StepMeteredCombat(c,input);
    if(step.Status==SourceImportedRoundStatus.Advanced&&step.After.Projectiles?.HelperCatches?.Any(catchReceipt=>catchReceipt.Frame==input.Frame)==true)
    {
     var wire=SourceImportedRoundCheckpoint.Capture(c);var repeat=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
     Need(repeat.Status==step.Status&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(repeat.After)),"actual helper catch rollback");
     touch=true;Console.WriteLine($"SCAN swap={swap} delay={delay} t={t} actual helper projectile catch");break;
    }
    if(step.Status!=SourceImportedRoundStatus.Advanced){
     Console.WriteLine($"SCAN swap={swap} delay={delay} t={t} {step.Reason}");
     if(step.Reason?.Contains("projectile contact with helper HitOverride")==true){
      var wire=SourceImportedRoundCheckpoint.Capture(c);var repeat=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
      Need(wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After))&&repeat.Reason==step.Reason&&wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(repeat.After)),"projectile boundary atomic");
      throw new Exception("Actual native projectile catch must now commit.");
     }
     break;
    }
    c=step.After;
   }
   if(touch)break;
  }
  Need(touch,"actual projectile/catcher contact not observed");
 }
}
