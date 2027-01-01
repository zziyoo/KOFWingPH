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


foreach(bool swap in args.Contains("--quick")?new[]{false}:new[]{false,true})foreach(K key in args.Contains("--heavy-diagnostic")?new[]{K.B}:new[]{K.A})foreach(float space in args.Contains("--quick")?new[]{112f}:new[]{34f,112f}){
 var p=new SourceImportedRoundProgram(swap?ky:kr,swap?kr:ky,new(-160,160));var c=p.Begin(-space,space,1);
 K back=swap?K.Right:K.Left;int seen=0;bool selected=false,complete=false;var reactions=new HashSet<int>();
 for(int t=0;t<360;t++){
  K held=t switch{12=>K.Down,13=>back,14=>key,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var step=p.StepMeteredCombat(c,input);
  var replay=args.Contains("--quick")?step:p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After))&&JsonSerializer.Serialize(step.ReactionVisuals)==JsonSerializer.Serialize(replay.ReactionVisuals),"exact root shake rollback");
  if(step.Status!=SourceImportedRoundStatus.Advanced)Console.WriteLine(JsonSerializer.Serialize(new{step.Status,step.Reason,step.Contacts,step.Decisions}));
  Need(step.Status==SourceImportedRoundStatus.Advanced,$"source attack must advance: {swap} {key} {space} frame={t} {step.Reason}");c=step.After;
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;selected|=a.State is 1040 or 1041;reactions.Add(d.State);
  foreach(var x in step.ReactionVisuals??[])if(x.Effect.Kind=="envshake"){
   var e=x.Effect;
   Need(x.Seat==(swap?1:0)&&x.SourceOwner==kr.Actions.Identity&&e.State==(key==K.A?1040:1041)&&e.Values["time"].AsInt==12&&e.Values["ampl"].AsInt==4&&e.Values["freq"].AsInt==85&&!e.Values.ContainsKey("phase"),"root source shake exact owner/time/amplitude/frequency");
   seen++;Console.WriteLine($"SHAKE {swap} {key} {space} t={t} state={a.State} line={e.Line}");
  }
  if(t>19&&selected&&a.State==0&&d.State==0&&a.Control&&d.Control&&c.ThrowCapture==null){
   Need(c.Continuity!.Paid is {Count:1}&&c.Continuity.Paid[0].Receipt is {ReceiverState:5070,Damage:65,FallFacts:{Recover:false}}&&c.Continuity.Life(swap?0:1)==935&&new[]{5070,5071,5110,5120}.All(reactions.Contains),"native trip shake, flight, down and getup; one payment");
   complete=true;Console.WriteLine($"COMPLETE {swap} {key} {space} t={t} paid={c.Continuity!.Paid.Count} states={string.Join(',',reactions)} damage={1000-c.Continuity.Life(swap?0:1)}");break;
  }
 }
 Need(selected&&seen==1&&complete,"source root shake once and both standing recovery");
}
