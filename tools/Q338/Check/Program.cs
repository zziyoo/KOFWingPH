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
bool cancelled=false,reversed=false; int effects=0,commonRequests=0,ticks=0;
for(int i=0;i<300;i++)
{
 var inp=new SourceImportedRoundInput(c.Left.Action.Frame,Input(qcf,i),wave?Input(qcb,i-lead):i==lead?K.X:K.None);
 var r=p.StepAirCombat(c,inp);
 if(strict){var copy=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),inp);if(copy.Status!=r.Status||!SourceImportedRoundCheckpoint.Capture(copy.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)))throw new Exception("rollback mismatch");}
 if(r.Status!=SourceImportedRoundStatus.Advanced){
   Console.WriteLine($"RED {i} {r.Reason} state={c.Left.Action.State}/{c.Right.Action.State} paid={c.Continuity?.Paid.Count}");return 4;
 }
 if(c.Continuity?.Reversals?.LastOrDefault() is {} previous)
 {
  int elapsed=c.Left.Action.Frame-previous.Frame-1;
  int lf=previous.CounterSeat==0?previous.CounterFreeze:previous.TargetFreeze;
  int rf=previous.CounterSeat==1?previous.CounterFreeze:previous.TargetFreeze;
  if(lf>elapsed&&r.After.Left.Action.Time!=c.Left.Action.Time)throw new Exception("left reversal pause advanced");
  if(rf>elapsed&&r.After.Right.Action.Time!=c.Right.Action.Time)throw new Exception("right reversal pause advanced");
 }
 foreach(var e in r.After.Pair.Explods.Instances.Where(e=>e.CreatedFrame==inp.Frame&&e.RootVisual is {PeerAnchor:true,SourceLine:223}))
 {
  var visual=e.RootVisual!;
  if(e.SourceId!=0||e.BindTarget!=2||e.Owner.Seat!=0||e.Animation!=4135||e.SuperMoveTime!=-1||e.BindTime!=0||visual.SourceLine!=223||visual.SpritePriority!=9||!visual.OwnPalette)
   throw new Exception($"wrong original P2 Explod operands: {e.Animation} line {visual.SourceLine} id {e.SourceId} time {e.BindTime} super {e.SuperMoveTime} priority {visual.SpritePriority}");
  var expectedX=r.After.Right.Action.X+visual.X*(e.AnchorFacing==NewKOF.BattleCore.State.Facing.Right?1:-1);
  var expectedY=-r.After.Right.Action.Y-visual.Y;
  float actualX=e.FloatAnchor?.WorldX(0,e.AnchorFacing)??(float)e.X.ToDouble(),actualY=e.FloatAnchor?.WorldY(0)??(float)e.Y.ToDouble();
  if(expectedX!=actualX||expectedY!=actualY)throw new Exception($"wrong P2 anchor {actualX:R},{actualY:R} vs {expectedX:R},{expectedY:R} offset {visual.X:R},{visual.Y:R} facing {e.AnchorFacing} root {r.After.Right.Action.X:R},{r.After.Right.Action.Y:R}");
  var rng=new NewKOF.BattleCore.State.SourceRandomFrame(c.Pair.Random!.Value);
  int n=checked((int)(r.After.Pair.Random!.Value.Draws-c.Pair.Random.Value.Draws));
  var draws=Enumerable.Range(0,n).Select(_=>rng.NextFloat(-50,50)).ToArray();
  if(!Enumerable.Range(0,n-1).Any(k=>draws[k]==visual.X&&-50+draws[k+1]==visual.Y))throw new Exception("missing native two consecutive random draws");
  Console.WriteLine($"P2 EXPLOD {i} x={visual.X:R} y={visual.Y:R} draws={n} owner={e.Owner.Seat} target={e.BindTarget}");
  effects++;
 }
 foreach(var prior in c.Pair.Explods.Instances.Where(e=>e.RootVisual?.PeerAnchor==true&&e.BindTime==0))
  if(r.After.Pair.Explods.Instances.FirstOrDefault(e=>e.InstanceId==prior.InstanceId) is {} later&&
      (later.X!=prior.X||later.Y!=prior.Y||later.FloatAnchor!=prior.FloatAnchor))
   throw new Exception("expired P2 bind moved an existing visual");
 foreach(var fx in (r.After.Pair.Explods.ExternalFightFx??[]).Where(e=>e.Frame==inp.Frame))
 {
  var receiver=fx.Seat==0?r.After.Left.Action:r.After.Right.Action;
  var priorActor=fx.Seat==0?c.Left.Action:c.Right.Action;
  int speed=receiver.Execution.Variables["sysvar(1)"];
  if(fx.State==5100&&speed!=priorActor.Execution.Variables["sysvar(1)"])throw new Exception("stored first landing speed changed");
  if(fx.Seat!=1||(fx.State,fx.Line) is not ((5100,2068) or (5110,2198))||fx.Animation!=60+(speed>5?1:0)+(speed>14?1:0)||fx.Under!=(speed<=14)||
     fx.X!=receiver.X||fx.Y!=receiver.Y||fx.ActionOwner!=receiver.Identity)
   throw new Exception($"wrong external fightfx receipt {fx}, speed {speed}");
  var effect=new NewKOF.BattleCore.State.SourceExplodOwner(fx.Seat,fx.Seat);
  if(r.After.Pair.Explods.ObservedCount(effect,0)!=null||r.After.Pair.Explods.ObservedCount(effect,-1)!=null||
     r.After.Pair.Explods.ObservedCount(effect,4500)==null)throw new Exception("unknown fightfx inventory leaked known count");
  bool refused=false;
  try{r.After.Pair.Explods.Count(effect,0);}catch(InvalidOperationException){refused=true;}
  if(!refused)throw new Exception("unknown external count admitted");
  if(r.ReactionVisuals?.Any(e=>e.Seat==fx.Seat&&e.Effect.Kind=="gamemakeanim"&&e.Effect.Line==fx.Line)!=true)
   throw new Exception("missing ordered presentation receipt");
  Console.WriteLine($"COMMON FFX {i} animation={fx.Animation} under={fx.Under} speed={speed} unresolved=true");
  commonRequests++;
 }
 c=r.After;ticks++;

 if(c.Projectiles?.Left.Kind==SourceProjectileContactKind.Cancelled){cancelled=true;}
 if(c.Continuity?.RightContact.Reversed>0){reversed=true;}
 if(!quiet&&(i%5==0||cancelled||reversed))Console.WriteLine($"{i} {c.Left.Action.State}/{c.Right.Action.State} x={c.Left.Action.X:R}/{c.Right.Action.X:R} contact={c.Continuity?.LeftContact}/{c.Continuity?.RightContact} projectile={c.Projectiles?.Left.Kind} paid={c.Continuity?.Paid.Count}");
 if(i>20&&c.Left.Action.State==0&&c.Right.Action.State==0&&c.Projectiles?.Instances.Count is null or 0)break;
}
bool idle=c.Left.Action.State==0&&c.Right.Action.State==0;
bool ok=wave?cancelled&&c.Projectiles?.RootCancels?.Count==1&&c.Continuity?.Paid.Count==0&&idle&&c.Projectiles.Instances.Count==0:
 reversed&&c.Continuity?.Reversals?.Count==1&&c.Continuity?.Paid.Count==1&&effects>0&&commonRequests>0&&idle&&c.Left.Action.Control&&c.Right.Action.Control;
Console.WriteLine($"{(ok?"PASS":"FAIL")} wave={wave} lead={lead} spacing={distance} reversed={reversed} cancelled={cancelled} ticks={ticks} external={commonRequests}");return ok?0:5;

}
