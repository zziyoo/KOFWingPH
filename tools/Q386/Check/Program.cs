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
var bank=Path.Combine(args[0],"banks");var ze=Read(Path.Combine(bank,"3"));var te=Read(Path.Combine(bank,"4"));
foreach(bool swap in args.Contains("--quick")?new[]{false}:new[]{false,true}) {
 var p=new SourceImportedRoundProgram(swap?te:ze,swap?ze:te,new(-160,160));var c=p.Begin(-34,34,1);
 K b=swap?K.Right:K.Left;int captured=0,bound=0;bool sawExplod=false;int colorCount=0,shakeCount=0,damage=0,payCount=0,pauseRequests=0,freezeTicks=0,floorCount=0;bool completed=false,sawDown=false,sawGetup=false;
 for(int t=0;t<360;t++){
  K held=t switch{12=>K.Down,13=>K.Down|b,14=>b,15=>K.A,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var r=p.StepMeteredCombat(c,input);
  var replay=args.Contains("--quick")?r:p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(r.Status==replay.Status&&r.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After))&&JsonSerializer.Serialize(r.ReactionVisuals)==JsonSerializer.Serialize(replay.ReactionVisuals),"exact state and visual receipt rollback");
  if(r.Status!=SourceImportedRoundStatus.Advanced){
   Need(wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)),"atomic refusal");
   var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
   Console.WriteLine($"REFUSED {swap}/{t}: {r.Reason}; a={a.State}/{a.Time} d={d.State}/{d.Time} {d.Execution.StateType}/{d.Execution.MoveType} x={d.X} y={d.Y}; captured={captured} bound={bound}");
   if(args.Contains("--diagnose")&&captured>0)break;
   throw new Exception("Actual special throw capture must advance");
  }
  var prior=c;c=r.After;
  if(prior.Pause is {} paused){
   static bool FrozenPose(SourceActionCursor old,SourceActionCursor next)=>next.Frame==old.Frame+1&&next.State==old.State&&next.Time==old.Time&&
       next.Animation==old.Animation&&next.AirTime==old.AirTime&&next.AirElement==old.AirElement&&next.X==old.X&&next.Y==old.Y&&
       next.VelocityX==old.VelocityX&&next.VelocityY==old.VelocityY&&next.Control==old.Control&&next.Facing==old.Facing;
   Need(FrozenPose(prior.Left.Action,c.Left.Action)&&FrozenPose(prior.Right.Action,c.Right.Action),"root action clocks frozen");
   foreach(var helper in prior.Pair.Helpers!.Instances){
    var after=c.Pair.Helpers!.Instances.SingleOrDefault(h=>h.Birth==helper.Birth);
    Need(after!=null&&(helper.PauseBudget==0?FrozenPose(helper.Cursor,after.Cursor):
        after.Cursor.Time>=helper.Cursor.Time&&after.PauseBudget==helper.PauseBudget-1),"native helper pause budget");
   }
   Need(c.ThrowCapture!.Timeline!.ScriptedFreezeTicks==++freezeTicks&&c.ThrowCapture.Timeline.Inputs.Count==prior.ThrowCapture!.Timeline!.Inputs.Count+1&&
       c.Continuity!.Life(swap?0:1)==786&&c.Continuity.ThrowPayments!.Count==1&&
       (paused.Remaining==1?c.Pause==null:c.Pause?.Remaining==paused.Remaining-1),
       "frozen world input recorded, no duplicate payment");
  }else if(c.Pause is {} request){
   var e=request.Request.Positive!.Effect;var d=swap?c.Left.Action:c.Right.Action;
   Need(request.OwnerSeat==(swap?0:1)&&request.Request.NativeActorId==(swap?c.Left.NativeActorId:c.Right.NativeActorId)&&
       request.Request.Positive.ActionOwner==ze.Actions.Identity&&e.State==1406&&e.Time is >=0 and <=11&&e.Values["time"].AsInt==2&&
       request.Remaining==2&&d.Time==e.Time+1&&c.ThrowCapture!.Timeline!.Released,
       "native borrowed receiver pause owner, source and duration");
   pauseRequests++;Need(e.Time==2*(pauseRequests-1)&&request.RequestedFrame==208+4*(pauseRequests-1),"actual Pause trigger order");
   Console.WriteLine($"PAUSE {swap} frame={request.RequestedFrame} sourceTime={e.Time} owner={request.OwnerSeat} duration={request.Remaining}");
   if(pauseRequests==1&&!args.Contains("--quick")){
    var fresh=new SourceImportedRoundProgram(swap?te:ze,swap?ze:te,new(-160,160));
    var n=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
    var expected=p.StepMeteredCombat(c,n);var restored=fresh.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),n);
    Need(expected.Status==SourceImportedRoundStatus.Advanced&&restored.Status==expected.Status&&SourceImportedRoundCheckpoint.Capture(expected.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(restored.After)),"fresh host replay of borrowed Pause");
    var wrong=c with{Pause=request with{Request=request.Request with{Positive=request.Request.Positive with{ActionOwner=te.Actions.Identity}}}};
    bool rejected=false;try{rejected=fresh.StepMeteredCombat(wrong,n).Status!=SourceImportedRoundStatus.Advanced;}catch(ArgumentException){rejected=true;}
    Need(rejected,"reject forged borrowed Pause source owner");
   }
  }
  sawExplod|=c.Pair.Explods.Instances.Any(e=>e.Animation==1502);
  var victim=swap?c.Left.Action:c.Right.Action;
  sawDown|=victim.State is 5100 or 5101 or 5110;
  sawGetup|=victim.State==5120;
  foreach(var visual in r.ReactionVisuals??[]){
   var e=visual.Effect;var v=e.Values;
   if(e.Kind=="envshake"&&e.State==1406){
    Need(visual.Seat==(swap?0:1)&&visual.SourceOwner==ze.Actions.Identity&&v.Count==3&&v["time"].AsInt==12&&v["ampl"].AsInt==3&&v["freq"].AsInt==90&&!v.ContainsKey("phase"),"native borrowed floor shake source and fields");
    Need(victim.State==5100&&victim.Y==0&&victim.BorrowedStateOwner==null&&victim.BorrowedAnimation==null,"same tick native SelfState floor entry");
    floorCount++;Console.WriteLine($"FLOOR {swap} frame={c.Left.Action.Frame} state={victim.State}/{victim.Time} y={victim.Y}");
   }
  }
  if(c.ThrowCapture==null&&captured==1){
   completed=true;
   Need(c.Left.Action.State==0&&c.Right.Action.State==0&&c.Left.Action.Control&&c.Right.Action.Control&&
    c.Left.Action.BorrowedStateOwner==null&&c.Right.Action.BorrowedStateOwner==null&&victim.Y==0&&
    c.Continuity!.ThrowPayments!.Count==1&&c.Continuity.Life(swap?0:1)==786&&c.Continuity.CompletedThrowTimeline!.Released&&
    floorCount==1&&sawDown&&sawGetup,"complete native special throw recovery");
   var timeline=c.Continuity!.CompletedThrowTimeline!;
   Need(timeline.Inputs.Count==256&&timeline.ScriptedFreezeTicks==12&&timeline.DownTicks>0&&c.Left.Action.Frame==313&&c.Continuity.Paid.Count==0,
       "full timeline, original frozen and down clocks preserved");
   Console.WriteLine($"COMPLETE {swap} frame={c.Left.Action.Frame} timeline={timeline.Inputs.Count} down={timeline.DownTicks}");
   if(!args.Contains("--quick")){
    var fresh=new SourceImportedRoundProgram(swap?te:ze,swap?ze:te,new(-160,160));
    var n=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
    var expected=p.StepMeteredCombat(c,n);
    var restored=fresh.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),n);
    Need(expected.Status==SourceImportedRoundStatus.Advanced&&restored.Status==expected.Status&&
         SourceImportedRoundCheckpoint.Capture(expected.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(restored.After)),"fresh host replays entire completed throw and resumes neutral");
    var wrong=c with{Continuity=c.Continuity with{CompletedThrowTimeline=timeline with{ScriptedFreezeTicks=11}}};
    bool rejected=false;try{rejected=fresh.StepMeteredCombat(wrong,n).Status!=SourceImportedRoundStatus.Advanced;}catch(ArgumentException){rejected=true;}
    Need(rejected,"reject forged completed throw frozen ticks");
   }
   break;
  }
  if(c.ThrowCapture is {} proof){
   var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
   foreach(var visual in r.ReactionVisuals??[]){
    var e=visual.Effect;var v=e.Values;
    if(e.Kind=="envcolor"){
     Need(visual.Seat==(swap?1:0)&&visual.SourceOwner==a.Identity&&e.State==1501&&e.Time==100&&v["time"].AsInt==1&&v["value"].AsInt==0&&v["value.2"].AsInt==0&&v["value.3"].AsInt==0&&v["under"].AsInt==-1,"actual black flash");
     colorCount++;
    }
    if(e.Kind=="envshake"&&e.State==1501){
     Need(visual.Seat==(swap?1:0)&&visual.SourceOwner==a.Identity&&v.Count==2&&v["time"].AsInt==18&&v["ampl"].AsInt==-6&&!v.ContainsKey("freq")&&!v.ContainsKey("phase"),"actual shake, authored operands only");
     shakeCount++;
    }
   }
   if(c.Continuity!.ThrowPayments is {Count:1} payments&&payCount==0){
    var pay=payments[0];int expected=-(int)Math.Ceiling((32+a.Execution.Variables.GetValueOrDefault("var(5)"))*a.Floats.GetValueOrDefault(1)*1000f/145f);
    Need(pay.Effect.State==1501&&pay.Effect.Values["value"].AsInt==expected&&pay.Effect.Values["value"].AsInt<0&&pay.Damage==214&&pay.LifeBefore==1000&&pay.LifeAfter==786&&pay.LifeAfter==c.Continuity.Life(swap?0:1)&&pay.LifeBefore-pay.Damage==pay.LifeAfter,"actual single source damage");
    damage=pay.Damage;payCount++;
    Console.WriteLine($"PAY {swap} frame={pay.Frame} raw={expected} debit={damage} life={pay.LifeBefore}->{pay.LifeAfter}");
   }
   Need((c.Continuity.ThrowPayments?.Count??0)<=1,"no repeated source payment");
   Need(proof.Hit.Values["attr"].Text=="S,ST"&&proof.Hit.Values["id"].AsInt==1500&&proof.AttackerState==1501&&proof.ReceiverState==1502,"authored capture");
   if(proof.Timeline==null){
    Need(a.ThrowEntryPending&&d.ThrowEntryPending&&a.State==1501&&d.State==1502&&d.BorrowedStateOwner==a.Identity&&d.Execution.StateType=="S"&&d.Execution.MoveType=="H","explicit grounded borrowed destination");
    Console.WriteLine($"CAPTURE {swap}: frame={c.Left.Action.Frame} a={a.State} d={d.State}/{d.Execution.StateType}");captured++;
   }
   else if(proof.Timeline.LastBind is {} bind){Need(bind.Values["time"].AsInt==1&&bind.Values["x"].AsInt==85&&d.X==a.X+a.Facing*85&&d.Y==a.Y,"actual authored bind");bound++;}
   if(bound==1&&proof.Timeline?.Inputs.Count==30&&!args.Contains("--quick")){
    Need(a.State==1501&&d.State==1502&&d.BorrowedAnimation?.Owner==a.Identity&&d.Animation==1503&&d.Y==0&&c.Continuity!.Paid.Count==0&&(c.Continuity.ThrowPayments?.Count??0)==0,"30-tick native capture, no invented damage");
    var fresh=new SourceImportedRoundProgram(swap?te:ze,swap?ze:te,new(-160,160));
    var n=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
    var expected=p.StepMeteredCombat(c,n);
    var restored=fresh.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),n);
    Need(expected.Status==SourceImportedRoundStatus.Advanced&&restored.Status==expected.Status&&SourceImportedRoundCheckpoint.Capture(restored.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(expected.After)),"fresh host replays native special capture and bind");
    var forgedRoot=swap?c.Left:c.Right;var forgedVictim=forgedRoot with{Action=forgedRoot.Action with{X=forgedRoot.Action.X+1}};
    var forged=c with{Pair=swap?c.Pair with{Left=forgedVictim}:c.Pair with{Right=forgedVictim}};
    bool rejected=false;try{rejected=fresh.StepMeteredCombat(forged,n).Status!=SourceImportedRoundStatus.Advanced;}catch(ArgumentException){rejected=true;}
    Need(rejected,"reject forged captured position");
   }
   if(proof.Timeline?.Inputs.Count==151){
    Console.WriteLine($"DETAIL {swap} a={a.State}/{a.Time} d={d.State}/{d.Time} anim={d.Animation}/{d.BorrowedAnimation?.Owner} y={d.Y} hit={c.Continuity!.Paid.Count} pay={c.Continuity.ThrowPayments?.Count} color={colorCount} shake={shakeCount} payCount={payCount} explod={sawExplod}");
    Need(a.State==1501&&d.State==1502&&d.BorrowedAnimation?.Owner==a.Identity&&d.Animation==1504&&d.Y==0&&a.Time==151&&d.Time==151&&
        c.Continuity!.Paid.Count==0&&(c.Continuity.ThrowPayments?.Count??0)==1&&sawExplod&&colorCount==1&&shakeCount==1&&payCount==1&&damage>0,"151-tick native prefix and once-only damage/visuals");
   }

  }
 }
 Need(captured==1&&bound==1&&sawExplod&&pauseRequests==6&&freezeTicks==12&&colorCount==1&&shakeCount==1&&payCount==1&&(args.Contains("--diagnose")||completed),"actual special capture, source visual and bound prefix");
 Console.WriteLine($"PREFIX {swap} frame={c.Left.Action.Frame} captured={captured} bound={bound} timeline={c.ThrowCapture?.Timeline?.Inputs.Count} requests={pauseRequests} frozen={freezeTicks}");
}
