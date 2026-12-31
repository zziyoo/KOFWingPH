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
bool mirror=args.Contains("--mirror"),clash=args.Contains("--clash"),guard=args.Contains("--guard"),heavy=args.Contains("--heavy");
var p=new SourceImportedRoundProgram(mirror?banks[0]:banks[2],mirror||clash?banks[2]:banks[0],new(-160,160));
int spacing=args.Contains("--far")?130:90;var c=p.Begin(-spacing,spacing,1);
var motion=new[]{K.Down,K.Down|K.Right,K.Right,heavy?K.Y:K.X};
K Flip(K k)=>(k&~(K.Left|K.Right))|((k&K.Left)!=0?K.Right:0)|((k&K.Right)!=0?K.Left:0);
bool seen=false,born=false,cancelled=false;int ticks=0;float? lastX=null;int? lastId=null;int activeMoves=0;var owner=mirror?1:0;
for(int i=0;i<180;i++){
 var a=i<motion.Length?motion[i]:K.None;var d=clash?Flip(a):guard&&i>=24&&i<100?K.Right:K.None;
 var input=new SourceImportedRoundInput(c.Left.Action.Frame,mirror?Flip(d):a,mirror?Flip(a):d);
 var r=p.StepAirCombat(c,input);
 var copy=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
 if(r.Status!=copy.Status||!SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(copy.After)))throw new Exception("rollback mismatch");
 if(r.Status!=SourceImportedRoundStatus.Advanced){Console.WriteLine($"RED tick={i} {r.Status} {r.Reason} left={c.Left.Action.State}:{c.Left.Action.Time} right={c.Right.Action.State}:{c.Right.Action.Time}");return 4;}
 c=r.After;ticks++;var actor=mirror?c.Right.Action:c.Left.Action;
 seen|=actor.State==(heavy?1150:1100);
 var ps=c.Projectiles;
 if(ps!=null){
   var wave=ps.Instances.FirstOrDefault(x=>x.Seat==owner&&x.Phase==SourceImportedProjectilePhase.Active);
   if(wave!=null){
     born=true;
     if(lastId==wave.Instance&&lastX is float prev&&wave.X-prev==wave.Facing*(heavy?7:4))activeMoves++;
     lastX=wave.X;lastId=wave.Instance;
   }
   cancelled|=ps.Left.Kind==SourceProjectileContactKind.Cancelled&&ps.Right.Kind==SourceProjectileContactKind.Cancelled;
 }
 if(r.Decisions?.Count>0&&c.Continuity!.Contact(owner)!=default)throw new Exception("Projectile changed root MoveContact.");
 if(r.Decisions?.Count>0)Console.WriteLine($"CONTACT {i} {r.Decisions[0].Kind} {r.Decisions[0].Receipt?.Damage} proj={r.Decisions[0].Receipt?.ProjectileInstance}");
 if(i>80&&born&&c.Projectiles?.Instances.Count==0&&c.Left.Action.State==0&&c.Right.Action.State==0)break;
 if(i%5==0)Console.WriteLine($"tick={i} state={actor.State} life={c.Continuity?.Life(mirror?0:1)}");
}
var paid=c.Continuity?.Paid??[];
Console.WriteLine($"ticks={ticks} selected={seen} spawned={born} motion={activeMoves} paid={paid.Count} cancelled={cancelled} live={c.Projectiles?.Instances.Count} left={c.Left.Action.State} right={c.Right.Action.State}");
bool pass=seen&&born&&activeMoves>0&&c.Projectiles?.Instances.Count==0&&c.Left.Action.State==0&&c.Right.Action.State==0&&
 (clash?cancelled&&paid.Count==0:paid.Count==1&&paid[0].Receipt.ProjectileInstance!=null&&paid[0].Receipt.Guarded==guard&&paid[0].Receipt.Damage==(guard?10:108)&&(owner==0?c.Projectiles?.Left.Kind:c.Projectiles?.Right.Kind)==(guard?SourceProjectileContactKind.Guarded:SourceProjectileContactKind.Hit));
return pass?0:5;
