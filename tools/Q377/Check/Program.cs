using System.Security.Cryptography;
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
var bank=Path.Combine(args[0],"banks");var kr=Read(Path.Combine(bank,"0"));var ky=Read(Path.Combine(bank,"1"));
foreach(bool swap in new[]{false,true})
foreach(K punch in new[]{K.X,K.Y}){
 var p=new SourceImportedRoundProgram(swap?ky:kr,swap?kr:ky,new(-160,160));
 var c=p.Begin(-34,34,1);int owner=swap?1:0,seen=0,advances=0,frozen=0,paid=0;bool moved=false,retired=false,recovered=false,mutantRejected=false;
 K f=swap?K.Left:K.Right;
 var live=new HashSet<int>();
 for(int t=0;t<360;t++){
  K held=t switch{12=>K.Down,13=>K.Down|f,14=>f,15=>punch,_=>K.None};
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
  var r=p.StepMeteredCombat(c,input);
  var wire=SourceImportedRoundCheckpoint.Capture(c);
  var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
  Need(r.Status==replay.Status&&r.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"exact rollback");
  if(r.Status!=SourceImportedRoundStatus.Advanced){
   Need(wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)),"atomic refusal");
   Console.WriteLine($"blocked {swap}/{punch} frame {t}: {r.Reason}");
   break;
  }
  var next=r.After;var target=owner==0?next.Right:next.Left;
  var prior=c.Pair.Explods.Instances.ToDictionary(e=>e.InstanceId);
  foreach(var e in next.Pair.Explods.Instances.Where(e=>e.Owner.Seat==owner&&e.RootVisual is {PeerAnchor:true}&&e.BindTime==-1)){
   var v=e.RootVisual!;
   Need(v.Helper==null&&v.PeerNativeActorId==target.NativeActorId,"persistent peer native identity");
   var birth=live.Add(e.InstanceId);if(birth)seen++;
   if(!mutantRejected){
    var original=next.Pair.Explods;
    var forged=new SourceExplodsState(original.NextInstanceId,original.Instances.Select(z=>z.InstanceId==e.InstanceId?
      z with{RootVisual=v with{PeerNativeActorId=target.NativeActorId!.Value+1000}}:z).ToArray(),original.Removals,original.ExternalFightFx);
    try{_ = SourceUnifiedRootPairCheckpoint.Capture(next.Pair with{Explods=forged});}
    catch(ArgumentException){mutantRejected=true;}
    Need(mutantRejected,"wrong peer identity must fail checkpoint");
   }
   if(birth||prior.TryGetValue(e.InstanceId,out var old)&&e.Time==old.Time+1){
    int sign=e.AnchorFacing==Facing.Right?1:-1;
    var (pose,anchor)=SourceRootExplodTransaction.Project(target.Action.X+v.X*sign,-target.Action.Y-v.Y);
    Need(e.X==pose.X&&e.Y==pose.Y&&e.FloatAnchor==anchor,"bound effect final pose");
    advances++;
    if(prior.TryGetValue(e.InstanceId,out old))moved|=old.X!=e.X||old.Y!=e.Y;
   }else if(prior.TryGetValue(e.InstanceId,out old)){
    Need(e.Time==old.Time&&e.X==old.X&&e.Y==old.Y&&e.FloatAnchor==old.FloatAnchor,"frozen binding does not move");frozen++;
   }
  }
  retired|=live.Any(n=>!next.Pair.Explods.Instances.Any(e=>e.InstanceId==n));
  c=next;paid=c.Continuity!.Paid.Count;
  var a=owner==0?c.Left.Action:c.Right.Action;var b=owner==0?c.Right.Action:c.Left.Action;
  if(t>20&&a.Control&&b.Control&&a.State==0&&b.State==0){recovered=true;break;}
 }
 Need(seen>=2&&advances>=4&&moved&&paid>=1&&mutantRejected,$"persistent peer effects must really advance: {swap}/{punch} seen={seen} advances={advances} moved={moved} paid={paid}");
 Console.WriteLine($"PASS {swap}/{punch} effects={seen} advances={advances} frozen={frozen} moved={moved} retired={retired} paid={paid} frame={c.Left.Action.Frame} recovered={recovered} peerForgeryRejected={mutantRejected} states={c.Left.Action.State}/{c.Right.Action.State}");
 Need(recovered,"complete move and receiver recovery");
}
