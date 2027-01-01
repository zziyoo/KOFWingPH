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
var root=Path.Combine(args[0],args.Length>1?args[1]:"release-banks");
var zero=Read(Path.Combine(root,"3"));var defender=Read(Path.Combine(args[0],"banks","0"));
int ticks=0;
foreach(bool swap in new[]{false,true}){
 var p=new SourceImportedRoundProgram(swap?defender:zero,swap?zero:defender,new(-160,160));
 var c=p.Begin(-24,24,1);
 var visited=new HashSet<int>();
 for(int i=0;i<256;i++){
  K k=i==1?(swap?K.Left:K.Right)|K.Y:K.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:k,swap?k:K.None);
  var r=p.StepAirCombat(c,input);
  var q=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(r.Status==q.Status&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(q.After)),"rollback mismatch");
  ticks++;
  Need(r.Status==SourceImportedRoundStatus.Advanced,$"throw binding frame {i}: {r.Status} {r.Reason}");
  c=r.After;
  visited.Add((swap?c.Left.Action:c.Right.Action).State);
  if(i>=2&&i<49){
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
  if(i==48){
   var bad=swap?c with{Pair=c.Pair with{Left=c.Left with{Action=c.Left.Action with{X=c.Left.Action.X+1}}}}:
    c with{Pair=c.Pair with{Right=c.Right with{Action=c.Right.Action with{X=c.Right.Action.X+1}}}};
   bool rejects=false;try{p.StepAirCombat(bad,new(bad.Left.Action.Frame,K.None,K.None));}catch(ArgumentException){rejects=true;}
   Need(rejects,"forged bound coordinate accepted");
  }
  if(i==49){var shake=r.ReactionVisuals?.SingleOrDefault(v=>v.Effect.Kind=="envshake");Need(shake!=null&&shake.Seat==(swap?1:0)&&shake.Effect.Values["time"].AsInt==10&&shake.Effect.Values["ampl"].AsInt==3&&shake.Effect.Values["freq"].AsInt==90,"native envshake cue");var released=swap?c.Left.Action:c.Right.Action;Need(released.VelocityX==-10&&released.VelocityY==20&&released.Y>-100,"native release velocity not applied");}
  if(i==51){
   var pay=c.Continuity!.ThrowPayments?.Single()??throw new Exception("missing independent payment");
   Need(pay.Frame==input.Frame&&pay.IssuerSeat==(swap?1:0)&&pay.ReceiverId==(swap?17:64)&&pay.Effect.State==810&&pay.Effect.Time==49&&pay.Effect.Values["value"].AsInt==-187&&pay.Damage==187&&pay.LifeBefore==1200&&pay.LifeAfter==1013,"native source throw damage unpaid or wrong");
  }
  if(i>=52&&c.ThrowCapture==null)break;
 }
 var attacker=swap?c.Right.Action:c.Left.Action;var victim=swap?c.Left.Action:c.Right.Action;
 Need(visited.IsSupersetOf(new[]{820,822,5100,5110,5120,0})&&c.ThrowCapture==null&&victim.State==0&&victim.Control&&victim.BorrowedStateOwner==null&&victim.BorrowedAnimation==null,"throw did not restore own standing state");
 Need(c.Continuity!.Life(1-(swap?1:0)) < defender.Actions.Profile.Life,"source throw damage unpaid");
 Need(c.Continuity.Paid.Count==0&&c.Continuity.ThrowPayments?.Count==1,"throw fabricated or repeated payment");
 var fresh=new SourceImportedRoundProgram(swap?defender:zero,swap?zero:defender,new(-160,160));
 var saved=SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c));
 var nextInput=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 var n=p.StepAirCombat(c,nextInput);var replayed=fresh.StepAirCombat(saved,nextInput);
 Need(n.Status==SourceImportedRoundStatus.Advanced&&replayed.Status==n.Status&&
   SourceImportedRoundCheckpoint.Capture(n.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replayed.After))&&n.After.Continuity!.Life(swap?0:1)==1013,"recovered history or fresh restore mismatch");
 var forged=c with{Continuity=c.Continuity with{ThrowPayments=[c.Continuity.ThrowPayments![0] with{LifeAfter=1014}]}};
 bool rejected=false;
 try{fresh.StepAirCombat(forged,nextInput);}catch(ArgumentException){rejected=true;}
 Need(rejected,"forged historical throw payment accepted");
 Console.WriteLine($"PASS swap={swap} ticks={ticks} Life={c.Continuity.Life(swap?0:1)} states={string.Join(",",visited.Order())}");
}
