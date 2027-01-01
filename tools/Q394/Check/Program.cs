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
foreach(bool swap in args.Contains("--quick")?new[]{false}:new[]{false,true})foreach(K key in args.Contains("--quick")?new[]{K.X}:new[]{K.X,K.Y})foreach(float space in args.Contains("--quick")?new[]{34f}:new[]{34f,112f})foreach(bool fullMotion in args.Contains("--quick")?new[]{false}:new[]{false,true}){
 var p=new SourceImportedRoundProgram(swap?ky:kr,swap?kr:ky,new(-160,160));var c=p.Begin(-space,space,1);
 K f=swap?K.Left:K.Right;K b=swap?K.Right:K.Left;bool captured=false,done=false,turned=false;int progressed=0,entry=0,binds=0,firstBind=0;
 for(int t=0;t<180;t++){
  K held=fullMotion?t switch{12=>f,13=>f|K.Down,14=>K.Down,15=>b|K.Down,16=>b,17=>key,_=>K.None}:t switch{12=>f,13=>K.Down,14=>b,15=>key,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var s=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(s.Status==replay.Status&&s.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(s.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"capture prefix rollback");
  Need(s.Status==SourceImportedRoundStatus.Advanced,$"capture must advance {swap} {key} {space} frame={t} {s.Reason}");
  var before=c;c=s.After;var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  if(c.ThrowCapture is {} capture){
   if(!captured){
    Need(capture.AttackerState==1031&&capture.ReceiverState==1033&&a.ThrowEntryPending&&d.ThrowEntryPending&&a.Time==0&&d.Time==0&&capture.ReceiverInitialFreeze==2&&capture.AttackerInitialFreeze==11&&a.HitCounts is {Hits:1,UniqueHits:1,Guards:0},"native captured entry");
    Need(c.Continuity!.Paid.Count==0&&(c.Continuity.ThrowPayments?.Count??0)==0&&c.Continuity.Life(swap?0:1)==1000,"no invented payment");
    bool rejected=false;
    try{var bad=c with{ThrowCapture=capture with{AttackerInitialFreeze=10}};var invalid=p.StepMeteredCombat(bad,new(c.Left.Action.Frame,K.None,K.None));rejected=invalid.Status!=SourceImportedRoundStatus.Advanced;}
    catch(ArgumentException){rejected=true;}
    Need(rejected,"forged issuer freeze rejected");
    captured=true;entry=t;Console.WriteLine($"ENTRY {swap} {key} {space} full={fullMotion} frame={t} states={a.State}/{d.State}");
   }else{
    progressed++;
    var oldA=swap?before.Right.Action:before.Left.Action;var oldD=swap?before.Left.Action:before.Right.Action;
    if(progressed<=11)Need(a.State==1031&&d.State==1033&&a.Time==0&&a.ThrowEntryPending&&d.Time==Math.Max(0,progressed-2)&&d.ThrowEntryPending==(progressed<=2),"independent frozen clocks");
    if(capture.Timeline?.LastBind is {} bind){
     if(bind.Kind=="bindtotarget"){
      Need(firstBind==0&&a.X==oldD.X+20*oldD.Facing&&a.Y==oldD.Y&&d.X==oldD.X&&d.Y==oldD.Y&&a.Facing==-oldA.Facing,"native feet anchor and source turn");
      firstBind++;Console.WriteLine($"BINDTO {swap} {key} {space} full={fullMotion} t={t} {a.X}/{d.X} facing={a.Facing}/{d.Facing}");
     }else if(bind.Kind=="targetbind"){binds++;Need(d.X==a.X+a.Facing*bind.Values["x"].AsFloat&&d.Y==a.Y+bind.Values["y"].AsFloat,"authored targetbind");}
    }
    turned|=d.Facing!=oldD.Facing;
    if(args.Contains("--prefix")&&firstBind>0){Console.WriteLine($"PREFIX {swap} {key} {space} t={t}");done=true;break;}
   }
  }else if(captured&&a.State==0&&d.State==0&&a.Control&&d.Control){
   Need(c.Continuity!.Paid.Count==0&&(c.Continuity.ThrowPayments?.Count??0)==0&&c.Continuity.Life(swap?0:1)==1000&&firstBind==1&&binds==8&&turned&&c.Continuity!.CompletedThrowTimeline is {Released:true},"zero damage neutral capture complete with native binds and both turns");
   var fresh=new SourceImportedRoundProgram(swap?ky:kr,swap?kr:ky,new(-160,160));
   var neutral=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
   var expected=p.StepMeteredCombat(c,neutral);var restored=fresh.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),neutral);
   Need(expected.Status==SourceImportedRoundStatus.Advanced&&restored.Status==expected.Status&&SourceImportedRoundCheckpoint.Capture(expected.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(restored.After)),"fresh host complete capture proof");
   done=true;Console.WriteLine($"COMPLETE {swap} {key} {space} full={fullMotion} t={t} binds={binds}");break;
  }
 }
 Need(captured&&done&&firstBind==1,"native capture bind and continuation");
}
