using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var zero=Read(Path.Combine(args[0],"throw-banks","3"));var kyo=Read(Path.Combine(args[0],"throw-banks","1"));var defender=Read(Path.Combine(args[0],"banks","0"));
int ticks=0;
foreach(var route in new[]{(actor:zero,key:K.Y,p1:810,p2:820),(actor:kyo,key:K.Y,p1:810,p2:820),(actor:kyo,key:K.B,p1:830,p2:840)})
foreach(bool swap in new[]{false,true}){
 var attacker=route.actor;
 var p=new SourceImportedRoundProgram(swap?defender:attacker,swap?attacker:defender,new(-160,160));
 var c=p.Begin(-24,24,1);
 bool captured=false;
 for(int i=0;i<30;i++){
  K k=i==1?(swap?K.Left:K.Right)|route.key:K.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:k,swap?k:K.None);
  var r=p.StepAirCombat(c,input);
  var q=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(r.Status==q.Status&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(q.After)),"rollback mismatch");
  ticks++;
  Console.WriteLine($"route={route.p1}/{route.p2} swap={swap} tick={i} {r.Status} {r.Reason} states={r.After.Left.Action.State}/{r.After.Right.Action.State} boxes={r.Contacts.Count}");
  if(r.Contacts.Any(x=>x.Layer==SourceImportedContactLayer.Throw)){
   Need(r.Status==SourceImportedRoundStatus.Advanced,"throw capture did not settle: "+r.Reason);
   var a=swap?r.After.Right.Action:r.After.Left.Action;var b=swap?r.After.Left.Action:r.After.Right.Action;
   Need(a.State==route.p1&&b.State==route.p2&&b.BorrowedStateOwner==a.Identity&&b.Execution.MoveType=="H"&&!a.Control&&!b.Control,"capture transfer did not preserve ownership");
   Need(r.After.Continuity?.Paid.Count==0&&r.After.Ground==null,"throw fabricated ordinary damage");
   var receipt=r.After.ThrowCapture??throw new Exception("missing independent throw proof");
   Need(receipt.AttackerSeat==(swap?1:0)&&a.ThrowEntryPending&&b.ThrowEntryPending&&receipt.Hit.Values["numhits"].AsInt==0,"bad throw proof");
   var saved=SourceImportedRoundCheckpoint.Capture(r.After);
   var restored=SourceImportedRoundCheckpoint.Restore(saved);
   var tail=p.StepAirCombat(restored,new(restored.Left.Action.Frame,K.None,K.None));
   Need(tail.Status==SourceImportedRoundStatus.SourceRefused&&tail.Reason?.Contains("targetbind",StringComparison.OrdinalIgnoreCase)==true&&saved.SequenceEqual(SourceImportedRoundCheckpoint.Capture(tail.After)),"unlinked timeline must stop atomically");
   bool rejected=false;
   try {
    var forged=restored with{ThrowCapture=receipt with{AttackIndex=999}};
    p.StepAirCombat(forged,new(forged.Left.Action.Frame,K.None,K.None));
   } catch(ArgumentException){rejected=true;}
   Need(rejected,"forged throw geometry accepted");
   captured=true;break;
  }
  Need(r.Status==SourceImportedRoundStatus.Advanced,$"source refused at {i}: {r.Reason}");c=r.After;
 }
 Need(captured,"no actual throw contact");
}
foreach(bool swap in new[]{false,true}){
 var p=new SourceImportedRoundProgram(swap?defender:zero,swap?zero:defender,new(-160,160));
 var c=p.Begin(-24,24,1);
 c=p.StepAirCombat(c,new(c.Left.Action.Frame,K.None,K.None)).After;
 SourceCandidateHitBySlot[] mask=[new(0,2,0,2,true)];
 c=swap?c with{LeftHitBy=mask}:c with{RightHitBy=mask};
 K key=(swap?K.Left:K.Right)|K.Y;
 var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:key,swap?key:K.None);
 var r=p.StepAirCombat(c,input);var q=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
 Need(r.Status==SourceImportedRoundStatus.Advanced&&r.After.ThrowCapture==null&&r.After.Ground==null&&r.After.Continuity?.Paid.Count==0&&
  r.Decisions?.Single().Kind==SourceImportedContactKind.Miss&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(q.After)),"NT HitBy exclusion failed");
 ticks+=2;
 Console.WriteLine($"immune swap={swap}");
}
Console.WriteLine($"PASS ticks={ticks}");
