using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var root=Path.Combine(args[0],args.Length>1?args[1]:"bind-banks");
var zero=Read(Path.Combine(root,"3"));var defender=Read(Path.Combine(args[0],"banks","0"));
int ticks=0;
foreach(bool swap in new[]{false,true}){
 var p=new SourceImportedRoundProgram(swap?defender:zero,swap?zero:defender,new(-160,160));
 var c=p.Begin(-24,24,1);
 for(int i=0;i<49;i++){
  K k=i==1?(swap?K.Left:K.Right)|K.Y:K.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:k,swap?k:K.None);
  var r=p.StepAirCombat(c,input);
  var q=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(r.Status==q.Status&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(q.After)),"rollback mismatch");
  ticks++;
  Need(r.Status==SourceImportedRoundStatus.Advanced,$"throw binding frame {i}: {r.Status} {r.Reason}");
  c=r.After;
  if(i>=2){
   var a=swap?c.Right.Action:c.Left.Action;var b=swap?c.Left.Action:c.Right.Action;
   Need(c.ThrowCapture!=null&&a.State==810&&b.State==820&&b.BorrowedStateOwner==a.Identity&&b.BorrowedAnimation?.Owner==a.Identity&&
    a.Time==i-1&&b.Time==a.Time&&b.Animation==820&&a.Animation==810,"wrong source clocks or ownership");
   var (offset,y)=i switch{
    <7=>(50,0),<32=>(52,-120),<36=>(50,-115),<40=>(45,-125),<43=>(45,-128),<46=>(8,-145),_=>(-8,-100)};
   Need(Math.Abs((b.X-a.X)*a.Facing-offset)<.001&&Math.Abs(b.Y-a.Y-y)<.001,"wrong native bound coordinates");
   Need(c.Ground==null&&c.Continuity?.Paid.Count==0,"early damage");
   var timeline=c.ThrowCapture!.Timeline??throw new Exception("missing throw timeline");
   Need(timeline.Inputs.Count==i-1,"timeline frame continuity");
   bool binds=i<32||i is 32 or 36 or 40 or 43 or 46;
   Need(binds?timeline.LastBind is {} e&&e.State==810&&e.Time==i-2&&e.Values["time"].AsInt==1&&e.Values["x"].AsFloat==offset&&e.Values["y"].AsFloat==y:
       timeline.LastBind==null,"actual TargetBind site or one-tick expiry");
  }
 }
 var saved=SourceImportedRoundCheckpoint.Capture(c);
 var bad=swap?c with{Pair=c.Pair with{Left=c.Left with{Action=c.Left.Action with{X=c.Left.Action.X+1}}}}:
  c with{Pair=c.Pair with{Right=c.Right with{Action=c.Right.Action with{X=c.Right.Action.X+1}}}};
 bool rejected=false;
 try {p.StepAirCombat(bad,new(bad.Left.Action.Frame,K.None,K.None));}catch(ArgumentException){rejected=true;}
 Need(rejected,"forged bound target coordinate admitted");
 var stop=p.StepAirCombat(c,new(c.Left.Action.Frame,K.None,K.None));
 Need((stop.Status is SourceImportedRoundStatus.SourceRefused or SourceImportedRoundStatus.ContactPending)&&saved.SequenceEqual(SourceImportedRoundCheckpoint.Capture(stop.After)),"unlinked release not atomic");
 Console.WriteLine($"PASS swap={swap} ticks={ticks} next={stop.Status} {stop.Reason}");
}
