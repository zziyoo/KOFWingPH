using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
int N(string s)=>int.Parse(s,CultureInfo.InvariantCulture);
uint B(string s)=>BitConverter.SingleToUInt32Bits(float.Parse(s,CultureInfo.InvariantCulture));
void Check(bool b,string label){if(!b)throw new InvalidDataException(label);}
var program=SourceAdmittedRouteProgram.Load(args[0]);
int cases=0,frames=0,prefix=0,tail=0,restores=0,rejects=0,closed=0,retries=0;
void Reject(Action a){try{a();throw new InvalidDataException("unsupported operation accepted");}catch(ArgumentException){rejects++;}catch(JsonException){rejects++;}}
var ordinary=BattleState.CreateDefault();
var ordinaryBytes=BattleCheckpoint.Write(ordinary);
Check(ordinaryBytes.SequenceEqual(BattleCheckpoint.Write(BattleCheckpoint.Read(ordinaryBytes))),"ordinary checkpoint changed");
Console.WriteLine("ordinary checkpoint SHA "+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(ordinaryBytes)));
foreach(var file in args.Skip(1)){
 var rows=File.ReadLines(file).Where(l=>l.StartsWith("Q80 ")).Select(l=>l.Split(' ',StringSplitOptions.RemoveEmptyEntries).Skip(2).ToDictionary(x=>x.Split('=',2)[0],x=>x.Split('=',2)[1].Split('/'))).ToArray();
 int begin=Array.FindIndex(rows,r=>N(r["A"][0])==1550);
 var prior=rows[begin-1];int seat=N(Path.GetFileName(Path.GetDirectoryName(file)!).Split('-')[^1]);
 var root=new SourceAdmittedRouteEntry(program.Archive,N(prior["A"][9]),B(prior["A"][5]),B(prior["D"][5]),N(prior["D"][1]),Convert.ToHexString(rows[(begin-8)..(begin+1)].Select(r=>checked((byte)N(r["input"][0]))).ToArray()),2,0,0,true,true,true,true,0,0,0);
 var sim=BattleSimulation.ForAdmittedRoute(program,root,seat);
 var session=new BattleSession(sim.CreateAdmittedRouteStart(),simulation:sim);
 var initial=session.CurrentState;
 Reject(()=>new BattleSimulation().Step(initial,FrameInput.Empty(0)));
 Reject(()=>sim.Step(ordinary,FrameInput.Empty(0)));
 Reject(()=>session.StepExact(1,i=>FrameInput.Empty(i)));
 Check(session.CurrentState==initial&&session.Scheduler.TotalSteps==0,"invalid input partially committed");
 bool done=false;
 for(int i=begin;i<rows.Length;i++){
  var r=rows[i];var a=r["A"];var d=r["D"];int raw=N(r["input"][0]),other=N(r["input"][1]);
  int frame=session.CurrentState.Frame;
  var input=seat==0?new FrameInput(frame,(InputBits)raw,(InputBits)other):new FrameInput(frame,(InputBits)other,(InputBits)raw);
  if(frame==0||session.CurrentState.SourceAdmittedRoute!.Receipt.Tail?.Ticks==0)
  {
   var before=session.CurrentState;
   var left=sim.Step(before,input);var right=sim.Step(before,input);
   Check(BattleCheckpoint.Write(left.State).SequenceEqual(BattleCheckpoint.Write(right.State))&&session.CurrentState==before,"pure same-frame retry");
   retries++;
  }
  session.StepExact(1,k=>input);
  var s=session.CurrentState;var linked=s.SourceAdmittedRoute??throw new InvalidDataException("lost admitted route host");
  var receipt=linked.Receipt;frames++;
  Check(s.Frame==frame+1&&receipt.Frame==s.Frame&&session.LastCommittedStep!.AdvancedExactlyOneFrame,"simulation frame clock");
  Check(s.Fighter(seat).PositionX==SourceFloat32.Project(B(a[5]))&&s.Fighter(1-seat).PositionX==SourceFloat32.Project(B(d[5])),"world carrier pose");
  Check(s.Fighter(seat).Facing==(N(a[9])==1?Facing.Right:Facing.Left)&&s.Fighter(1-seat).Facing==(N(d[9])==1?Facing.Right:Facing.Left),"seat mapping");
  if(receipt.Tail==null||receipt.Tail.Ticks==0){
   prefix++;
   var x=receipt.Front.Attacker;var y=receipt.Front.Receiver;
   Check(x.State==N(a[0])&&x.Time==N(a[1])&&x.Animation==N(a[2])&&x.Element==N(a[10])&&x.DrawElement==N(a[11])&&x.X==B(a[5])&&x.VX==B(a[6])&&x.Pause==N(r["pause"][0]),"native actor front");
   Check(y.State==N(d[0])&&y.Time==N(d[1])&&y.Animation==N(d[2])&&y.Posture==N(d[4])&&y.Element==N(d[10])&&y.DrawElement==N(d[11])&&y.X==B(d[5])&&y.Y==B(d[7])&&y.VX==B(d[6])&&y.VY==B(d[8])&&y.Shake==N(r["shake"][0])&&y.HitTime==N(r["hit"][0]),"native receiver front");
  } else {
   tail++;var t=receipt.Tail;var x=t.Peer;var y=t.Pair.Receiver;var o=t.Owned;
   Check(x.State==N(a[0])&&x.Time==N(a[1])&&x.Animation==N(a[2])&&x.Element==N(a[10])&&x.X==B(a[5])&&x.Y==B(a[7])&&x.VX==B(a[6])&&x.Pause==N(r["pause"][0]),"native actor tail");
   if(o==null)Check(y.State==N(d[0])&&y.Time==N(d[1])&&y.Animation==N(d[2])&&y.Element==N(d[10])&&y.X==B(d[5])&&y.Y==B(d[7])&&y.VX==B(d[6])&&y.VY==B(d[8]),"native borrowed receiver");
   else {
    Check(o.State==N(d[0])&&o.Time==N(d[1])&&o.Animation==N(d[2])&&o.Element==N(d[10])&&o.X==B(d[5])&&o.Y==B(d[7])&&o.Control==bool.Parse(d[3])&&o.Posture==N(d[4]),"native owned receiver");
    var masks=r["wake1"].Select(N).ToArray();Check(o.Mask0==masks[0]&&o.Time0==masks[1]&&o.Mask1==masks[2]&&o.Time1==masks[3],"native protection");
   }
  }
  if(frame%12==0||receipt.Tail?.Ticks==0||receipt.Complete){
   byte[] bytes=BattleCheckpoint.Write(s);
   var restored=sim.ReadAdmittedRouteCheckpoint(bytes);
   Check(BattleCheckpoint.Write(restored).SequenceEqual(bytes)&&restored.SourceAdmittedRoute==s.SourceAdmittedRoute,"checkpoint replay");
   Reject(()=>BattleCheckpoint.Read(bytes));
   session=new BattleSession(restored,simulation:sim);restores++;
  }
  if(receipt.Complete){
   var final=session.CurrentState;Reject(()=>session.StepExact(1));
   Check(session.CurrentState==final&&session.Scheduler.TotalSteps==0,"terminal input partially committed");
   Reject(()=>sim.ReadAdmittedRouteCheckpoint(BattleCheckpoint.Write(ordinary)));
   var altered=s with{SourceAdmittedRoute=linked with{Receipt=receipt with{RootIdentity="wrong"}}};
   Reject(()=>sim.Step(altered,FrameInput.Empty(s.Frame)));
   var alteredFighters=s.Fighters.ToArray();
   alteredFighters[seat]=alteredFighters[seat] with{PositionX=alteredFighters[seat].PositionX+FixedPoint.FromInt(1)};
   var forgedCarrier=new BattleState(s.Frame,alteredFighters,s.StateVersion){SourceAdmittedRoute=linked};
   Reject(()=>BattleCheckpoint.Write(forgedCarrier));
   Reject(()=>sim.Step(forgedCarrier,FrameInput.Empty(s.Frame)));
   var wrongSeat=BattleSimulation.ForAdmittedRoute(program,root,1-seat);
   Reject(()=>wrongSeat.ReadAdmittedRouteCheckpoint(BattleCheckpoint.Write(s)));
   done=true;closed++;break;
  }
 }
 Check(done,"route did not return");cases++;
}
Check(cases==10&&prefix==494&&tail==1016&&closed==10,"native coverage differs");
Console.WriteLine($"{cases} BattleSimulation/BattleSession routes, {frames} ticks ({prefix}+{tail}), {restores} checkpoint replays, {rejects} refusals, {retries} pure retries, {closed} complete returns");
