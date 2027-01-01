using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
var dir=args[0];byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));
var m=F("source-unified-root.json");
var bank=SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
var p=new SourceImportedRoundProgram(bank,bank,new(-50,50));
var c=p.Begin(-30,30,1);
for(int tick=1;tick<=10;tick++)
{
 var input=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 var step=p.StepAirCombat(c,input);
 var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
 if(step.Status!=replay.Status||!SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)))throw new Exception("rollback mismatch");
 if(step.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"RED {tick}: {step.Status} {step.Reason}");return 4;}
 var after=step.After;
 var h=after.Pair.Helpers!.Instances.Single(h=>h.Birth.SourceId==92);
 var e0=after.Pair.Explods.Instances.Single(e=>e.SourceId==101);var e1=after.Pair.Explods.Instances.Single(e=>e.SourceId==102);var e2=after.Pair.Explods.Instances.Single(e=>e.SourceId==103);
 if(e2.Owner.HelperId!=h.Birth.InstanceId||e0.Owner.HelperId!=null||e1.Owner.HelperId!=null||after.Left.Action.Execution.Variables["var(22)"]!=h.Cursor.Time)throw new Exception("wrong owner or PauseTime read");
 int[] expected0=[1,2,2,2,3,4,4,4,5,6],expected1=[1,2,3,3,4,5,5,5,6,7];
 if(e0.Time!=expected0[tick-1]||e1.Time!=expected1[tick-1]||e2.Time!=expected1[tick-1])throw new Exception($"wrong effect timer {tick}: {e0.Time}/{e1.Time}/{e2.Time}");
 if(tick==3&&e2.X.RawValue==c.Pair.Explods.Instances.Single(e=>e.SourceId==103).X.RawValue)throw new Exception("allowed helper effect did not follow");
 if(tick is 4 or 7 or 8&&e2.X.RawValue!=c.Pair.Explods.Instances.Single(e=>e.SourceId==103).X.RawValue)throw new Exception("frozen effect moved");
 Console.WriteLine($"{tick}: root={after.Left.Action.Time} helper={h.Cursor.Time} visual ages={e0.Time}/{e1.Time}/{e2.Time} x={e2.X.RawValue}");
 c=after;
}
for(int tick=11;tick<=25;tick++)
{
 var input=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 var step=p.StepAirCombat(c,input);
 var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
 if(step.Status!=SourceImportedRoundStatus.Advanced||replay.Status!=step.Status||!SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)))throw new Exception("expiry rollback");
 c=step.After;
 foreach(int id in new[]{101,102,103})
 {
  int age=tick-(id==101?4:3);
  var e=c.Pair.Explods.Instances.SingleOrDefault(e=>e.SourceId==id);
  if(age<=20?e?.Time!=age:e!=null)throw new Exception($"effect lifetime spent frozen time: {tick}:{id}:{e?.Time}");
 }
}
Console.WriteLine("PASS actual native time-based Explod clocks, helper owner anchor, expiry and conditional parent PauseTime=0");return 0;
