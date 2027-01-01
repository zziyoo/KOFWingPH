using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var bank=Path.Combine(args[0],"banks");var te=Read(Path.Combine(bank,"4"));var kr=Read(Path.Combine(bank,"0"));
foreach(K button in new[]{K.X,K.Y})
foreach(bool swap in new[]{false,true})
foreach(float space in new[]{34f,112f}){
 if(args.Contains("--first")&&(button!=K.X||swap||space!=34))continue;
 int routeIndex=(button==K.X?0:4)+(swap?2:0)+(space==34?0:1);
 int only=Array.IndexOf(args,"--case");if(only>=0&&routeIndex!=int.Parse(args[only+1]))continue;
 var p=new SourceImportedRoundProgram(swap?kr:te,swap?te:kr,new(-160,160));
 var c=p.Begin(-space,space,1,swap?0:1000,swap?1000:0);
 int seat=swap?1:0,stopped=0,initial=-1,peerTime=-1,peerAir=-1,frame0=-1,dmId=-1,dmNativeId=-1,helperBudget=-1,helperPause=-1,allocator=-1;
 bool complete=false,recovered=false,wave=false,active=false,shadow=false,shake=false;int flash=0;int snd=0,globalFrames=0;float px=0,py=0;
 var effects=new HashSet<int>(); string reason=""; var route=new List<string>(); int paid=0;
 for(int t=0;t<360;t++){
  K f=swap?K.Left:K.Right,b=swap?K.Right:K.Left;
  K held=t switch{12=>K.Down,13=>b,14=>f,15=>button,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var step=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"super rollback");
  Need(JsonSerializer.Serialize(step.ReactionVisuals)==JsonSerializer.Serialize(replay.ReactionVisuals)&&JsonSerializer.Serialize(step.HelperSounds)==JsonSerializer.Serialize(replay.HelperSounds),"presentation receipt rollback");
  if(step.Status!=SourceImportedRoundStatus.Advanced){
    Need(wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)),"atomic refusal");
    reason=$"t={t} {step.Status}: {step.Reason}";
    if(!args.Contains("--probe"))throw new Exception($"actual Terry super {button} {swap} {space}: {reason}");
    break;
  }
  bool was=c.SuperPause!=null;c=step.After;
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  if(dmId<0&&c.SuperPause is {} sp){
   Need(sp.OwnerSeat==seat&&sp.Remaining==28&&a.State==(button==K.X?3000:3010)&&a.Power==0,"actual super activation and separate power debit");
   var dm=c.Pair.Helpers!.Instances.Single(h=>h.Birth.Seat==seat&&h.Birth.SourceId==7000);
   Need(dm.Birth.EntryState==7000&&dm.Birth.CreatedFrame==sp.RequestedFrame&&dm.Birth.PauseMoveTime==999&&dm.Birth.SuperMoveTime==999,"same-tick authored DM helper");
   dmId=dm.Birth.InstanceId;dmNativeId=dm.Birth.NativeId;allocator=c.Pair.Helpers.NextInstanceId;helperBudget=dm.SuperBudget;helperPause=dm.PauseBudget;
   initial=a.Time;peerTime=d.Time;peerAir=d.AirTime;px=d.X;py=d.Y;frame0=c.Left.Action.Frame;
  }
  if(dmId>0&&!complete){
   foreach(var v in step.ReactionVisuals??[]){if(v.Seat==seat&&v.Effect.Kind=="assertspecial"&&v.Effect.Values.Values.Any(v=>v.Text=="GLOBALNOSHADOW")){Need(v.SourceOwner==te.Actions.Identity&&v.HelperInstanceId==dmId&&v.HelperNativeActorId==dmNativeId,"exact helper global assertion ownership");globalFrames++;}}
   foreach(var s in step.HelperSounds??[]){if(s.InstanceId==dmId&&s.Effect.Values["value.group"].AsInt==9&&s.Effect.Values["value.number"].AsInt==0){Need(s.NativeActorId==dmNativeId&&s.ActionOwner==te.Actions.Identity,"exact helper sound ownership");snd++;}}
   foreach(var e in c.Pair.Explods.Instances.Where(e=>e.Owner.HelperId==dmId)){
    effects.Add(e.Animation);
    if(e.Animation is 7005 or 7006)Need(e.RootVisual is {Screen:true,BackAnchor:true,RemoveOnGetHit:true} v&&v.ScreenRight==swap&&e.SuperMoveTime==-1,"actual back screen effects");
   }
  }
  if(was){
   stopped++;
   Need(d.Time==peerTime&&d.AirTime==peerAir&&d.X==px&&d.Y==py&&a.Time==initial+stopped&&a.Power==0&&c.Left.Action.Frame==frame0+stopped,"real moving owner and frozen peer");
   var dm=c.Pair.Helpers!.Instances.SingleOrDefault(h=>h.Birth.InstanceId==dmId);
   if(dm!=null)Need(dm.SuperBudget==helperBudget-stopped&&dm.PauseBudget==helperPause,"independent DM budget");
   if(c.SuperPause==null){
    Need(stopped==28&&dm==null&&effects.IsSupersetOf(new[]{7005,7006,7000,7001})&&snd==1&&globalFrames==29&&c.Pair.Helpers.NextInstanceId>allocator,"complete same-tick DM lifecycle, effects and sound");
    complete=true;
   }
  }
  if(complete){
   string states=$"{a.State}/{d.State}";
   if(route.Count==0||route[^1]!=states)route.Add(states);
   wave|=c.Pair.Helpers!.Instances.Any(h=>h.Birth.Seat==seat&&h.Birth.EntryState==3020);
   active|=c.Pair.Helpers.Instances.Any(h=>h.Birth.Seat==seat&&h.Birth.EntryState==3020&&h.Cursor.ActiveHit?.Values.GetValueOrDefault("attr").Text=="A,HP");
   shadow|=c.Pair.Explods.Instances.Any(e=>e.Owner.Seat==seat&&e.Animation==6040&&e.RootVisual?.ExplicitZeroShadow==true);
   shake|=(step.ReactionVisuals??[]).Any(v=>v.Seat==seat&&v.SourceOwner==te.Actions.Identity&&v.Effect.Kind=="envshake"&&v.Effect.Values["time"].AsInt==12&&v.Effect.Values["phase"].AsInt==95);
   flash+=(step.ReactionVisuals??[]).Count(v=>v.Seat==seat&&v.SourceOwner==te.Actions.Identity&&v.HelperInstanceId!=null&&v.HelperNativeActorId!=null&&v.Effect.Kind=="envcolor"&&v.Effect.Values["under"].AsInt==1&&v.Effect.Values["value"].AsInt==255);
   var receipts=c.Continuity!.Paid.Where(x=>x.Receipt.Helper is {EntryState:3020} h&&h.Seat==seat).ToArray();
   if(receipts.Length!=paid){paid=receipts.Length;Console.WriteLine($"PAID {button} {swap} {space} t={t} count={paid} dmg={string.Join(',',receipts.Select(x=>x.Receipt.Damage))}");}

   if(t>44&&a.State==0&&d.State==0&&a.Control&&d.Control&&(c.Ground==null||c.Ground.Recovered)&&
     !c.Pair.Helpers.Instances.Any(h=>h.Birth.Seat==seat&&h.Birth.EntryState==3020)){recovered=true;break;}
  }
 }
 if(args.Contains("--probe")){Console.WriteLine($"PROBE {button} {swap} {space} phase={complete} wave={wave} active={active} shadow={shadow} shake={shake} flash={flash} paid={paid} recovered={recovered} states={string.Join(',',route)} reason={reason}");continue;}
 Need(complete&&wave&&active&&shadow&&shake&&recovered,"Terry actual source super attack to standing");
 bool near=space==34;int expected=near?1:0;int damage=button==K.X?276:269;
 Need(paid==expected&&c.Continuity!.Paid.Count==expected&&flash==expected,"one native paid hit/flash near, no damage/flash on far whiff");
 Need(c.Continuity.Life(1-seat)==kr.Actions.Profile.Life-(near?damage:0),"exact final receiver life");
 if(near){
  var r=c.Continuity!.Paid.Single().Receipt;
  Need(r.Helper is {EntryState:3020,SourceId:3000} h&&h.CreatorState==(button==K.X?3000:3010)&&
   r.AttackerState==3020&&r.AttackerSeat==seat&&r.ProjectileInstance==null&&!r.Guarded&&r.Fall&&r.Damage==damage&&
   r.ReceiverLifeBefore-r.ReceiverLifeAfter==damage&&r.ReceiverState==5000&&r.MeterDamage!=null,"authenticated single HP source receipt, damage and launch");
  Need(new[]{5000,5030,5050,5100,5110,5120}.All(st=>route.Any(s=>s.EndsWith("/"+st))),"source launch, fall, landing and get-up");
 }else Need(route.All(s=>s.EndsWith("/0")),"no fake far receiver state");

 Console.WriteLine($"FULL {button} {swap} {space} ticks={stopped} sourcePower=0 DM={dmId} effects={string.Join(',',effects)} sound={snd} global={globalFrames} paid={paid} life={c.Continuity!.Life(1-seat)} flash={flash} worldFrames={c.Left.Action.Frame-1}");
}
