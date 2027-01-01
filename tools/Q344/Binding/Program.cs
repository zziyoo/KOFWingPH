using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
byte[] F(string n)=>File.ReadAllBytes(Path.Combine(args[0],n));
var m=F("source-unified-root.json");
var bank=SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
var p=new SourceImportedRoundProgram(bank,bank,new(-120,120));
var c=p.Begin(-40,40,1);bool refused=args.Contains("--refuse");int followed=0,frozen=0,detached=0;
for(int i=1;i<=12;i++)
{
 var input=new SourceImportedRoundInput(c.Left.Action.Frame,i==1?K.X:K.None,K.None);
 var prior=SourceImportedRoundCheckpoint.Capture(c);
 var step=p.StepAirCombat(c,input);var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(prior),input);
 if(step.Status!=replay.Status||!SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)))throw new Exception("rollback");
 if(step.Status!=SourceImportedRoundStatus.Advanced)
 {
  if(!refused||step.Status!=SourceImportedRoundStatus.SourceRefused||!prior.SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))throw new Exception(step.Reason);
  Console.WriteLine($"PASS refused {step.Reason}");return 0;
 }
 var a=step.After;var e=a.Pair.Explods.Instances.SingleOrDefault(e=>e.SourceId==73);
 if(e!=null)
 {
  var old=c.Pair.Explods.Instances.SingleOrDefault(e=>e.SourceId==73);
  if(e.RootVisual is not {InitialBindTime:3,Phase:0}||e.BindTime!=Math.Max(0,3-e.Time))throw new Exception("binding budget");
  if(old==null||e.Time>old.Time&&old.BindTime>0)
  {
   followed++;if(Math.Abs(e.X.ToDouble()-(a.Left.Action.X+3))>0.00002||Math.Abs(e.Y.ToDouble()-(-a.Left.Action.Y+2))>0.00002)throw new Exception("position not post-motion");
   if(old==null)
   {
    bool rejected=false;try{_ = new SourceExplodsState(a.Pair.Explods.NextInstanceId,[e with{BindTime=99}],[]);}catch(ArgumentException){rejected=true;}
    if(!rejected)throw new Exception("forged duration accepted");
   }
  }
  if(old!=null&&c.Pause!=null){frozen++;if(e.Time!=old.Time||e.BindTime!=old.BindTime||e.X!=old.X||e.Y!=old.Y)throw new Exception("effect advanced in pause");}
  if(old is {BindTime:0}&&c.Pause==null){detached++;if(e.X!=old.X||e.Y!=old.Y)throw new Exception("detached moved");}
  Console.WriteLine($"{i} root={a.Left.Action.X} pause={a.Pause?.Remaining} time={e.Time} remaining={e.BindTime} x={e.X.ToDouble()}");
 }
 c=a;
}
if(refused||followed!=3||frozen!=2||detached<2)throw new Exception($"incomplete proof {followed}/{frozen}/{detached}");
Console.WriteLine("PASS finite P1 binding budget, post-motion position, freeze, detach and rollback");return 0;
