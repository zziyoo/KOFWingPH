using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
var contact=args.Contains("--contact");var dir=args[0];byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));
var m=F("source-unified-root.json");
var bank=SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
var p=new SourceImportedRoundProgram(bank,bank,new(-160,160));
var c=p.Begin(contact?-30:-50,contact?30:50,1);
int[] ids=[101,102,103,104,105], budgets=[0,1,3,-1,-2], ages=[0,0,0,0,0];
for(int tick=1;tick<=16;tick++)
{
 var input=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 var step=p.StepAirCombat(c,input);
 var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
 if(step.Status!=replay.Status||!SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)))throw new Exception("rollback mismatch");
 if(contact&&tick==3)
 {
  if(step.Status!=SourceImportedRoundStatus.PhysicalBoundary||!step.Reason!.Contains("projectile contact")||!SourceImportedRoundCheckpoint.Capture(c).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))throw new Exception($"unproved contact not refused: {step.Status} {step.Reason}");
  Console.WriteLine("PASS moving projectile contact during scripted pause refused atomically");return 0;
 }
 if(step.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"RED {tick}: {step.Status} {step.Reason}");return 4;}
 var next=step.After;
 if(contact){c=next;continue;}
 bool paused=tick is 3 or 4 or 7 or 8;
 for(int i=0;i<ids.Length;i++)
 {
  var wave=next.Projectiles!.Instances.SingleOrDefault(x=>x.Id==ids[i]);
  bool advance=!paused||budgets[i]>0||budgets[i]==-1;
  if(advance){ages[i]++;if(budgets[i]>0)budgets[i]--;}
  if(ages[i]>10){if(wave!=null)throw new Exception("expired wave survived");continue;}
  if(wave==null||wave.PauseBudget!=budgets[i]||wave.PauseMoveTimeRemaining.HasValue!=(i!=0)||wave.Remaining!=10-ages[i]||wave.Clock!=((ages[i]-1)%4+1)||wave.X!=-50+i+ages[i])throw new Exception($"projectile clock/motion/lifetime mismatch {tick} / {ids[i]}: {wave}");
  if(wave.Birth.Values.TryGetValue("pausemovetime",out var authored)!=(i!=0)||i!=0&&authored.AsInt!=new[]{0,0,2,-1,-2}[i])throw new Exception("source operand was not retained");
  if(paused&&next.Left.Action.Time!=c.Left.Action.Time)throw new Exception("frozen root clock advanced");
 }
 bool expectedNear=Enumerable.Range(0,5).Any(i=>ages[i]<=10&&100-i-ages[i]<90);
 if(next.Guard!.Right.InGuardDistance!=expectedNear||next.Guard.Left.InGuardDistance)throw new Exception($"wrong guard distance on {tick}");
 if(tick==8&&!expectedNear)throw new Exception("moving wave never crossed guard distance while root froze");
 if(tick==1)
 {
  var ps=next.Projectiles!;
  foreach(var id in new[]{101,103,104})
  {
   var invalid=next with{Projectiles=ps with{Instances=ps.Instances.Select(x=>x.Id==id?x with{PauseMoveTimeRemaining=100}:x).ToArray()}};
   bool rejected=false;
   try{SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(invalid));}catch(ArgumentException){rejected=true;}
   if(!rejected)throw new Exception("forged pause budget accepted");
  }
 }
 Console.WriteLine($"{tick}: paused={paused} budget={string.Join(",",budgets)} age={string.Join(",",ages)}");
 c=next;
}
if(c.Projectiles!.Instances.Count!=0)throw new Exception("not expired");
Console.WriteLine("PASS authored/default independent native Projectile movement, AIR, timer, lifetime, rollback");return 0;
