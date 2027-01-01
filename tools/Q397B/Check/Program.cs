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
 var p=new SourceImportedRoundProgram(swap?ru:ky,swap?ky:ru,new(-160,160));
 var c=p.Begin(-space,space,1,swap?0:1000,swap?1000:0);
 int seat=swap?1:0,stopped=0,activeTime=-1,frozenTime=-1,frozenAir=-1,frame0=-1;
 float frozenX=0,frozenY=0; bool began=false,complete=false;
 var ids=new HashSet<int>(); var visuals=new Dictionary<string,int>();
 int movingHelpers=0,frozenHelpers=0,fxTicks=0; bool removeFlag=false;
 for(int t=0;t<100;t++){
  K f=swap?K.Left:K.Right,b=swap?K.Right:K.Left;
  K held=t switch{12=>f,13=>b,14=>f,15=>button,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var step=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"super rollback");
  Need(step.Status==SourceImportedRoundStatus.Advanced,$"actual super {button} {swap} {space} t={t}: {step.Reason}");
  Need(JsonSerializer.Serialize(step.ReactionVisuals)==JsonSerializer.Serialize(replay.ReactionVisuals),"visual receipt rollback");
  var before=c;bool was=c.SuperPause!=null;c=step.After;
  foreach(var v in step.ReactionVisuals??[]){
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
  if(began)foreach(var e in c.Pair.Explods.Instances.Where(x=>x.Owner.Seat==seat)){
   ids.Add(e.Animation);
   if(e.Animation==2005){Need(e.SuperMoveTime==-1&&e.RootVisual?.RemoveOnGetHit==true,"actual legacy Explod flag");removeFlag=true;}
  }
  if(was){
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
   if(c.SuperPause==null){Need(stopped==32&&ids.Contains(2005)&&ids.Contains(7000)&&ids.Contains(7010),"all 32 ticks and authored Explod births");complete=true;break;}
  }
 }
 Need(complete&&removeFlag&&fxTicks==32&&movingHelpers+frozenHelpers>=32,"full source superpause phase");
 Need(visuals.GetValueOrDefault("superpause")==1&&visuals.GetValueOrDefault("envcolor")==3&&visuals.GetValueOrDefault("assertspecial")>0,"original visual receipts");

 Console.WriteLine($"CLOCK {button} {swap} {space} ticks={stopped} sourcePower=0 effects={string.Join(',',ids)} movingHelpers={movingHelpers} frozenHelpers={frozenHelpers} fxTicks={fxTicks} visual={string.Join(',',visuals)}");
}
