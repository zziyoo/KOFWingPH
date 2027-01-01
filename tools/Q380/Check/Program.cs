using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;

static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var bank=Path.Combine(args[0],"banks");var ze=Read(Path.Combine(bank,"3"));var ru=Read(Path.Combine(bank,"2"));
foreach(bool swap in new[]{false,true}){
 var p=new SourceImportedRoundProgram(swap?ru:ze,swap?ze:ru,new(-200,200));var c=p.Begin(-112,112,1);
 K forward=swap?K.Left:K.Right,other=swap?K.Right:K.Left;
 K Motion(int t,K f)=>t switch{0=>K.Down,1=>K.Down|f,2=>f,3=>K.X,_=>K.None};
 int zeroSeat=swap?1:0;bool caught=false,launched=false;int powerBefore=0,award=0;bool retired=false,paid=false,recovered=false;int paidDamage=0;
 for(int t=0;t<260;t++){
  var z=Motion(t-24,forward);var r=Motion(t-8,other);
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?r:z,swap?z:r);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var step=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"exact rollback");
  if(step.Status!=SourceImportedRoundStatus.Advanced){
   Need(wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)),"atomic refusal");
   if(!args.Contains("--full")||!launched)throw new Exception($"swap={swap} t={t}: {step.Reason}");
   var rr=swap?c.Left.Action:c.Right.Action;
   Console.WriteLine($"BOUNDARY swap={swap} t={t} state={rr.State}:{rr.Time} move={rr.Execution.MoveType} paid={paid} retired={retired} {step.Reason}");
   break;
  }
  var next=step.After;var oldWave=c.Projectiles?.Instances.SingleOrDefault(x=>x.Seat!=zeroSeat&&x.Phase==SourceImportedProjectilePhase.Active);
  if(t==44){
   Need(oldWave!=null&&next.Projectiles!.Instances.Any(w=>w.Instance==oldWave.Instance&&w.Hits==0&&w.Phase==SourceImportedProjectilePhase.Hit),"actual incoming wave consumed by hit");
   Need(next.Continuity!.Paid.Count==0&&next.Ground==null,"helper hit is not root reception");
   var proof=next.Projectiles!.HelperCatches!.Single();
   Need(proof.Frame==input.Frame&&proof.Wave.Instance==oldWave!.Instance&&proof.Target==9001&&
        next.Pair.Helpers!.Instances.Any(h=>h.Birth==proof.Catcher&&h.PendingOverrideInstance==proof.Wave.Instance),"exact pending proof");
   bool forgedRejected=false;
   var forged=next with{Projectiles=next.Projectiles with{HelperCatches=[proof with{Wave=proof.Wave with{X=proof.Wave.X+1000}}]}};
   try{_ = p.StepMeteredCombat(forged,new SourceImportedRoundInput(next.Left.Action.Frame,K.None,K.None));}catch(ArgumentException){forgedRejected=true;}
   Need(forgedRejected,"reject forged source wave position");
   award=oldWave.Birth.Values["getpower"].AsInt;powerBefore=(swap?next.Left:next.Right).Action.Power;
   caught=true;
  }
  if(t==45){
   Need(caught,"catch preceding launch");
   var wave=next.Projectiles?.Instances.SingleOrDefault(x=>x.Seat==zeroSeat&&x.Id==9001&&x.Phase==SourceImportedProjectilePhase.Active);
   Need(wave!=null&&wave.HelperCatchInstance==1&&wave.Birth.State==9001&&wave.Birth.Time==0&&wave.Birth.ProjectileOrigin!.Frame==input.Frame,"new authored root-owned wave");
   Need(next.Pair.Helpers!.Instances.Any(h=>h.Cursor.State==9001),"actual destination state");
   Need((swap?next.Left:next.Right).Action.Power==Math.Min((swap?next.Left:next.Right).Action.PowerMax,powerBefore+award),"original attacker power paid once");
   Need(next.Continuity!.Paid.Count==0,"no root receipt on helper catch");
   var parent=(swap?next.Right:next.Left).Action;
   int v=parent.Execution.Variables["var(5)"];float fv=parent.Floats[1];
   Need(wave!.Birth.Values["damage"].AsInt==(int)MathF.Ceiling((16+v)*fv*1000/145),"authored parent damage formula");
   Need(step.ReactionVisuals?.Any(e=>e.Seat!=zeroSeat&&e.Effect.Kind=="envcolor"&&e.Effect.Values["time"].AsInt==1&&e.Effect.Values["under"].AsInt==1)==true,"real native flash receipt");
   launched=true;
   Console.WriteLine($"PASS catch/launch swap={swap} frame={next.Left.Action.Frame} wave={wave.Instance} damage={wave.Birth.Values["damage"].AsInt} award={award} x={wave.X} y={wave.Y}");
   if(!args.Contains("--full"))break;
  }
  if(launched){
   retired=!next.Pair.Helpers!.Instances.Any(h=>h.Birth.EntryState==9000);
   var payment=next.Continuity!.Paid.SingleOrDefault(x=>x.Receipt.AttackerSeat==zeroSeat&&x.Receipt.ProjectileInstance==2);
   if(payment!=null){paid=true;paidDamage=payment.Receipt.Damage;}
   var aa=swap?next.Right.Action:next.Left.Action;var dd=swap?next.Left.Action:next.Right.Action;
   if(retired&&paid&&aa.Control&&dd.Control&&aa.State==0&&dd.State==0){recovered=true;Console.WriteLine($"PASS full swap={swap} frame={next.Left.Action.Frame} damage={paidDamage}");break;}
  }
  c=next;
 }
 Need(launched,"missing correct launch");
 if(args.Contains("--full")){
  Need(retired&&paid&&paidDamage==83,"native returned wave hit and helper retired");
  Console.WriteLine($"FULL RESULT retired={retired} paid={paid} damage={paidDamage} recovered={recovered}");
 }
}
