using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
byte[] F(string name)=>File.ReadAllBytes(Path.Combine(args[0],name));
var m=F("source-unified-root.json");
var bank=SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
var p=new SourceImportedRoundProgram(bank,bank,new(-160,160));
var c=p.Begin(-35,35,1);
bool refuse=args.Contains("--refuse");int births=0;
for(int i=0;i<12;i++)
{
 var input=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 var step=p.StepAirCombat(c,input);
 var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
 if(replay.Status!=step.Status||!SourceImportedRoundCheckpoint.Capture(replay.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))throw new Exception("rollback mismatch");
 if(step.Status!=SourceImportedRoundStatus.Advanced)
 {
  if(!refuse||c.Pause==null||step.Status!=SourceImportedRoundStatus.PhysicalBoundary||!SourceImportedRoundCheckpoint.Capture(c).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))throw new Exception(step.Reason);
  Console.WriteLine($"PASS refused {step.Reason}");return 0;
 }
 var a=step.After;var child=a.Pair.Helpers!.Instances.SingleOrDefault(x=>x.Birth.SourceId==93);
 if(child!=null&&c.Pair.Helpers!.Instances.All(h=>h.Birth.SourceId!=93))
 {
  var parent=c.Pair.Helpers.Instances.Single(x=>x.Birth.SourceId==92);
  if(refuse||c.Pause==null||child.Birth.ParentNativeId!=parent.Birth.NativeId||child.Birth.Phase!=-1||child.PauseBudget!=1||child.Cursor.Time!=1||
     child.Cursor.Execution.Variables["var(23)"]!=1||a.Left.Action.Time!=c.Left.Action.Time||a.Right.Action.Time!=c.Right.Action.Time)
   throw new Exception("bad source birth boundary");
  births++;
 }
 Console.WriteLine($"{i}: pause={a.Pause?.Remaining} helper={string.Join(",",a.Pair.Helpers.Instances.Select(h=>$"{h.Birth.SourceId}:{h.Cursor.Time}/{h.PauseBudget}"))}");
 c=a;
}
if(refuse||births!=1)throw new Exception("missing nested birth proof");
Console.WriteLine("PASS moving parent source -1 newborn budget, actor clocks and rollback");return 0;
