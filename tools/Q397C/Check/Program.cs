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
 var p=new SourceImportedRoundProgram(swap?kr:te,swap?te:kr,new(-160,160));
 var c=p.Begin(-space,space,1,swap?0:1000,swap?1000:0);
 int seat=swap?1:0,stopped=0,initial=-1,peerTime=-1,peerAir=-1,frame0=-1,dmId=-1,dmNativeId=-1,helperBudget=-1,helperPause=-1,allocator=-1;
 bool complete=false;int snd=0,globalFrames=0;float px=0,py=0;
 var effects=new HashSet<int>();
 for(int t=0;t<100;t++){
  K f=swap?K.Left:K.Right,b=swap?K.Right:K.Left;
  K held=t switch{12=>K.Down,13=>b,14=>f,15=>button,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var step=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"super rollback");
  Need(JsonSerializer.Serialize(step.ReactionVisuals)==JsonSerializer.Serialize(replay.ReactionVisuals)&&JsonSerializer.Serialize(step.HelperSounds)==JsonSerializer.Serialize(replay.HelperSounds),"presentation receipt rollback");
  Need(step.Status==SourceImportedRoundStatus.Advanced,$"actual Terry super {button} {swap} {space} t={t}: {step.Reason}");
  bool was=c.SuperPause!=null;c=step.After;
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  if(dmId<0&&c.SuperPause is {} sp){
   Need(sp.OwnerSeat==seat&&sp.Remaining==28&&a.State==(button==K.X?3000:3010)&&a.Power==0,"actual super activation and separate power debit");
   var dm=c.Pair.Helpers!.Instances.Single(h=>h.Birth.Seat==seat&&h.Birth.SourceId==7000);
   Need(dm.Birth.EntryState==7000&&dm.Birth.CreatedFrame==sp.RequestedFrame&&dm.Birth.PauseMoveTime==999&&dm.Birth.SuperMoveTime==999,"same-tick authored DM helper");
   dmId=dm.Birth.InstanceId;dmNativeId=dm.Birth.NativeId;allocator=c.Pair.Helpers.NextInstanceId;helperBudget=dm.SuperBudget;helperPause=dm.PauseBudget;
   initial=a.Time;peerTime=d.Time;peerAir=d.AirTime;px=d.X;py=d.Y;frame0=c.Left.Action.Frame;
  }
  if(dmId>0){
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
    complete=true;break;
   }
  }
 }
 Need(complete,"Terry full source super-stop phase");
 Console.WriteLine($"CLOCK {button} {swap} {space} ticks={stopped} sourcePower=0 DM={dmId} effects={string.Join(',',effects)} sound={snd} global={globalFrames} newborns={c.Pair.Helpers!.NextInstanceId-allocator}");
}
