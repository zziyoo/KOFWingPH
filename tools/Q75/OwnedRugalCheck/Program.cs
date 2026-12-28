using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Eq<T>(T a,T b,string label){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{label}: {a} != {b}");}
static uint B(float x)=>BitConverter.SingleToUInt32Bits(x);
static float F(uint x)=>BitConverter.UInt32BitsToSingle(x);
var p=SourceRugalOwnedSession.Parse(File.ReadAllBytes(args[0]),File.ReadAllBytes(args[1]),File.ReadAllBytes(args[2]),File.ReadAllBytes(args[3]),File.ReadAllBytes(args[4]));
int steps=0,visits=0,births=0,moves=0,rejected=0,hostSteps=0;
var stage=new StageDefinition(-500,500,0,40);
var host=BattleSimulation.ForRugalOwned(p,stage);
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(bool mirror in new[]{false,true})foreach(int palette in new[]{1,11})
{
 int facing=seat==0?1:-1;float x=-100*facing,peer=100*facing,vel=0;
 var f=p.Start(seat,x,peer,mirror,seed,palette,80);
 var bs=host.CreateRugalOwnedStart(seat,x,peer,mirror,seed,palette,80);
 int prior=0,time=0,air=0,anim=0;long rng=seed;
 var dirs=Enumerable.Repeat(0,5).Concat(Enumerable.Repeat(1,18)).Concat(Enumerable.Repeat(0,14)).Concat(Enumerable.Repeat(-1,18)).Concat(Enumerable.Repeat(0,14)).Concat(Enumerable.Repeat(1,18)).Concat(Enumerable.Repeat(0,14));
 foreach(int dir in dirs)
 {
  int state=dir==0?0:20;
  if(state!=prior)time=0;
  if(state==20)vel=2.4140625f*dir;
  else if(MathF.Abs(vel)<2||time==4)vel=0;
  var raw=dir==0?InputBits.None:dir*facing==1?InputBits.Right:InputBits.Left;
  var a=p.Step(f,raw);
  var input=new FrameInput(bs.Frame,seat==0?raw:InputBits.None,seat==1?raw:InputBits.None);
  var wire=BattleCheckpoint.Write(bs);
  var h=host.Step(bs,input);
  var repeat=BattleSimulation.ForRugalOwned(p,stage).Step(BattleCheckpoint.Read(wire),input);
  if(!BattleCheckpoint.Write(h.State).SequenceEqual(BattleCheckpoint.Write(repeat.State))||!wire.SequenceEqual(BattleCheckpoint.Write(bs)))
      throw new Exception("BattleSimulation checkpoint mismatch");
  Eq(JsonSerializer.Serialize(h.RugalOwnedSchedule),JsonSerializer.Serialize(a),"actual host vs session");
  Eq(JsonSerializer.Serialize(h.RugalOwnedSchedule),JsonSerializer.Serialize(repeat.RugalOwnedSchedule),"host restored receipt");
  Eq(h.State.Fighter(1-seat).Health,mirror?1000:1200,"stationary peer life");
  if(h.Contacts.Count!=0||h.Events.Count!=0)throw new Exception("unexpected contact");
  bs=h.State;hostSteps++;
  var json=JsonSerializer.Serialize(f);var b=p.Step(JsonSerializer.Deserialize<SourceRugalOwnedFrame>(json)!,raw);
  Eq(JsonSerializer.Serialize(a),JsonSerializer.Serialize(b),"restored step");Eq(JsonSerializer.Serialize(f),json,"immutable");
  Eq(a.GapBefore,B((peer-x)*facing),"actual owner-relative gap");Eq(a.Global.Visited,472,"negative order count");
  x+=vel*facing;vel*=.85f;if(MathF.Abs(vel)<1)vel=0;
  Eq(a.After.Motion.PositionX,B(x),"authored owner physical motion");Eq(a.After.Motion.VelocityX,B(vel),"authored friction");
  Eq(a.After.Motion.State,state,"state");Eq(a.After.Motion.Time,++time,"body clock");
  int wanted=dir==0?0:dir==1?20:21;if(anim!=wanted){anim=wanted;air=0;}air=(air==(anim==0?148:64)?0:air)+1;
  Eq(a.After.Motion.Animation,anim,"AIR");Eq(a.After.Motion.AirTime,air,"AIR clock");
  Eq(a.After.Global.FloatBank[2],B(F(a.GapBefore)-8),"fractional source gap");
  Eq(a.After.Motion.Var30,a.After.Global.IntBank[30],"same tick root bank");Eq(a.After.Motion.Var30,80,"actual GameTime latch");
  Eq(a.Motion.ImmunityTicks,0,"global bank suppresses stale immunity");
  for(int k=0;k<3;k++)rng=rng*16807%int.MaxValue;
  Eq(a.After.Global.Random.Seed,(int)rng,"shared root RNG");
  steps++;visits+=a.Global.Visited;births+=a.Global.Command.Births;if(a.After.Motion.PositionX!=f.Motion.PositionX)moves++;
  prior=state;f=a.After;
 }
 void Reject(Action act){try{act();throw new Exception("invalid accepted");}catch(ArgumentException){rejected++;}}
 Reject(()=>p.Step(f,InputBits.LightPunch));
 Reject(()=>host.Step(bs,new(bs.Frame,seat==0?InputBits.None:InputBits.Right,seat==1?InputBits.None:InputBits.Left)));
 Reject(()=>new BattleSimulation().Step(bs,FrameInput.Empty(bs.Frame)));
 Reject(()=>p.Step(f with{PeerX=B(facing*400)},InputBits.None));
 Reject(()=>p.Step(f with{Motion=f.Motion with{Var30=0}},InputBits.None));
 var tap=p.Step(p.Start(seat,-100*facing,100*facing,mirror,seed,palette),seat==0?InputBits.Right:InputBits.Left).After;
 tap=p.Step(tap,InputBits.None).After;
 Reject(()=>p.Step(tap,seat==0?InputBits.Right:InputBits.Left));
}
Console.WriteLine($"owned: {steps} steps/restores, {hostSteps} BattleSimulation checkpoints, {visits} visits, {moves} motion steps, {births} births, {rejected} rejects");
