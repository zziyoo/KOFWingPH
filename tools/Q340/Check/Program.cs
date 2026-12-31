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
bool strong=args.Contains("--strong"),guard=args.Contains("--guard"),capture=args.Contains("--capture-only");
int spacing=strong?50:35;
var cursor=program.Begin(-spacing,spacing,1);
var command=Enumerable.Repeat(K.None,15).Concat(new[]{K.Down,K.Down|K.Right,K.Right,K.Right|(strong?K.Y:K.X)}).ToArray();
for(int i=0;i<80;i++)
{
 var input=new SourceImportedRoundInput(cursor.Left.Action.Frame,i<command.Length?command[i]:K.None,guard&&i>=31?K.Right:K.None);
 var step=program.StepAirCombat(cursor,input);
 var replay=program.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(cursor)),input);
 if(replay.Status!=step.Status||!SourceImportedRoundCheckpoint.Capture(replay.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))throw new Exception("rollback mismatch");
 if(step.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"RED {i} {step.Status} {step.Reason}");return 4;}
 cursor=step.After;
 if(capture&&cursor.Ground is {} pending&&!pending.Paid)
 {
  var h=cursor.Pair.Helpers!.Instances.Single(h=>h.Birth.SourceId==(strong?1010:1000));
  var r=pending.Receipt;
  if(r.Helper!=h.Birth||r.ProjectileInstance!=null||r.Guarded!=guard||r.Damage!=(guard?9:strong?107:84)||r.ReceiverLifeAfter!=1200-r.Damage||
     h.Contact!=(guard?new SourceActionContact(0,1,0):new SourceActionContact(1,0,0))||h.TargetNativeId!=cursor.Right.NativeActorId||h.TargetHitId!=r.HitDefId||
     h.Cursor.HitCounts!=(guard?new SourceActionHitCounts(0,0,1):new SourceActionHitCounts(1,1,0))||cursor.Left.Action.HitCounts is not {Hits:0,Guards:0}||
     cursor.Continuity!.Paid.Count!=0||cursor.Continuity.LeftContact!=default||r.AttackerFreeze!=0)
   throw new Exception($"wrong independent capture: {r}");
  Console.WriteLine($"CAPTURE PASS tick={i} guard={guard} damage={r.Damage} lifeProposal={r.ReceiverLifeAfter} owner={h.Birth.NativeId} powerProposal={r.AttackerPowerAfter}/{r.ReceiverPowerAfter}");
  // This bank contains unresolved Target redirects; do not treat a captured
  // proposal as paid or suppress its next source-controller barrier.
  var next=program.StepAirCombat(cursor,new(cursor.Left.Action.Frame,K.None,guard?K.Right:K.None));
  if(next.Status!=SourceImportedRoundStatus.SourceRefused||!next.Reason!.Contains("unresolved positive redirect")||
     !SourceImportedRoundCheckpoint.Capture(next.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(cursor)))throw new Exception($"unexpected continuation {next.Status} {next.Reason}");
  Console.WriteLine($"EXPLICIT PAYMENT BOUNDARY {next.Reason}");
  return 0;
 }
 if(cursor.Ground is {} g&&g.Paid)
 {
  var h=cursor.Pair.Helpers!.Instances.SingleOrDefault(h=>h.Birth.SourceId==(strong?1010:1000));
  if(g.Receipt.Damage!=(strong?107:84)||g.Receipt.ReceiverLifeAfter!=(strong?1093:1116)||cursor.Continuity!.Paid.Count!=1||cursor.Left.Action.Power!=187||cursor.Right.Action.Power!=15||h==null||cursor.Left.Action.HitCounts is not {Hits:0})throw new Exception("wrong actual independent payment");
  Console.WriteLine($"PAYMENT PASS tick={i} damage={g.Receipt.Damage} life={g.Receipt.ReceiverLifeAfter} rootpower={cursor.Left.Action.Power} targetpower={cursor.Right.Action.Power} actor={h.Birth.NativeId}");
  return 0;
 }
}
return 5;
