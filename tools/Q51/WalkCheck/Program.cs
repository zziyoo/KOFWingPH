using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var doc=JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
var p=SourceActualNeutralProgram.Parse(doc);
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(p,new StageDefinition(-600,600,0,60));
var air=doc.GetProperty("walk").GetProperty("animations").EnumerateArray().ToDictionary(x=>x.GetProperty("action").GetInt32());
int steps=0,restores=0,walking=0,idle=0,tail=0,transfers=0,rejects=0,draws=0,aux=0;
for(int seed=1;seed<=4;seed++)
{
 var sim=Make();var state=sim.CreateActualNeutralStart(-220,220,seed,new int[60],new int[60]);
 for(int t=0;t<112;t++)
 {
  int Dir(int seat)=>t<2||t>=88?0:((t+(seat==0?0:2))%28) switch{>=4 and <9=>1,>=17 and <22=>-1,_=>0};
  InputBits Raw(int seat)=>Dir(seat)==0?0:(Dir(seat)==1)==(seat==0)?InputBits.Right:InputBits.Left;
  var input=new FrameInput(t,Raw(0),Raw(1));byte[] before=BattleCheckpoint.Write(state);
  var result=sim.Step(state,input);var replay=Make().Step(BattleCheckpoint.Read(before),input);
  Check(BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&result.Events.SequenceEqual(replay.Events),"walk replay");
  Check(BattleCheckpoint.Write(state).SequenceEqual(before),"prior mutated");steps++;restores++;
  int frameDraws=0;
  for(int i=0;i<2;i++)
  {
   var prev=state.Fighter(i).SourceActualNeutralHost!.Root;var actual=result.State.Fighter(i).SourceActualNeutralHost!.Root;
   bool walk=Dir(i)!=0;int expectedState=walk?20:0;
   int clock=prev.State==expectedState?prev.Time:0;
   if(prev.State!=expectedState)transfers++;
   frameDraws+=clock==1?28:27;
   float v=BitConverter.UInt32BitsToSingle(prev.VelocityX);
   float dx=walk?(Dir(i)==1?2.6f:-2.5f):(clock==4||MathF.Abs(v)<2?0:v);
   float next=dx*.85f;if(MathF.Abs(next)<1)next=0;
   float oldX=BitConverter.UInt32BitsToSingle(prev.PositionX);
   Check(actual.State==expectedState&&actual.Time==clock+1&&actual.Animation==(walk?(Dir(i)==1?20:21):0),"public state/clock");
   var durations=air[actual.Animation].GetProperty("durations").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
   int total=durations.Sum();var loop=air[actual.Animation].GetProperty("loopStart");
   int start=loop.ValueKind==JsonValueKind.Null?0:durations.Take(loop.GetInt32()).Sum();
   int airTick=prev.Animation!=actual.Animation?1:prev.AirTime>=total?start+1:prev.AirTime+1;
   Check(actual.AirTime==airTick,"native animation cursor");
   Check(actual.PositionX==BitConverter.SingleToUInt32Bits(oldX+dx*actual.Facing)&&actual.VelocityX==BitConverter.SingleToUInt32Bits(next),"native float walk");
   Check(result.State.Fighter(i).Health==1000&&result.State.Fighter(i).Power==0&&actual.Variables[22]==(t>=1?1000:0),"actual quiet walk bank");
   if(walk)walking++;else{idle++;if(dx!=0)tail++;}
   var cues=result.Events.Where(e=>e.SourceFighterId==i).Select(e=>e.ActualAux!.Value).ToArray();
   Check(cues.Select(c=>c.Kind).SequenceEqual(t%2==0?new[]{"debug","explod","noshadow","stopsnd","stopsnd","stopsnd","stopsnd"}:new[]{"debug","explod","stopsnd","stopsnd","stopsnd","stopsnd"}),"live request ordering");
   var enemy=(i==0?state:result.State).Fighter(1-i).SourceActualNeutralHost!.Root;
   int distance=(int)((BitConverter.UInt32BitsToSingle(enemy.PositionX)-oldX)*actual.Facing-32);
   int ev=(int)(BitConverter.UInt32BitsToSingle(enemy.VelocityX)*20);
   Check(cues[0].A==distance&&cues[0].B==0&&cues[0].C==ev,"ordered moving debug operands");
   Check(cues[1].A==6000&&cues[1].B==6000&&cues[1].C==(i==0?10:277)&&cues[1].D==220,"source effect operands");
   Check(cues.Where(c=>c.Kind=="stopsnd").Select(c=>c.A).SequenceEqual(new[]{11,12,13,6}),"source channel requests");
   aux+=cues.Length;
  }
  var independent=new SourceRandomFrame(state.SourceRandom!.Value);for(int i=0;i<frameDraws;i++)independent.Next();
  Check(result.State.SourceRandom==independent.State,"source random "+t+" expected "+frameDraws+" got "+(result.State.SourceRandom!.Value.Draws-state.SourceRandom!.Value.Draws));
  draws+=frameDraws;Check(JsonNode.Parse(BattleCheckpoint.Write(result.State))!["RootSchema"]!.GetValue<string>()=="Q51/C/ActualQuietWalkSource","walk schema");
  state=result.State;
 }
 void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}throw new Exception("unproved walk accepted");}
 Reject(()=>sim.Step(state,new(112,0,0)));
 var init=sim.CreateActualNeutralStart(-220,220,seed,new int[60],new int[60]);
 Reject(()=>sim.Step(init,new(0,InputBits.Right,0)));
 var s=sim.Step(init,new(0,0,0)).State;s=sim.Step(s,new(1,0,0)).State;
 Reject(()=>sim.Step(s,new(2,InputBits.LightPunch,0)));
 s=sim.Step(s,new(2,InputBits.Right,0)).State;s=sim.Step(s,new(3,0,0)).State;
 Reject(()=>sim.Step(s,new(4,InputBits.Right,0)));
 var bad=JsonNode.Parse(BattleCheckpoint.Write(s))!;
 bad["Fighters"]![0]!["State"]!["SourceActualNeutralHost"]!["QuietWalk"]=false;
 Reject(()=>sim.Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(bad.ToJsonString())),new(4,0,0)));
}
Check(steps==448&&restores==448&&walking==248&&tail==52&&rejects==20,"quiet walk coverage");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores,walking,idle,tail,transfers,rejects,draws,aux}));
