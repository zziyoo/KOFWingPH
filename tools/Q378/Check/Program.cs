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
var bank=Path.Combine(args[0],"banks");var ru=Read(Path.Combine(bank,"2"));var ze=Read(Path.Combine(bank,"3"));
foreach(bool swap in new[]{false,true})
foreach(K kick in new[]{K.A,K.B}){
 var p=new SourceImportedRoundProgram(swap?ze:ru,swap?ru:ze,new(-160,160));
 var c=p.Begin(-34,34,1);int paid=0,borrowed=0,repeated=0;bool recovered=false;
 K f=swap?K.Left:K.Right;var states=new List<int>();
 for(int t=0;t<360;t++){
  K held=t switch{12=>K.Down,13=>K.Down|f,14=>f,15=>kick,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);
  var r=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(r.Status==replay.Status&&r.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"exact rollback");
  if(r.Status!=SourceImportedRoundStatus.Advanced){
   Need(wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)),"atomic refusal");
   var last=swap?c.Left.Action:c.Right.Action;
   Console.WriteLine($"blocked {swap}/{kick} frame {t}: {r.Reason} receiver state={last.State} time={last.Time} y={last.Y} vy={last.VelocityY} anim={last.Animation} airTime={last.AirTime} element={last.AirElement} physics={last.Physics} borrower={last.BorrowedStateOwner}");break;
  }
  var before=swap?c.Left.Action:c.Right.Action;
  c=r.After;
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  paid=c.Continuity!.Paid.Count;
  if(states.Count==0||states[^1]!=d.State)states.Add(d.State);
  if(d.BorrowedStateOwner!=null){
   Need(d.BorrowedStateOwner==a.Identity&&d.Execution.MoveType=="H"&&!d.Control,"target owner and hit state");
   borrowed++;
   if(before.BorrowedStateOwner==a.Identity&&before.State==d.State&&before.Execution.StartedFrame!=d.Execution.StartedFrame)repeated++;
  }
  if(t>20&&a.State==0&&a.Control&&d.State==0&&d.Control&&d.BorrowedStateOwner==null&&d.BorrowedAnimation==null){recovered=true;break;}
 }
 int expected=kick==K.A?1320:1370;
 Need(states.Contains(expected)&&borrowed>0&&repeated>0&&paid>0&&recovered,$"expected native borrowed state and complete recovery: {swap}/{kick}, paid={paid}, borrowed={borrowed}, repeated={repeated}, recovered={recovered}, states={string.Join(",",states)}");
 Console.WriteLine($"PASS {swap}/{kick} frames={c.Left.Action.Frame} paid={paid} borrowed={borrowed} repeated={repeated} recovered={recovered} states={string.Join(",",states)}");
}
