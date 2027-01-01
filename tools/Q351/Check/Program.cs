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

int opponent=args.Length>4&&!args[4].StartsWith("--")?int.Parse(args[4]):0;
var program=new SourceImportedRoundProgram(banks[4],banks[opponent],new(-320,320));
string route=args[1],mode=args[2];int spacing=int.Parse(args[3]);bool strong=route.EndsWith("s"),guard=mode=="guard";
K punch=strong?K.Y:K.X,kick=strong?K.B:K.A;
(K[] motion,int wanted)=route.TrimEnd('s') switch
{
 "burn"=>(new[]{K.Down,K.Down|K.Left,K.Left,K.Left|punch},strong?1110:1100),
 "crack"=>(new[]{K.Down,K.Down|K.Left,K.Left,K.Left|kick},strong?1310:1300),
 "rise"=>(new[]{K.Right,K.Down,K.Down|K.Right,(K.Down|K.Right)|punch},strong?1210:1200),
 "dunk"=>(new[]{K.Right,K.Down,K.Down|K.Right,(K.Down|K.Right)|kick},strong?1410:1400),
 "charge"=>(new[]{K.Left,K.Down|K.Left,K.Down,K.Down|K.Right,K.Right,K.Right|kick},strong?1510:1500),
 _=>throw new ArgumentException(route)
};
var cursor=program.Begin(-spacing,spacing,1);
var command=Enumerable.Repeat(K.None,15).Concat(motion).ToArray();
bool selected=false;int boundTicks=0,detachedTicks=0,resetCount=0,shakeCount=0,crossings=0,getupTicks=0;
for(int i=0;i<300;i++)
{
 var input=new SourceImportedRoundInput(cursor.Left.Action.Frame,i<command.Length?command[i]:K.None,guard&&i>=command.Length&&(!selected||cursor.Left.Action.State!=0)?K.Right:K.None);
 var step=program.StepAirCombat(cursor,input);
 if(args.Contains("--strict")) {
  var replay=program.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(cursor)),input);
  if(replay.Status!=step.Status||!SourceImportedRoundCheckpoint.Capture(replay.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After))||
     System.Text.Json.JsonSerializer.Serialize(replay.ReactionVisuals)!=System.Text.Json.JsonSerializer.Serialize(step.ReactionVisuals)||System.Text.Json.JsonSerializer.Serialize(replay.HelperSounds)!=System.Text.Json.JsonSerializer.Serialize(step.HelperSounds))throw new Exception("rollback mismatch");
 }
 if(args.Contains("--expect-second-payment")&&step.Status==SourceImportedRoundStatus.Advanced&&step.After.Continuity!.Paid.Count==2)
 {
  var p=step.After.Continuity.Paid[^1];var r=p.Receipt;
  if(i!=(strong?64:59)||r.ReceiverState!=5610||r.ReceiverStateOwnerSeat!=0||r.ReceiverAnimationOwnerSeat!=1||r.Damage!=115||
    step.After.Continuity.Life(1)!=1200-(strong?54:61)-115||!p.ComboHit||step.After.Ground is not {Paid:true}||
    step.After.Right.Action.BorrowedStateOwner!=step.After.Left.Action.Identity)throw new Exception("incorrect second borrowed payment");
  Console.WriteLine($"PASS second borrowed payment tick={i} damage={r.Damage} life={step.After.Continuity.Life(1)} state={step.After.Right.Action.State}");
  var paid=step.After;
  var badReceipt=r with{ReceiverState=5613};
  var tampered=paid with{Ground=paid.Ground! with{Receipt=badReceipt},Continuity=paid.Continuity! with{Paid=paid.Continuity.Paid.Take(paid.Continuity.Paid.Count-1).Append(p with{Receipt=badReceipt}).ToArray()}};
  var forged=SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(tampered));
  try
  {
   program.StepAirCombat(forged,new(forged.Left.Action.Frame,K.None,K.None));
   throw new Exception("wrong authored borrowed destination accepted");
  }
  catch(ArgumentException e) when(e.Message.Contains("Unbound continuous history owner or HitDef site")){Console.WriteLine("PASS forged reachable but non-authored borrowed target refused");}

  return 0;
 }
 if(step.Status!=SourceImportedRoundStatus.Advanced)
 {
  Console.WriteLine($"RED {i} {step.Status} {step.Reason} L={cursor.Left.Action.State}:{cursor.Left.Action.Time} R={cursor.Right.Action.State}:{cursor.Right.Action.Time}");
  foreach(var d in step.Decisions??[])Console.WriteLine("DECISION "+System.Text.Json.JsonSerializer.Serialize(d));
  if(args.Contains("--expect-recovery-boundary")&&step.Status==SourceImportedRoundStatus.SourceRefused&&step.Reason!.Contains("State 5693")&&
     cursor.Right.Action.State==5692&&cursor.Right.Action.Y==0&&cursor.Continuity!.Paid.Count==2&&shakeCount==1&&
     SourceImportedRoundCheckpoint.Capture(cursor).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))
  {Console.WriteLine($"PASS full-round landing and bounce through recovery boundary tick={i}, two paid and one shake");return 0;}
  if(args.Contains("--expect-helper-boundary")&&route.TrimEnd('s')=="dunk"&&mode=="hit"&&crossings==1&&
     step.Status==SourceImportedRoundStatus.SourceRefused&&step.Reason!.Contains("unsupported literal flag P2")&&
     cursor.Right.Action.State==5613&&cursor.Right.Action.Y>0&&cursor.Continuity!.Paid.Count==2&&
     SourceImportedRoundCheckpoint.Capture(cursor).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))
  {
   var target=cursor.Right.Action;var attacker=cursor.Left.Action;
   var facts=new SourceActionFacts(0,default,new(attacker.X,attacker.Y,attacker.Facing,attacker.State,attacker.Execution.StateType,attacker.Execution.MoveType,cursor.Continuity.Life(0)),
     Commands:[],Life:cursor.Continuity.Life(1),LifeMax:banks[opponent].Actions.Profile.Life,RoundState:2,PalNo:1,GameTime:target.Frame,AutoTurn:false,
     SharedRandom:cursor.Pair.Random,Alive:true,OwnState:false,NativeActorId:cursor.Right.NativeActorId)
    {Reaction=cursor.Ground!.Reaction,RootLabels=banks[opponent].Labels,BorrowedStateBank=banks[4].Actions,AirAwareGroundGuard=true};
   var isolated=banks[opponent].Actions.Step(target,facts);
   var second=banks[opponent].Actions.Step(System.Text.Json.JsonSerializer.Deserialize<SourceActionCursor>(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(target))!,facts);
   if(!System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(isolated).SequenceEqual(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(second)))throw new Exception("isolated landing replay");
   var shake=isolated.Effects.Single(e=>e.Kind=="envshake");
   if(isolated.After.State!=5614||isolated.After.Y!=0||isolated.After.Animation!=5613||isolated.After.BorrowedAnimation?.Owner!=attacker.Identity||
     isolated.After.Identity!=target.Identity||shake.State!=5614||shake.Time!=0||shake.Values["time"].AsInt!=12||shake.Values["ampl"].AsFloat!=-6||
     shake.Values["phase"].AsFloat!=90||shake.Values["freq"].AsFloat!=90)throw new Exception("isolated landing visual mismatch");
   Console.WriteLine($"PASS isolated authored landing/borrowed AIR/EnvShake at tick={i}; full round remains atomic at helper P2 barrier");
   return 0;
  }
  if(args.Contains("--expect-floor-boundary")&&route.TrimEnd('s')=="dunk"&&mode=="hit"&&
     step.Status==SourceImportedRoundStatus.PhysicalBoundary&&step.Reason=="Unlinked native floor penetration."&&
     cursor.Right.Action.State==5613&&cursor.Continuity!.Paid.Count==2&&cursor.Continuity.Paid[^1].Receipt.Damage==115&&
     SourceImportedRoundCheckpoint.Capture(cursor).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))
  {Console.WriteLine($"PASS borrowed floor boundary tick={i} prior paid=2 life={cursor.Continuity.Life(1)}");return 0;}
  if(args.Contains("--expect-borrowed")&&route.TrimEnd('s')=="dunk"&&mode=="hit"&&
     step.Status==SourceImportedRoundStatus.ContactPending&&step.Decisions?.SingleOrDefault()?.Receipt is {} r&&r.ReceiverState==5610&&
     r.ReceiverStateOwnerSeat==0&&r.ReceiverAnimationOwnerSeat==1&&r.Damage==115&&
     cursor.Continuity!.Paid.Count==1&&i==(strong?63:58)&&
     SourceImportedRoundCheckpoint.Capture(cursor).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))
   {Console.WriteLine($"PASS explicit borrowed aerial reception boundary tick={i} prior paid={cursor.Continuity.Paid.Count} proposed={r.Damage}");return 0;}
  return 4;
 }
 var before=cursor;cursor=step.After;var a=cursor.Left.Action;var b=cursor.Right.Action;
 if(a.State==wanted)selected=true;
 if(args.Contains("--expect-getup"))
 {
  if(cursor.Continuity!.Paid.Count>2)throw new Exception("extra damage");
  if(b.State==5693)
  {
   if(b.BorrowedStateOwner!=a.Identity||b.BorrowedAnimation!=null||b.Execution.MoveType!="I"||b.Execution.StateType!="L"||b.Control||b.Y!=0||
     b.Animation!=5120||cursor.Ground is not {Paid:true,Recovered:false}||cursor.Continuity.Paid.Count!=2)throw new Exception("wrong source getup state");
   if(getupTicks++==0)
   {
    Console.WriteLine($"GETUP {i} native anim={b.Animation} frame={b.AirTime} owner={b.BorrowedStateOwner}");
    var wrong=b with{PreviousState=5613};
    try{banks[opponent].Actions.ValidateCursor(wrong,banks[4].Actions);throw new Exception("forged getup edge accepted");}
    catch(ArgumentException){Console.WriteLine("PASS forged recovery edge refused");}
    var premature=b with{Control=true};
    try{banks[opponent].Actions.ValidateCursor(premature,banks[4].Actions);throw new Exception("premature control accepted");}
    catch(ArgumentException){Console.WriteLine("PASS premature recovery control refused");}
    var own=b with{BorrowedStateOwner=null};
    try{banks[opponent].Actions.ValidateCursor(own);throw new Exception("forged own getup accepted");}
    catch(ArgumentException){Console.WriteLine("PASS own-bank recovery impersonation refused");}
   }
  }
  if(before.Right.Action.State==5693&&b.State==0)
  {
   if(!b.Control||b.BorrowedStateOwner!=null||b.BorrowedAnimation!=null||b.Execution.StateType!="S"||b.Y!=0||
     cursor.Ground is not {Paid:true,Recovered:true}||cursor.Continuity.Paid.Count!=2||
     cursor.RightHitBy?.SingleOrDefault(x=>x.Slot==1) is not {Time:8,Exclusion:true})throw new Exception("wrong native recovery exit");
   Console.WriteLine($"PASS native getup exit tick={i} getupTicks={getupTicks} life={cursor.Continuity.Life(1)}");
   var broad=cursor.RightHitBy!.Single(x=>x.Slot==0);var throws=cursor.RightHitBy.Single(x=>x.Slot==1);
   if(broad.Time!=1||broad.Postures!=7||broad.Attacks!=0||!broad.Exclusion||throws.Time!=8||throws.Postures!=0||throws.Attacks!=146)
    throw new Exception("wrong independent recovery masks");
   var follow=cursor;
   for(int age=1;age<=8;age++)
   {
    var nextInput=new SourceImportedRoundInput(follow.Left.Action.Frame,K.None,K.None);
    var forward=program.StepAirCombat(follow,nextInput);
    var replay=program.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(follow)),nextInput);
    if(forward.Status!=SourceImportedRoundStatus.Advanced||!SourceImportedRoundCheckpoint.Capture(forward.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After))||
      forward.After.Continuity!.Paid.Count!=2||forward.After.Continuity.Life(1)!=cursor.Continuity.Life(1))throw new Exception("recovery immunity rollback or payment drift");
    follow=forward.After;
    if(age<8)
    {
     var mask=follow.RightHitBy?.SingleOrDefault();
     if(mask is not {Slot:1}||mask.Time!=8-age||!mask.Allows("S","NA")||mask.Allows("S","NT")||mask.Allows("C","ST")||mask.Allows("A","HT"))
      throw new Exception("wrong independent throw immunity timer");
    }
    else if(follow.RightHitBy!=null)throw new Exception("throw immunity never expired");
   }
   Console.WriteLine("PASS independent broad/throw immunity expiry and 8-frame rollback");
  }
 }
 if(args.Contains("--expect-peer-visual"))
 {
  var effects=cursor.Pair.Explods.Instances.Where(e=>e.CreatedFrame==input.Frame&&e.RootVisual?.PeerAnchor==true&&e.Owner.HelperId!=null).ToArray();
  if(effects.Length>0)
  {
   if(effects.Length!=2||!effects.Select(e=>e.Animation).Order().SequenceEqual(new[]{6045,6046})||effects.Select(e=>e.InstanceId).Distinct().Count()!=2||
      effects.Any(e=>e.SourceId!=0||e.Owner.Seat!=0||e.BindTarget!=2||e.BindHelperId!=null||e.BindTime!=0||e.Time!=1||
        e.RootVisual!.NativeActorId==cursor.Left.NativeActorId||e.RootVisual.NativeActorId==cursor.Right.NativeActorId||e.RootVisual.X!=-24||e.RootVisual.Y!=0||
        e.RootVisual.PeerNativeActorId!=cursor.Right.NativeActorId||e.RootVisual.ActionOwner!=a.Identity||(int)e.AnchorFacing!=b.Facing||
        Math.Abs((e.FloatAnchor?.WorldX(e.OffsetX,e.AnchorFacing)??(float)e.X.ToDouble())-(b.X-24*b.Facing))>.0001||Math.Abs((e.FloatAnchor?.WorldY(e.OffsetY)??(float)e.Y.ToDouble())+b.Y)>.0001)||
      !effects.Select(e=>e.RootVisual!.SpritePriority).Order().SequenceEqual(new[]{-1,1})||cursor.Continuity!.Paid.Count!=2||
      step.ReactionVisuals?.Count(v=>v.Effect.Kind=="envshake")!=1||step.HelperSounds?.Count!=1||step.HelperSounds[0].Effect.Values["value.bank"].Text!="S"||step.HelperSounds[0].Effect.Values["value.group"].AsInt!=6||step.HelperSounds[0].Effect.Values["value.number"].AsInt!=1||b.State!=5614||b.Y!=0)throw new Exception("wrong committed helper P2 anchor or visual");
   Console.WriteLine($"PASS actual helper P2 visual pair tick={i} IDs={string.Join(",",effects.Select(e=>e.InstanceId))} peer={b.X}/{b.Y} paid=2");
   var inv=cursor.Pair.Explods;
   var forged=effects[0] with{RootVisual=effects[0].RootVisual! with{PeerNativeActorId=999999}};
   var bad=cursor with{Pair=cursor.Pair with{Explods=new NewKOF.BattleCore.State.SourceExplodsState(inv.NextInstanceId,
      inv.Instances.Select(e=>e.InstanceId==forged.InstanceId?forged:e).ToArray(),inv.Removals,inv.ExternalFightFx)}};
   try{SourceImportedRoundCheckpoint.Capture(bad);throw new Exception("forged P2 identity accepted");}
   catch(ArgumentException e) when(e.Message.Contains("Unproved root object checkpoint")){Console.WriteLine("PASS forged peer native ID rejected");}
   try
   {
    _=new NewKOF.BattleCore.State.SourceExplodsState(inv.NextInstanceId,inv.Instances.Select(e=>e.InstanceId==effects[0].InstanceId?e with{BindTime=1}:e).ToArray(),inv.Removals,inv.ExternalFightFx);
    throw new Exception("forged expired bind accepted");
   }
   catch(ArgumentException e) when(e.Message.Contains("Invalid Explod instance")){Console.WriteLine("PASS forged expired P2 bind rejected");}
   var later=program.StepAirCombat(cursor,new(cursor.Left.Action.Frame,K.None,K.None));
   if(later.Status!=SourceImportedRoundStatus.Advanced)throw new Exception("post-birth effect step refused "+later.Reason);
   foreach(var birth in effects)
   {
    var detached=later.After.Pair.Explods.Instances.Single(e=>e.InstanceId==birth.InstanceId);
    if(detached.BindTime!=0||detached.Time!=2||detached.X!=birth.X||detached.Y!=birth.Y||detached.FloatAnchor!=birth.FloatAnchor)throw new Exception("P2 effect failed to detach");
   }
   Console.WriteLine("PASS one-tick P2 bind detached");

   return 0;
  }
 }
 if(args.Contains("--expect-borrowed-landing")||args.Contains("--expect-helper-boundary")||args.Contains("--expect-recovery-boundary"))
 {
  if(b.BorrowedStateOwner!=null&&b.Y>0)
  {
   if(before.Right.Action.Y>0||b.VelocityY<=0||b.Y>b.VelocityY||cursor.Continuity!.Paid.Count!=2)throw new Exception("unbounded floor crossing");
   crossings++;Console.WriteLine($"FLOOR CROSS {i} y={b.Y} vy={b.VelocityY} state={b.State}");
   var wrong=cursor with{Pair=cursor.Pair with{Right=cursor.Right with{Action=b with{Y=b.VelocityY+1}}}};
   var badWire=SourceImportedRoundCheckpoint.Capture(wrong);
   var blocked=program.StepAirCombat(SourceImportedRoundCheckpoint.Restore(badWire),new(cursor.Left.Action.Frame,K.None,K.None));
   if(blocked.Status!=SourceImportedRoundStatus.PhysicalBoundary||blocked.Reason!="Unproved borrowed floor checkpoint."||
     !SourceImportedRoundCheckpoint.Capture(blocked.After).SequenceEqual(badWire))throw new Exception("excessive borrowed floor checkpoint advanced");
   Console.WriteLine("PASS forged excessive floor checkpoint refused");
  }
  if(before.Right.Action.BorrowedStateOwner!=null&&before.Right.Action.Y>0)
  {
   if(b.Y>0||b.State==before.Right.Action.State)throw new Exception("floor crossing not resolved");
   Console.WriteLine($"FLOOR RESET {i} y={b.Y} state={b.State}");
  }
  foreach(var v in step.ReactionVisuals??[])
   if(v.Effect.Kind=="envshake")
   {
    var e=v.Effect;
    if(v.Seat!=1||v.SourceOwner!=a.Identity||e.State!=5614||e.Time!=0||e.Values["time"].AsInt!=12||e.Values["ampl"].AsFloat!=-6||e.Values["phase"].AsFloat!=90||e.Values["freq"].AsFloat!=90||
     b.BorrowedAnimation?.Owner!=a.Identity||b.Animation!=5613||b.Identity!=banks[opponent].Actions.Identity||b.Y!=0)throw new Exception("bad borrowed shake or AIR");
    shakeCount++;Console.WriteLine($"PASS borrowed landing animation and shake tick={i}");
   }
  if(shakeCount>1||cursor.Continuity!.Paid.Count>2)throw new Exception("duplicate settlement or shake");
  if(crossings==2&&shakeCount==1&&b.State==5692)
  {
   if(cursor.Continuity.Life(1)!=1200-(strong?54:61)-115||b.Y!=0)throw new Exception("wrong borrowed bounce completion");
   Console.WriteLine($"PASS two authored floor crossings and one shake tick={i} paid=2");return 0;
  }
 }
 foreach(var v in step.ReactionVisuals??[])
  if(v.Effect.Kind=="palfx"&&v.Effect.State==5120)
  {
   if(v.Seat!=1||v.Effect.Time!=0||v.Effect.Values.Count!=1||v.Effect.Values["time"].AsInt!=1)throw new Exception("wrong get-up reset receipt");
   resetCount++;Console.WriteLine($"GETUP RESET {i}");
  }
 foreach(var e in cursor.Pair.Explods.Instances.Where(e=>e.RootVisual is {InitialBindTime:>0}))
 {
  var v=e.RootVisual!;var old=before.Pair.Explods.Instances.FirstOrDefault(x=>x.InstanceId==e.InstanceId);
  if(e.BindTime!=Math.Max(0,v.InitialBindTime-e.Time))throw new Exception("wrong finite bind clock");
  if(old==null&&e.Time>0||old is {BindTime:>0}&&e.Time>old.Time)
  {
   boundTicks++;
   float x=e.FloatAnchor?.WorldX(e.OffsetX,e.AnchorFacing)??(float)e.X.ToDouble(),y=e.FloatAnchor?.WorldY(e.OffsetY)??(float)e.Y.ToDouble();
   var root=e.Owner.Seat==0?a:b;int sign=(int)e.AnchorFacing;
   if(Math.Abs(x-root.X-e.OffsetX*sign)>.00002||Math.Abs(y+root.Y+e.OffsetY)>.00002)throw new Exception("finite root binding drift");
  }
  if(old is {BindTime:0}){detachedTicks++;if(e.X!=old.X||e.Y!=old.Y||e.FloatAnchor!=old.FloatAnchor)throw new Exception("detached effect moved");}
 }
 if(i>=15&&(a.State!=before.Left.Action.State||b.State!=before.Right.Action.State||cursor.Continuity!.Paid.Count!=before.Continuity!.Paid.Count||cursor.Pause!=before.Pause))
 Console.WriteLine($"{i} L={a.State}:{a.Time} R={b.State}:{b.Time} x={a.X}/{b.X} y={a.Y}/{b.Y} life={cursor.Continuity!.Life(1)} power={a.Power}/{b.Power} paid={cursor.Continuity.Paid.Count} damages={string.Join(",",cursor.Continuity.Paid.Select(p=>$"{p.Receipt.Damage}:{p.Receipt.Guarded}"))} pause={cursor.Pause?.Remaining}");
 if(i>command.Length+10&&a.State==0&&b.State==0&&cursor.Ground==null&&a.Control&&b.Control)
 {Console.WriteLine($"END {route}/{mode}/{spacing} chosen={selected} frames={i+1} life={cursor.Continuity!.Life(1)} payments={cursor.Continuity.Paid.Count} bound={boundTicks} detached={detachedTicks} damages={string.Join(",",cursor.Continuity.Paid.Select(p=>$"{p.Receipt.Damage}:{p.Receipt.Guarded}"))}");bool correct=mode=="whiff"?cursor.Continuity.Paid.Count==0:cursor.Continuity.Paid.Count>0&&cursor.Continuity.Paid.All(x=>x.Receipt.Guarded==guard);if(args.Contains("--expect-getup")&&(getupTicks==0||cursor.Continuity!.Paid.Count!=2||cursor.Continuity.Life(1)!=1200-(strong?54:61)-115))throw new Exception("missing exact getup closure");if(args.Contains("--expect-borrowed"))return 5;if(route.TrimEnd('s')=="dunk"&&guard&&(boundTicks!=9||detachedTicks==0))throw new Exception("missing authored 9-tick binding");if(args.Contains("--expect-reset")&&resetCount!=1)throw new Exception($"expected exactly one get-up reset, got {resetCount}");return selected&&correct?0:5;}
}
return 5;
