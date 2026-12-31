using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
var dir=args[0];int duration=args.Length>1?int.Parse(args[1]):2;
byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));
var m=F("source-unified-root.json");
var bank=SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
var p=new SourceImportedRoundProgram(bank,bank,new(-160,160));
var c=p.Begin(-50,50,1);
for(int tick=1;tick<=7;tick++)
{
 var input=new SourceImportedRoundInput(c.Left.Action.Frame,tick==3?K.X:K.None,K.None);
 var step=p.StepAirCombat(c,input);
 var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
 if(step.Status!=replay.Status||!SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)))throw new Exception("rollback mismatch");
 if(step.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"RED {tick}: {step.Status} {step.Reason}");return 4;}
 var after=step.After;
 Console.WriteLine($"{tick} frame {after.Left.Action.Frame} states {after.Left.Action.State}/{after.Right.Action.State} times {after.Left.Action.Time}/{after.Right.Action.Time} writes {after.Left.Action.Execution.Variables["var(1)"]}/{after.Right.Action.Execution.Variables["var(1)"]}");
 if(tick==2)
 {
  if(after.Pause is not {} pause||pause.RequestedFrame!=2||pause.Remaining!=duration||pause.OwnerSeat!=0||after.Left.Action.Time!=c.Left.Action.Time+1||after.Right.Action.Time!=c.Right.Action.Time+1)throw new Exception("request must not freeze its own tick");
  try{SourceImportedRoundCheckpoint.Capture(after with{Pause=pause with{Remaining=duration+1}});throw new Exception("forged pause accepted");}catch(ArgumentException){}
 }
 if(tick>=3&&tick<3+duration)
 {
  if(after.Left.Action.Time!=c.Left.Action.Time||after.Right.Action.Time!=c.Right.Action.Time||after.Left.Action.AirTime!=c.Left.Action.AirTime||after.Right.Action.AirTime!=c.Right.Action.AirTime||
     after.Left.Action.Execution.Variables["var(1)"]!=c.Left.Action.Execution.Variables["var(1)"]||after.Right.Action.Execution.Variables["var(1)"]!=c.Right.Action.Execution.Variables["var(1)"]||
     after.Left.Commands.Frame!=c.Left.Commands.Frame+1||after.Right.Commands.Frame!=c.Right.Commands.Frame+1||after.Left.Action.Frame!=c.Left.Action.Frame+1||after.Pair.Random!=c.Pair.Random)
    throw new Exception("script pause clock did not freeze");
 }
 if(tick==3+duration&&(after.Left.Action.State!=9000||after.Pause!=null))throw new Exception("buffered command lost during global pause");
 c=after;
}
Console.WriteLine("PASS source pause activates next tick, exact frozen action ticks, buffered command, rollback");return 0;
