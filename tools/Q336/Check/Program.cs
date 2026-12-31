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
bool wave=args.Contains("--wave"),strict=args.Contains("--strict");
int lead=args.Length>1&&int.TryParse(args[1],out int v)?v:wave?20:0;
int distance=args.Length>2&&int.TryParse(args[2],out int d)?d:wave?90:30;
if(args.Contains("--scan"))
{
 foreach(int spacing in new[]{90,75,110})
 foreach(int offset in Enumerable.Range(2,10).Select(i=>i*2))
 {
  int result=Probe(true,offset,spacing,false,true);
  if(result==0)return 0;
 }
 return 6;
}
return Probe(wave,lead,distance,strict,false);

int Probe(bool wave,int lead,int distance,bool strict,bool quiet)
{
var p=new SourceImportedRoundProgram(wave?banks[2]:banks[1],wave?banks[1]:banks[2],new(-160,160));
var c=p.Begin(-distance,distance,1);
var qcf=new[]{K.Down,K.Down|K.Right,K.Right,K.X};
var qcb=new[]{K.Down,K.Down|K.Left,K.Left,K.X};
K Input(K[] a,int i)=>i>=0&&i<a.Length?a[i]:K.None;
bool cancelled=false,reversed=false;
for(int i=0;i<160;i++)
{
 var inp=new SourceImportedRoundInput(c.Left.Action.Frame,Input(qcf,i),wave?Input(qcb,i-lead):i==lead?K.X:K.None);
 var r=p.StepAirCombat(c,inp);
 if(strict){var copy=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),inp);if(copy.Status!=r.Status||!SourceImportedRoundCheckpoint.Capture(copy.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)))throw new Exception("rollback mismatch");}
 if(r.Status!=SourceImportedRoundStatus.Advanced){
   bool boundary=args.Contains("--counter-boundary")&&!wave&&reversed&&c.Continuity?.Reversals?.Count==1&&c.Continuity.Paid.Count==1&&
    r.Reason?.Contains("negative/-2:223: reached unsupported controller: explod")==true&&
    SourceImportedRoundCheckpoint.Capture(c).SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After));
   Console.WriteLine($"{(boundary?"COUNTER BOUNDARY PASS":"RED")} {i} {r.Reason} state={c.Left.Action.State}/{c.Right.Action.State} paid={c.Continuity?.Paid.Count}");return boundary?0:4;
 }
 if(c.Continuity?.Reversals?.LastOrDefault() is {} previous)
 {
  int elapsed=c.Left.Action.Frame-previous.Frame-1;
  int lf=previous.CounterSeat==0?previous.CounterFreeze:previous.TargetFreeze;
  int rf=previous.CounterSeat==1?previous.CounterFreeze:previous.TargetFreeze;
  if(lf>elapsed&&r.After.Left.Action.Time!=c.Left.Action.Time)throw new Exception("left reversal pause advanced");
  if(rf>elapsed&&r.After.Right.Action.Time!=c.Right.Action.Time)throw new Exception("right reversal pause advanced");
 }
 c=r.After;
 if(c.Projectiles?.Left.Kind==SourceProjectileContactKind.Cancelled){cancelled=true;}
 if(c.Continuity?.RightContact.Reversed>0){reversed=true;}
 if(!quiet&&(i%5==0||cancelled||reversed))Console.WriteLine($"{i} {c.Left.Action.State}/{c.Right.Action.State} x={c.Left.Action.X:R}/{c.Right.Action.X:R} contact={c.Continuity?.LeftContact}/{c.Continuity?.RightContact} projectile={c.Projectiles?.Left.Kind} paid={c.Continuity?.Paid.Count}");
 if(i>20&&c.Left.Action.State==0&&c.Right.Action.State==0&&c.Projectiles?.Instances.Count is null or 0)break;
}
bool idle=c.Left.Action.State==0&&c.Right.Action.State==0;
bool ok=wave?cancelled&&c.Projectiles?.RootCancels?.Count==1&&c.Continuity?.Paid.Count==0&&idle&&c.Projectiles.Instances.Count==0:
 reversed&&c.Continuity?.Reversals?.Count==1&&idle;
Console.WriteLine($"{(ok?"PASS":"FAIL")} wave={wave} lead={lead} spacing={distance} reversed={reversed} cancelled={cancelled}");return ok?0:5;

}
