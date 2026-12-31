using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static SourceUnifiedRootProgram Read(string dir)
{
    byte[] F(string name)=>File.ReadAllBytes(Path.Combine(dir,name));
    var m=F("source-unified-root.json");
    return SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var banks=Enumerable.Range(0,5).Select(i=>Read(Path.Combine(args[0],i.ToString()))).ToArray();
if(args.Contains("--debit"))
{
 var prog=new SourceImportedRoundProgram(banks[1],banks[0],new(-160,160));
 var cur=prog.Begin(-31,31,1);var tape=new[]{K.Down,K.Down|K.Right,K.Right,K.A};int ticks=0;
 for(int i=0;i<200;i++)
 {
  var input0=new SourceImportedRoundInput(cur.Left.Action.Frame,i<tape.Length?tape[i]:K.None,K.None);
  var step=prog.StepAirCombat(cur,input0);
  if(step.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"DEBIT RED {i} {step.Reason}");return 4;}
  var copy=prog.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(cur)),input0);
  if(!SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(copy.After)))throw new Exception("debit rollback mismatch");
  cur=step.After;ticks++;
  if(cur.Continuity!.Paid.Count>=2&&cur.Left.Action.State==0&&cur.Right.Action.State==0&&cur.Right.Action.Control)break;
 }
 var paidDebit=cur.Continuity!.Paid;
 foreach(var hit in paidDebit)Console.WriteLine($"DEBIT state={hit.Receipt.AttackerState} fall={hit.Receipt.Fall} {hit.Receipt.Juggle}");
 bool ok=paidDebit.Count==2&&paidDebit[^1].Receipt.Juggle is {Falling:true,Bypassed:false,Cost:>0} j&&j.After==j.Before-j.Cost&&cur.Left.Action.State==0&&cur.Right.Action.State==0;
 Console.WriteLine($"DEBIT {(ok?"PASS":"FAIL")} ticks={ticks}");return ok?0:5;
}
if(args.Contains("--air"))
{
 int failures=0;
 foreach(int lead in new[]{5,10,15})
 {
  var prog=new SourceImportedRoundProgram(banks[4],banks[0],new(-160,160));
  var c0=prog.Begin(-25,25,1);var tape=new[]{K.Down,K.Down|K.Left,K.Left,K.A};int ticks=0,paid0=0;
  for(int i=0;i<180;i++)
  {
   var input0=new SourceImportedRoundInput(c0.Left.Action.Frame,i>=lead&&i-lead<tape.Length?tape[i-lead]:K.None,i<3?K.Up:K.None);
   var step=prog.StepAirCombat(c0,input0);
   var retry=prog.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c0)),input0);
   if(step.Status!=retry.Status||!SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(retry.After)))throw new Exception("air rollback mismatch");
   if(step.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"AIR RED lead={lead} tick={i} {step.Reason}");failures++;break;}
   c0=step.After;ticks++;
   if(c0.Continuity!.Paid.Count!=paid0){paid0=c0.Continuity.Paid.Count;var hit=c0.Continuity.Paid[^1];Console.WriteLine($"AIR PAID lead={lead} hit={paid0} tick={i} receiver={hit.Receipt.ReceiverState} damage={hit.Receipt.Damage} combo={hit.ComboHit} juggle={hit.Receipt.Juggle}");}
   if(paid0>0&&c0.Left.Action.State==0&&c0.Right.Action.State==0&&c0.Right.Action.Control)break;
  }
  var paidAir=c0.Continuity!.Paid;
  bool ok=paidAir.Count==3&&paidAir.Skip(1).All(h=>h.ComboHit&&h.Receipt.ReceiverState==5020)&&paidAir.All(h=>h.Receipt.Juggle is {Falling:true,Cost:0} j&&j.Before==j.After&&!h.Receipt.Guarded)&&c0.Left.Action.State==0&&c0.Right.Action.State==0;
  Console.WriteLine($"AIR {(ok?"PASS":"FAIL")} lead={lead} ticks={ticks} paid={paidAir.Count}");if(!ok)failures++;
 }
 return failures==0?0:5;
}
bool mirror=args.Contains("--mirror"),strict=args.Contains("--strict"),guardFinal=args.Contains("--guard-final");
var p=new SourceImportedRoundProgram(mirror?banks[0]:banks[2],mirror?banks[2]:banks[0],new(-160,160));var c=p.Begin(-90,90,1);
var motion=new[]{K.Down,K.Down|K.Right,K.Right,K.X};
K Flip(K k)=>!mirror?k:(k&~(K.Left|K.Right))|((k&K.Left)!=0?K.Right:0)|((k&K.Right)!=0?K.Left:0);
int victim=mirror?0:1,owner=1-victim,paid=0,phase=-1,launches=0;
SourceActionCursor A(SourceImportedRoundCursor s)=>mirror?s.Right.Action:s.Left.Action;
SourceActionCursor D(SourceImportedRoundCursor s)=>mirror?s.Left.Action:s.Right.Action;
int targetLife=banks[0].Actions.Profile.Life;
for(int i=0;i<1800;i++)
{
 if(phase<0&&A(c).State==0&&D(c).State==0&&c.Projectiles?.Instances.Count is null or 0){phase=0;launches++;}
 var a=phase>=0&&phase<motion.Length?Flip(motion[phase]):K.None;
 var d=guardFinal&&(c.Continuity?.Life(victim)??targetLife)<=108&&c.Projectiles?.Instances.Any(x=>x.Phase==SourceImportedProjectilePhase.Active)==true?Flip(K.Right):K.None;
 if(phase>=0)phase=phase==motion.Length-1?-1:phase+1;
 var inp=new SourceImportedRoundInput(c.Left.Action.Frame,mirror?d:a,mirror?a:d);
 var r=p.StepAirCombat(c,inp);
 if(strict){var copy=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),inp);if(copy.Status!=r.Status||!SourceImportedRoundCheckpoint.Capture(copy.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)))throw new Exception("rollback mismatch");}
 if(r.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"RED {i} {r.Status} {r.Reason} life={c.Continuity?.Life(victim)} paid={paid} launches={launches}");return 4;}
 c=r.After;var co=c.Continuity!;
 if(co.Paid.Count!=paid){paid=co.Paid.Count;var rec=co.Paid[^1].Receipt;Console.WriteLine($"PAID {paid} tick={i} damage={rec.Damage} guard={rec.Guarded} life={rec.ReceiverLifeAfter}");}
 if(co.Life(victim)==0){
   var final=co.Paid[^1].Receipt;
   var bytes=SourceImportedRoundCheckpoint.Capture(c);
   var stopped=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(bytes),new(c.Left.Action.Frame,K.X,K.Y));
   bool ok=c.WinnerSeat==owner&&stopped.Status==SourceImportedRoundStatus.RoundComplete&&bytes.SequenceEqual(SourceImportedRoundCheckpoint.Capture(stopped.After))&&final.GuardKo==guardFinal&&!final.Guarded;
   Console.WriteLine($"ZERO tick={i} paid={paid} launches={launches} winner={c.WinnerSeat} guardKO={final.GuardKo} terminal={stopped.Status} {(ok?"PASS":"FAIL")}");return ok?0:5;
 }
}
Console.WriteLine($"FAIL life={c.Continuity?.Life(victim)} paid={paid} launches={launches}");return 5;
