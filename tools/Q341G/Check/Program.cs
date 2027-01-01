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
var guard=args.Contains("--guard");var locked=args.Contains("--lock");
var attacker=Read(args[0]);var receiver=Read(args[1]);
var round=new SourceImportedRoundProgram(attacker,receiver,new(-160,160));var c=round.Begin(-35,35,1);
int frozen=0,requests=0,activeFrozen=0,paidAt=-1,chargeAt=-1,releaseAt=-1;bool heldAfterPause=false,activeSeen=false;
for(int i=0;i<260;i++)
{
 var prior=c.Meters?.Right;
 bool active=prior?.Active==true;var holdDuringPause=c.Pause!=null&&active;
 K raw=active?(holdDuringPause||heldAfterPause?K.X:requests<2?K.None:i%2==0?K.A:K.None):
     guard&&i>=15&&c.Continuity?.Paid.Count is null or 0?K.Right:K.None;
 var input=new SourceImportedRoundInput(c.Left.Action.Frame,i==15?K.X:K.None,raw);
 var step=round.StepMeteredCombat(c,input);
 var replay=round.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
 if(step.Status!=replay.Status||!SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)))throw new Exception("rollback mismatch");
 if(step.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"RED {i} {step.Status} {step.Reason} meter={prior?.Phase}");return 4;}
 var after=step.After;var m=after.Meters!.Right;
 if(after.Meters.Frame!=after.Left.Action.Frame)throw new Exception("meter/world clock mismatch");
 if(after.Continuity!.Paid.Count>(c.Continuity?.Paid.Count??0))
 {
  var receipt=after.Continuity.Paid.Single().Receipt;
  if(receipt.Helper?.SourceId!=77||receipt.Guarded!=guard||receipt.Damage!=(guard?6:60)||receipt.MeterDamage is not {} debit||debit.Dizzy!=(guard?0:locked?1500:200)||debit.Guard!=(guard?locked?1500:150:0))throw new Exception($"unexpected source payment {receipt.MeterDamage}");
  if(m.Dizzy!=Math.Max(0,m.DizzyMax-debit.Dizzy)||m.Guard!=Math.Max(0,m.GuardMax-debit.Guard)||m.Pending!=locked)throw new Exception("wrong paid meter values");
  paidAt=i;Console.WriteLine($"PAID {i} {receipt.MeterDamage} {m.Phase}");
 }
 if(c.Pause==null&&after.Pause!=null)
 {
  requests++;
  if(active&&(m.Age!=prior!.Age+1||m.Remaining!=prior.Remaining-1))throw new Exception("request frame incorrectly frozen");
 }
 if(c.Pause!=null)
 {
  if(c.Meters==null||after.Meters.Left!=c.Meters.Left with{LastRawHeld=input.Left}||m!=prior! with{LastRawHeld=raw}||
     after.Continuity.Paid.Count!=c.Continuity!.Paid.Count||after.Left.Action.Time!=c.Left.Action.Time||after.Right.Action.Time!=c.Right.Action.Time||
     after.Right.Action.Control!=c.Right.Action.Control||after.Right.Action.Animation!=c.Right.Action.Animation||after.Right.Action.AirTime!=c.Right.Action.AirTime)
      throw new Exception($"paused meter advanced {i}: {prior} -> {m}");
  if(active){activeFrozen++;heldAfterPause=true;}
  frozen++;
  Console.WriteLine($"FREEZE {i} request={requests} {m.Phase} remaining={m.Remaining} age={m.Age} dc={m.DizzyCooldown} gc={m.GuardCooldown}");
 }
 else if(heldAfterPause)
 {
  if(!active||m.Remaining!=prior!.Remaining-1||m.Age!=prior.Age+1)throw new Exception("held-on-resume generated phantom mash or spent pause time");
  heldAfterPause=false;
 }
 if(m.Active)
 {
  activeSeen=true;
  if(after.Right.Action.Control||after.Right.Action.Animation!=m.Animation(after.Right.Action.Execution.StateType)||after.Right.Action.Execution.MoveType!="I")throw new Exception("meter lock escaped");
 }
 if(activeSeen&&!m.InputLocked&&releaseAt<0){releaseAt=i;Console.WriteLine($"RELEASE {i}");}
 if(!locked&&paidAt>=0&&chargeAt<0&&(guard?m.Guard>m.GuardMax-150:m.Dizzy>m.DizzyMax-200))
 {
  chargeAt=i;Console.WriteLine($"RECHARGE {i} delta={i-paidAt}");
 }
 c=after;
 if(requests==2&&frozen==4&&c.Pair.Helpers!.Instances.Count==0&&c.Left.Action.Control&&c.Right.Action.Control&&c.Continuity.Paid.Count==1&&
    (locked?releaseAt>=0:chargeAt>=0))
 {
  if(locked?activeFrozen!=2:activeFrozen!=0||chargeAt-paidAt<64)throw new Exception("wrong pause coverage");
  Console.WriteLine($"PASS meter pause guard={guard} locked={locked} ticks={i+1} frozen={frozen} activeFrozen={activeFrozen}");return 0;
 }
}
Console.WriteLine($"UNPROVED timeout requests={requests} frozen={frozen} lock={activeSeen} activeFrozen={activeFrozen} paid={paidAt} release={releaseAt} charge={chargeAt}");return 5;
