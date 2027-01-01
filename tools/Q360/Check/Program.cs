using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var root=Path.Combine(args[0],args.Length>1?args[1]:"release-banks");
var kyo=Read(Path.Combine(root,"1"));var defender=Read(Path.Combine(args[0],"banks","0"));
int ticks=0;
Need(SourceUnifiedRootPairProgram.ComputeThrowDamage(-5,2,20,true)==3&&
 SourceUnifiedRootPairProgram.ComputeThrowDamage(-5,2,2,false)==1&&
 SourceUnifiedRootPairProgram.ComputeThrowDamage(-5,2,1,false)==0&&
 SourceUnifiedRootPairProgram.ComputeThrowDamage(-1,100,20,true)==1,"native TargetLifeAdd rounding/cap");
foreach(bool swap in new[]{false,true}){
 var p=new SourceImportedRoundProgram(swap?defender:kyo,swap?kyo:defender,new(-160,160));
 var c=p.Begin(-24,24,1);
 var visited=new HashSet<int>();
 bool captured=false;
 for(int i=0;i<240;i++){
  K k=i==1?(swap?K.Left:K.Right)|K.B:K.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:k,swap?k:K.None);
  var r=p.StepAirCombat(c,input);
  var q=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(r.Status==q.Status&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(q.After)),"rollback mismatch");
  ticks++;
  Need(r.Status==SourceImportedRoundStatus.Advanced,$"Kyo throw frame {i}: {r.Status} {r.Reason}");
  c=r.After;var a=swap?c.Right.Action:c.Left.Action;var b=swap?c.Left.Action:c.Right.Action;
  visited.Add(b.State);captured|=c.ThrowCapture!=null;
  if(i>=2&&i<=47){
   var (x,y)=i switch{<17=>(40,0),<22=>(5,-95),<27=>(-20,-95),<45=>(50,0),_=>(60,0)};
   Need(c.ThrowCapture?.Timeline?.LastBind is {} bind&&bind.Values["x"].AsFloat==x&&bind.Values["y"].AsFloat==y&&
    (b.X-a.X)*a.Facing==x&&b.Y-a.Y==y,"actual Kyo bind geometry");
  }
  if(i==31||i==52){
   var receipt=c.Continuity!.ThrowPayments!.Last();
   Need(receipt.Frame==input.Frame&&receipt.Effect.State==830&&receipt.Effect.Time==i-2&&receipt.Effect.Values["value"].AsInt==-50,"source payment clock");
   var shake=r.ReactionVisuals?.SingleOrDefault(v=>v.Effect.Kind=="envshake");
   Need(shake!=null&&shake.Seat==(swap?1:0)&&shake.Effect.Values["time"].AsInt==(i==31?15:20)&&shake.Effect.Values["ampl"].AsInt==(i==31?5:6)&&shake.Effect.Values["freq"].AsInt==80,"source shake cue");
   if(i==52){
    var fx=c.Pair.Explods.ExternalFightFx?.SingleOrDefault(x=>x.AuthoredExplod!=null);
    Need(fx?.Animation==3&&fx.AuthoredExplod!.Values["x"].AsFloat==40&&fx.AuthoredExplod.Values["y"].AsFloat==-10&&fx.AuthoredExplod.Values["sprpriority"].AsInt==5&&fx.AuthoredExplod.Values["ownpal"].AsInt==1,"shared F3 request lost");
   }
  }
  if(i==66)Need(b.State==845&&b.VelocityX==4&&b.VelocityY==-5&&b.BorrowedStateOwner==a.Identity,"source launch not applied");
  if(i<3||i is 31 or 52 or 66||captured&&c.ThrowCapture==null)Console.WriteLine($"swap={swap} i={i} a={a.State} t={a.Time} face={a.Facing} x={a.X} b={b.State} t={b.Time} x={b.X},y={b.Y},vx={b.VelocityX},vy={b.VelocityY} payments={c.Continuity?.ThrowPayments?.Count??0}");
  if(captured&&c.ThrowCapture==null)break;
 }
 var victim=swap?c.Left.Action:c.Right.Action;
 Need(captured&&visited.IsSupersetOf(new[]{840,845,5100,5110,5120,0})&&c.ThrowCapture==null&&victim.State==0&&victim.Control&&victim.BorrowedStateOwner==null&&victim.BorrowedAnimation==null,"Kyo throw did not recover");
 var payments=c.Continuity!.ThrowPayments??throw new Exception("no throw payment");
 Need(payments.Count==2&&payments[0].Damage==50&&payments[1].Damage==50&&payments[0].Effect.Values["kill"].AsInt==0&&payments[1].Effect.Values["kill"].AsInt==1&&c.Continuity.Life(swap?0:1)==1100&&c.Continuity.Paid.Count==0,"incorrect double payment");
 var fresh=new SourceImportedRoundProgram(swap?defender:kyo,swap?kyo:defender,new(-160,160));
 var restored=SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c));
 var inputNext=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 var n=p.StepAirCombat(c,inputNext);var qn=fresh.StepAirCombat(restored,inputNext);
 Need(n.Status==SourceImportedRoundStatus.Advanced&&qn.Status==n.Status&&SourceImportedRoundCheckpoint.Capture(n.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(qn.After))&&qn.After.Continuity!.Life(swap?0:1)==1100,"completed Kyo fresh rollback mismatch");
 var forged=c with{Continuity=c.Continuity with{ThrowPayments=[payments[0] with{LifeAfter=1151},payments[1] with{LifeBefore=1151}]}};
 bool rejected=false;try{fresh.StepAirCombat(forged,inputNext);}catch(ArgumentException){rejected=true;}
 Need(rejected,"forged first payment accepted");
 Console.WriteLine($"PASS swap={swap} ticks={ticks} life={c.Continuity.Life(swap?0:1)}");
}
