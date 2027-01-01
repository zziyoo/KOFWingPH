using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;

static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static void Reject(Action action){try{action();}catch(ArgumentException){return;}throw new Exception("unbounded initial power");}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var bank=Path.Combine(args[0],"banks");var roles=Enumerable.Range(0,5).Select(i=>Read(Path.Combine(bank,i.ToString()))).ToArray();
var init=new SourceImportedRoundProgram(roles[1],roles[4],new(-160,160));
Reject(()=>init.Begin(-34,34,1,-1,0));
Reject(()=>init.Begin(-34,34,1,0,-1));
Reject(()=>init.Begin(-34,34,1,roles[1].Actions.Profile.PowerMax+1,0));
Reject(()=>init.Begin(-34,34,1,0,roles[4].Actions.Profile.PowerMax+1));
var zero=init.Begin(-34,34,1);
Need(SourceImportedRoundCheckpoint.Capture(zero).SequenceEqual(SourceImportedRoundCheckpoint.Capture(init.Begin(-34,34,1,0,0))),"unchanged default start");
var full=init.Begin(-34,34,1,roles[1].Actions.Profile.PowerMax,roles[4].Actions.Profile.PowerMax);
Need(full.Left.Action.Power==roles[1].Actions.Profile.PowerMax&&full.Right.Action.Power==roles[4].Actions.Profile.PowerMax,"bounded max");
var mixed=init.Begin(-34,34,1,1000,1234);
Need(mixed.Left.Action.Power==1000&&mixed.Right.Action.Power==1234&&mixed.Left.Action.State==0&&mixed.Right.Action.State==0,"independent meter and unchanged standing state");
Need(SourceImportedRoundCheckpoint.Capture(mixed).SequenceEqual(SourceImportedRoundCheckpoint.Capture(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(mixed)))),"initial power rollback");
Console.WriteLine("INITIAL POWER: bounded and independent, unchanged default and rollback");
foreach(int role in new[]{1,4})
foreach(K button in new[]{K.X,K.Y})
foreach(bool swap in new[]{false,true})
foreach(float space in new[]{34f,112f})
foreach(int power in new[]{0,1000}){
 int peer=(role+1)%5,seat=swap?1:0;
 var p=new SourceImportedRoundProgram(swap?roles[peer]:roles[role],swap?roles[role]:roles[peer],new(-160,160));
 var c=p.Begin(-space,space,1,swap?0:power,swap?power:0);
 K f=swap?K.Left:K.Right,b=swap?K.Right:K.Left;
 int target=role==1?2000:button==K.X?3000:3010;
 bool selected=false,advanced=false,completed=false,debited=false;
 string reason="";int ticks=0;
 for(int t=0;t<360;t++){
  K held=t switch{12=>role==1?f:K.Down,13=>b,14=>f,15=>button,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var step=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(step.Status==replay.Status&&step.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(step.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"meter source rollback");
  if(step.Status!=SourceImportedRoundStatus.Advanced){
   Need(wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)),"atomic non-admission");
   reason=step.Reason??"";
   selected|=reason.Contains("State "+target+",",StringComparison.Ordinal);
   break;
  }
  c=step.After;ticks++;
  var a=swap?c.Right.Action:c.Left.Action;var d=swap?c.Left.Action:c.Right.Action;
  advanced|=a.State==target;selected|=advanced;debited|=advanced&&a.Power<power;
  if(t>18&&a.State==0&&d.State==0&&a.Control&&d.Control){completed=true;break;}
 }
 Need(power==0?!selected&&completed: selected,"actual super selection must respect source meter prerequisite");
 Console.WriteLine($"ROUTE {role} {button} {swap} {space} power={power} selected={selected} entered={advanced} debited={debited} completed={completed} tick={ticks} reason={reason}");
 if(power!=0&&!args.Contains("--probe"))Need(advanced&&debited&&completed,"full funded super route required");
}
