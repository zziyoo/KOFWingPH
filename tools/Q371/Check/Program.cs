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
                    f["guardPointRule"]=mode=="gp-force"?JsonNode.Parse("{\"mode\":\"forceGuard\",\"postures\":\"SCA\",\"classes\":\"NA,SA,HA,SP\"}"):JsonNode.Parse("{\"mode\":\"retainGuard\",\"chip\":\""+(mode.Contains("chip")?"guardDamage":"none")+"\",\"receiverPause\":\""+(mode.Contains("noPause")?"none":"guardPause")+"\",\"postures\":\"SCA\",\"classes\":\""+(mode=="gp-excluded"?"SA":"NA,SA,HA,SP")+"\"}");
                    foreach(var b in f["attack"]!.AsArray()){b![0]=-260;b[2]=-200;}
                }
            }
        }
        act=JsonSerializer.SerializeToUtf8Bytes(doc);man["products"]!["source-action-bank.json"]=Hash(act);m=JsonSerializer.SerializeToUtf8Bytes(man);
    }
    return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),act);
}


var root=Path.Combine(args[0],"banks");var attacker=Read(Path.Combine(root,"0"));int ticks=0;
foreach(bool swap in new[]{false,true})foreach(string mode in new[]{"gp-force","gp-retain","gp-noPause"})foreach(bool metered in new[]{false,true}){
 if(args.Length>1&&(swap||mode!="gp-retain"||!metered))continue;
 var defender=Read(Path.Combine(root,"1"),mode);
 var p=new SourceImportedRoundProgram(swap?defender:attacker,swap?attacker:defender,new(-160,160));
 var c=p.Begin(-30,30,1);int seat=swap?1:0;int launched=0;int release=1;int firstGpFrame=0;
 SourceImportedRoundStep Step(SourceImportedRoundProgram host,SourceImportedRoundCursor prior,SourceImportedRoundInput input)=>metered?host.StepMeteredCombat(prior,input):host.StepAirCombat(prior,input);
 for(int i=0;i<340;i++){
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  K atk=K.None,def=K.None;int paid=c.Continuity?.Paid.Count??0;
  if(launched<5&&paid==launched&&a.Control&&d.Control&&(a.State is 0 or 20)&&d.State==0){
    if(Math.Abs(a.X-d.X)>60){atk=swap?K.Left:K.Right;release=1;}
    else if(a.State!=0||release>0){if(a.State==0)release--;}
    else {atk=K.X;def=launched is 0 or 4?K.None:K.X;launched++;release=1;}
  }
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?def:atk,swap?atk:def);
  var r=Step(p,c,input);Need(r.Status==SourceImportedRoundStatus.Advanced,$"{mode} swap={swap} metered={metered} tick={i}: {r.Status} {r.Reason}");
  var replay=Step(p,SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(replay.Status==r.Status&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"rollback");
  c=r.After;ticks++;
  if(c.Continuity!.Paid.Count>paid){
    var last=c.Continuity.Paid[^1].Receipt;
    Need(last.GuardPoint==(paid is >0 and <4),$"contact kind {paid}");if(paid is >0 and <4)Need(last.RetainedGuardPoint==(mode!="gp-force")&&last.Guarded,"GP kind");
    if(metered&&paid is >0 and <4)Need(last.MeterDamage is {Guard:45,Dizzy:0},"metered GP debit");
    if(paid==1)firstGpFrame=last.Frame;
    if(paid==3)Need(last.Frame>firstGpFrame&&c.Continuity.Paid.Skip(1).Select(x=>x.ActivationStarted).Distinct().Count()==3,"distinct GP activations");
  }
  if(c.Continuity.Paid.Count==5&&c.Left.Action.State==0&&c.Right.Action.State==0&&c.Left.Action.Control&&c.Right.Action.Control)break;
 }
 Need(c.Continuity!.Paid.Count==5&&launched==5&&c.Continuity.Paid.Skip(1).Take(3).All(x=>x.Receipt.GuardPoint)&&!c.Continuity.Paid[^1].Receipt.GuardPoint,"ordinary then 3 GP payments then ordinary");
 var fresh=new SourceImportedRoundProgram(swap?defender:attacker,swap?attacker:defender,new(-160,160));
 var n=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 Need(Step(fresh,SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),n).Status==SourceImportedRoundStatus.Advanced,"fresh completed repeated GP proof");
 var latest=c.Continuity.GuardPointProof!;var prefix=c.Continuity.PreviousGuardPointProofs!;
 Need(prefix.Count==2,"three independent GP proofs");
 var sizes=prefix.Append(latest).Select(x=>x.EntryCheckpoint.Length).ToArray();
 Need(sizes.Max()<2*sizes.Min(),"flat proof entries; no nested history growth");
 foreach(var proof in prefix.Skip(1).Append(latest)){
    using var doc=JsonDocument.Parse(proof.EntryCheckpoint);
    Need(doc.RootElement.GetProperty("Format").GetInt32()==2&&!doc.RootElement.GetProperty("Continuity").TryGetProperty("GuardPointProof",out _)&&
      !doc.RootElement.GetProperty("Continuity").TryGetProperty("PreviousGuardPointProofs",out _),"flat format 2 proof prefix");
    bool standaloneRejected=false;try{SourceImportedRoundCheckpoint.Restore(proof.EntryCheckpoint);}catch(ArgumentException){standaloneRejected=true;}Need(standaloneRejected,"proof entry must not restore without prefix");
 }
 var dropped=c with{Continuity=c.Continuity with{PreviousGuardPointProofs=[prefix[1]]}};
 bool dropRejected=false;try{dropRejected=Step(fresh,dropped,n).Status!=SourceImportedRoundStatus.Advanced;}catch(ArgumentException){dropRejected=true;}Need(dropRejected,"dropped earlier proof cannot pay");
 var ordinary=c.Continuity.Paid[0];var changedOrdinary=ordinary with{Receipt=ordinary.Receipt with{AttackerPowerAfter=ordinary.Receipt.AttackerPowerAfter+1}};
 var wrongPrefix=c with{Continuity=c.Continuity with{Paid=[changedOrdinary,..c.Continuity.Paid.Skip(1)]}};
 bool prefixRejected=false;try{prefixRejected=Step(fresh,wrongPrefix,n).Status!=SourceImportedRoundStatus.Advanced;}catch(ArgumentException){prefixRejected=true;}Need(prefixRejected,"GP proof entry must match historical ordinary payments");
 var bogus=latest.Payment with{Receipt=latest.Payment.Receipt with{Damage=1,ReceiverLifeAfter=latest.Payment.Receipt.ReceiverLifeBefore-1}};
 var forged=c with{Continuity=c.Continuity with{Paid=c.Continuity.Paid.Take(3).Append(bogus).Append(c.Continuity.Paid[4]).ToArray(),GuardPointProof=latest with{Payment=bogus}}};
 bool rejected=false;try{rejected=Step(fresh,forged,n).Status!=SourceImportedRoundStatus.Advanced;}catch(ArgumentException){rejected=true;}Need(rejected,"forged latest GP proof");
 Console.WriteLine($"PASS {mode} swap={swap} metered={metered} paid={c.Continuity.Paid.Count} size={SourceImportedRoundCheckpoint.Capture(c).Length}");
}
Console.WriteLine($"PASS ticks={ticks}");
