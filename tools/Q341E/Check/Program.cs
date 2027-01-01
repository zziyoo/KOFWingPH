using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
var refuse=args.Contains("--refuse");var dir=args[0];byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));
var m=F("source-unified-root.json");
var bank=SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
var p=new SourceImportedRoundProgram(bank,bank,new(-50,50));
var c=p.Begin(-30,30,1);int birthFrame=c.Left.Action.Frame+2;

for(int tick=1;tick<=16;tick++)
{
 var input=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 var step=p.StepAirCombat(c,input);
 var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
 if(step.Status!=replay.Status||!SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)))throw new Exception("rollback mismatch");
 if(refuse&&tick==3)
 {
  if(step.Status!=SourceImportedRoundStatus.PhysicalBoundary||!SourceImportedRoundCheckpoint.Capture(c).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))throw new Exception("unproved birth did not atomically refuse");
  Console.WriteLine("PASS same-tick retired birth refused atomically");return 0;
 }
 if(step.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"RED {tick}: {step.Status} {step.Reason}");return 4;}
 var after=step.After;
 var h=after.Pair.Helpers!.Instances.Single(h=>h.Birth.SourceId==92);
 int?[] ages0=[null,null,0,0,1,2,2,2,3,4,5,6,7,8,null,null],ages1=[null,null,1,2,3,4,4,4,5,6,7,8,null,null,null,null];
 foreach(int id in new[]{104,105})
 {
  var e=after.Pair.Explods.Instances.SingleOrDefault(e=>e.SourceId==id);
  int? expected=(id==104?ages0:ages1)[tick-1];
  if(e?.Time!=expected)throw new Exception($"visual {id} tick {tick}: expected {expected}, got {e?.Time}");
  if(e is null)continue;
  if(e.CreatedFrame!=birthFrame||e.Owner.HelperId!=h.Birth.InstanceId||e.RootVisual?.NativeActorId!=h.Birth.NativeId||e.RootVisual?.Phase!=0||e.RootVisual.Helper?.BirthFrame!=h.Birth.CreatedFrame||e.SourceState!=9002||e.RootVisual?.Archive!=h.Birth.Archive||e.RootVisual?.ActionOwner!=h.Birth.ActionOwner)throw new Exception($"unbound visual birth {e} helper {h.Birth} expected frame {birthFrame}");
  if(tick==3&&e.InstanceId!=(id==104?4:5))throw new Exception("allocator order");
  if(tick is 4 or 7 or 8&&e.X!=c.Pair.Explods.Instances.Single(x=>x.SourceId==id).X)throw new Exception("frozen helper anchor moved");
  if(tick>=5&&tick is not(7 or 8)&&e.X.RawValue!=NewKOF.BattleCore.Numerics.FixedPoint.FromInt((int)h.Cursor.X).RawValue)throw new Exception($"visual detached from live helper {tick}");
 }
 Console.WriteLine($"{tick}: helper={h.Cursor.Time} new age0={after.Pair.Explods.Instances.SingleOrDefault(e=>e.SourceId==104)?.Time} new age3={after.Pair.Explods.Instances.SingleOrDefault(e=>e.SourceId==105)?.Time}");
 c=after;
}
Console.WriteLine("PASS two source helper Explod births during native pause: age, anchor, owner, expiry, rollback");return 0;
