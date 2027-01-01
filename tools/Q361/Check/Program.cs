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
var kriz=Read(Path.Combine(root,"0"));var zero=Read(Path.Combine(args[0],"banks","3"));
int ticks=0;
foreach(K key in new[]{K.Y,K.B})
foreach(bool swap in new[]{false,true}){
 var p=new SourceImportedRoundProgram(swap?zero:kriz,swap?kriz:zero,new(-160,160));var c=p.Begin(-18,18,1);
 bool captured=false;var visited=new HashSet<int>();
 for(int i=0;i<240;i++){
  K k=i==1?(swap?K.Left:K.Right)|key:i==2?(swap?K.Left:K.Right):K.None;
  var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:k,swap?k:K.None);
  var r=p.StepAirCombat(c,input);var q=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
  Need(r.Status==q.Status&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(q.After)),"rollback mismatch");
  ticks++;Need(r.Status==SourceImportedRoundStatus.Advanced,$"Kriz throw i={i}: {r.Status} {r.Reason}");c=r.After;
  var a=swap?c.Right.Action:c.Left.Action;var b=swap?c.Left.Action:c.Right.Action;visited.Add(b.State);captured|=c.ThrowCapture!=null;
  if(i<6||i is 8 or 12 or 34 or 36 or 38 or 41 or 46||captured&&c.ThrowCapture==null)Console.WriteLine($"key={key} swap={swap} i={i} a={a.State}/{a.Time} x={a.X} face={a.Facing} b={b.State}/{b.Time} x={b.X} y={b.Y} vx={b.VelocityX} vy={b.VelocityY} pending={b.ThrowEntryPending} pay={c.Continuity?.ThrowPayments?.Count??0}");
  if(i==2)Need(a.State==810&&b.State==820&&a.ThrowEntryPending&&b.ThrowEntryPending&&c.ThrowCapture!.Hit.Values["hitpausedefender"].AsInt==3&&c.ThrowCapture.ReceiverInitialFreeze==2,"actual capture");
  if(i is 3 or 4)Need(a.Time==i-2&&b.Time==0&&b.ThrowEntryPending&&b.BorrowedAnimation==null,"asymmetric native hitpause clocks");
  if(i==5)Need(a.Time==3&&b.Time==1&&!b.ThrowEntryPending&&b.BorrowedAnimation?.Owner==a.Identity&&a.Power==60,"delayed borrowed header and issuer power");
  if(i is 3 or 8 or 12 or 34 or 36 or 41){
   var (x,y)=i switch{3=>(25,0),8=>(25,-140),12=>(10,-155),34=>(10,-90),36=>(5,0),_=>(8,0)};
   var bind=c.ThrowCapture!.Timeline!.LastBind;
   Need(bind!=null&&bind.Values["x"].AsFloat==x&&bind.Values["y"].AsFloat==y&&(b.X-a.X)*a.Facing==x&&b.Y-a.Y==y,"actual native bind geometry");
  }
  if(i==4)Need(c.ThrowCapture!.Timeline!.LastBind==null&&(b.X-a.X)*a.Facing==25,"one-frame binding expired during freeze");
  if(i==8)Need(a.Facing==(swap?-1:1)*(key==K.B?-1:1),"actual B throw turn");
  if(i==36){
   var effects=c.Pair.Explods.Instances.Where(e=>e.CreatedFrame==input.Frame&&e.Animation is 7040 or 7045).OrderBy(e=>e.Animation).ToArray();
   Need(effects.Length==2&&effects.All(e=>e.RootVisual is {PeerAnchor:true,X:5,Y:10})&&effects[0].RootVisual!.SpritePriority==-1&&effects[1].RootVisual!.SpritePriority==6,"native two P2 effects");
  }
  if(i==38){
   var shake=r.ReactionVisuals?.SingleOrDefault(v=>v.Effect.Kind=="envshake");
   Need(shake!=null&&shake.Effect.Values["time"].AsInt==10&&shake.Effect.Values["ampl"].AsInt==3&&shake.Effect.Values["freq"].AsInt==90,"actual shake cue");
  }
  if(i==41){
   var payment=c.Continuity!.ThrowPayments!.Single();
   Need(payment.Frame==input.Frame&&payment.Effect.State==810&&payment.Effect.Time==38&&payment.Effect.Values["value"].AsInt==-95&&payment.ReceiverId==(swap?17:64),"source actual payment frame and target");
  }
  if(i==46){
   var target=c.ThrowCapture!.Timeline!.LastTargetState;
   Need(target!=null&&target.State==810&&target.Time==43&&target.Values["value"].AsInt==821&&b.State==5101&&b.PreviousState==821&&b.BorrowedStateOwner==null&&b.BorrowedAnimation==null&&b.VelocityX==-5&&Math.Abs(b.VelocityY+4.1f)<.001,"actual ordered TargetState to own bounce");
  }
  if(captured&&c.ThrowCapture==null)break;
 }
 var victim=swap?c.Left.Action:c.Right.Action;
 Need(captured&&c.ThrowCapture==null&&victim.State==0&&victim.Control&&victim.BorrowedStateOwner==null&&visited.Contains(5101)&&visited.Contains(5110)&&visited.Contains(5120),"Kriz throw incomplete");
 var pay=c.Continuity!.ThrowPayments!.Single();Need(pay.Damage==95&&pay.LifeBefore==1500&&pay.LifeAfter==1405&&c.Continuity.Paid.Count==0,"throw payment");
 var restored=SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c));
 var fresh=new SourceImportedRoundProgram(swap?zero:kriz,swap?kriz:zero,new(-160,160));
 var nextInput=new SourceImportedRoundInput(c.Left.Action.Frame,K.None,K.None);
 var n=p.StepAirCombat(c,nextInput);var qn=fresh.StepAirCombat(restored,nextInput);
 Need(n.Status==SourceImportedRoundStatus.Advanced&&qn.Status==n.Status&&SourceImportedRoundCheckpoint.Capture(n.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(qn.After))&&qn.After.Continuity!.Life(swap?0:1)==1405,"post-completion fresh proof");
 var forged=c with{Continuity=c.Continuity with{ThrowPayments=[pay with{LifeAfter=1406}]}};
 bool rejected=false;try{fresh.StepAirCombat(forged,nextInput);}catch(ArgumentException){rejected=true;}
 Need(rejected,"forged payment accepted");
 Console.WriteLine($"PASS key={key} swap={swap} ticks={ticks} life={c.Continuity.Life(swap?0:1)}");
}
