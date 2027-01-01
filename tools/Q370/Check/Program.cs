using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir,bool low=false){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");var act=F("source-action-bank.json");
 if(low){var d=JsonNode.Parse(act)!;var man=JsonNode.Parse(m)!;d["profile"]!["dataDizzyPoints"]=20;act=JsonSerializer.SerializeToUtf8Bytes(d);man["products"]!["source-action-bank.json"]=Hash(act);m=JsonSerializer.SerializeToUtf8Bytes(man);}
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),act);
}
var root=Path.Combine(args[0],"banks");int ticks=0;
foreach(bool swap in new[]{false,true})foreach(bool strike in new[]{false,true})foreach(bool low in new[]{false,true}){
 var attacker=Read(Path.Combine(root,strike?"1":"0"));var receiver=Read(Path.Combine(root,strike?"0":"3"),low);
 var p=new SourceImportedRoundProgram(swap?receiver:attacker,swap?attacker:receiver,new(-160,160));
 int seat=swap?0:1;int dist=strike?24:18;var c=p.Begin(-dist,dist,1);bool captured=false,settled=false;int locked=0;int debit=0;
 for(int i=0;i<340;i++){
  K forward=swap?K.Left:K.Right;
  K k=i==1?forward|K.Y:!strike&&i==2?forward:K.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:k,swap?k:K.None);
  var r=p.StepMeteredCombat(c,input);Need(r.Status==SourceImportedRoundStatus.Advanced,$"throw strike={strike} swap={swap} low={low} i={i}: {r.Reason}");
  var q=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(q.Status==r.Status&&SourceImportedRoundCheckpoint.Capture(q.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)),"metered throw rollback");
  c=r.After;ticks++;var d=c.Meters!.At(seat);var a=seat==0?c.Left.Action:c.Right.Action;
  captured|=c.ThrowCapture!=null;
  if(c.ThrowCapture!=null){
    Need(!d.InputLocked&&d.Dizzy==d.DizzyMax&&d.Guard==d.GuardMax,"no invented throw debit or lock during borrow");
    if(i==8){var fresh=new SourceImportedRoundProgram(swap?receiver:attacker,swap?attacker:receiver,new(-160,160));
       var next=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
       var f=fresh.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),next);
       Need(f.Status==SourceImportedRoundStatus.Advanced,"fresh active metered throw");}
  }
  if(!settled&&strike&&c.Continuity!.Paid.Count==1){
   var rec=c.Continuity.Paid[0].Receipt;
   Need(rec.Damage==100&&rec.MeterDamage is {Dizzy:>0,Guard:0}&&c.Continuity.ThrowPayments==null,"actual throw strike meter debit");
   debit=rec.MeterDamage!.Dizzy;Need(d.Dizzy==Math.Max(0,d.DizzyMax-debit)&&d.DizzyCooldown==60,"source meter debit");
   settled=true;
   var fresh=new SourceImportedRoundProgram(swap?receiver:attacker,swap?attacker:receiver,new(-160,160));
   var next=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
   Need(fresh.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),next).Status==SourceImportedRoundStatus.Advanced,"fresh paid strike");
   var proof=c.Continuity.CompletedThrowTimeline!;
   var fake=proof.Strike! with{Receipt=rec with{MeterDamage=rec.MeterDamage with{Dizzy=debit+1}}};
   var forged=c with{Continuity=c.Continuity with{Paid=[fake],CompletedThrowTimeline=proof with{Strike=fake}}};
   bool rejected=false;try{rejected=fresh.StepMeteredCombat(forged,next).Status!=SourceImportedRoundStatus.Advanced;}catch(ArgumentException){rejected=true;}Need(rejected,"forged captured strike meter receipt");
  }
  if(!strike&&c.Continuity!.ThrowPayments is {Count:1} payments){Need(payments[0].Damage==95&&c.Continuity.Paid.Count==0&&d.Dizzy==d.DizzyMax&&d.Guard==d.GuardMax,"TargetLifeAdd must not fabricate a hit meter debit");settled=true;}
  if(d.Phase==SourceImportedMeterPhase.Dizzy){locked++;Need(c.ThrowCapture==null&&a.State==0&&!a.Control&&a.BorrowedStateOwner==null&&a.BorrowedAnimation==null,"defer dizzy until own grounded state after throw");}
  if(captured&&settled&&c.Left.Action.State==0&&c.Right.Action.State==0&&c.Left.Action.Control&&c.Right.Action.Control&&!d.InputLocked&&c.ThrowCapture==null)break;
 }
 Need(captured&&settled&&c.ThrowCapture==null&&c.Continuity!.Life(seat)==(strike?1100:1405)&&c.Left.Action.Control&&c.Right.Action.Control,"throw full completion");
 Need(locked==(strike&&low?180:0),"meter threshold/recovery");
 Console.WriteLine($"PASS strike={strike} swap={swap} low={low} debit={debit} lock={locked} life={c.Continuity!.Life(seat)}");
}
Console.WriteLine($"PASS total {ticks} frames");
