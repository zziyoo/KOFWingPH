using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir,string mode="",int guard=1000,int dizzy=1000,bool asymmetric=false)
{
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var act=F("source-action-bank.json");var m=F("source-unified-root.json");
 var doc=JsonNode.Parse(act)!;var man=JsonNode.Parse(m)!;
 doc["profile"]!["dataGuardPoints"]=guard;doc["profile"]!["dataDizzyPoints"]=dizzy;
 if(asymmetric)
 foreach(var row in doc["states"]!.AsArray().Where(x=>x!["state"]!.GetValue<int>()==200))
 foreach(var controller in row!["controllers"]!.AsArray().Where(x=>x!["kind"]!.GetValue<string>()=="hitdef"))
    controller!["values"]!["hitpausedefender"]!["value"]="5";
 if(mode.StartsWith("gp"))
 foreach(var row in doc["animations"]!.AsArray())
 foreach(var f in row!["elements"]!.AsArray())
 if(row!["id"]!.GetValue<int>() is 200 or 205)
 {
    f!["guardPoint"]=JsonNode.Parse("[[-120,-110,120,0]]");
    f["guardPointRule"]=mode=="gp-force"?JsonNode.Parse("{\"mode\":\"forceGuard\",\"postures\":\"SCA\",\"classes\":\"NA,SA,HA,SP\"}"):
     JsonNode.Parse("{\"mode\":\"retainGuard\",\"chip\":\"none\",\"receiverPause\":\""+(mode=="gp-retain-noPause"?"none":"guardPause")+"\",\"postures\":\"SCA\",\"classes\":\"NA,SA,HA,SP\"}");
    foreach(var b in f["attack"]!.AsArray()){b![0]=-260;b[2]=-200;}
 }
 act=JsonSerializer.SerializeToUtf8Bytes(doc);man["products"]!["source-action-bank.json"]=Hash(act);m=JsonSerializer.SerializeToUtf8Bytes(man);
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),act);
}
var root=Path.Combine(args[0],"banks");int ticks=0;
foreach(bool swap in new[]{false,true})
foreach(string mode in new[]{"gp-force","gp-retain","gp-retain-noPause"})
foreach(int threshold in new[]{20,1000}){
 var source=Read(Path.Combine(root,"0"));var defender=Read(Path.Combine(root,"1"),mode,threshold);
 var p=new SourceImportedRoundProgram(swap?defender:source,swap?source:defender,new(-160,160));
 var c=p.Begin(-30,30,1);int seat=swap?0:1;int lockFrames=0;bool paid=false,seenPending=false,seenActive=false;int debit=0;
 for(int i=0;i<180;i++){
  var k=i==1?K.X:K.None;var input=new SourceImportedRoundInput(c.Left.Action.Frame,k,k);
  var r=p.StepMeteredCombat(c,input);Need(r.Status==SourceImportedRoundStatus.Advanced,$"{mode} swap={swap} threshold={threshold} frame={i}: {r.Reason}");
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"GP rollback");
  c=r.After;ticks++;var s=c.Meters!.At(seat);var a=seat==0?c.Left.Action:c.Right.Action;
  if(!paid&&c.Continuity!.Paid.Count==1){
   paid=true;var rec=c.Continuity.Paid[0].Receipt;
   Need(rec.GuardPoint&&rec.Guarded&&rec.MeterDamage is {Dizzy:0,Guard:>0},"paid guard debit");
   debit=rec.MeterDamage!.Guard;
   Need(s.Guard==Math.Max(0,threshold-debit)&&s.Dizzy==s.DizzyMax&&s.GuardCooldown==60,"applied guard debit once");
   var fresh=new SourceImportedRoundProgram(swap?defender:source,swap?source:defender,new(-160,160));
   var ni=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
   Need(fresh.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),ni).Status==SourceImportedRoundStatus.Advanced,"fresh metered proof");
   var proof=c.Continuity.GuardPointProof!;
   var bogus=proof.Payment with{Receipt=rec with{MeterDamage=rec.MeterDamage! with{Guard=debit+1}}};
   var forged=c with{Continuity=c.Continuity with{Paid=[bogus],GuardPointProof=proof with{Payment=bogus}}};
   bool rejected=false;try{fresh.StepMeteredCombat(forged,ni);}catch(ArgumentException){rejected=true;}Need(rejected,"forged GP meter receipt");
  }
  if(s.Phase==SourceImportedMeterPhase.GuardBreakPending){seenPending=true;Need(s.Guard==0,"pending guard depleted");}
  if(s.Phase==SourceImportedMeterPhase.GuardBreak){seenActive=true;lockFrames++;Need(!a.Control&&s.Guard==0,"active guard break control");}
  if(paid&&c.Left.Action.State==0&&c.Right.Action.State==0&&s.Phase==SourceImportedMeterPhase.None&&(!seenPending||seenActive))break;
 }
 Need(paid&&c.Continuity!.Paid.Count==1,"single GP payment");
 Need(threshold==20?seenPending&&seenActive&&lockFrames==80&&c.Meters!.At(seat).Guard==threshold:!seenActive&&c.Meters!.At(seat).Guard==threshold-debit,"guard threshold/restore");
 Console.WriteLine($"PASS {mode} swap={swap} threshold={threshold} debit={debit} lock={lockFrames}");
}
foreach(bool swap in new[]{false,true})foreach(bool asymmetric in new[]{false,true})foreach(int threshold in new[]{20,1000}){
 var kr=Read(Path.Combine(root,"0"),dizzy:threshold);var kyo=Read(Path.Combine(root,"1"),dizzy:threshold,asymmetric:asymmetric);
 var p=new SourceImportedRoundProgram(swap?kr:kyo,swap?kyo:kr,new(-160,160));
 var c=p.Begin(-30,30,1);bool paid=false;
 int[] locked=[0,0];
 for(int i=0;i<260;i++){
  K k=i==1?K.X:K.None;var input=new SourceImportedRoundInput(c.Left.Action.Frame,k,k);
  var r=p.StepMeteredCombat(c,input);Need(r.Status==SourceImportedRoundStatus.Advanced,$"trade {swap} {threshold} {i}: {r.Reason}");
  var q=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(SourceImportedRoundCheckpoint.Capture(q.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)),"trade rollback");
  c=r.After;ticks++;
  if(!paid&&c.Continuity!.Paid.Count==2){
   paid=true;
   for(int seat=0;seat<2;seat++){
    var rec=c.Continuity.Paid.Single(x=>x.Receipt.ReceiverSeat==seat).Receipt;var s=c.Meters!.At(seat);
    Need(rec.MeterDamage is {Dizzy:>0,Guard:0}&&s.Dizzy==Math.Max(0,threshold-rec.MeterDamage.Dizzy)&&s.DizzyCooldown==60,"dual meter payment");
   }
   var fresh=new SourceImportedRoundProgram(swap?kr:kyo,swap?kyo:kr,new(-160,160));
   var ni=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
   Need(fresh.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),ni).Status==SourceImportedRoundStatus.Advanced,"fresh metered trade");
   var proof=c.Continuity.TradeProof!;
   var bogus=proof.RightAttack with{Receipt=proof.RightAttack.Receipt with{MeterDamage=proof.RightAttack.Receipt.MeterDamage! with{Dizzy=proof.RightAttack.Receipt.MeterDamage!.Dizzy+1}}};
   var forged=c with{Continuity=c.Continuity with{Paid=[proof.LeftAttack,bogus],TradeProof=proof with{RightAttack=bogus}}};
   bool rejected=false;try{fresh.StepMeteredCombat(forged,ni);}catch(ArgumentException){rejected=true;}Need(rejected||fresh.StepMeteredCombat(forged,ni).Status!=SourceImportedRoundStatus.Advanced,"forged trade meter receipt");
  }
  for(int seat=0;seat<2;seat++)if(c.Meters!.At(seat).Phase==SourceImportedMeterPhase.Dizzy)locked[seat]++;
  if(paid&&c.Trade==null&&c.Left.Action.State==0&&c.Right.Action.State==0&&!c.Meters!.Left.InputLocked&&!c.Meters.Right.InputLocked)break;
 }
 Need(paid&&c.Continuity!.Paid.Count==2&&c.Trade==null,"dual payment and recovery");
 Need(threshold==20?locked.All(x=>x==180):locked.All(x=>x==0),"dual dizzy lock");
 Console.WriteLine($"PASS trade swap={swap} asymmetric={asymmetric} threshold={threshold} dizzy={string.Join("/",locked)}");
}
Console.WriteLine($"PASS {ticks} frames");
