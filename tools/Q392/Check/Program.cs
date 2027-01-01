using System.Security.Cryptography;
using System.Text.Json;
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
var bank=Path.Combine(args[0],"banks");var kr=Read(Path.Combine(bank,"0"));var ky=Read(Path.Combine(bank,"1"));

foreach(bool swap in args.Contains("--quick")?new[]{false}:new[]{false,true})foreach(K key in args.Contains("--quick")?new[]{K.X}:new[]{K.X,K.Y})foreach(float space in args.Contains("--quick")?new[]{34f}:new[]{34f,112f}){
 var p=new SourceImportedRoundProgram(swap?ky:kr,swap?kr:ky,new(-160,160));var c=p.Begin(-space,space,1);
 K f=swap?K.Left:K.Right; K back=swap?K.Left:K.Right;
 bool contact=false,paid=false,complete=false,guardFollow=false,followContact=false;int guardedFrame=0,cancelCount=0,residualFrames=0;
 for(int t=0;t<240;t++){
  K held=t switch{12=>f,13=>K.Down,14=>back==K.Left?K.Right:K.Left,15=>key,_=>K.None};
  K block=c.Left.Action.Frame>=(space==34?25:34)&&c.Left.Action.Frame<50?back:K.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?block:held,swap?held:block);
  var checkpoint=SourceImportedRoundCheckpoint.Capture(c);var step=p.StepMeteredCombat(c,input);
  var replay=args.Contains("--quick")?step:p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(checkpoint),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After))&&JsonSerializer.Serialize(step.ReactionVisuals)==JsonSerializer.Serialize(replay.ReactionVisuals),"guard rollback");
  if(step.Status!=SourceImportedRoundStatus.Advanced)Console.WriteLine(JsonSerializer.Serialize(new{step.Contacts,step.Decisions}));
  Need(step.Status==SourceImportedRoundStatus.Advanced,$"guard must advance: {swap} {key} frame={t} {step.Reason}");
  var prior=c;c=step.After;
  if(c.Ground is {Recovered:true,AttackerFreeze:>0} heldFreeze){
   residualFrames++;
   var old=swap?prior.Right.Action:prior.Left.Action;var now=swap?c.Right.Action:c.Left.Action;
   Need(now.State==old.State&&now.Time==old.Time&&heldFreeze.Reaction.ShakeTime==0,"receiver recovered independently, attacker clock still frozen");
  }
  foreach(var v in step.ReactionVisuals??[])if(v.Effect.Kind=="afterimagetime"){Need(v.SourceOwner==kr.Actions.Identity&&v.Seat==(swap?1:0)&&v.Effect.State==1032&&v.Effect.Values["time"].AsInt==0,"real source afterimage termination");cancelCount++;}
  Need(c.ThrowCapture==null&&(c.Continuity?.ThrowPayments?.Count??0)==0,"guard does not enter captured strike");
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  foreach(var dec in step.Decisions??[])if(dec.Receipt is {} r){
   Console.WriteLine($"CONTACT {swap} {key} frame={t} state={a.State}/{d.State} kind={dec.Kind} damage={r.Damage} freeze={r.AttackerFreeze}/{r.ReceiverShake}");
   if(!contact){
    Need(dec.Kind==SourceImportedContactKind.Guard&&r.Guarded&&!r.GuardKo&&r.ReceiverState==150&&r.ReceiverStateOwnerSeat==r.ReceiverSeat&&r.Damage==0&&r.ReceiverLifeAfter==1000&&r.AttackerFreeze==11&&r.ReceiverShake==3&&a.State is 1030 or 1035&&d.BorrowedStateOwner==null&&a.HitCounts is {Hits:0,UniqueHits:0,Guards:1},"actual standing guard with no transfer");
    var neutral=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(checkpoint),input with{Left=swap?K.None:input.Left,Right=swap?input.Right:K.None});
    Need(neutral.Status==SourceImportedRoundStatus.Advanced&&neutral.After.ThrowCapture is {AttackerInitialFreeze:11,ReceiverInitialFreeze:2}&&(neutral.After.Continuity?.Paid.Count??0)==0,"neutral enters source capture, guard does not");
    contact=true;guardedFrame=t;
   }else{Need(!followContact&&r.Guarded&&r.Damage==10&&r.ReceiverLifeAfter==990&&r.AttackerState==1032&&r.AttackerFreeze==11&&r.ReceiverShake==12,"authored independent guard follow-up");followContact=true;}
  }
  if(c.Continuity is {} ledger&&ledger.Paid.Count>0){
   Need(ledger.Paid.Count is 1 or 2&&ledger.Paid[0].Receipt is {Guarded:true,Damage:0}&&ledger.Life(swap?0:1)==(ledger.Paid.Count==1?1000:990)&&(ledger.Paid.Count==1||ledger.Paid[1].Receipt is {Guarded:true,Damage:10,AttackerState:1032}),"one initial guard and one real follow-up chip payment at most");
   if(!paid){Need(a.HitCounts is {Hits:0,UniqueHits:0,Guards:1},"native numhits=1 increments guardCount once");Console.WriteLine($"PAID {swap} {key} frame={t} life={ledger.Life(swap?0:1)} counts={a.HitCounts}");paid=true;}
  }
  guardFollow|=a.State==1032;
  if(contact&&paid&&a.State==0&&d.State==0&&a.Control&&d.Control){
   Need(a.HitCounts is {Hits:0,UniqueHits:0},"guard cannot increase hit count");
   complete=true;Console.WriteLine($"COMPLETE {swap} {key} {space} frame={t} contact={guardedFrame} residual={residualFrames} paid={c.Continuity!.Paid.Count} life={c.Continuity.Life(swap?0:1)}");break;
  }
 }
 Need(contact&&paid&&complete&&guardFollow&&followContact&&c.Continuity!.Paid.Count==2&&cancelCount==1&&residualFrames==7,"guard chip and full standing recovery");
}
