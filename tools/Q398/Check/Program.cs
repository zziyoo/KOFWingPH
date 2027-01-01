using System.Security.Cryptography;
using System.Reflection;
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
var bank=Path.Combine(args[0],"banks");var terry=Read(Path.Combine(bank,"4"));var kriz=Read(Path.Combine(bank,"0"));
// Diagnostic source-mode boundary only; not the native full intro or combat handoff.
foreach(bool swap in new[]{false,true}){
 if(args.Contains("--first")&&swap)continue;
 int seat=swap?1:0;
 var p=new SourceImportedRoundProgram(swap?kriz:terry,swap?terry:kriz,new(-160,160));
 var c=p.Begin(-34,34,1);var pair=new SourceUnifiedRootPairProgram(swap?kriz:terry,swap?terry:kriz);
 var actor=typeof(SourceImportedRoundProgram).GetMethod("Actor",BindingFlags.NonPublic|BindingFlags.Instance)!;
 var facts=typeof(SourceImportedRoundProgram).GetMethod("LiveFacts",BindingFlags.NonPublic|BindingFlags.Instance)!;
 int selectedPalette=args.Contains("--extra-palette")?7:10;
 K[] grant=[K.Up,K.None,K.Up,K.Down,K.None,K.Down,K.Up,K.Down];
 K[] kain=[K.Down,K.None,K.Down,K.Up,K.None,K.Up,K.Down,K.Up];
 var input=new Dictionary<int,K>();
 void Schedule(int start,K[] raw){for(int i=0;i<raw.Length;i++)input[start+i]=raw[i];}
 Schedule(5,grant);Schedule(16,kain);Schedule(27,grant);input[39]=K.Start;
 int switches=0;var sounds=new List<int>();
 for(int t=0;t<43;t++){
  int phase=t<5?0:t<41?1:2;
  SourceLiveRouteActor A(int n){
   var a=(SourceLiveRouteActor)actor.Invoke(p,new object?[]{n,n==0?c.Left:c.Right,c.Pair.Explods,null,null,null,null})!;
   return a with{Body=a.Body with{Palette=n==seat?selectedPalette:1}};
  }
  SourceActionFacts F(int n)=>((SourceActionFacts)facts.Invoke(p,new object?[]{n,c,null})!) with{RoundState=phase,PalNo=n==seat?selectedPalette:1,SharedRandom=c.Pair.Random};
  var l=A(0);var r=A(1);var lf=F(0);var rf=F(1);var k=input.GetValueOrDefault(t);
  var li=new SourceCommandSample(swap?K.None:k,c.Left.Action.Facing);var ri=new SourceCommandSample(swap?k:K.None,c.Right.Action.Facing);
  var wire=SourceImportedRoundCheckpoint.Capture(c);int Mode(SourceImportedRoundCursor x)=>(swap?x.Right:x.Left).Action.Execution.Variables["var(10)"];
  int old=Mode(c);
  var next=pair.Step(c.Pair,l,r,li,ri,lf,rf);
  var replay=pair.Step(SourceImportedRoundCheckpoint.Restore(wire).Pair,l,r,li,ri,lf,rf);
  Need(next.Status==replay.Status&&next.Reason==replay.Reason&&SourceUnifiedRootPairCheckpoint.Capture(next.After).SequenceEqual(SourceUnifiedRootPairCheckpoint.Capture(replay.After)),"exact source pair rollback");
  Console.WriteLine($"OPEN {swap} {t} phase={phase} status={next.Status} reason={next.Reason} {next.RefusedPhase}:{next.RefusedLine}");
  if(next.Status!=SourceUnifiedRootStatus.Advanced){Need(wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(c with{Pair=next.After})),"atomic refusal");throw new Exception("source opening refused");}
  c=c with{Pair=next.After};
  int mode=Mode(c);
  if(mode!=old)switches++;
  sounds.AddRange((next.HelperSteps??[]).Where(h=>h.Birth.Seat==seat&&h.Birth.SourceId==7600).SelectMany(h=>h.Action.Effects.Where(e=>e.Kind=="playsnd"&&e.Values["value.group"].AsInt==14).Select(e=>e.Values["value.number"].AsInt)));
  Need(c.Pair.MusicSuppressed==(phase<2),"per-tick global music assertion");
  if(t==1)Need(mode==1,"native initial mode");
  if(t==12||t==34)Need(mode==2,"native Grant command");
  if(t==23)Need(mode==1,"native Kain command");
  if(t==39)Need(c.Pair.Helpers!.Instances.All(h=>h.Birth.Seat!=seat||h.Birth.SourceId!=7600),"native start retirement");
  Console.WriteLine($"mode={mode} state={c.Left.Action.State}/{c.Right.Action.State} helpers={string.Join(',',c.Pair.Helpers!.Instances.Select(h=>$"{h.Birth.Seat}/{h.Birth.SourceId}:{h.Birth.NativeId}/{h.Birth.ParentNativeId}:{h.Cursor.Time}:{h.Cursor.State}"))}");
 }
 Need(ModeEnd()==2&&switches==4&&sounds.SequenceEqual(new[]{10,11,10,1}),"source mode and sound receipts");
 int ModeEnd()=>(swap?c.Right:c.Left).Action.Execution.Variables["var(10)"];
 Console.WriteLine($"FULL diagnostic swap={swap} frames=43 mode={ModeEnd()} switches={switches} sound={string.Join(',',sounds)}");
}
