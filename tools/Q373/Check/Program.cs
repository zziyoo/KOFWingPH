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
                if(anim==210||anim==215){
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
 var c=p.Begin(-30,30,1);int launched=0;int release=1;int[] expected=[0,1,3,4,6,7];
 SourceImportedRoundStep Step(SourceImportedRoundProgram host,SourceImportedRoundCursor prior,SourceImportedRoundInput input)=>metered?host.StepMeteredCombat(prior,input):host.StepAirCombat(prior,input);
 for(int i=0;i<400;i++){
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  K atk=K.None,def=K.None;int paid=c.Continuity?.Paid.Count??0;
  if(launched<5&&paid==expected[launched]&&a.Control&&d.Control&&(a.State is 0 or 20)&&d.State==0){
    if(Math.Abs(a.X-d.X)>60){atk=swap?K.Left:K.Right;release=1;}
    else if(a.State!=0||release>0){if(a.State==0)release--;}
    else {atk=K.X;def=launched is 0 or 2?K.Y:launched is 1 or 3?K.X:K.None;launched++;release=1;}
  }
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?def:atk,swap?atk:def);
  var r=Step(p,c,input);Need(r.Status==SourceImportedRoundStatus.Advanced,$"{mode} swap={swap} metered={metered} tick={i} launched={launched} paid={paid}: {r.Status} {r.Reason}");
  var replay=Step(p,SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(replay.Status==r.Status&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"rollback");
  var prior=c;c=r.After;ticks++;
  if(c.Continuity!.Paid.Count>paid){
    Need(c.Continuity.Paid.Count==expected[launched],"exact payments");
    var last=c.Continuity.Paid[^1].Receipt;
    Need(last.GuardPoint==(launched is 1 or 3),"mixed GP/ordinary payment");
    if(launched is 1 or 3){
      Need(last.Guarded&&last.RetainedGuardPoint==(mode!="gp-force"),"GP mode");
      if(metered)Need(last.MeterDamage is {Guard:45,Dizzy:0},"GP meter receipt");
    }
    if(launched is 2 or 4){
      var pair=c.Continuity.Paid.TakeLast(2).ToArray();
      Need(pair[0].Receipt.AttackerSeat==0&&pair[1].Receipt.AttackerSeat==1&&pair[0].Receipt.Frame==pair[1].Receipt.Frame,"same frame distinct payments");
      for(int seat=0;seat<2;seat++){
        var outgoing=pair[seat].Receipt;var incoming=pair[1-seat].Receipt;
        Need(c.Continuity.Life(seat)==incoming.ReceiverLifeAfter&&prior.Continuity!.Life(seat)==incoming.ReceiverLifeBefore,"exact life");
        var actor=seat==0?c.Left.Action:c.Right.Action;
        Need(actor.Power==Math.Min(actor.PowerMax,outgoing.AttackerPowerAfter+incoming.ReceiverPowerAfter-incoming.ReceiverPowerBefore),"exact power");
        if(metered)Need(c.Meters!.At(seat).Dizzy==Math.Max(0,prior.Meters!.At(seat).Dizzy-incoming.MeterDamage!.Dizzy),"exact dizzy");
      }
    }
  }
  if(c.Continuity.Paid.Count==7&&c.Left.Action.State==0&&c.Right.Action.State==0&&c.Left.Action.Control&&c.Right.Action.Control)break;
 }
 Need(c.Continuity!.Paid.Count==7&&launched==5,"GP trade GP trade ordinary");
 var fresh=new SourceImportedRoundProgram(swap?defender:attacker,swap?attacker:defender,new(-160,160));
 var n=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 Need(Step(fresh,SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),n).Status==SourceImportedRoundStatus.Advanced,"fresh mixed proof");
 var g=c.Continuity.GuardPointProof!;var t=c.Continuity.TradeProof!;
 Need(c.Continuity.PreviousGuardPointProofs!.Count==1&&c.Continuity.PreviousTradeProofs!.Count==1,"both histories");
 foreach(var bytes in new[]{g.EntryCheckpoint,t.EntryCheckpoint}){
  using var doc=JsonDocument.Parse(bytes);
  Need(doc.RootElement.GetProperty("Format").GetInt32()==4,"mixed internal format");
  var cont=doc.RootElement.GetProperty("Continuity");
  foreach(var name in new[]{"GuardPointProof","PreviousGuardPointProofs","TradeProof","PreviousTradeProofs"})Need(!cont.TryGetProperty(name,out _),"no nested history");
  bool rejected=false;try{SourceImportedRoundCheckpoint.Restore(bytes);}catch(ArgumentException){rejected=true;}Need(rejected,"no standalone internal restore");
 }
 void Reject(SourceImportedRoundCursor forged,string why){bool rejected=false;try{rejected=Step(fresh,forged,n).Status!=SourceImportedRoundStatus.Advanced;}catch(ArgumentException){rejected=true;}Need(rejected,why);}
 Reject(c with{Continuity=c.Continuity with{PreviousGuardPointProofs=null}},"missing GP prefix");
 Reject(c with{Continuity=c.Continuity with{PreviousTradeProofs=null}},"missing trade prefix");
 var altered=t.LeftAttack with{Receipt=t.LeftAttack.Receipt with{AttackerPowerAfter=t.LeftAttack.Receipt.AttackerPowerAfter+1}};
 Reject(c with{Continuity=c.Continuity with{Paid=[..c.Continuity.Paid.Take(4),altered,..c.Continuity.Paid.Skip(5)],TradeProof=t with{LeftAttack=altered}}},"forged mixed paired receipt");
 Console.WriteLine($"PASS {mode} swap={swap} metered={metered} size={SourceImportedRoundCheckpoint.Capture(c).Length}");
}
Console.WriteLine($"PASS ticks={ticks}");
