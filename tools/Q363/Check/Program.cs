using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir,string variant=""){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");var act=F("source-action-bank.json");
 if(variant!=""){
  var doc=JsonNode.Parse(act)!;var manifest=JsonNode.Parse(m)!;
  foreach(var row in doc["states"]!.AsArray().Where(x=>x!["state"]!.GetValue<int>()==800))
   foreach(var c in row!["controllers"]!.AsArray()){
    if(c!["kind"]!.GetValue<string>()=="nothitby")c["values"]!["value"]!["value"]="A,NT,ST,HT";
    if(c["kind"]!.GetValue<string>()=="hitdef"&&variant=="equal")c["values"]!["priority"]!["value"]="3";
    if(c["kind"]!.GetValue<string>()=="hitdef"&&variant=="higher")c["values"]!["priority"]!["value"]="5";
   }
  act=JsonSerializer.SerializeToUtf8Bytes(doc);manifest["products"]!["source-action-bank.json"]=Hash(act);m=JsonSerializer.SerializeToUtf8Bytes(manifest);
 }
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),act);
}
var root=Path.Combine(args[0],args.Length>1?args[1]:"pause-throw-banks");
var kyo=Read(Path.Combine(root,"1"));var fighter=Read(Path.Combine(args[0],"banks","0"));
int ticks=0;
foreach(bool swap in new[]{false,true})foreach(var (offset,throwWins,variant) in new[]{(0,true,""),(1,true,""),(2,true,""),(2,false,"lower"),(2,false,"equal"),(2,true,"higher")}){
 var actor=variant==""?kyo:Read(Path.Combine(root,"1"),variant);
 var p=new SourceImportedRoundProgram(swap?fighter:actor,swap?actor:fighter,new(-160,160));
 var c=p.Begin(-24,24,1);int issuer=swap?1:0;bool contact=false;int overlap=-1;
 for(int i=0;i<190;i++){
  K th=i==1+offset?(swap?K.Left:K.Right)|K.Y:K.None;
  K st=i==1?K.X:K.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?st:th,swap?th:st);
  var r=p.StepAirCombat(c,input);
  Need(r.Status==SourceImportedRoundStatus.Advanced,$"swap={swap} off={offset} i={i} {r.Status} {r.Reason}");
  var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"rollback");
  c=r.After;ticks++;
  if(r.Contacts.Any(x=>x.Layer==SourceImportedContactLayer.Throw)){
   contact=true;overlap=i;
   if(throwWins){
    Need(c.ThrowCapture?.AttackerSeat==issuer&&c.Ground==null&&c.ThrowCapture.ReceiverBefore.Execution.MoveType=="A","throw should capture startup");
    if(offset==2){
     Need(r.Contacts.Select(x=>x.AttackerSeat).Distinct().Count()==2&&c.ThrowCapture!.ReceiverBefore.ActiveHit!=null,"mixed geometry and counter activation missing");
     var nextInput=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
     var fresh=new SourceImportedRoundProgram(swap?fighter:actor,swap?actor:fighter,new(-160,160));
     var direct=p.StepAirCombat(c,nextInput);var restored=fresh.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),nextInput);
     Need(direct.Status==SourceImportedRoundStatus.Advanced&&restored.Status==direct.Status&&SourceImportedRoundCheckpoint.Capture(direct.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(restored.After)),"fresh captured arbitration");
     if(variant==""){
      var forged=issuer==0?c with{LeftHitBy=null}:c with{RightHitBy=null};
      bool rejected=false;try{fresh.StepAirCombat(forged,nextInput);}catch(ArgumentException){rejected=true;}
      Need(rejected,"native higher-priority counter becomes eligible after mask removal");
     }
    }
   }
   else Need(r.Contacts.Select(x=>x.AttackerSeat).Distinct().Count()==2&&c.ThrowCapture==null&&c.Ground?.Receipt.AttackerSeat==1-issuer&&c.Ground.Receipt.Damage==30,"normal strike should win overlap");
   Console.WriteLine($"contact={i} swap={swap} off={offset} variant={variant} won={(throwWins?"throw":"strike")}");
  }
  if(contact&&c.Continuity!.Paid.Count==1&&c.Left.Action.State==0&&c.Right.Action.State==0)break;
 }
 Need(contact&&overlap==1+offset&&c.Continuity!.Paid.Count==1&&c.Left.Action.State==0&&c.Right.Action.State==0&&c.Left.Action.Control&&c.Right.Action.Control&&c.Continuity.Paid[0].Receipt.AttackerSeat==(throwWins?issuer:1-issuer),"wrong mixed route payment/recovery");
 Console.WriteLine($"PASS swap={swap} off={offset} variant={variant} damage={c.Continuity!.Paid[0].Receipt.Damage}");
}
Console.WriteLine($"PASS ticks={ticks}");
