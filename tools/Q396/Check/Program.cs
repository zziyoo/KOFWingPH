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
var bank=Path.Combine(args[0],"banks");var ky=Read(Path.Combine(bank,"1"));var ru=Read(Path.Combine(bank,"2"));
foreach(var (counter,dest,offset) in new[]{(K.X,1305,-3),(K.X,1310,4),(K.Y,1305,-3),(K.Y,1310,8)})
foreach(bool swap in new[]{false,true}){
 var p=new SourceImportedRoundProgram(swap?ru:ky,swap?ky:ru,new(-160,160));var c=p.Begin(-34,34,1);
 int counterSeat=swap?1:0,targetSeat=1-counterSeat,ticks=0,pendingTicks=0,pendingPower=-1;
 bool selected=false,completed=false,entered=false,tamperChecked=false;
 SourceImportedReversalReceipt? receipt=null;
 for(int t=0;t<360;t++){
  K back=swap?K.Right:K.Left;
  K held=t switch{12=>K.Down,13=>K.Down|back,14=>back,15=>counter,_=>K.None};
  K other=t==15+offset?K.X:K.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?other:held,swap?held:other);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var step=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"exact reversal rollback");
  Need(step.Status==SourceImportedRoundStatus.Advanced,$"reversal {counter} {dest} {swap} t={t} {step.Reason}");
  c=step.After;ticks++;
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  selected|=a.State is 1300 or 1350;
  if(c.Continuity?.Reversals?.LastOrDefault() is {} rev){
   Need(c.Continuity.Reversals.Count==1&&rev.CounterSeat==counterSeat&&rev.CounterOwner==ky.Actions.Identity&&rev.TargetOwner==ru.Actions.Identity&&
        rev.Counter.Values["numhits"].AsInt==1&&rev.Counter.Values["p1stateno"].AsInt==dest&&rev.Target.State==200&&rev.CounterFreeze==11&&rev.TargetFreeze==13,"bound real reversal and own destination");
   receipt=rev;
   if(a.ReversalEntryPending){
    pendingTicks++;
    if(pendingPower<0)pendingPower=a.Power;
    Need(a.Power==pendingPower,"header power must not be applied during reversal freeze");
    if(!tamperChecked){
     var root=swap?c.Right:c.Left;var changed=root with{Action=a with{ReversalEntryPending=false}};
     var forged=c with{Pair=swap?c.Pair with{Right=changed}:c.Pair with{Left=changed}};
     Rejected(()=>SourceImportedRoundCheckpoint.Capture(forged),"pending reversal checkpoint must be bound");
     tamperChecked=true;
    }
    Need(a.State==dest&&a.Time==0&&!a.Control&&a.Animation==(counter==K.X?1300:1350)&&a.HitCounts is {Hits:1,UniqueHits:1}&&
         d.ActiveHit==null&&c.Continuity.Paid.Count==0&&c.Continuity.Life(targetSeat)==ru.Actions.Profile.Life,"pending native destination, count, freeze, and no fake damage");
   }else if(a.State==dest&&!entered){
    Need(pendingTicks==rev.CounterFreeze+1&&a.Time==1&&a.Animation==dest&&a.HitCounts is {Hits:0,UniqueHits:0}&&a.Power==pendingPower+(dest==1305?50:100),"deferred header resets counters after freeze");
    entered=true;
    Console.WriteLine($"ENTER {counter} {dest} {swap} t={t} pause={rev.CounterFreeze}/{rev.TargetFreeze}");
   }
  }
  if(selected&&receipt!=null&&entered&&a.State==0&&d.State==0&&a.Control&&d.Control){
   Need(tamperChecked&&c.Continuity!.Paid.Count==1&&c.Continuity.Paid[0].Receipt is {Damage:45} paid&&
        paid.AttackerState==dest&&paid.AttackerSeat==counterSeat&&c.Continuity.Life(targetSeat)==955,"one real own follow-up HitDef payment, not reversal damage");
   completed=true;
   Console.WriteLine($"COMPLETE {counter} {dest} {swap} ticks={ticks} paid={c.Continuity!.Paid.Count} life={c.Continuity.Life(targetSeat)}");
   break;
  }
 }
 Need(completed&&receipt!=null&&entered,"source reversal and both recovery");
}
