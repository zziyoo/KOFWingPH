using System.Security.Cryptography;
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
var bank=Path.Combine(args[0],"banks");var ze=Read(Path.Combine(bank,"3"));var te=Read(Path.Combine(bank,"4"));
foreach(bool swap in new[]{false,true}) {
 var p=new SourceImportedRoundProgram(swap?te:ze,swap?ze:te,new(-160,160));var c=p.Begin(-34,34,1);
 K f=swap?K.Left:K.Right;int dense=0;bool recovered=false;
 for(int t=0;t<360;t++){
  K held=t switch{12=>f,13=>K.Down,14=>K.Down|f,15=>K.X,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var wire=SourceImportedRoundCheckpoint.Capture(c);var r=p.StepMeteredCombat(c,input);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(r.Status==replay.Status&&r.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"exact rollback");
  if(r.Status!=SourceImportedRoundStatus.Advanced){
   Need(wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)),"atomic refusal");
   var a=swap?c.Right.Action:c.Left.Action;var b=swap?c.Left.Action:c.Right.Action;
   Console.WriteLine($"REFUSED {swap}/{t}: {r.Reason}; attacker={a.State}/{a.Time}/{a.Execution.StartedFrame}, receiver={b.State}/{b.Time}/{b.Execution.StateType} Y={b.Y} hitpause={c.Ground?.Reaction.ShakeTime}; paid={c.Continuity?.Paid.Count}; ground={System.Text.Json.JsonSerializer.Serialize(c.Ground)}");
   foreach(var x in r.Contacts??[])Console.WriteLine($"CONTACT id={x.Activation.Values.GetValueOrDefault("id")} state={x.Activation.State} site={x.Activation.Site} time={x.Activation.Time} seat={x.AttackerSeat} frame={x.Frame}");
   throw new Exception("Actual close DP must recover");
  }
  if(c.Ground is {Paid:false} prior&&r.After.Ground is {Paid:false} later&&prior.Receipt.Frame+1==later.Receipt.Frame){
   Need(prior.Receipt.HitDefId==1203&&later.Receipt.HitDefId==1204&&prior.AttackerFreeze==0&&!prior.Receipt.Guarded&&!later.Receipt.Guarded&&prior.Receipt.ReceiverShake==1,"actual native adjacent HitDef ids and unfrozen root");
   Need(r.After.Continuity!.Paid.Count==(c.Continuity?.Paid.Count??0)+1&&r.After.Continuity.Paid[^1].Receipt==prior.Receipt&&later.Receipt.ReceiverLifeBefore==prior.Receipt.ReceiverLifeAfter,"ordered old payment then new pending hit");
   dense++;Console.WriteLine($"DENSE {swap} frames={prior.Receipt.Frame}->{later.Receipt.Frame} IDs={prior.Receipt.HitDefId}->{later.Receipt.HitDefId}");
  }
  c=r.After;
  var a1=swap?c.Right.Action:c.Left.Action;var b1=swap?c.Left.Action:c.Right.Action;
  if(t>20&&a1.State==0&&a1.Control&&b1.State==0&&b1.Control&&b1.Y==0){recovered=true;break;}
 }
 Need(recovered&&dense==1&&c.Continuity!.Paid.Count==7&&c.Continuity.Paid.Select(p=>p.Receipt.HitDefId).SequenceEqual(Enumerable.Range(1200,7))&&c.Continuity.Paid.Sum(p=>p.Receipt.Damage)==172,"full dense recovery with seven distinct authored HitDefs");
 Console.WriteLine($"PASS {swap} frames={c.Left.Action.Frame} payments={c.Continuity!.Paid.Count} damage={c.Continuity.Paid.Sum(p=>p.Receipt.Damage)} dense={dense} ids={string.Join(",",c.Continuity.Paid.Select(p=>p.Receipt.HitDefId))}");
}
