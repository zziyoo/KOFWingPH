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
 var c=p.Begin(-30,30,1);int launched=0,release=1;int[] expected=[0,1,3,4,5,7,8,9],throws=[0,0,0,1,1,1,2,2];
 SourceImportedRoundStep Step(SourceImportedRoundProgram host,SourceImportedRoundCursor prior,SourceImportedRoundInput input)=>metered?host.StepMeteredCombat(prior,input):host.StepAirCombat(prior,input);
 for(int i=0;i<800;i++){
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  K atk=K.None,def=K.None;int paid=c.Continuity?.Paid.Count??0;
  int completed=c.Continuity?.CompletedThrowTimeline==null?0:1+(c.Continuity.PreviousCompletedThrowTimelines?.Count??0);
  bool throwing=launched is 2 or 5;
  if(launched<7&&paid==expected[launched]&&completed==throws[launched]&&a.Control&&d.Control&&c.ThrowCapture==null&&
      a.State is 0 or 20&&d.State is 0 or 20){
    if(Math.Abs(a.X-d.X)>(throwing?48:60)){
      if(throwing)def=d.Facing>0?K.Right:K.Left;else atk=a.Facing>0?K.Right:K.Left;release=1;
    }
    else if(a.State!=0||d.State!=0||release>0){if(a.State==0&&d.State==0)release--;}
    else {
      if(throwing)def=(d.Facing>0?K.Right:K.Left)|K.Y;
      else{atk=K.X;def=launched is 0 or 3?K.Y:launched is 1 or 4?K.X:K.None;}
      launched++;release=1;
    }
  }
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?def:atk,swap?atk:def);
  var r=Step(p,c,input);Need(r.Status==SourceImportedRoundStatus.Advanced,$"{mode} swap={swap} meter={metered} i={i} launched={launched} paid={paid} completed={completed} a={a.State} d={d.State}: {r.Status} {r.Reason}");
  var replay=Step(p,SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(replay.Status==r.Status&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"rollback");
  var prior=c;c=r.After;ticks++;
  if(c.Continuity!.Paid.Count>paid){
    Need(c.Continuity.Paid.Count==expected[launched],"exact payments");
    var last=c.Continuity.Paid[^1].Receipt;
    Need(last.GuardPoint==(launched is 1 or 4),"GP identity");
    if(launched is 1 or 4)Need(last.Guarded&&last.RetainedGuardPoint==(mode!="gp-force"),"GP mode");
    if(launched is 3 or 6)Need(last.Damage==100&&!last.Guarded&&(!metered||last.MeterDamage is {Dizzy:180}),"native captured strike");
    if(launched is 2 or 5){
      var pair=c.Continuity.Paid.TakeLast(2).ToArray();
      Need(pair[0].Receipt.AttackerSeat==0&&pair[1].Receipt.AttackerSeat==1&&pair[0].Receipt.Frame==pair[1].Receipt.Frame,"same-frame paired hits");
    }
    foreach(var pay in c.Continuity.Paid.Skip(paid)){
      var receipt=pay.Receipt;
      Need(c.Continuity.Life(receipt.ReceiverSeat)==receipt.ReceiverLifeAfter&&prior.Continuity!.Life(receipt.ReceiverSeat)==receipt.ReceiverLifeBefore,"exact life");
    }
  }
  if(c.Continuity.Paid.Count==9&&launched==7&&c.Left.Action.State==0&&c.Right.Action.State==0&&c.Left.Action.Control&&c.Right.Action.Control)break;
 }
 Need(c.Continuity!.Paid.Count==9&&launched==7,"GP trade throw GP trade throw ordinary");
 var fresh=new SourceImportedRoundProgram(swap?defender:attacker,swap?attacker:defender,new(-160,160));
 var n=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 Need(Step(fresh,SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),n).Status==SourceImportedRoundStatus.Advanced,"fresh full mixed history");
 var g=c.Continuity.GuardPointProof!;var t=c.Continuity.TradeProof!;var th=c.Continuity.CompletedThrowTimeline!;
 Need(c.Continuity.PreviousGuardPointProofs!.Count==1&&c.Continuity.PreviousTradeProofs!.Count==1&&c.Continuity.PreviousCompletedThrowTimelines!.Count==1,"all three histories");
 foreach(var bytes in new[]{g.EntryCheckpoint,t.EntryCheckpoint,th.EntryCheckpoint}){
   using var doc=JsonDocument.Parse(bytes);
   Need(doc.RootElement.GetProperty("Format").GetInt32()==6,"three-kind internal format");
   var cont=doc.RootElement.GetProperty("Continuity");
   foreach(var name in new[]{"GuardPointProof","PreviousGuardPointProofs","TradeProof","PreviousTradeProofs","CompletedThrowTimeline","PreviousCompletedThrowTimelines"})Need(!cont.TryGetProperty(name,out _),"flat proof");
   bool rejected=false;try{SourceImportedRoundCheckpoint.Restore(bytes);}catch(ArgumentException){rejected=true;}Need(rejected,"prefix required");
 }
 void Reject(SourceImportedRoundCursor forged,string why){bool denied=false;try{denied=Step(fresh,forged,n).Status!=SourceImportedRoundStatus.Advanced;}catch(ArgumentException){denied=true;}Need(denied,why);}
 Reject(c with{Continuity=c.Continuity with{PreviousGuardPointProofs=null}},"missing GP prefix");
 Reject(c with{Continuity=c.Continuity with{PreviousTradeProofs=null}},"missing trade prefix");
 Reject(c with{Continuity=c.Continuity with{PreviousCompletedThrowTimelines=null}},"missing throw prefix");
 var original=th.Strike!;var fake=original with{Receipt=original.Receipt with{AttackerPowerAfter=original.Receipt.AttackerPowerAfter+1}};
 Reject(c with{Continuity=c.Continuity with{Paid=[..c.Continuity.Paid.Take(7),fake,c.Continuity.Paid[8]],CompletedThrowTimeline=th with{Strike=fake}}},"forged throw receipt");
 Console.WriteLine($"PASS {mode} swap={swap} meter={metered} size={SourceImportedRoundCheckpoint.Capture(c).Length}");
}
Console.WriteLine($"PASS ticks={ticks}");
