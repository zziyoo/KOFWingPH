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
foreach(bool swap in args.Contains("--quick")?new[]{false}:new[]{false,true})foreach(K key in args.Contains("--quick")?new[]{K.X}:new[]{K.X,K.Y})foreach(float space in args.Contains("--quick")?new[]{34f}:new[]{34f,112f}){
 var p=new SourceImportedRoundProgram(swap?ky:kr,swap?kr:ky,new(-160,160));var c=p.Begin(-space,space,1);
 K f=swap?K.Left:K.Right;K b=swap?K.Right:K.Left;bool captured=false;int progressed=0,entry=0;
 for(int t=0;t<180;t++){
  K held=t switch{12=>f,13=>K.Down,14=>b,15=>key,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var s=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(s.Status==replay.Status&&s.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(s.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"capture prefix rollback");
  Need(s.Status==SourceImportedRoundStatus.Advanced,$"capture prefix must advance {swap} {key} {space} frame={t} {s.Reason}");
  c=s.After;var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  if(c.ThrowCapture is {} capture){
   if(!captured){
    Need(capture.AttackerState==1031&&capture.ReceiverState==1033&&a.ThrowEntryPending&&d.ThrowEntryPending&&a.Time==0&&d.Time==0&&capture.ReceiverInitialFreeze==2&&capture.AttackerInitialFreeze==11&&a.HitCounts is {Hits:1,UniqueHits:1,Guards:0},"native captured entry");
    Need(c.Continuity!.Paid.Count==0&&(c.Continuity.ThrowPayments?.Count??0)==0&&c.Continuity.Life(swap?0:1)==1000,"no invented payment");
    bool rejected=false;
    try{var bad=c with{ThrowCapture=capture with{AttackerInitialFreeze=10}};var invalid=p.StepMeteredCombat(bad,new(c.Left.Action.Frame,K.None,K.None));rejected=invalid.Status!=SourceImportedRoundStatus.Advanced;}
    catch(ArgumentException){rejected=true;}
    Need(rejected,"forged issuer freeze rejected");
    captured=true;entry=t;Console.WriteLine($"ENTRY {swap} {key} {space} frame={t} states={a.State}/{d.State}");
   }else{
    progressed++;
    Need(a.State==1031&&d.State==1033&&a.Time==0&&a.ThrowEntryPending&&d.Time==Math.Max(0,progressed-2)&&d.ThrowEntryPending==(progressed<=2),"independent source attacker and receiver freeze clocks");
    Need(c.Continuity!.Paid.Count==0&&(c.Continuity.ThrowPayments?.Count??0)==0,"no fake damage");
    if(progressed==11){
        Console.WriteLine($"PREFIX {swap} {key} {space} entry={entry} frame={t} clocks={a.Time}/{d.Time}");
        var nextInput=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
        var boundary=p.StepMeteredCombat(c,nextInput);
        Need(boundary.Status!=SourceImportedRoundStatus.Advanced&&SourceImportedRoundCheckpoint.Capture(c).SequenceEqual(SourceImportedRoundCheckpoint.Capture(boundary.After)),"unimplemented BindToTarget remains atomic");
        Console.WriteLine($"BOUNDARY {boundary.Reason}");
        break;
    }
   }
  }
 }
 Need(captured&&progressed==11,"full asymmetric capture prefix");
}
