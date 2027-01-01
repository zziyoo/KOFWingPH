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
foreach(bool swap in args.Contains("--quick")?new[]{false}:new[]{false,true})foreach(K key in args.Contains("--quick")?new[]{K.A}:new[]{K.A,K.B}){
 var p=new SourceImportedRoundProgram(swap?ky:kr,swap?kr:ky,new(-160,160));var c=p.Begin(-34,34,1);
 K f=swap?K.Left:K.Right;
 bool captured=false;int frame=0;int bindCount=0,shakeCount=0;bool sawHitAdd=false,paid=false,sawDown=false,sawGetup=false,completed=false;
 for(int t=0;t<360;t++){
  K held=t switch{12=>K.Down,13=>K.Down|f,14=>f,15=>key,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var checkpoint=SourceImportedRoundCheckpoint.Capture(c);var step=p.StepMeteredCombat(c,input);
  var replay=args.Contains("--quick")?step:p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(checkpoint),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After))&&JsonSerializer.Serialize(step.ReactionVisuals)==JsonSerializer.Serialize(replay.ReactionVisuals),"exact capture and effect rollback");
  if(step.Status!=SourceImportedRoundStatus.Advanced){
   Console.WriteLine($"BOUNDARY {swap} {key} frame={c.Left.Action.Frame} {step.Reason}");
   Need(checkpoint.SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)),"atomic genuine refusal");
   if(args.Contains("--diagnose")&&captured)break;
   throw new Exception("authored strike capture must advance");
  }
  c=step.After;
  foreach(var visual in step.ReactionVisuals??[]){
   var effect=visual.Effect;
   if(effect.Kind=="envshake"&&effect.State==1012){
    Need(visual.Seat==(swap?1:0)&&visual.SourceOwner==kr.Actions.Identity&&
      effect.Values["time"].AsInt==10&&effect.Values["ampl"].AsInt==3&&effect.Values["freq"].AsInt==90&&!effect.Values.ContainsKey("phase"),
      "authored release shake emitted in correct source ownership");
    shakeCount++;
   }
  }
  var victim=swap?c.Left.Action:c.Right.Action;
  if(c.Continuity?.ThrowPayments is {Count:1} payments&&!paid){
   var payment=payments[0];paid=true;
   Need(payment.Effect.Values["value"].AsInt==-95&&payment.LifeBefore==1000&&payment.Damage==95&&payment.LifeAfter==905&&
        c.Continuity.Life(swap?0:1)==905,"one actual captured TargetLifeAdd payment");
   Console.WriteLine($"PAY {swap} {key} frame={payment.Frame} damage={payment.Damage} life={payment.LifeAfter} victim={victim.State}/{victim.Time} y={victim.Y}");
  }
  if(paid){
   Need(c.Continuity!.ThrowPayments!.Count==1&&c.Continuity.Life(swap?0:1)==905,"no duplicate captured payment");
   sawDown|=victim.State is 5100 or 5101 or 5110;
   sawGetup|=victim.State==5120;
  }
  if(captured&&c.ThrowCapture==null){
   var completedTimeline=c.Continuity!.CompletedThrowTimeline;
   Need(paid&&sawDown&&sawGetup&&completedTimeline is {Released:true}&&c.Left.Action.State==0&&c.Right.Action.State==0&&
        c.Left.Action.Control&&c.Right.Action.Control&&victim.BorrowedStateOwner==null&&victim.Y==0&&bindCount==14&&shakeCount==1,
        "all authored bindings, full landed and standing recovery");
   completed=true;Console.WriteLine($"COMPLETE {swap} {key} frame={c.Left.Action.Frame} timeline={completedTimeline!.Inputs.Count} down={completedTimeline.DownTicks} bindCount={bindCount}");
   if(!args.Contains("--quick")){
    var fresh=new SourceImportedRoundProgram(swap?ky:kr,swap?kr:ky,new(-160,160));
    var n=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
    var expected=p.StepMeteredCombat(c,n);
    var restored=fresh.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),n);
    Need(expected.Status==SourceImportedRoundStatus.Advanced&&restored.Status==expected.Status&&
      SourceImportedRoundCheckpoint.Capture(expected.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(restored.After)),"fresh host completed capture proof");
   }
   break;
  }
  if(c.ThrowCapture is {} current && current.Timeline is {} timeline){
   var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
   if(a.HitCounts is {Hits:1,UniqueHits:1})sawHitAdd=true;
   if(timeline.LastBind is {} bound){
    var v=bound.Values;Need(v["time"].AsInt==1&&d.X==a.X+a.Facing*v["x"].AsFloat&&d.Y==a.Y+v["y"].AsFloat,"native one-frame bind");
    bindCount++;Console.WriteLine($"BIND {swap} {key} frame={c.Left.Action.Frame} state={d.State}/{d.Time} position={d.X},{d.Y} h={a.HitCounts}");
   }
  }
  if(c.ThrowCapture is {Timeline:null} proof){
   captured=true;frame=c.Left.Action.Frame;var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
   Need(proof.Hit.Values["attr"].Text=="S,SA"&&proof.Hit.Values["guardflag"].Text=="MA"&&proof.Hit.Values["priority.type"].Text=="MISS"&&
        proof.AttackerState==1012&&proof.ReceiverState==1013&&a.ThrowEntryPending&&d.ThrowEntryPending&&d.BorrowedStateOwner==a.Identity&&
        d.Execution.StateType=="S"&&d.Execution.MoveType=="H"&&a.Facing==-d.Facing&&proof.ReceiverInitialFreeze is 11 or 12&&
        c.Continuity!.Paid.Count==0&&(c.Continuity.ThrowPayments?.Count??0)==0,"source guardable zero-damage strike capture, no fake payment");
   var defended=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(checkpoint),
       input with{Left=swap?K.Left:input.Left,Right=swap?input.Right:K.Right});
   Need(defended.After.ThrowCapture==null,"guard attempt must not enter captured strike");
   if(defended.Status!=SourceImportedRoundStatus.Advanced)
      Need(checkpoint.SequenceEqual(SourceImportedRoundCheckpoint.Capture(defended.After)),"unsupported guard remains atomic");
   Console.WriteLine($"CAPTURE {swap} {key} frame={frame} freeze={proof.ReceiverInitialFreeze} a={a.State} d={d.State} guard={defended.Status}");
  }
 }
 Need(captured&&frame>0&&sawHitAdd&&bindCount>0&&(args.Contains("--diagnose")||completed),"real captured strike, hit counts, bindings and recovery");
}
