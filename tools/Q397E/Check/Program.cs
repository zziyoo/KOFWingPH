using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;

static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static void Rejected(Action test,string why){try{test();}catch(ArgumentException){return;}throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var bank=Path.Combine(args[0],"banks");var ky=Read(Path.Combine(bank,"1"));var ru=Read(Path.Combine(bank,"2"));
foreach(K button in new[]{K.X,K.Y})
foreach(bool swap in new[]{false,true})
foreach(float space in new[]{34f,112f}){
 if(args.Contains("--first")&&(button!=K.X||swap||space!=34))continue;
 var p=new SourceImportedRoundProgram(swap?ru:ky,swap?ky:ru,new(-160,160));
 var c=p.Begin(-space,space,1,swap?0:1000,swap?1000:0);
 int seat=swap?1:0,stopped=0,activeTime=-1,frozenTime=-1,frozenAir=-1,frame0=-1;
 float frozenX=0,frozenY=0; bool began=false,complete=false,recovered=false,helper=false,attack=false,palette=false,overrideSeen=false;int bindings=0;string reason="";var route=new List<string>();int paid=0,helperStops=0,helperRequests=0,randomEffects=0,hitFlash=0;
 var ids=new HashSet<int>(); var visuals=new Dictionary<string,int>();
 int movingHelpers=0,frozenHelpers=0,fxTicks=0; bool removeFlag=false;
 for(int t=0;t<360;t++){
  K f=swap?K.Left:K.Right,b=swap?K.Right:K.Left;
  K held=t switch{12=>f,13=>b,14=>f,15=>button,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var step=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"super rollback");
  if(step.Status!=SourceImportedRoundStatus.Advanced){
   Need(wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)),"atomic refusal");
   reason=$"t={t} {step.Status}: {step.Reason}";
   if(!args.Contains("--probe")&&!args.Contains("--launch"))throw new Exception(reason);
   break;
  }
  Need(JsonSerializer.Serialize(step.ReactionVisuals)==JsonSerializer.Serialize(replay.ReactionVisuals)&&JsonSerializer.Serialize(step.HelperSounds)==JsonSerializer.Serialize(replay.HelperSounds),"presentation receipt rollback");
  var before=c;bool was=c.SuperPause!=null;c=step.After;
  if(!complete)foreach(var v in step.ReactionVisuals??[]){
   if(v.Effect.Kind is "superpause" or "envcolor" or "assertspecial"){
    Need(v.Seat==seat&&v.SourceOwner==ky.Actions.Identity,"source-owned visual receipt");
    visuals[v.Effect.Kind]=visuals.GetValueOrDefault(v.Effect.Kind)+1;
   }
  }
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  if(!began&&c.SuperPause is {} sp){
   Need(sp.OwnerSeat==seat&&sp.Remaining==32&&a.State==2000&&a.Power==0&&c.Continuity!.Paid.Count==0,"source activation and actual debit");
   Need(c.Pair.Helpers!.Instances.Any(h=>h.Birth.Seat==1-seat&&h.Birth.SourceId==31250),"real Rugal helper");
   Rejected(()=>SourceImportedRoundCheckpoint.Capture(c with{SuperPause=sp with{Remaining=33}}),"forged super pause remaining");
   began=true;activeTime=a.Time;frozenTime=d.Time;frozenAir=d.AirTime;frozenX=d.X;frozenY=d.Y;frame0=c.Left.Action.Frame;
  }
  if(began&&!complete)foreach(var e in c.Pair.Explods.Instances.Where(x=>x.Owner.Seat==seat)){
   ids.Add(e.Animation);
   if(e.Animation==2005){Need(e.SuperMoveTime==-1&&e.RootVisual?.RemoveOnGetHit==true,"actual legacy Explod flag");removeFlag=true;}
  }
  if(was&&!complete){
   stopped++;
   foreach(var old in before.Pair.Helpers!.Instances){
    var next=c.Pair.Helpers!.Instances.Single(h=>h.Birth.InstanceId==old.Birth.InstanceId);
    Need(next.Cursor.Frame==old.Cursor.Frame+1&&next.SuperBudget==Math.Max(0,old.SuperBudget-1)&&next.PauseBudget==old.PauseBudget,"independent original helper super clock");
    if(old.SuperBudget==0){Need(next.Cursor.Time==old.Cursor.Time&&next.Cursor.AirTime==old.Cursor.AirTime,"zero-budget helper freeze");frozenHelpers++;}
    else movingHelpers++;
   }
   foreach(var old in before.Pair.Explods.Instances.Where(e=>e.Animation==2005&&e.Owner.Seat==seat)){
    var next=c.Pair.Explods.Instances.Single(e=>e.InstanceId==old.InstanceId);
    Need(next.Time==old.Time+1,"legacy indefinite Explod moves through super");fxTicks++;
   }
   Need(d.Time==frozenTime&&d.AirTime==frozenAir&&d.X==frozenX&&d.Y==frozenY&&a.Time==activeTime+stopped&&a.Power==0&&c.Continuity!.Paid.Count==0,
       "real owner-moving/peer-frozen ticks");
   Need(c.Left.Action.Frame==frame0+stopped,"true world frame");
   if(c.SuperPause==null){Need(stopped==32&&ids.Contains(2005)&&ids.Contains(7000)&&ids.Contains(7010),"all 32 ticks and authored Explod births");complete=true;}
  }
  if(complete){
   if(before.SuperPause is {Helper:not null} stop){
    helperStops++;
    Need(c.SuperPause==null&&before.Ground is {Paid:true} bg&&c.Ground is {Paid:true} ng&&
      ng.ScriptedFreezeTicks==bg.ScriptedFreezeTicks+1&&ng.Reaction==bg.Reaction,"one world-only helper SuperPause tick");
    foreach(int s in new[]{0,1}){
     var prev=s==0?before.Left.Action:before.Right.Action;var cur=s==0?c.Left.Action:c.Right.Action;
     Need(cur.Frame==prev.Frame+1&&cur.Time==prev.Time&&cur.AirTime==prev.AirTime&&cur.X==prev.X&&cur.Y==prev.Y,"both roots frozen");
    }
    var old=before.Pair.Helpers!.Instances.Single(h=>h.Birth==stop.Helper);
    var next=c.Pair.Helpers!.Instances.Single(h=>h.Birth==stop.Helper);
    Need(old.SuperBudget==0&&next.SuperBudget==0&&next.Cursor.Time==old.Cursor.Time&&next.Cursor.AirTime==old.Cursor.AirTime&&
      next.Contact==old.Contact&&next.PauseBudget==old.PauseBudget,"issuing HP helper frozen without consuming normal pause budget");
    foreach(var h in before.Pair.Helpers.Instances.Where(h=>h.Birth!=stop.Helper)){
     var n=c.Pair.Helpers.Instances.Single(a=>a.Birth==h.Birth);
     Need(n.SuperBudget==Math.Max(0,h.SuperBudget-1)&&n.PauseBudget==h.PauseBudget,"independent other helper super clock");
    }
   }
   if(c.SuperPause is {Helper:not null} helperStop){
    helperRequests++;
    Need(helperStop.OwnerSeat==seat&&helperStop.Helper.EntryState==2020&&helperStop.Remaining==1&&
     (step.ReactionVisuals??[]).Any(v=>v.Effect.Kind=="superpause"&&v.HelperInstanceId==helperStop.Helper.InstanceId&&
      v.HelperNativeActorId==helperStop.Helper.NativeId&&v.SourceOwner==ky.Actions.Identity&&v.Effect.Values["sound"].AsInt==-1),
      "source-authenticated silent helper SuperPause request");
   }
   hitFlash+=(step.ReactionVisuals??[]).Count(v=>v.Effect.Kind=="envcolor"&&v.HelperInstanceId!=null&&v.SourceOwner==ky.Actions.Identity&&v.Effect.Values["under"].AsInt==0);
   foreach(var e in c.Pair.Explods.Instances.Where(e=>e.CreatedFrame==input.Frame&&e.RootVisual?.RandomOffset!=null)){
    var v=e.RootVisual!;var rnd=v.RandomOffset!;randomEffects++;
    Need(e.Owner.Seat==seat&&e.SourceId==-1&&v.Helper!=null&&v.PeerAnchor&&rnd.ExtentX==100&&rnd.ExtentY==100&&
      rnd.OffsetX is >=-50 and <=50&&rnd.OffsetY is >=-50 and <=50&&v.X==rnd.OffsetX&&v.Y==-50+rnd.OffsetY&&
      e.Animation is 4130 or 4135,"authored randomized P2 peer effects with actual sampled offsets");
   }
   string states=$"{a.State}/{d.State}";
   if(route.Count==0||route[^1]!=states)route.Add(states);
   helper|=c.Pair.Helpers!.Instances.Any(h=>h.Birth.Seat==seat&&h.Birth.EntryState==2020);
   attack|=c.Pair.Helpers!.Instances.Any(h=>h.Birth.Seat==seat&&h.Birth.EntryState==2020&&h.Cursor.ActiveHit?.Values.GetValueOrDefault("attr").Text=="A,HP");
   palette|=(step.ReactionVisuals??[]).Any(v=>v.Seat==seat&&v.SourceOwner==ky.Actions.Identity&&v.Effect.Kind=="palfx"&&v.Effect.Values["time"].AsInt==27&&v.Effect.Values["mul.2"].AsInt==180&&v.Effect.Values["add"].AsInt==230);
   foreach(var h in c.Pair.Helpers.Instances.Where(h=>h.Birth.Seat==seat&&h.Birth.EntryState==2020)){
    overrideSeen|=h.HitOverride is {Time:-1} o&&o.Source.Values["attr"].Text=="SCA,NT,ST,HT,NA,SA,HA,NP,SP,HP"&&
      h.HitBy?.Any(s=>s.Exclusion&&s.Postures==7&&s.Attacks==0)==true;
    if(h.Cursor.Time<=21&&a.State==2010){
     Need(h.Cursor.X==a.X+a.Facing*60&&h.Cursor.Y==a.Y,$"authored one-tick parent bind after root update/push t={t} helper=({h.Cursor.X},{h.Cursor.Y}) root=({a.X},{a.Y}) face={a.Facing} helperTime={h.Cursor.Time}");
     bindings++;
    }
   }
   var receipts=c.Continuity!.Paid.Where(x=>x.Receipt.Helper is {EntryState:2020} h&&h.Seat==seat).ToArray();
   if(receipts.Length!=paid){paid=receipts.Length;Console.WriteLine($"PAID {button} {swap} {space} t={t} count={paid} dmg={string.Join(',',receipts.Select(x=>x.Receipt.Damage))}");}
   if(t>60&&a.State==0&&d.State==0&&a.Control&&d.Control&&(c.Ground==null||c.Ground.Recovered)&&
      !c.Pair.Helpers.Instances.Any(h=>h.Birth.Seat==seat&&h.Birth.EntryState==2020)){recovered=true;break;}
  }
 }
 if(args.Contains("--probe")){Console.WriteLine($"PROBE {button} {swap} {space} phase={complete} palette={palette} helper={helper} attack={attack} override={overrideSeen} bindings={bindings} helperStops={helperStops} requests={helperRequests} random={randomEffects} flash={hitFlash} paid={paid} recovered={recovered} pending={c.Ground?.Receipt.Damage} states={string.Join(',',route)} reason={reason}");continue;}
 if(args.Contains("--launch")){
  Need(complete&&palette&&helper&&attack&&overrideSeen&&bindings>0,"source super follow-up launch and bound protected HP helper");
  if(recovered){
   Need(c.Continuity!.Paid.Count==0&&c.Continuity.Life(1-seat)==ru.Actions.Profile.Life,"genuine whiff and neutral recovery");
  }else{
   Need(reason.Contains("superpause")&&c.Ground is {Paid:false,Receipt:{Guarded:false,ReceiverState:5000,Helper:{EntryState:2020}}},"actual first contact, next source SuperPause explicitly unlinked");
   Need(c.Continuity!.Paid.Count==0&&c.Continuity.Life(1-seat)==ru.Actions.Profile.Life,"no fabricated payment at source refusal");
  }
  Console.WriteLine($"LAUNCH {button} {swap} {space} pending={c.Ground?.Receipt.Damage} bindings={bindings} recovered={recovered} reason={reason}");
  continue;
 }
 Need(complete&&helper&&attack&&palette&&overrideSeen&&bindings>0&&recovered,"Kyo actual source super attack to standing");
 bool near=space==34;
 Need(paid==(near?1:0)&&c.Continuity!.Paid.Count==paid&&c.Continuity.Life(1-seat)==ru.Actions.Profile.Life-(near?125:0),"one real damage payment or genuine far whiff");
 if(near){
  var r=c.Continuity!.Paid.Single().Receipt;
  Need(r.Helper is {EntryState:2020,SourceId:2000,CreatorState:2010}&&r.AttackerState==2020&&r.Damage==125&&!r.Guarded&&r.Fall&&
   r.ReceiverLifeBefore-r.ReceiverLifeAfter==125&&helperStops>0&&helperStops==helperRequests&&randomEffects>0&&hitFlash==1,
   "original 125 damage, source helper stop and randomized hits");
 }else Need(helperRequests==0&&helperStops==0&&randomEffects==0&&hitFlash==0,"no synthetic far contact effects");
 Need(complete&&removeFlag&&fxTicks==32&&movingHelpers+frozenHelpers>=32,"full source superpause phase");
 Need(visuals.GetValueOrDefault("superpause")==1&&visuals.GetValueOrDefault("envcolor")==3&&visuals.GetValueOrDefault("assertspecial")>0,"original visual receipts");

 Console.WriteLine($"FULL {button} {swap} {space} ticks={stopped} sourcePower=0 effects={string.Join(',',ids)} movingHelpers={movingHelpers} frozenHelpers={frozenHelpers} fxTicks={fxTicks} visual={string.Join(',',visuals)} paid={paid} life={c.Continuity!.Life(1-seat)} helperStops={helperStops} randomEffects={randomEffects} hitFlash={hitFlash} worldFrames={c.Left.Action.Frame-1}");
}
