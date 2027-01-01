using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir,bool asymmetric=false)
{
    byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var act=F("source-action-bank.json");var m=F("source-unified-root.json");
    if(asymmetric){
        var doc=JsonNode.Parse(act)!;var man=JsonNode.Parse(m)!;
        foreach(var row in doc["states"]!.AsArray().Where(r=>r!["state"]!.GetValue<int>()==200))
            foreach(var controller in row!["controllers"]!.AsArray().Where(r=>r!["kind"]!.GetValue<string>()=="hitdef"))
                controller!["values"]!["hitpausedefender"]!["value"]="5";
        act=JsonSerializer.SerializeToUtf8Bytes(doc);man["products"]!["source-action-bank.json"]=Hash(act);m=JsonSerializer.SerializeToUtf8Bytes(man);
    }
    return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),act);
}
var root=Path.Combine(args[0],"banks");var attacker=Read(Path.Combine(root,"0"));int ticks=0;
foreach(bool swap in new[]{false,true})foreach(bool metered in new[]{false,true})foreach(bool asymmetric in new[]{false,true}){
 var defender=Read(Path.Combine(root,"1"),asymmetric);
 var p=new SourceImportedRoundProgram(swap?defender:attacker,swap?attacker:defender,new(-160,160));
 var c=p.Begin(-30,30,1);int launched=0;int release=1;
 int[] expected=[0,1,3,5,6];
 SourceImportedRoundStep Step(SourceImportedRoundProgram host,SourceImportedRoundCursor prior,SourceImportedRoundInput input)=>metered?host.StepMeteredCombat(prior,input):host.StepAirCombat(prior,input);
 for(int i=0;i<400;i++){
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  K atk=K.None,def=K.None;int paid=c.Continuity?.Paid.Count??0;
  if(launched<4&&paid==expected[launched]&&a.Control&&d.Control&&(a.State is 0 or 20)&&d.State==0){
    if(Math.Abs(a.X-d.X)>60){atk=swap?K.Left:K.Right;release=1;}
    else if(a.State!=0||release>0){if(a.State==0)release--;}
    else {atk=K.X;def=launched is 0 or 3?K.None:K.X;launched++;release=1;}
  }
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?def:atk,swap?atk:def);
  var r=Step(p,c,input);Need(r.Status==SourceImportedRoundStatus.Advanced,$"swap={swap} metered={metered} tick={i} launched={launched} paid={paid}: {r.Status} {r.Reason}");
  var replay=Step(p,SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(replay.Status==r.Status&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"rollback");
  var prior=c;c=r.After;ticks++;
  if(c.Trade is {} trade&&c.Left.Action.Frame==c.Continuity!.TradeProof!.Input.Frame+1){
    var freshPending=new SourceImportedRoundProgram(swap?defender:attacker,swap?attacker:defender,new(-160,160));
    var n=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
    Need(Step(freshPending,SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),n).Status==SourceImportedRoundStatus.Advanced,"fresh pending paired proof");
    if(asymmetric)Need(trade.LeftAttack.Receipt.ReceiverShake!=trade.RightAttack.Receipt.ReceiverShake,"independent receiver pause budgets");
  }
  if(c.Continuity!.Paid.Count>paid){
   Need(c.Continuity.Paid.Count==expected[launched],"exact payments");
   if(launched is 2 or 3){
    var pair=c.Continuity.Paid.TakeLast(2).ToArray();
    Need(pair[0].Receipt.AttackerSeat==0&&pair[1].Receipt.AttackerSeat==1&&pair[0].Receipt.Frame==pair[1].Receipt.Frame,"same-frame seat ordered pair");
    Need(pair.All(x=>!x.Receipt.Guarded&&!x.ComboHit&&(!metered||x.Receipt.MeterDamage is {Dizzy:>0})),"independent ordinary meter");
    for(int seat=0;seat<2;seat++){
      var outgoing=pair[seat].Receipt;var incoming=pair[1-seat].Receipt;
      var actor=seat==0?c.Left.Action:c.Right.Action;
      Need(c.Continuity.Life(seat)==incoming.ReceiverLifeAfter&&prior.Continuity!.Life(seat)==incoming.ReceiverLifeBefore,"exact source life chain");
      Need(actor.Power==Math.Min(actor.PowerMax,outgoing.AttackerPowerBefore+outgoing.AttackerPowerAfter-outgoing.AttackerPowerBefore+incoming.ReceiverPowerAfter-incoming.ReceiverPowerBefore),"exact combined power");
      if(metered){
        var old=prior.Meters!.At(seat);var now=c.Meters!.At(seat);
        Need(now.Dizzy==Math.Max(0,old.Dizzy-incoming.MeterDamage!.Dizzy)&&now.Guard==old.Guard,"exact independent meter debit");
      }
    }
   }
  }
  if(c.Continuity.Paid.Count==6&&c.Left.Action.State==0&&c.Right.Action.State==0&&c.Left.Action.Control&&c.Right.Action.Control)break;
 }
 Need(c.Continuity!.Paid.Count==6&&launched==4,"ordinary then two paired trades then ordinary");
 var fresh=new SourceImportedRoundProgram(swap?defender:attacker,swap?attacker:defender,new(-160,160));
 var next=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 Need(Step(fresh,SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),next).Status==SourceImportedRoundStatus.Advanced,"fresh completed repeated trade proof");
 var latest=c.Continuity.TradeProof!;var prefix=c.Continuity.PreviousTradeProofs!;
 Need(prefix.Count==1,"two independent trade proofs");
 Need(latest.EntryCheckpoint.Length<2*prefix[0].EntryCheckpoint.Length,"flat checkpoint size");
 using(var doc=JsonDocument.Parse(latest.EntryCheckpoint)){
  Need(doc.RootElement.GetProperty("Format").GetInt32()==3&&!doc.RootElement.GetProperty("Continuity").TryGetProperty("TradeProof",out _)&&
      !doc.RootElement.GetProperty("Continuity").TryGetProperty("PreviousTradeProofs",out _),"flat format 3 proof prefix");
 }
 bool rejected=false;try{SourceImportedRoundCheckpoint.Restore(latest.EntryCheckpoint);}catch(ArgumentException){rejected=true;}Need(rejected,"prefix cannot restore alone");
 void Reject(SourceImportedRoundCursor forged,string reason){
    bool denied=false;try{denied=Step(fresh,forged,next).Status!=SourceImportedRoundStatus.Advanced;}catch(ArgumentException){denied=true;}Need(denied,reason);
 }
 Reject(c with{Continuity=c.Continuity with{PreviousTradeProofs=null}},"missing earlier pair proof");
 var ordinary=c.Continuity.Paid[0];var changed=ordinary with{Receipt=ordinary.Receipt with{AttackerPowerAfter=ordinary.Receipt.AttackerPowerAfter+1}};
 Reject(c with{Continuity=c.Continuity with{Paid=[changed,..c.Continuity.Paid.Skip(1)]}},"ordinary history must match proof");
 var swapped=latest.LeftAttack with{Receipt=latest.LeftAttack.Receipt with{AttackerPowerAfter=latest.LeftAttack.Receipt.AttackerPowerAfter+1}};
 Reject(c with{Continuity=c.Continuity with{Paid=[..c.Continuity.Paid.Take(3),swapped,..c.Continuity.Paid.Skip(4)],TradeProof=latest with{LeftAttack=swapped}}},"forged latest pair");
 Console.WriteLine($"PASS asymmetric={asymmetric} swap={swap} metered={metered} paid={c.Continuity.Paid.Count} size={SourceImportedRoundCheckpoint.Capture(c).Length}");
}
Console.WriteLine($"PASS ticks={ticks}");
