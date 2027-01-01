using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
if(args.Length>=3&&args[0]=="--paid"){Paid(args[1],args[2],args.Contains("--guard"));return 0;}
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
 var h0=after.Pair.Helpers!.Instances.Single(h=>h.Birth.SourceId==91);var h1=after.Pair.Helpers.Instances.Single(h=>h.Birth.SourceId==92);
 int old0=tick==1?0:c.Pair.Helpers!.Instances.Single(h=>h.Birth.SourceId==91).Cursor.Time;
 int old1=tick==1?0:c.Pair.Helpers!.Instances.Single(h=>h.Birth.SourceId==92).Cursor.Time;
 Console.WriteLine($"{tick} root={after.Left.Action.Time} helper time={h0.Cursor.Time}/{h1.Cursor.Time} parent={after.Left.Action.Execution.Variables["var(21)"]}/{after.Left.Action.Execution.Variables["var(22)"]}");
 if(h0.Cursor.Frame!=after.Left.Action.Frame||h1.Cursor.Frame!=after.Left.Action.Frame||after.Left.Action.Execution.Variables["var(21)"]!=h0.Cursor.Time||after.Left.Action.Execution.Variables["var(22)"]!=h1.Cursor.Time)throw new Exception("helper world or parent clock");
 if(tick==3&&(h0.Cursor.Time!=old0||h1.Cursor.Time!=old1+1||h1.PauseBudget!=0||after.Left.Action.Time!=c.Left.Action.Time))throw new Exception("independent helper allowance not applied");
 if(tick is 4 or 7 or 8&&(h0.Cursor.Time!=old0||h1.Cursor.Time!=old1||h1.PauseBudget!=0||after.Left.Action.Time!=c.Left.Action.Time))throw new Exception("helper allowance not consumed");
 if(tick is not (3 or 4 or 7 or 8)&&(h0.Cursor.Time!=old0+1||h1.Cursor.Time!=old1+1))throw new Exception("helper normal tick missing");
 if(tick==3)
 {
  var hs=after.Pair.Helpers!;
  try{_ = new SourceRootHelpersState(hs.NextInstanceId,hs.NextNativeId,hs.MaxPerSeat,hs.Instances.Select(h=>h.Birth.SourceId==92?h with{PauseMoveTimeRemaining=2}:h).ToArray());throw new Exception("forged helper budget accepted");}catch(ArgumentException){}
 }
 c=after;
}
Console.WriteLine("PASS independent helper local clocks, one allowed tick across two pauses, parent writes, root freeze and replay");return 0;
static void Paid(string attacker,string receiver,bool guard)
{
 SourceUnifiedRootProgram Read(string dir)
 {
  byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));
  var m=F("source-unified-root.json");
  return SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
 }
 var round=new SourceImportedRoundProgram(Read(attacker),Read(receiver),new(-160,160));var c=round.Begin(-35,35,1);
 int frozen=0,requests=0;bool paid=false;
 for(int i=0;i<90;i++)
 {
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,i==15?K.X:K.None,guard&&i>=15?K.Right:K.None);
  var step=round.StepAirCombat(c,input);
  var replay=round.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  if(step.Status!=replay.Status||!SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)))throw new Exception("rollback mismatch");
  if(step.Status!=SourceImportedRoundStatus.Advanced)throw new Exception($"paid {i} {step.Status} {step.Reason}");
  var after=step.After;
  if(after.Ground is {Paid:true} g)
  {
   if(g.Receipt.Helper?.SourceId!=77||g.Receipt.Guarded!=guard||g.Receipt.Damage!=(guard?6:60)||after.Left.Action.Power!=(guard?21:42)||after.Right.Action.Power!=(guard?8:16)||after.Continuity!.Paid.Count!=1||after.Left.Action.Execution.Variables["var(17)"]!=14||after.Left.Action.HitCounts is not {Hits:0,Guards:0})throw new Exception("helper payment/owner");
   paid=true;
  }
  if(c.Pause==null&&after.Pause!=null)requests++;
  if(c.Pause!=null)
  {
   var h0=c.Pair.Helpers!.Instances.Single(h=>h.Birth.SourceId==77);var h1=after.Pair.Helpers!.Instances.Single(h=>h.Birth.SourceId==77);
   if(c.Ground is not {} before||after.Ground is not {} now||now.Reaction!=before.Reaction||now.ScriptedFreezeTicks!=before.ScriptedFreezeTicks+1||
      c.Left.Action.Time!=after.Left.Action.Time||c.Right.Action.Time!=after.Right.Action.Time||h1.Cursor.Time!=h0.Cursor.Time+(frozen==0?1:0)||
      h1.PauseBudget!=0||(guard?h1.Contact.Guarded:h1.Contact.Hit)!=(guard?h0.Contact.Guarded:h0.Contact.Hit)+(frozen==0?1:0)||h1.Cursor.Frame!=after.Left.Action.Frame||after.Continuity!.Paid.Count!=1)throw new Exception("helper/receiver pause clock");
   frozen++;
  }
  c=after;
  if(paid&&c.Pair.Helpers!.Instances.All(h=>h.Birth.SourceId!=77)&&c.Left.Action.State==0&&c.Right.Action.Execution.MoveType=="I"&&c.Left.Action.Control&&c.Right.Action.Control)
  {
   if(frozen!=2||requests!=1||c.Left.Action.Execution.Variables["var(18)"]!=1)throw new Exception("helper pause or target release not verified");
   Console.WriteLine($"PASS paid independent helper guard={guard} two frozen receiver ticks, one active helper tick, one payment, recovery {i+1} frames");return;
  }
 }
 throw new Exception("paid helper incomplete");
}
