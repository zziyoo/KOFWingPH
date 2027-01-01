using System.Security.Cryptography;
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
var program=new SourceImportedRoundProgram(banks[4],banks[0],new(-160,160));
bool strong=args.Contains("--strong"),guard=args.Contains("--guard");
int spacing=strong?50:35;
var cursor=program.Begin(-spacing,spacing,1);
var command=Enumerable.Repeat(K.None,15).Concat(new[]{K.Down,K.Down|K.Right,K.Right,K.Right|(strong?K.Y:K.X)}).ToArray();

int paidAt=-1,paused=0,newborns=0;
for(int i=0;i<260;i++)
{
 var input=new SourceImportedRoundInput(cursor.Left.Action.Frame,i<command.Length?command[i]:K.None,guard&&i>=31&&cursor.Continuity!.Paid.Count==0?K.Right:K.None);
 var step=program.StepAirCombat(cursor,input);
 var replay=program.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(cursor)),input);
 if(replay.Status!=step.Status||!SourceImportedRoundCheckpoint.Capture(replay.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))throw new Exception("rollback mismatch");
 if(step.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"RED {i} {step.Status} {step.Reason}");foreach(var z in cursor.Pair.Helpers!.Instances) Console.WriteLine($" ACTOR {z.Birth.NativeId} source={z.Birth.SourceId} state={z.Cursor.State}:{z.Cursor.Time} pause={z.PauseBudget} creator={z.Birth.CreatorState}");return 4;}
 var prior=cursor;
 cursor=step.After;
 if(prior.Pause!=null)
 {
  paused++;
  if(cursor.Left.Action.Time!=prior.Left.Action.Time||cursor.Right.Action.Time!=prior.Right.Action.Time||
     cursor.Left.Action.X!=prior.Left.Action.X||cursor.Right.Action.X!=prior.Right.Action.X||
     cursor.Left.Action.AirTime!=prior.Left.Action.AirTime||cursor.Right.Action.AirTime!=prior.Right.Action.AirTime||
     cursor.Continuity!.Paid.Count!=prior.Continuity!.Paid.Count)throw new Exception("pause advanced root or paid contact");
  int delta=cursor.Pair.Helpers!.NextInstanceId-prior.Pair.Helpers!.NextInstanceId;
  if(delta>0){newborns+=delta;Console.WriteLine($"PAUSE BIRTH tick={i} allocations={delta}");}
  foreach(var live in cursor.Pair.Helpers.Instances.Where(h=>h.Birth.InstanceId>=prior.Pair.Helpers.NextInstanceId))
   if(live.Birth.Phase!=-1||live.Birth.ParentNativeId==null||live.PauseBudget!=live.Birth.PauseMoveTime-1)throw new Exception("wrong nested pause birth");
 }
 var a=cursor.Left.Action;var b=cursor.Right.Action;
 var h=cursor.Pair.Helpers!.Instances.SingleOrDefault(h=>h.Birth.SourceId==(strong?1010:1000));
 var rec=cursor.Continuity!.Paid.LastOrDefault()?.Receipt;
 if(rec!=null)
 {
  if(cursor.Continuity.Paid.Count!=1||rec.Damage!=(guard?9:strong?107:84)||rec.Guarded!=guard||
     cursor.Continuity.Life(1)!=1200-rec.Damage||a.Power!=187||b.Power!=15||rec.Helper==null||rec.Helper.SourceId!=(strong?1010:1000)||
     a.HitCounts is not {Hits:0,Guards:0})throw new Exception("wrong independent payment");
  if(paidAt<0){paidAt=i;if(i!=(strong?39:35)||a.Execution.Variables["var(17)"]!=6||a.Execution.Variables["var(18)"]!=2)throw new Exception("wrong source payment timing/write");}
 }
 Console.WriteLine($"{i} L={a.State}:{a.Time} R={b.State}:{b.Time} H={h?.Birth.NativeId}/{h?.Cursor.State}:{h?.Cursor.Time} v17={a.Execution.Variables["var(17)"]} v18={a.Execution.Variables["var(18)"]} v31={a.Execution.Variables["var(31)"]} pause={cursor.Pause?.Remaining} power={a.Power}/{b.Power}/{h?.Cursor.Power} paid={cursor.Continuity.Paid.Count}/{rec?.Damage} life={cursor.Continuity.Life(1)}");
 if(rec!=null&&h==null&&a.State==0&&b.State==0&&cursor.Ground==null){if(paidAt<0||paused!=(guard?0:12)||(!guard&&newborns<1))throw new Exception("wrong source pause history");Console.WriteLine($"PASS neutral frames={i+1} guard={guard} strong={strong} payment={paidAt} pause={paused} nestedBirths={newborns}");return 0;}
}
return 5;
