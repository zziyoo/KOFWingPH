using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
var dir=args[0];byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));
var m=F("source-unified-root.json");
var bank=SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
var p=new SourceImportedRoundProgram(bank,bank,new(-120,120));
var c=p.Begin(-40,40,1);
bool metered=args.Contains("--meter"),unsupported=args.Contains("--legacy"),ambiguous=args.Contains("--ambiguous")||args.Contains("--both"),invalid=args.Contains("--invalid");
SourceImportedRoundStep Step(SourceImportedRoundCursor x,SourceImportedRoundInput i)=>unsupported?p.StepCornerCombat(x,i):metered?p.StepMeteredCombat(x,i):p.StepAirCombat(x,i);
int duration=args.Contains("--one")?1:args.Contains("--maximum")?600:2;
int Count(SourceUnifiedRootCursor a,int i)=>a.Action.Execution.Variables[$"var({i})"];
for(int tick=1;tick<=duration+8;tick++)
{
 var input=new SourceImportedRoundInput(c.Left.Action.Frame,tick==1?K.X:K.None,tick==1&&args.Contains("--both")?K.X:K.None);
 var step=Step(c,input);
 var replay=Step(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
 if(step.Status!=replay.Status||!SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)))throw new Exception("rollback mismatch");
 if(tick==2&&(unsupported||ambiguous||invalid))
 {
  if(step.Status!= (ambiguous?SourceImportedRoundStatus.PhysicalBoundary:SourceImportedRoundStatus.SourceRefused)||
     !step.Reason!.Contains(ambiguous?"Pause arbitration":invalid?"duration":"Pause match host")||
     !SourceImportedRoundCheckpoint.Capture(c).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))throw new Exception($"unproved Pause did not refuse atomically: {step.Status} {step.Reason}");
  Console.WriteLine($"PASS refused {step.Reason}");return 0;
 }
 if(step.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"RED {tick}: {step.Status} {step.Reason}");return 4;}
 var after=step.After;
 bool frozen=tick>=3&&tick<3+duration;
 if(Count(after.Left,1)!=tick-Math.Min(duration,Math.Max(0,tick-2))||Count(after.Right,1)!=Count(after.Left,1))throw new Exception("negative clock");
 if(tick==2)
 {
  if(after.Pause is not {} pause||pause.Request.Phase!=0||pause.Request.Duration!=duration||pause.Remaining!=duration||pause.OwnerSeat!=0||
      pause.Request.NativeActorId!=after.Left.NativeActorId||pause.Request.Positive is not {} origin||origin.Frame!=input.Frame||
      origin.ActionOwner!=bank.Actions.Identity||origin.Effect.State!=9000||origin.Effect.Time!=1||origin.Effect.Line!=pause.Request.SourceLine||
      origin.Effect.Values["time"].AsInt!=duration||Count(after.Left,2)!=1||Count(after.Left,5)!=duration||after.Left.Action.X!=c.Left.Action.X+1)
      throw new Exception("positive source scheduled wrong boundary or skipped same-frame body");
  var forged=after with{Pause=pause with{Request=pause.Request with{Positive=origin with{Effect=origin.Effect with{Site=999999}}}}};
  var forgedBytes=SourceImportedRoundCheckpoint.Capture(forged);
  var refusal=Step(SourceImportedRoundCheckpoint.Restore(forgedBytes),new(after.Left.Action.Frame,K.None,K.None));
  if(refusal.Status!=SourceImportedRoundStatus.PhysicalBoundary||!forgedBytes.SequenceEqual(SourceImportedRoundCheckpoint.Capture(refusal.After)))
      throw new Exception("unbound positive source site was permitted");
  bool rejected=false;
  try{SourceImportedRoundCheckpoint.Capture(after with{Pause=pause with{Request=pause.Request with{Positive=origin with{Frame=origin.Frame-1}}}});}
  catch(ArgumentException){rejected=true;}
  if(!rejected)throw new Exception("unbound positive request world frame accepted");
 }
 if(frozen&&(after.Left.Action.Time!=c.Left.Action.Time||after.Right.Action.Time!=c.Right.Action.Time||after.Left.Action.X!=c.Left.Action.X||
     after.Left.Action.AirTime!=c.Left.Action.AirTime||after.Left.Action.Animation!=c.Left.Action.Animation||Count(after.Left,2)!=1||
     (metered&&(after.Meters!.Left!=c.Meters!.Left||after.Meters.Right!=c.Meters.Right||after.Meters.Frame!=after.Left.Action.Frame))))
  throw new Exception("frozen actor or meter advanced");
 if(tick>=3+duration&&after.Pause!=null)throw new Exception("pause never cleared");
 if(after.Continuity!.Paid.Count!=0)throw new Exception("unexpected contact");
 Console.WriteLine($"{tick}: root={after.Left.Action.State}:{after.Left.Action.Time} x={after.Left.Action.X} pause={after.Pause?.Remaining} v1={Count(after.Left,1)} sameTick={Count(after.Left,2)}");
 c=after;
}
if(c.Left.Action.State!=0||c.Right.Action.State!=0||!c.Left.Action.Control)throw new Exception("did not return to neutral");
Console.WriteLine($"PASS actual positive source Pause, same tick continuation, next tick activation, rollback metered={metered} duration={duration}");return 0;
