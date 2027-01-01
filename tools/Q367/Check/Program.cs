using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir,string mode="")
{
    byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var act=F("source-action-bank.json");var m=F("source-unified-root.json");
    if(mode!=""){
        var doc=JsonNode.Parse(act)!;var man=JsonNode.Parse(m)!;
        foreach(var row in doc["animations"]!.AsArray())
          foreach(var f in row!["elements"]!.AsArray()){
            if(mode.StartsWith("gp")){
                int anim=row["id"]!.GetValue<int>();
                if(anim==200||anim==205){
                    f!["guardPoint"]=JsonNode.Parse("[[-120,-110,120,0]]");
                    f["guardPointRule"]=JsonNode.Parse("{\"mode\":\"retainGuard\",\"chip\":\""+(mode.Contains("chip")?"guardDamage":"none")+"\",\"receiverPause\":\""+(mode.Contains("noPause")?"none":"guardPause")+"\",\"postures\":\"SCA\",\"classes\":\""+(mode=="gp-excluded"?"SA":"NA,SA,HA,SP")+"\"}");
                    foreach(var b in f["attack"]!.AsArray()){b![0]=-260;b[2]=-200;}
                }
            }
        }
        act=JsonSerializer.SerializeToUtf8Bytes(doc);man["products"]!["source-action-bank.json"]=Hash(act);m=JsonSerializer.SerializeToUtf8Bytes(man);
    }
    return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),act);
}

var root=Path.Combine(args[0],"banks");var attacker=Read(Path.Combine(root,"0"));int ticks=0;
foreach(bool swap in new[]{false,true})foreach(string mode in new[]{"gp-retain","gp-noPause","gp-chip","gp-chip-noPause"}){
 var defender=Read(Path.Combine(root,"1"),mode);
 var p=new SourceImportedRoundProgram(swap?defender:attacker,swap?attacker:defender,new(-160,160));
 var c=p.Begin(-30,30,1);int seat=swap?1:0;bool seen=false;int held=0,atkHeld=0;
 for(int i=0;i<180;i++){
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,i==1?K.X:K.None,i==1?K.X:K.None);
  var prior=swap?c.Left.Action:c.Right.Action;var priorAtk=swap?c.Right.Action:c.Left.Action;
  var r=p.StepAirCombat(c,input);Need(r.Status==SourceImportedRoundStatus.Advanced,$"swap={swap} tick={i}: {r.Status} {r.Reason}");
  var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"rollback");
  c=r.After;ticks++;var d=swap?c.Left.Action:c.Right.Action;
  if(r.Contacts.Count>0){
   Need(!seen&&c.Ground==null&&c.Continuity?.Paid.Count==1,"retained GP single immediate payment");
   var receipt=c.Continuity!.Paid[0].Receipt;
   Need(receipt.GuardPoint&&receipt.Guarded&&receipt.Damage==0&&d.State==200&&d.Execution.MoveType=="A"&&d.ActiveHit!=null&&receipt.ReceiverState==d.State,"retained state/active attack");
   seen=true;held=receipt.ReceiverShake;atkHeld=receipt.AttackerFreeze;
   Need(atkHeld>0&&(mode.Contains("noPause")?held==0:held>0),"explicit independent pause policy");
   Need((swap?c.Right.Action:c.Left.Action).Power==receipt.AttackerPowerAfter&&d.Power==receipt.ReceiverPowerAfter,"paid guard power");
   var fresh=new SourceImportedRoundProgram(swap?defender:attacker,swap?attacker:defender,new(-160,160));
   var ni=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
   Need(fresh.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),ni).Status==SourceImportedRoundStatus.Advanced,"fresh proof");
   var proof=c.Continuity.GuardPointProof!;
   var bogus=proof.Payment with{Receipt=receipt with{Damage=1,ReceiverLifeAfter=receipt.ReceiverLifeBefore-1}};
   var forged=c with{Continuity=c.Continuity with{Paid=[bogus],GuardPointProof=proof with{Payment=bogus}}};
   bool rejected=false;try{fresh.StepAirCombat(forged,ni);}catch(ArgumentException){rejected=true;}Need(rejected,"forged retained payment");
  }else if(seen){
    if(held>0){Need(d.Time==prior.Time&&d.State==prior.State,"receiver independent freeze");held--;}
    if(atkHeld>0){var a=swap?c.Right.Action:c.Left.Action;Need(a.Time==priorAtk.Time&&a.State==priorAtk.State,"attacker independent freeze");atkHeld--;}
 }
  if(seen&&d.State==0&&c.Left.Action.State==0&&c.Right.Action.State==0)break;
 }
 Need(seen&&held==0&&atkHeld==0&&c.Continuity!.Paid.Count==1&&c.Left.Action.State==0&&c.Right.Action.State==0,"retained GP full recovery");
}
foreach(bool swap in new[]{false,true})foreach(string mode in new[]{"gp-retain","gp-chip"}){
 var source=Read(Path.Combine(root,"1"));var defender=Read(Path.Combine(root,"1"),mode);
 var p=new SourceImportedRoundProgram(swap?defender:source,swap?source:defender,new(-160,160));
 var c=p.Begin(-30,30,1);bool seen=false;
 for(int i=0;i<100;i++){
  K f=swap?K.Left:K.Right;
  K a=i switch{14=>K.Down,15=>K.Down|f,16=>f,17=>K.X,_=>K.None};
  K d=i==25?K.X:K.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?d:a,swap?a:d);
  var r=p.StepAirCombat(c,input);Need(r.Status==SourceImportedRoundStatus.Advanced,$"special {mode} swap={swap} tick={i}: {r.Reason}");
  var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"special rollback");
  c=r.After;ticks++;
  if(r.Contacts.Count>0){
    var receipt=c.Continuity?.Paid.FirstOrDefault()?.Receipt;
    Need(receipt is {RetainedGuardPoint:true,AttackerState:1605}&&receipt.Damage==(mode=="gp-chip"?8:0),$"actual special chip {receipt?.Damage} {receipt?.AttackerState} {i} states={c.Left.Action.State},{c.Right.Action.State} ground={c.Ground?.Receipt.AttackerState} layers={string.Join(",",r.Contacts.Select(c=>c.Layer))}");
    seen=true;
  }
  if(seen&&c.Left.Action.State==0&&c.Right.Action.State==0)break;
 }
 Need(seen&&c.Continuity?.Paid.Count==1,"actual special guard settlement");
}
Console.WriteLine($"PASS ticks={ticks}");
