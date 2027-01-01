using System.Security.Cryptography;
using System.Text.Json;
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

foreach(bool swap in args.Contains("--quick")?new[]{false}:new[]{false,true})foreach(K key in args.Contains("--quick")?new[]{K.A}:new[]{K.A,K.B}){
 var p=new SourceImportedRoundProgram(swap?ky:kr,swap?kr:ky,new(-160,160));var c=p.Begin(-34,34,1);
 K f=swap?K.Left:K.Right; K back=swap?K.Left:K.Right;
 bool contact=false,paid=false,complete=false;int guardedFrame=0;
 for(int t=0;t<240;t++){
  K held=t switch{12=>K.Down,13=>K.Down|f,14=>f,15=>key,_=>K.None};
  K block=c.Left.Action.Frame>=17&&c.Left.Action.Frame<30?back:K.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?block:held,swap?held:block);
  var checkpoint=SourceImportedRoundCheckpoint.Capture(c);var step=p.StepMeteredCombat(c,input);
  var replay=args.Contains("--quick")?step:p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(checkpoint),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"guard rollback");
  Need(step.Status==SourceImportedRoundStatus.Advanced,$"guard must advance: {swap} {key} frame={t} {step.Reason}");
  c=step.After;
  Need(c.ThrowCapture==null&&(c.Continuity?.ThrowPayments?.Count??0)==0,"guard does not enter captured strike");
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  foreach(var dec in step.Decisions??[])if(dec.Receipt is {} r){
   Console.WriteLine($"CONTACT {swap} {key} frame={t} state={a.State}/{d.State} kind={dec.Kind} damage={r.Damage} freeze={r.AttackerFreeze}/{r.ReceiverShake}");
   if(!contact){
    Need(dec.Kind==SourceImportedContactKind.Guard&&r.Guarded&&!r.GuardKo&&r.ReceiverState==150&&r.ReceiverStateOwnerSeat==r.ReceiverSeat&&r.Damage==10&&r.ReceiverLifeAfter==990&&r.AttackerFreeze==11&&r.ReceiverShake==12&&a.State is 1010 or 1017&&d.BorrowedStateOwner==null&&a.HitCounts is {Hits:0,UniqueHits:0,Guards:0},"actual standing guard with no transfer");
    contact=true;guardedFrame=t;
   }
  }
  if(c.Continuity is {} ledger&&ledger.Paid.Count>0){
   Need(ledger.Paid.Count==1&&ledger.Life(swap?0:1)==990&&ledger.Paid[0].Receipt.Guarded,"exactly one real chip payment");
   if(!paid){Need(a.HitCounts is {Hits:0,UniqueHits:0,Guards:0},"native numhits=0 keeps guardCount unchanged");Console.WriteLine($"PAID {swap} {key} frame={t} life={ledger.Life(swap?0:1)} counts={a.HitCounts}");paid=true;}
  }
  if(contact&&paid&&a.State==0&&d.State==0&&a.Control&&d.Control){
   Need(a.HitCounts is {Hits:0,UniqueHits:0},"guard cannot increase hit count");
   complete=true;Console.WriteLine($"COMPLETE {swap} {key} frame={t} contact={guardedFrame}");break;
  }
 }
 Need(contact&&paid&&complete,"guard chip and full standing recovery");
}
