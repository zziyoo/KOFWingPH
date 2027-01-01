using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;

static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static void Rejected(Action action,string why){try{action();}catch(ArgumentException){return;}throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var bank=Path.Combine(args[0],"banks");var kr=Read(Path.Combine(bank,"0"));var ky=Read(Path.Combine(bank,"1"));


foreach(bool swap in new[]{false,true}){
 var p=new SourceImportedRoundProgram(swap?ky:kr,swap?kr:ky,new(-160,160));var c=p.Begin(-34,34,1);
 K back=swap?K.Right:K.Left;bool selected=false,complete=false,borrowed=false,lift=false,ownAnim=false,landed=false,tamperChecked=false;int ticks=0;
 for(int t=0;t<360;t++){
  K held=t switch{12=>K.Down,13=>back,14=>K.B,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var step=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)), "exact heavy sweep rollback");
  Need(step.Status==SourceImportedRoundStatus.Advanced,$"heavy {swap} frame {t} {step.Reason}");
  c=step.After;ticks++;
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;selected|=a.State==1041;
  if(c.Ground is {Receipt:{ReceiverState:1042} r}){
   Need(!r.Fall&&r.GroundType==3&&r.Damage==65&&r.ReceiverStateOwner==kr.Actions.Identity&&r.ReceiverY==0,"source heavy trip receipt");
   if(!tamperChecked&&c.Ground is {Paid:false} pending){
    Rejected(()=>SourceImportedRoundCheckpoint.Capture(c with{Ground=pending with{Reaction=pending.Reaction with{NonFallingTrip=false}}}),"forged reaction domain");
    Rejected(()=>SourceImportedRoundCheckpoint.Capture(c with{Ground=pending with{Receipt=r with{Fall=true}}}),"forged source fall flag");
    tamperChecked=true;
   }
   borrowed|=d.BorrowedStateOwner==kr.Actions.Identity&&d.BorrowedAnimation?.Owner==kr.Actions.Identity;
   lift|=d.Y<0&&d.BorrowedStateOwner==kr.Actions.Identity;
   ownAnim|=d.State==1042&&d.Animation is 5030 or 5050&&d.BorrowedAnimation==null;
  }
  landed|=d.State==5110&&d.Y==0&&d.BorrowedStateOwner==null;
  if(selected&&t>30&&a.State==0&&d.State==0&&a.Control&&d.Control&&c.ThrowCapture==null){
   Need(borrowed&&lift&&ownAnim&&landed,"real borrowed launch, own animation and landing");
   Need(tamperChecked&&c.Continuity!.Paid.Count==1&&c.Continuity.Paid[0].Receipt is {ReceiverState:1042,Damage:65,Fall:false}&&c.Continuity.Life(swap?0:1)==935,"exact one paid heavy receipt");
   complete=true;Console.WriteLine($"COMPLETE {swap} ticks={ticks} paid={c.Continuity!.Paid.Count} life={c.Continuity.Life(swap?0:1)}");break;
  }
 }
 Need(complete,"both recover");
}
