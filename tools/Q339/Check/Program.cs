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
int spacing=args.Contains("--spacing")?int.Parse(args[Array.IndexOf(args,"--spacing")+1]):35;
var cursor=program.Begin(-spacing,spacing,1);
K punch=args.Contains("--strong")?K.Y:K.X;
var command=Enumerable.Repeat(K.None,args.Contains("--warm")?15:0).Concat(new[]{K.Down,K.Down|K.Right,K.Right,K.Right|punch}).ToArray();
bool strict=args.Contains("--strict");bool born=false,armed=false;int ownerId=0,spawnFrame=0;
for(int i=0;i<150;i++)
{
 var input=new SourceImportedRoundInput(cursor.Left.Action.Frame,i<command.Length?command[i]:K.None,K.None);
 var step=program.StepAirCombat(cursor,input);
 if(strict){var replay=program.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(cursor)),input);if(replay.Status!=step.Status||System.Text.Json.JsonSerializer.Serialize(replay.Contacts)!=System.Text.Json.JsonSerializer.Serialize(step.Contacts)||!SourceImportedRoundCheckpoint.Capture(replay.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))throw new Exception("rollback mismatch");}
 if(step.Status!=SourceImportedRoundStatus.Advanced)
 {
  var candidate=step.Contacts.FirstOrDefault(c=>c.Helper!=null);
  bool ok=born&&(!args.Contains("--require-armed")||armed)&&step.Status==SourceImportedRoundStatus.ContactPending&&step.Reason=="Unlinked independent helper-hit settlement."&&
      candidate?.Helper is {} h&&h.NativeId==ownerId&&h.CreatedFrame==spawnFrame&&candidate.Activation.Kind=="hitdef"&&
      candidate.AttackerState==1020&&candidate.Activation.Values["attr"].Text=="S,SP"&&candidate.Activation.Values["damage"].AsInt>0&&cursor.Continuity?.Paid.Count==0&&
      SourceImportedRoundCheckpoint.Capture(cursor).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After));
  Console.WriteLine($"{(ok?"HELPER CONTACT BOUNDARY PASS":"RED")} {i} root={cursor.Left.Action.State}:{cursor.Left.Action.Time} {step.Reason} candidate={candidate?.Activation.Line} owner={candidate?.Helper?.NativeId} damage={candidate?.Activation.Values["damage"].AsInt} gain={candidate?.Activation.Values["getpower"].AsInt} give={candidate?.Activation.Values["givepower"].AsInt} pause={candidate?.Activation.Values["hitpauseattacker"].AsInt} shake={candidate?.Activation.Values["hitpausedefender"].AsInt}");
  return ok?0:4;
 }
 cursor=step.After;
 var helper=cursor.Pair.Helpers!.Instances.SingleOrDefault(h=>h.Birth.SourceId==(args.Contains("--strong")?1010:1000));
 if(helper is {} active)
 {
   if(!born)
   {
     int expected=args.Contains("--strong")?1010:1000;
     if(active.Birth.Phase!=0||active.Birth.CreatorState!=expected||active.Birth.EntryState!=1020||active.Birth.CreatedFrame!=input.Frame||
        active.Birth.Name!="Proj"||active.Birth.NativeId==active.Birth.RootNativeId||active.Cursor.Execution.Variables["var(1)"]!=(expected==1000?1:2)||
        active.Cursor.VelocityX!=(expected==1000?2.5f:5f)||active.Cursor.State!=1020)
       throw new Exception("wrong actual positive helper birth");
     born=true;ownerId=active.Birth.NativeId;spawnFrame=active.Birth.CreatedFrame;
     Console.WriteLine($"HELPER BIRTH {i} {active.Birth} xvel={active.Cursor.VelocityX}");
   }
   if(active.Cursor.ActiveHit is {} hit&&active.Cursor.Execution.MoveType=="A")
   {
     if(hit.Values["attr"].Text!="S,SP"||active.Cursor.CurrentHit==null||cursor.Left.Action.ActiveHit!=null)
       throw new Exception("helper activation aliased to root");
     if(!armed)Console.WriteLine($"HELPER ARMED {i} line={hit.Line} damage={hit.Values["damage"].AsInt}");
     armed=true;
   }
 }
 if(args.Contains("--whiff")&&born&&armed&&helper==null&&cursor.Left.Action.State==0&&cursor.Right.Action.State==0&&cursor.Continuity?.Paid.Count==0)
 { Console.WriteLine($"HELPER WHIFF PASS {i} born={spawnFrame} owner={ownerId}");return 0; }
 Console.WriteLine($"{i} root={cursor.Left.Action.State}:{cursor.Left.Action.Time} helpers={string.Join(",",cursor.Pair.Helpers!.Instances.Select(h=>$"{h.Birth.SourceId}/{h.Cursor.State}:{h.Cursor.Time}"))}");
}
return 5;
