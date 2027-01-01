using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var banks=Enumerable.Range(0,5).Select(i=>Read(Path.Combine(args[0],"banks",i.ToString()))).ToArray();
var r=banks[2].Actions;
Need(new[]{1200,1250,1210,1211,1212,1213,1215,1220,1221,1222}.All(r.States.Contains),"carry graph bodies");
Need(new[]{1220,1221,1222}.All(r.BorrowedReactionCandidates.Contains),"captured states authenticated");
Need(SourceActionBank.FrontEdgeBodyDistance(new(-160,160),120,1,15)==25&&
    SourceActionBank.FrontEdgeBodyDistance(new(-160,160),-120,-1,15)==25&&
    SourceActionBank.FrontEdgeBodyDistance(new(-160,160),144.5f,1,15)==0&&
    SourceActionBank.FrontEdgeBodyDistance(new(-160,160),-144.5f,-1,15)==0,"native directional edge truncation");
Console.WriteLine("PASS five banks parse; original delayed capture graph and all three borrowed receiver states");
foreach(var state in new[]{1200,1250})
{
 var plan=r.DelayedCarryPlan(state,1200);
 Need(plan!=null&&plan.ReceiverEntry==1220&&plan.Carry==(state==1200?1210:1212)&&
      plan.Finish==(state==1200?1211:1213)&&plan.Hold==1221&&plan.Release==1222&&plan.Recover==1215,"exact native carry plan");
 Need(r.DelayedCarryPlan(state,1201)==null,"reject mismatched native hit ID");
}
Need(r.DelayedCarryPlan(1400,1402)==null,"ordinary borrowed launch must not become capture");
int cases=0,frames=0,hits=0,whiffs=0;
foreach(bool swap in new[]{false,true})
foreach(var button in new[]{SourceCommandKeys.X,SourceCommandKeys.Y})
foreach(float space in new[]{34f,112f})
{
 var round=new SourceImportedRoundProgram(swap?banks[3]:banks[2],swap?banks[2]:banks[3],new(-160,160));
 var c=round.Begin(-space,space,1);var f=swap?SourceCommandKeys.Left:SourceCommandKeys.Right;var b=swap?SourceCommandKeys.Right:SourceCommandKeys.Left;
 SourceCommandKeys[] keys=[f,f|SourceCommandKeys.Down,SourceCommandKeys.Down,b|SourceCommandKeys.Down,b,button];
 bool expectedHit=space==34||button==SourceCommandKeys.Y, selected=false, completed=false;
 int issuer=swap?1:0,receiver=1-issuer,entry=-1,paymentFrame=-1;
 var aStates=new HashSet<int>();var dStates=new HashSet<int>();var sounds=new List<(int,string)>();
 SourceImportedContactReceipt? receipt=null;
 for(int i=0;i<360;i++)
 {
  var k=i>=12&&i-12<keys.Length?keys[i-12]:SourceCommandKeys.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?SourceCommandKeys.None:k,swap?k:SourceCommandKeys.None);
  var before=SourceImportedRoundCheckpoint.Capture(c);
  var step=round.StepMeteredCombat(c,input);
  var replay=round.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(before),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"exact rollback");
  Need(System.Text.Json.JsonSerializer.Serialize(step.RootSounds)==System.Text.Json.JsonSerializer.Serialize(replay.RootSounds)&&
       System.Text.Json.JsonSerializer.Serialize(step.ReactionVisuals)==System.Text.Json.JsonSerializer.Serialize(replay.ReactionVisuals),"exact sound and visual rollback");
  Need(step.Status==SourceImportedRoundStatus.Advanced,$"swap={swap} button={button} space={space} frame={input.Frame}: {step.Reason}");
  c=step.After;frames++;
  var root=swap?c.Right:c.Left;var target=swap?c.Left:c.Right;var a=root.Action;var d=target.Action;
  selected|=a.State==(button==SourceCommandKeys.X?1200:1250);
  aStates.Add(a.State);dStates.Add(d.State);
  foreach(var snd in step.RootSounds??[])if(snd.Seat==issuer&&snd.Effect.Values.GetValueOrDefault("channel").AsInt==28)sounds.Add((i,snd.Effect.Kind));
  if(c.ThrowCapture?.Delayed is {} delayed&&receipt==null)
  {
   receipt=delayed.Initial.Receipt;entry=a.Frame;
   Need(expectedHit&&receipt is {HitDefId:1200,Damage:0,Fall:true,Guarded:false}&&!delayed.Initial.Paid&&c.Continuity!.Paid.Count==0&&c.ThrowCapture.Timeline==null,"exact unpaid initial native contact");
   Need(receipt.AttackerPowerAfter-receipt.AttackerPowerBefore==100&&receipt.ReceiverPowerAfter-receipt.ReceiverPowerBefore==15,"native initial power");
  }
  if(receipt!=null&&a.Frame>entry)
    Need(c.Continuity!.Paid.Count==1&&c.Continuity.Paid[0].Receipt==receipt,"single exact initial payment");
  if(c.Continuity!.ThrowPayments is {Count:>0} payments)
  {
   Need(payments.Count==1,"no duplicate life payment");
   if(paymentFrame<0)
   {
    var p=payments[0];paymentFrame=p.Frame;
    var baseValue=button==SourceCommandKeys.X?151:171;
    int v=a.Execution.Variables.GetValueOrDefault("var(50)");
    float f10=a.Floats.GetValueOrDefault(10),f37=a.Floats.GetValueOrDefault(37);
    var expectedAdd=-(int)Math.Ceiling(baseValue*v/100*f10*f37/100f);
    Need(p.Effect.State==(button==SourceCommandKeys.X?1211:1213)&&p.Effect.Values["value"].AsInt==expectedAdd&&p.Damage>0&&p.IssuerSeat==issuer,"exact original targetlifeadd expression");
    Need(p.LifeAfter==c.Continuity.Life(receiver),"life ledger boundary");
    Console.WriteLine($"PAY swap={swap} {button} space={space} frame={paymentFrame} value={expectedAdd} damage={p.Damage}");
   }
  }
  if(c.ThrowCapture?.Timeline?.Released==true||c.Continuity.CompletedThrowTimeline!=null)
    Need(d.X>=-160&&d.X<=160,"released receiver remains on stage");
  if(i>20&&selected&&a.State==0&&d.State==0&&a.Control&&d.Control&&c.ThrowCapture==null)
  {
   Need(d.BorrowedStateOwner==null&&d.BorrowedAnimation==null,"both roots recover without borrowed ownership");
   if(expectedHit)
   {
    Need(receipt!=null&&paymentFrame>entry&&c.Continuity.CompletedThrowTimeline is {Released:true}&&
        c.Continuity.ThrowPayments is {Count:1}&&aStates.Contains(button==SourceCommandKeys.X?1210:1212)&&
        aStates.Contains(button==SourceCommandKeys.X?1211:1213)&&aStates.Contains(1215)&&
        new[]{1220,1221,1222,5100,5101,5110,5120}.All(dStates.Contains),"original carry impact release and recovery");
    hits++;
   }
   else
   {
    Need(receipt==null&&c.Continuity.Paid.Count==0&&(c.Continuity.ThrowPayments?.Count??0)==0&&
        sounds.SequenceEqual(new[]{(27,"playsnd"),(43,"stopsnd")}),"light far complete whiff and authored loop stop");
    whiffs++;
   }
   Console.WriteLine($"PASS swap={swap} button={button} space={space} frame={a.Frame} entry={entry} payment={paymentFrame} sounds={string.Join(",",sounds)}");
   completed=true;cases++;break;
  }
 }
 Need(completed,"complete within bounded horizon");
}
Need(cases==8&&hits==6&&whiffs==2,"six new complete routes and two retained whiffs");
Console.WriteLine($"MATRIX cases={cases} frames={frames} hits={hits} whiffs={whiffs} exact rollback and receipts");
