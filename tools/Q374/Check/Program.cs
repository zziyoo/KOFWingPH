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
foreach(bool swap in new[]{false,true})foreach(bool strike in new[]{false,true})foreach(bool metered in new[]{false,true}){
 if(args.Length>1&&(swap||!metered||(args[1]=="one" && strike)))continue;
 var attacker=Read(Path.Combine(root,strike?"1":"0"));var receiver=Read(Path.Combine(root,strike?"0":"3"));
 var p=new SourceImportedRoundProgram(swap?receiver:attacker,swap?attacker:receiver,new(-160,160));
 int target=swap?0:1;var c=p.Begin(-30,30,1);int launched=0,release=1;bool holdForward=false;
 SourceImportedRoundStep Step(SourceImportedRoundProgram host,SourceImportedRoundCursor before,SourceImportedRoundInput input)=>metered?host.StepMeteredCombat(before,input):host.StepAirCombat(before,input);
 for(int i=0;i<800;i++){
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  K forward=a.Facing>0?K.Right:K.Left;
  var k=K.None;var oldPaid=c.Continuity?.Paid.Count??0;var oldThrows=c.Continuity?.ThrowPayments?.Count??0;
  var oldCompletions=c.Continuity?.CompletedThrowTimeline==null?0:1+(c.Continuity.PreviousCompletedThrowTimelines?.Count??0);
  if(holdForward){k=forward;holdForward=false;}
  else if(launched<4&&a.Control&&d.Control&&(a.State is 0 or 20)&&d.State==0&&c.ThrowCapture==null&&
     oldPaid==(strike?launched:launched==0?0:1)&&oldCompletions==Math.Max(0,launched-1)){
    int distance=launched is 1 or 2?(strike?48:36):60;
    if(Math.Abs(a.X-d.X)>distance){k=forward;release=1;}
    else if(a.State!=0||release>0){if(a.State==0)release--;}
    else {bool throwing=launched is 1 or 2;k=throwing?forward|K.Y:K.X;holdForward=throwing&&!strike;launched++;release=1;}
  }
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:k,swap?k:K.None);
  var r=Step(p,c,input);Need(r.Status==SourceImportedRoundStatus.Advanced,$"strike={strike} swap={swap} metered={metered} i={i} launched={launched} paid={oldPaid} throws={oldThrows} state={a.State}/{d.State} distance={Math.Abs(a.X-d.X)}: {r.Status} {r.Reason}");
  var q=Step(p,SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(q.Status==r.Status&&SourceImportedRoundCheckpoint.Capture(q.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)),"rollback");
  var prior=c;c=r.After;ticks++;
  if(launched==3&&c.ThrowCapture?.Timeline?.Inputs.Count==3){
    var activeFresh=new SourceImportedRoundProgram(swap?receiver:attacker,swap?attacker:receiver,new(-160,160));
    var n2=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
    var actual=Step(p,c,n2);var restored=Step(activeFresh,SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),n2);
    Need(actual.Status==SourceImportedRoundStatus.Advanced&&restored.Status==actual.Status&&SourceImportedRoundCheckpoint.Capture(restored.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(actual.After)),"fresh second captured throw");
  }
  if(c.Continuity!.Paid.Count>oldPaid){
    var rec=c.Continuity.Paid[^1].Receipt;
    Need(c.Continuity.Life(target)==prior.Continuity!.Life(target)-rec.Damage,"exact life debit");
    if(metered&&strike&&launched is 2 or 3)Need(rec.Damage==100&&rec.MeterDamage is {Dizzy:>0,Guard:0}&&c.Meters!.At(target).Dizzy==Math.Max(0,prior.Meters!.At(target).Dizzy-rec.MeterDamage.Dizzy),"exact captured strike dizzy");
  }
  if((c.Continuity.ThrowPayments?.Count??0)>oldThrows){
    var rec=c.Continuity.ThrowPayments![^1];
    Need(!strike&&rec.Damage==95&&c.Continuity.Life(target)==prior.Continuity!.Life(target)-rec.Damage,"exact source TargetLifeAdd");
    if(metered)Need(c.Meters!.At(target).Dizzy>=prior.Meters!.At(target).Dizzy,"no invented throw dizzy");
  }
  if(c.Continuity.Paid.Count==(strike?4:2)&&launched==4&&c.Left.Action.State==0&&c.Right.Action.State==0&&c.Left.Action.Control&&c.Right.Action.Control&&c.ThrowCapture==null)break;
 }
 Need(launched==4&&c.Continuity!.Paid.Count==(strike?4:2)&&c.Continuity.PreviousCompletedThrowTimelines?.Count==1&&c.Continuity.CompletedThrowTimeline!=null,"ordinary throw throw ordinary");
 Need((c.Continuity!.ThrowPayments?.Count??0)==(strike?0:2),"exact throw payments");
 var fresh=new SourceImportedRoundProgram(swap?receiver:attacker,swap?attacker:receiver,new(-160,160));
 var n=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 Need(Step(fresh,SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),n).Status==SourceImportedRoundStatus.Advanced,"fresh completed throws");
 var first=c.Continuity.PreviousCompletedThrowTimelines![0];var last=c.Continuity.CompletedThrowTimeline!;
 using(var doc=JsonDocument.Parse(last.EntryCheckpoint)){
   Need(doc.RootElement.GetProperty("Format").GetInt32()==5,"flat throw format");
   Need(!doc.RootElement.GetProperty("Continuity").TryGetProperty("CompletedThrowTimeline",out _)&&!doc.RootElement.GetProperty("Continuity").TryGetProperty("PreviousCompletedThrowTimelines",out _),"no nested timeline");
 }
 Need(last.EntryCheckpoint.Length<first.EntryCheckpoint.Length*2,"bounded sizes");
 bool standalone=false;try{SourceImportedRoundCheckpoint.Restore(last.EntryCheckpoint);}catch(ArgumentException){standalone=true;}Need(standalone,"cannot restore throw entry without prefix");
 void Reject(SourceImportedRoundCursor forged,string why){bool denied=false;try{denied=Step(fresh,forged,n).Status!=SourceImportedRoundStatus.Advanced;}catch(ArgumentException){denied=true;}Need(denied,why);}
 Reject(c with{Continuity=c.Continuity with{PreviousCompletedThrowTimelines=null}},"dropped throw proof");
 var ordinary=c.Continuity.Paid[0];var changed=ordinary with{Receipt=ordinary.Receipt with{AttackerPowerAfter=ordinary.Receipt.AttackerPowerAfter+1}};
 Reject(c with{Continuity=c.Continuity with{Paid=[changed,..c.Continuity.Paid.Skip(1)]}},"forged previous ordinary");
 if(!strike){
  var rec=c.Continuity.ThrowPayments![0];var fake=rec with{Effect=rec.Effect with{Site=rec.Effect.Site+1}};
  Reject(c with{Continuity=c.Continuity with{ThrowPayments=[fake,c.Continuity.ThrowPayments[1]]}},"forged prior native throw controller");
 }
 if(strike){
  var rec=first.Strike!;var fake=rec with{Receipt=rec.Receipt with{AttackerPowerAfter=rec.Receipt.AttackerPowerAfter+1}};
  Reject(c with{Continuity=c.Continuity with{Paid=[c.Continuity.Paid[0],fake,..c.Continuity.Paid.Skip(2)],PreviousCompletedThrowTimelines=[first with{Strike=fake}]}},"forged past strike");
 }
 Console.WriteLine($"PASS strike={strike} swap={swap} metered={metered} paid={c.Continuity.Paid.Count} throws={c.Continuity.ThrowPayments?.Count??0} size={SourceImportedRoundCheckpoint.Capture(c).Length}");
}
Console.WriteLine($"PASS ticks={ticks}");
