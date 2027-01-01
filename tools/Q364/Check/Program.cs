using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir,bool asymmetric=false){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");var act=F("source-action-bank.json");
 if(asymmetric){
  var doc=JsonNode.Parse(act)!;var manifest=JsonNode.Parse(m)!;
  foreach(var row in doc["states"]!.AsArray().Where(x=>x!["state"]!.GetValue<int>()==200))
   foreach(var controller in row!["controllers"]!.AsArray().Where(x=>x!["kind"]!.GetValue<string>()=="hitdef"))
    controller!["values"]!["hitpausedefender"]!["value"]="5";
  act=JsonSerializer.SerializeToUtf8Bytes(doc);manifest["products"]!["source-action-bank.json"]=Hash(act);m=JsonSerializer.SerializeToUtf8Bytes(manifest);
 }
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),act);
}
var root=Path.Combine(args[0],args.Length>1?args[1]:"banks");
var defender=Read(Path.Combine(root,"0"));int ticks=0;
foreach(bool swap in new[]{false,true})foreach(bool asymmetric in new[]{false,true}){
 var kyo=Read(Path.Combine(root,"1"),asymmetric);
 var p=new SourceImportedRoundProgram(swap?defender:kyo,swap?kyo:defender,new(-160,160));
 var c=p.Begin(-30,30,1);bool collided=false;SourceImportedTradeProof? proof=null;
 for(int i=0;i<100;i++){
  K k=i==1?K.X:K.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,k,k);
  var r=p.StepAirCombat(c,input);
  if(r.Contacts.Count>0||r.Status!=SourceImportedRoundStatus.Advanced)Console.WriteLine($"swap={swap} i={i} {r.Status} {r.Reason} contacts={r.Contacts.Select(x=>x.AttackerSeat).Distinct().Count()} decisions={r.Decisions?.Count}");
  Need(r.Status==SourceImportedRoundStatus.Advanced,$"same priority trade: {i}: {r.Status} {r.Reason}");
  var q=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(q.Status==r.Status&&SourceImportedRoundCheckpoint.Capture(q.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)),"rollback");
  c=r.After;ticks++;
  if(i==3){
   collided=true;proof=c.Continuity!.TradeProof;
   Need(c.Trade!=null&&proof!=null&&r.Contacts.Select(x=>x.AttackerSeat).Distinct().Count()==2&&r.Decisions?.Count==2&&r.Decisions.All(x=>x.Kind==SourceImportedContactKind.Hit),"two genuine hit decisions");
   Need(c.Continuity.Paid.Count==0&&c.Continuity.LeftContact.Hit==1&&c.Continuity.RightContact.Hit==1&&c.Left.Action.ReactionEntryPending&&c.Right.Action.ReactionEntryPending,"pending dual settlement");
   var left=c.Trade!.LeftAttack.Receipt;var right=c.Trade.RightAttack.Receipt;
   Need(left.Damage==(swap?30:23)&&right.Damage==(swap?23:30)&&left.Priority==3&&right.Priority==3&&
    left.ReceiverShake==(asymmetric&&!swap?5:10)&&right.ReceiverShake==(asymmetric&&swap?5:10),"authored damage and independent receive pauses");
   Console.WriteLine($"swap={swap} asym={asymmetric} incoming shake={right.ReceiverShake}/{left.ReceiverShake} outgoing raw={left.AttackerFreeze}/{right.AttackerFreeze}");
   var fresh=new SourceImportedRoundProgram(swap?defender:kyo,swap?kyo:defender,new(-160,160));
   var ni=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
   var direct=p.StepAirCombat(c,ni);var restored=fresh.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),ni);
   Need(restored.Status==SourceImportedRoundStatus.Advanced&&SourceImportedRoundCheckpoint.Capture(restored.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(direct.After)),"fresh pending trade");
  }
  if(i==4){
   var left=proof!.LeftAttack.Receipt;var right=proof.RightAttack.Receipt;
   int Power(SourceImportedContactReceipt own,SourceImportedContactReceipt incoming,int max)=>Math.Min(max,own.AttackerPowerBefore+(own.AttackerPowerAfter-own.AttackerPowerBefore)+(incoming.ReceiverPowerAfter-incoming.ReceiverPowerBefore));
   Need(c.Continuity!.Paid.Count==2&&c.Continuity.Life(0)==right.ReceiverLifeAfter&&c.Continuity.Life(1)==left.ReceiverLifeAfter&&
    c.Left.Action.Power==Power(left,right,c.Left.Action.PowerMax)&&c.Right.Action.Power==Power(right,left,c.Right.Action.PowerMax),"simultaneous damage and combined source power");
   Console.WriteLine($"power={c.Left.Action.Power}/{c.Right.Action.Power}");
  }
  if(c.Trade is {} t)Need(t.LeftAttack.Reaction.ShakeTime==Math.Max(0,t.LeftAttack.Receipt.ReceiverShake-(i-3))&&
    t.RightAttack.Reaction.ShakeTime==Math.Max(0,t.RightAttack.Receipt.ReceiverShake-(i-3)),"independent incoming clock");
  if(i>3&&c.Continuity?.Paid.Count==2&&c.Left.Action.State==0&&c.Right.Action.State==0)break;
 }
 Need(collided&&c.Trade==null&&c.Continuity?.Paid.Count==2&&c.Continuity.Paid[0].Receipt.Frame==c.Continuity.Paid[1].Receipt.Frame&&c.Left.Action.State==0&&c.Right.Action.State==0&&c.Left.Action.Control&&c.Right.Action.Control,"both paid and recovered");
 var completed=new SourceImportedRoundProgram(swap?defender:kyo,swap?kyo:defender,new(-160,160));
 var inputNext=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 var continued=completed.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),inputNext);
 Need(continued.Status==SourceImportedRoundStatus.Advanced&&continued.After.Continuity!.Paid.Count==2,"fresh completed pair");
 var wrong=proof!.RightAttack with{Receipt=proof.RightAttack.Receipt with{Damage=proof.RightAttack.Receipt.Damage+1,ReceiverLifeAfter=proof.RightAttack.Receipt.ReceiverLifeAfter-1}};
 var forged=c with{Continuity=c.Continuity! with{Paid=[proof.LeftAttack,wrong],TradeProof=proof with{RightAttack=wrong}}};
 bool rejected=false;try{completed.StepAirCombat(forged,inputNext);}catch(ArgumentException){rejected=true;}Need(rejected,"forged paired damage accepted");
 Console.WriteLine($"PASS swap={swap} life={c.Continuity!.Life(0)}/{c.Continuity.Life(1)}");
}
Console.WriteLine($"PASS total ticks={ticks}");
