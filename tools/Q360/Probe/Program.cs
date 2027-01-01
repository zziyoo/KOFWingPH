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
var kyo=Read(Path.Combine(root,"1"));var kriz=Read(Path.Combine(root,"0"));var zero=Read(Path.Combine(args[0],"banks","3"));
foreach(var route in new[]{(actor:kyo,key:K.Y),(actor:kriz,key:K.Y),(actor:kriz,key:K.B)}){
 foreach(bool swap in new[]{false,true}){
  var defender=ReferenceEquals(route.actor,kyo)?kriz:zero;int start=ReferenceEquals(route.actor,kyo)?24:18;var p=new SourceImportedRoundProgram(swap?defender:route.actor,swap?route.actor:defender,new(-160,160));var c=p.Begin(-start,start,1);
  bool stopped=false;
  for(int i=0;i<60;i++){
   K k=i==1?(swap?K.Left:K.Right)|route.key:i==2?(swap?K.Left:K.Right):K.None;
   var r=p.StepAirCombat(c,new(c.Left.Action.Frame,swap?K.None:k,swap?k:K.None));
   if(i<4||r.Status!=SourceImportedRoundStatus.Advanced)Console.WriteLine($"route={route.actor.Actions.Definition} {route.key} swap={swap} i={i} status={r.Status} reason={r.Reason} states={r.After.Left.Action.State}/{r.After.Right.Action.State} contacts={r.Contacts.Count}");
   if(r.Status!=SourceImportedRoundStatus.Advanced){
    Need(SourceImportedRoundCheckpoint.Capture(c).SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)),"source blocker did not stop atomically");
    if(ReferenceEquals(route.actor,kyo))Need(i==2&&r.Status==SourceImportedRoundStatus.ContactPending&&c.ThrowCapture!=null&&r.Reason!.Contains("secondary activation"),"expected authored strike after captured Kyo throw");
    else Need(i==46&&r.Status==SourceImportedRoundStatus.SourceRefused&&c.ThrowCapture!=null&&r.Reason!.Contains("targetstate",StringComparison.OrdinalIgnoreCase)&&c.Continuity!.ThrowPayments?.Count==1,"old bank missing actual TargetState");
    stopped=true;break;
   }
   c=r.After;
  }
  Need(stopped,"missing known next source boundary");
 }
}
