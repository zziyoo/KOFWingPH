using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;

static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var bank=Path.Combine(args[0],"banks");var kr=Read(Path.Combine(bank,"0"));var ky=Read(Path.Combine(bank,"1"));
foreach(bool swap in new[]{false,true})foreach(K key in new[]{K.A,K.B}){
 var p=new SourceImportedRoundProgram(swap?ky:kr,swap?kr:ky,new(-160,160));var c=p.Begin(-34,34,1);
 K f=swap?K.Left:K.Right;
 bool captured=false;int frame=0;
 for(int t=0;t<100;t++){
  K held=t switch{12=>K.Down,13=>K.Down|f,14=>f,15=>key,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var checkpoint=SourceImportedRoundCheckpoint.Capture(c);var step=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(checkpoint),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"exact capture rollback");
  if(step.Status!=SourceImportedRoundStatus.Advanced){
   Console.WriteLine($"BOUNDARY {swap} {key} frame={c.Left.Action.Frame} {step.Reason}");
   Need(checkpoint.SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)),"atomic genuine refusal");
   if(args.Contains("--diagnose")&&captured)break;
   throw new Exception("authored strike capture must advance");
  }
  c=step.After;
  if(c.ThrowCapture is {Timeline:null} proof){
   captured=true;frame=c.Left.Action.Frame;var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
   Need(proof.Hit.Values["attr"].Text=="S,SA"&&proof.Hit.Values["guardflag"].Text=="MA"&&proof.Hit.Values["priority.type"].Text=="MISS"&&
        proof.AttackerState==1012&&proof.ReceiverState==1013&&a.ThrowEntryPending&&d.ThrowEntryPending&&d.BorrowedStateOwner==a.Identity&&
        d.Execution.StateType=="S"&&d.Execution.MoveType=="H"&&a.Facing==-d.Facing&&proof.ReceiverInitialFreeze is 11 or 12&&
        c.Continuity!.Paid.Count==0&&(c.Continuity.ThrowPayments?.Count??0)==0,"source guardable zero-damage strike capture, no fake payment");
   var defended=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(checkpoint),
       input with{Left=swap?K.Left:input.Left,Right=swap?input.Right:K.Right});
   Need(defended.After.ThrowCapture==null,"guard attempt must not enter captured strike");
   if(defended.Status!=SourceImportedRoundStatus.Advanced)
      Need(checkpoint.SequenceEqual(SourceImportedRoundCheckpoint.Capture(defended.After)),"unsupported guard remains atomic");
   Console.WriteLine($"CAPTURE {swap} {key} frame={frame} freeze={proof.ReceiverInitialFreeze} a={a.State} d={d.State} guard={defended.Status}");
   if(!args.Contains("--diagnose"))break;
  }
 }
 Need(captured&&frame>0,"real captured strike entry");
}
