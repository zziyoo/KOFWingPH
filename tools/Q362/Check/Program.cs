using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var root=Path.Combine(args[0],args.Length>1?args[1]:"pause-throw-banks");
var kyo=Read(Path.Combine(root,"1"));var defender=Read(Path.Combine(args[0],"banks","0"));
foreach(bool swap in new[]{false,true}){
 var p=new SourceImportedRoundProgram(swap?defender:kyo,swap?kyo:defender,new(-160,160));
 var c=p.Begin(-24,24,1); bool captured=false; int hits=0;
 for(int i=0;i<220;i++){
  K k=i==1?(swap?K.Left:K.Right)|K.Y:K.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:k,swap?k:K.None);
  var r=p.StepAirCombat(c,input);
  Need(r.Status==SourceImportedRoundStatus.Advanced,$"Kyo Y swap={swap} i={i}: {r.Status} {r.Reason}");
  var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"rollback");
  c=r.After; var a=swap?c.Right.Action:c.Left.Action; var b=swap?c.Left.Action:c.Right.Action;
  captured|=c.ThrowCapture!=null;
  if(i<4||i>=29&&i<=35||c.Ground?.Receipt.Frame==input.Frame||c.Ground?.Recovered==true)
   Console.WriteLine($"swap={swap} i={i} a={a.State}:{a.Time} b={b.State}:{b.Time} {b.X},{b.Y} hit={c.Ground?.Receipt.Damage} paid={c.Continuity!.Paid.Count}");
  if(i==2)Need(c.ThrowCapture!=null&&a.ActiveHit?.Values["attr"].Text=="S,NA"&&c.Ground==null&&c.Continuity!.Paid.Count==0,"activation is not contact");
  if(i<31)Need(c.Ground==null&&c.Continuity!.Paid.Count==0,"premature strike payment");
  if(c.Ground?.Receipt.Frame==input.Frame){
   hits++;var g=c.Ground;var receipt=g.Receipt;
   Need(i==31&&receipt.Damage==100&&receipt.AttackerFreeze==4&&receipt.ReceiverShake==10&&receipt.XVelocity==(swap?-4.5f:4.5f)&&receipt.YVelocity==-5.5f&&!g.ComboHit&&receipt.Fall&&c.ThrowCapture==null&&g.Receipt.Juggle is {Falling:true}&&
    r.Contacts.Single().Activation==a.ActiveHit&&r.Contacts[0].AttackerElement==5&&b.ReactionEntryPending&&b.BorrowedStateOwner==null&&b.BorrowedAnimation?.Owner==a.Identity&&
    c.Continuity!.Paid.Count==0&&c.Continuity.ThrowPayments==null,"real captured ordinary hit");
   Console.WriteLine($"receipt pause={receipt.AttackerFreeze}/{receipt.ReceiverShake} velocity={receipt.XVelocity},{receipt.YVelocity} juggle={receipt.Juggle}");
   var freshPending=new SourceImportedRoundProgram(swap?defender:kyo,swap?kyo:defender,new(-160,160));
   var pendingInput=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
   var direct=p.StepAirCombat(c,pendingInput);
   var freshResult=freshPending.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),pendingInput);
   Need(direct.Status==SourceImportedRoundStatus.Advanced&&freshResult.Status==direct.Status&&SourceImportedRoundCheckpoint.Capture(direct.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(freshResult.After)),"fresh pending transfer replay");
   var history=c.Continuity!;
   var forged=c with{Continuity=history with{CompletedThrowTimeline=history.CompletedThrowTimeline! with{Strike=history.CompletedThrowTimeline!.Strike! with{ActivationSite=999}}}};
   bool rejected=false;try{freshPending.StepAirCombat(forged,pendingInput);}catch(ArgumentException){rejected=true;}Need(rejected,"forged capture strike accepted");
  }
  if(i==32)Need(c.Continuity!.Paid.Count==1&&c.Continuity.Life(swap?0:1)==1100,"single next-frame payment");

  if(c.Ground?.Recovered==true)break;
 }
 Need(captured&&hits==1&&c.Continuity!.Paid.Count==1&&c.Continuity.Life(swap?0:1)==1100&&c.Ground?.Recovered==true,"full strike and recovery");
 var fresh=new SourceImportedRoundProgram(swap?defender:kyo,swap?kyo:defender,new(-160,160));
 var n=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 var check=fresh.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),n);
 Need(check.Status==SourceImportedRoundStatus.Advanced,"fresh restore");
 Console.WriteLine($"PASS swap={swap} life={c.Continuity!.Life(swap?0:1)}");
}
