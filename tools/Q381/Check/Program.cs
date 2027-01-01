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
var bank=Path.Combine(args[0],"banks");var ze=Read(Path.Combine(bank,"3"));var te=Read(Path.Combine(bank,"4"));
foreach(bool swap in new[]{false,true})foreach(K attack in new[]{K.X,K.Y}){
 float space=34f; var p=new SourceImportedRoundProgram(swap?te:ze,swap?ze:te,new(-160,160));var c=p.Begin(-space,space,1);
 K f=swap?K.Left:K.Right;bool recovered=false;int observed=0;int state=0;bool airborne=false,borrowed=false;int transfers=0,launches=0; var states=new List<int>();
 for(int t=0;t<300;t++){
  K held=t switch{12=>K.Down,13=>K.Down|f,14=>f,15=>attack,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var r=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(r.Status==replay.Status&&r.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"exact rollback");
  if(r.Status!=SourceImportedRoundStatus.Advanced){
   Need(wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)),"atomic refusal");
   var victim=swap?c.Left.Action:c.Right.Action;
   Console.WriteLine($"REFUSED {swap}/{attack}/{t}: {r.Reason}; victim={victim.State} {victim.Execution.StateType}/{victim.Execution.MoveType} Y={victim.Y} VX={victim.VelocityX} VY={victim.VelocityY}; paid={c.Continuity!.Paid.Count}; ground={System.Text.Json.JsonSerializer.Serialize(c.Ground)}");
   throw new Exception("Actual close QCF must recover");
  }
  var prior=swap?c.Left.Action:c.Right.Action; var ground=c.Ground; int paidBefore=c.Continuity?.Paid.Count??0;
  c=r.After;
  var a=swap?c.Right.Action:c.Left.Action; var b=swap?c.Left.Action:c.Right.Action; state=a.State; borrowed|=b.BorrowedStateOwner==a.Identity; airborne|=b.Y<0;
  if(states.Count==0||states[^1]!=b.State)states.Add(b.State);
  if(b.BorrowedStateOwner!=null){
   Need(b.BorrowedStateOwner==a.Identity&&b.Execution.MoveType=="H"&&b.Execution.StateType=="A"&&b.Physics=="N"&&!b.Control&&b.State==1005,"exact foreign owner and A/H/N state");
   if(prior.BorrowedStateOwner==null){
    Need(prior.State==5000&&prior.Execution.StateType=="S"&&prior.ReactionEntryPending&&prior.Y==0&&b.Animation==1005&&b.BorrowedAnimation?.Owner==a.Identity&&b.Time==1&&b.Y==0&&b.VelocityX==0&&b.VelocityY==0,"authored deferred header and borrowed ChangeAnim2; no fabricated lift");
    Need(ground is {Paid:false,Receipt:{Fall:true}}&&ground.Receipt.HitDefId==(attack==K.X?1005:1106)&&c.Continuity!.Paid.Count==paidBefore+1,"actual final hit paid once at entry");
    transfers++;
   }
   if(prior.Y==0&&b.Y<0){Need(b.VelocityY==-15.5f&&b.Y==-15.5f,"authored AnimElem 2 negative launch and gravity");launches++;}
  }

  foreach(var h in c.Pair.Helpers!.Instances.Where(h=>h.Cursor.State==9000)){
   Need(h.HitOverride is {Time:2} o&&o.Source.Values["stateno"].AsInt==9001&&o.Source.Values["attr"].Text=="SCA,AP"&&h.HitBy?.Count==1,"real source register");
   observed++;
  }
  if(t>20&&a.Control&&a.State==0&&b.Control&&b.State==0&&b.Y==0&&!c.Pair.Helpers!.Instances.Any(h=>h.Birth.EntryState==9000)){recovered=true;break;}
 }
 Need((attack==K.X?observed>0:observed==0)&&recovered&&airborne&&borrowed&&transfers==1&&launches==1&&states.Contains(5100)&&states.Contains(5110)&&states.Contains(5120)&&c.Continuity!.Paid.Count==(attack==K.X?6:7),$"actual recovery {swap}/{attack}: {state} {observed} recovered={recovered} paid={c.Continuity!.Paid.Count} borrowed={borrowed} airborne={airborne}");
 Console.WriteLine($"PASS {swap}/{attack} frames={c.Left.Action.Frame} override={observed} recovered={recovered} payments={c.Continuity!.Paid.Count} totalDamage={c.Continuity.Paid.Sum(p=>p.Receipt.Damage)} states={string.Join(",",states)}");
}
