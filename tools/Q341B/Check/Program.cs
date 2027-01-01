using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static SourceUnifiedRootProgram Read(string dir)
{
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));
 var m=F("source-unified-root.json");
 return SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
bool guard=args.Contains("--guard"),baseline=args.Contains("--baseline");
var p=new SourceImportedRoundProgram(Read(args[0]),Read(args[1]),new(-160,160));
var c=p.Begin(-35,35,1);int frozen=0,requests=0;bool paid=false;
for(int i=0;i<90;i++)
{
 var input=new SourceImportedRoundInput(c.Left.Action.Frame,i==15?K.X:K.None,guard&&i>=15?K.Right:K.None);
 var step=p.StepAirCombat(c,input);
 var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
 if(step.Status!=replay.Status||!SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)))throw new Exception("rollback mismatch");
 if(step.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"RED {i}: {step.Status} {step.Reason}");return 4;}
 var after=step.After;
 if(after.Ground is {Paid:true} g)
 {
  if(g.Receipt.Guarded!=guard||g.Receipt.Damage!=(guard?6:60)||after.Continuity!.Paid.Count!=1||after.Left.Action.Power!=(guard?21:42)||after.Right.Action.Power!=(guard?8:16))throw new Exception("wrong original payment");
  paid=true;
 }
 if(c.Pause==null&&after.Pause!=null)
 {
  if(after.Ground is not {Paid:true,Recovered:false})throw new Exception("wrong request scope");
  requests++;Console.WriteLine($"REQUEST {i} shake={after.Ground.Reaction.ShakeTime} hit={after.Ground.Reaction.HitTime}");
 }
 if(c.Pause!=null)
 {
  if(c.Ground is not {} before||after.Ground is not {} paused||before.Reaction!=paused.Reaction||before.AttackerFreeze!=paused.AttackerFreeze||before.ContactAge!=paused.ContactAge||paused.ScriptedFreezeTicks!=before.ScriptedFreezeTicks+1||
     c.Left.Action.Time!=after.Left.Action.Time||c.Right.Action.Time!=after.Right.Action.Time||c.Left.Action.AirTime!=after.Left.Action.AirTime||c.Right.Action.AirTime!=after.Right.Action.AirTime||
     c.Right.Action.X!=after.Right.Action.X||c.Right.Action.Y!=after.Right.Action.Y||c.Continuity!.Paid.Count!=after.Continuity!.Paid.Count||
     after.Left.Action.Frame!=c.Left.Action.Frame+1||after.Left.Commands.Frame!=c.Left.Commands.Frame+1)throw new Exception("reaction or root clock advanced during scripted pause");
  try{SourceImportedRoundCheckpoint.Capture(after with{Ground=paused with{ScriptedFreezeTicks=paused.ScriptedFreezeTicks+1}});throw new Exception("forged reaction freeze accepted");}catch(ArgumentException){}
  frozen++;Console.WriteLine($"FROZEN {i} shake={paused.Reaction.ShakeTime} hit={paused.Reaction.HitTime}");
 }
 c=after;
 if(paid&&c.Left.Action.State==0&&c.Left.Action.Control&&c.Right.Action.Control&&c.Right.Action.Execution.MoveType=="I")
 {
  if(frozen!=(baseline?0:2)||requests!=(baseline?0:1)||c.Continuity!.Paid.Count!=1)throw new Exception("wrong number of pause/payment ticks");
  Console.WriteLine($"PASS guard={guard} one payment, {frozen} frozen reaction ticks, both recover {i+1} frames");
  return 0;
 }
}
return 5;
