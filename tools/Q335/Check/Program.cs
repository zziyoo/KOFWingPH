using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static SourceUnifiedRootProgram Read(string dir)
{
 byte[] F(string name)=>File.ReadAllBytes(Path.Combine(dir,name));
 var m=F("source-unified-root.json");
 return SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var banks=Enumerable.Range(0,5).Select(i=>Read(Path.Combine(args[0],i.ToString()))).ToArray();
bool guard=args.Contains("--guard"),strict=args.Contains("--strict"),cooldown=args.Contains("--cooldown"),interrupt=args.Contains("--interrupt");
var p=new SourceImportedRoundProgram(banks[2],banks[0],new(-160,160));
var c=p.Begin(-90,90,1);
var motion=new[]{K.Down,K.Down|K.Right,K.Right,K.X};
int phase=-1,paid=0,locked=0,release=-1,firstGauge=-1,firstAt=-1,ticks=0;
bool sawPending=false,sawActive=false,sawRecharge=false,launchedInterrupt=false;
for(int i=0;i<2200;i++)
{
 var meter=c.Meters?.Right;
 bool active=meter?.Phase is SourceImportedMeterPhase.Dizzy or SourceImportedMeterPhase.GuardBreak;
 bool waiting=meter?.InputLocked==true;
 if(!sawActive&&!waiting&&(!cooldown||paid==0)&&phase<0&&c.Left.Action.State==0&&c.Right.Action.State==0&&c.Projectiles?.Instances.Count is null or 0)phase=0;
 if(interrupt&&active&&!launchedInterrupt&&phase<0&&c.Left.Action.State==0&&c.Projectiles?.Instances.Count is null or 0){phase=0;launchedInterrupt=true;}
 var a=phase>=0&&phase<motion.Length?motion[phase]:K.None;
 var d=guard&&c.Projectiles?.Instances.Any(x=>x.Phase==SourceImportedProjectilePhase.Active)==true?K.Right:K.None;
 if(active)d=i%2==0?K.Up|K.A:K.None;
 if(release>=0&&i==release+1)d=K.X;
 if(phase>=0)phase=phase==motion.Length-1?-1:phase+1;
 var inp=new SourceImportedRoundInput(c.Left.Action.Frame,a,d);
 var r=p.StepMeteredCombat(c,inp);
 if(strict){var copy=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),inp);if(copy.Status!=r.Status||!SourceImportedRoundCheckpoint.Capture(copy.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)))throw new Exception("meter rollback mismatch");}
 if(r.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"RED {i} {r.Reason} paid={paid} status={meter?.Phase}");return 4;}
 c=r.After;ticks++;
 var m=c.Meters!.Right;
 if(c.Continuity!.Paid.Count>paid)
 {
  paid=c.Continuity.Paid.Count;var rec=c.Continuity.Paid[^1].Receipt;
  Console.WriteLine($"PAID {paid} tick={i} life={c.Continuity.Life(1)} guard={rec.Guarded} debit={rec.MeterDamage} state={m.Phase} dizzy={m.Dizzy}/{m.DizzyMax} guard={m.Guard}/{m.GuardMax}");
  if(interrupt&&sawActive&&launchedInterrupt)
  {
   bool ok=!rec.Guarded&&!m.InputLocked&&c.Right.Action.Execution.MoveType=="H"&&(guard?m.Guard==m.GuardMax:m.Dizzy==m.DizzyMax&&m.DizzyRearm&&rec.MeterDamage?.Dizzy==0);
   Console.WriteLine($"INTERRUPT {(ok?"PASS":"FAIL")} guard={guard} tick={i} rearm={m.DizzyRearm}");return ok?0:11;
  }
  if(rec.MeterDamage==null||rec.Guarded!=guard||guard&&(rec.MeterDamage.Guard<=0||m.Dizzy!=m.DizzyMax)||!guard&&(rec.MeterDamage.Dizzy<=0||m.Guard!=m.GuardMax))return 5;
  if(paid==1){firstGauge=guard?m.Guard:m.Dizzy;firstAt=i;}
 }
 if(m.Pending){sawPending=true;}
 if(m.Phase is SourceImportedMeterPhase.Dizzy or SourceImportedMeterPhase.GuardBreak)
 {
  if(!sawActive)Console.WriteLine($"LOCK at {i} {m.Phase} remaining={m.Remaining}");
  sawActive=true;locked++;
  if(c.Right.Action.Control||c.Right.Action.Animation!=m.Animation(c.Right.Action.Execution.StateType)||c.Right.Action.Execution.MoveType!="I"||c.Right.Action.Y!=0||c.Right.Action.State is not(0 or 11))throw new Exception($"lock admitted action {c.Right.Action.State}");
 }
 if(sawActive&&m.Phase==SourceImportedMeterPhase.None&&release<0){release=i;Console.WriteLine($"RELEASE {i} locked={locked} dizzy={m.Dizzy} guard={m.Guard}");if(guard?m.Guard!=m.GuardMax:m.Dizzy!=m.DizzyMax)return 7;}
 if(release>=0&&i>release&&c.Right.Action.Execution.MoveType=="A")
 {
   bool ok=sawPending&&sawActive&&locked>=(guard?80:60)&&c.WinnerSeat==null;
   Console.WriteLine($"METER {(ok?"PASS":"FAIL")} guard={guard} ticks={ticks} paid={paid} locked={locked} resumed={c.Right.Action.State}");return ok?0:8;
 }
 if(cooldown&&paid==1&&(guard?m.Guard:m.Dizzy)>firstGauge)
 {
  sawRecharge=true;Console.WriteLine($"RECHARGE at {i} first={firstAt} gauge={firstGauge}->{(guard?m.Guard:m.Dizzy)}");
  return sawRecharge&&i-firstAt>=60?0:9;
 }
 if(c.WinnerSeat!=null){Console.WriteLine("FAIL KO before common status");return 10;}
}
Console.WriteLine($"FAIL timeout paid={paid} lock={locked} release={release}");return 6;
