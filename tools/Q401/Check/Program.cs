using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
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
static K Input(string step,int facing){
 K f=facing>0?K.Right:K.Left,b=facing>0?K.Left:K.Right;
 return step switch{"D"=>K.Down,"F"=>f,"B"=>b,"DF"=>K.Down|f,"DB"=>K.Down|b,"U"=>K.Up,
 "a"=>K.A,"b"=>K.B,"x"=>K.X,"y"=>K.Y,"c"=>K.C,"z"=>K.Z,_=>throw new ArgumentException(step)};
}
var root=Path.Combine(args[0],"banks");var banks=Enumerable.Range(0,5).Select(i=>Read(Path.Combine(root,i.ToString()))).ToArray();
int cases=0,frames=0,full=0,hit=0,nohit=0,unselected=0,blocked=0,horizon=0,verified=0;
bool quick=args.Contains("--quick"),both=args.Contains("--both"),strict=args.Contains("--strict");
bool funded=args.Contains("--funded-supers"),zeroControls=args.Contains("--zero-super-controls");
Need(!(funded&&zeroControls),"choose funded matrix or zero controls");
static bool MeteredSuper(int i,string raw)=>i==1&&(raw is "~F,B,F,x" or "~F,B,F,y")||
 i==4&&(raw is "~D,B,F,x" or "~D,B,F,y");
int only=Array.IndexOf(args,"--role");int role=only>=0?int.Parse(args[only+1]):-1;
foreach(int i in Enumerable.Range(0,5)){
 if(role>=0&&i!=role)continue;
 using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,i.ToString(),"source-command-bank.json")));
 var motions=doc.RootElement.GetProperty("commands").EnumerateArray()
  .Where(c=>c.GetProperty("origin").GetString()=="character")
  .Select(c=>Regex.Replace(c.GetProperty("raw").GetString()!,"\\s+",""))
  .Where(r=>Regex.IsMatch(r,@"^~(?:D|F|B)(?:,(?:DF|DB|D|F|B)){1,4},[abxy]$")&&!Regex.IsMatch(r,@"D,(?:DF,)?F,D,(?:DF,)?F|D,B,D,B|D,F,D,B|B,D,F,B,D,F"))
  .Distinct().OrderBy(r=>r,StringComparer.Ordinal).ToArray();
 if(zeroControls)motions=motions.Where(x=>MeteredSuper(i,x)).ToArray();
 if(quick)motions=motions.Where(x=>x is "~D,DF,F,x" or "~D,DF,F,y" or "~D,DF,F,a" or "~D,DF,F,b" or "~F,D,DF,x" or "~D,DB,B,a").ToArray();
 var filter=Array.IndexOf(args,"--motion");
 if(filter>=0)motions=motions.Where(x=>x==args[filter+1]).ToArray();
 var peer=(i+1)%5;
 foreach(string raw in motions)
 foreach(bool swap in both?new[]{false,true}:new[]{false})
 foreach(float space in new[]{34f,112f}){
  var p=new SourceImportedRoundProgram(swap?banks[peer]:banks[i],swap?banks[i]:banks[peer],new(-160,160));
  int initialPower=funded&&MeteredSuper(i,raw)?1000:0;
  var c=p.Begin(-space,space,1,swap?0:initialPower,swap?initialPower:0);var schedule=new List<K>();
  string[] steps=raw.TrimStart('~').Split(',');
  foreach(var step in steps)schedule.Add(Input(step,swap?-1:1));
  int seat=swap?1:0;var states=new List<int>();var receiverStates=new List<int>();var channelRequests=new List<(int Frame,string Kind,int Actor)>();bool selected=false,debited=false;string outcome="horizon",reason="";int start=-1;
  for(int t=0;t<360;t++){
   var held=t>=12&&t-12<schedule.Count?schedule[t-12]:K.None;
   var input=new SourceImportedRoundInput(c.Left.Action.Frame,swap?K.None:held,swap?held:K.None);
   var r=p.StepMeteredCombat(c,input);
   bool terminal=r.Status!=SourceImportedRoundStatus.Advanced;
   if(strict||terminal||t==12+schedule.Count||r.After.Continuity?.Paid.Count!=c.Continuity?.Paid.Count||r.After.ThrowCapture==null!=(c.ThrowCapture==null)){
     var wire=SourceImportedRoundCheckpoint.Capture(c);
     var replay=p.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(wire),input);
     Need(r.Status==replay.Status&&r.Reason==replay.Reason&&SourceImportedRoundCheckpoint.Capture(r.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"exact rollback");
     Need(JsonSerializer.Serialize(r.RootSounds)==JsonSerializer.Serialize(replay.RootSounds),"root sound receipts rollback");
     if(terminal)Need(wire.SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)),"atomic refusal");
     verified++;
   }
   if(terminal){
    var a0=seat==0?c.Left.Action:c.Right.Action;var d0=seat==0?c.Right.Action:c.Left.Action;
    Console.WriteLine($"REFUSAL t={t} A={a0.State}/{a0.Time}/{a0.Execution.StateType}/{a0.Execution.MoveType} D={d0.State}/{d0.Time}/{d0.Execution.StateType}/{d0.Execution.MoveType} pos={d0.X},{d0.Y} vel={d0.VelocityX},{d0.VelocityY} pending={d0.ReactionEntryPending} owner={d0.BorrowedStateOwner}");
    Console.WriteLine(JsonSerializer.Serialize(c.Ground));
    outcome=r.Status.ToString();reason=r.Reason??"";break;
   }
   c=r.After;frames++;
   foreach(var sound in r.RootSounds??[])
    if(sound.Seat==seat&&sound.Effect.Values.GetValueOrDefault("channel").AsInt==28)
    {
      Need(sound.ActionOwner==banks[i].Actions.Identity,"sound source owner");
      if(sound.Effect.Kind=="playsnd")Need(sound.Effect.Values["loop"].AsInt==1,"authored loop");
      channelRequests.Add((t,sound.Effect.Kind,sound.NativeActorId));
    }
   var a=seat==0?c.Left.Action:c.Right.Action;var d=seat==0?c.Right.Action:c.Left.Action;
   if(states.Count==0||states[^1]!=a.State)states.Add(a.State);
   if(receiverStates.Count==0||receiverStates[^1]!=d.State)receiverStates.Add(d.State);
   if(a.Power<initialPower)debited=true;
   if(a.Execution.MoveType=="A"&&a.State>=1000&&a.State<5000){selected=true;if(start<0)start=t;}
   bool quiet=(c.Projectiles?.Instances.Count??0)==0&&c.Pair.Helpers?.Instances.Any(h=>h.Cursor.ActiveHit!=null)!=true;
   if(t>15+schedule.Count&&a.Control&&d.Control&&a.State==0&&d.State==0&&c.ThrowCapture==null&&c.Trade==null&&quiet){
     outcome=!selected?"unselected":(c.Continuity!.Paid.Count+(c.Continuity.ThrowPayments?.Count??0)>0||c.Continuity.CompletedThrowTimeline is {Released:true})?"hit":"whiff";break;
   }
  }
  if(zeroControls)Need(outcome=="unselected"&&!selected&&!debited,"zero meter must not select super");
  if(initialPower>0)Need(selected&&debited&&(outcome=="hit"||outcome=="whiff"),"funded super must select, debit and complete");
  cases++;if(outcome=="hit"){full++;hit++;}else if(outcome=="whiff"){full++;nohit++;}else if(outcome=="unselected")unselected++;else if(outcome=="horizon")horizon++;else blocked++;
  var aEnd=seat==0?c.Left.Action:c.Right.Action;var dEnd=seat==0?c.Right.Action:c.Left.Action;
  if(args.Contains("--q400")&&i==2&&raw is "~F,DF,D,DB,B,x" or "~F,DF,D,DB,B,y")
  {
    Need(selected&&channelRequests.Count>=1&&channelRequests[0]==(27,"playsnd",swap?64:17),"authored local loop start");
    if(space==112&&raw.EndsWith(",x",StringComparison.Ordinal))
      Need(outcome=="whiff"&&aEnd.Control&&dEnd.Control&&c.Continuity!.Paid.Count==0&&
        channelRequests.SequenceEqual(new[]{(27,"playsnd",swap?64:17),(43,"stopsnd",swap?64:17)}),"complete local sound-stop whiff and zero payments");
    else
      Need(outcome=="SourceRefused"&&reason.Contains("ordered airborne TargetState receiver",StringComparison.Ordinal)&&
        c.Ground is {Paid:false,Receipt:{HitDefId:1200,Priority:7,Guarded:false,Damage:0,Fall:true}}&&
        c.Continuity!.Paid.Count==0&&dEnd.ReactionEntryPending,"explicit delayed capture boundary, no duplicate payment");
  }
  if(args.Contains("--q401")&&i==3&&raw=="~F,D,DF,y")
  {
    Need(selected&&aEnd.State==0&&dEnd.State==0&&aEnd.Control&&dEnd.Control,"complete both roots");
    var receipts=c.Continuity!.Paid.Select(r=>r.Receipt).ToArray();
    Need(receipts.Select(r=>r.HitDefId).SequenceEqual(space==34?new[]{1300,1301,1302,1303,1304,1305}:Array.Empty<int>()),"six distinct native activations or far whiff");
    if(space==34)
      Need(outcome=="hit"&&receipts.Skip(2).All(r=>r.Fall&&r.AirType!=0)&&
        receiverStates.Contains(1005)&&receiverStates.Contains(5100)&&receiverStates.Contains(5110)&&receiverStates.Contains(5120),"authored repeated air launch, foreign end and recovery");
    else Need(outcome=="whiff"&&!receiverStates.Contains(1005),"far whiff has no foreign receiver");
  }
  Console.WriteLine("CHANNEL "+string.Join(",",channelRequests));
  Console.WriteLine("PAYMENTS "+string.Join(",",c.Continuity?.Paid.Select(x=>$"{x.Receipt.HitDefId}:{x.Receipt.Damage}:{x.Receipt.Fall}")??[]));
  if(args.Contains("--q399")&&i==2&&raw is "~F,DF,D,DB,B,a" or "~F,DF,D,DB,B,b")
   {
     Need(selected&&aEnd.State==0&&dEnd.State==0&&aEnd.Control&&dEnd.Control,"both roots recover");
     bool heavy=raw.EndsWith(",b",StringComparison.Ordinal);
     var receipts=c.Continuity!.Paid.Select(r=>r.Receipt).ToArray();
     int[] expected=space==34?(heavy?[1450,1451,1452,1453]:[1400,1401,1402]):heavy?[1453]:[];
     Need(receipts.Select(r=>r.HitDefId).SequenceEqual(expected)&&outcome==(expected.Length>0?"hit":"whiff"),"original exact HitDef payment sequence");
     if(space==34)
     {
       Need(receiverStates.Contains(1420)&&receiverStates.Contains(1421)&&receiverStates.Contains(5100)&&receiverStates.Contains(5110)&&receiverStates.Contains(5120),"native shake launch, floor/getup");
       Need(receipts.Single(r=>r.HitDefId==(heavy?1452:1402)) is {Fall:false,YVelocity:<0,FallFacts:{Valid:true,Elapsed:0}},"nonfall launch original GHV");
       if(heavy)Need(receipts[^1].Fall&&receiverStates.Contains(5020),"fourth authored aerial hit");
     }
     else Need(!receiverStates.Contains(1420)&&!receiverStates.Contains(1421),"far route must not borrow shake launch");
   }
   Console.WriteLine(JsonSerializer.Serialize(new{role=i,peer,swap,space,command=raw,initialPower,debited,outcome,reason,selected,start,states,receiverStates,paid=c.Continuity?.Paid.Count??0,throwPaid=c.Continuity?.ThrowPayments?.Count??0,captureCompleted=c.Continuity?.CompletedThrowTimeline is {Released:true},frame=c.Left.Action.Frame,a=aEnd.State,d=dEnd.State}));
 }
}
Console.WriteLine($"MATRIX cases={cases} frames={frames} full={full} hit={hit} whiff={nohit} unselected={unselected} blocked={blocked} horizon={horizon} verified={verified}");
