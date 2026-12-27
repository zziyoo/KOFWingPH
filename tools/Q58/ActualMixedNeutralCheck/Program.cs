using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var docs=args.Take(2).Select(f=>JsonDocument.Parse(File.ReadAllText(f)).RootElement).ToArray();
var p=docs.Select(SourceActualNeutralProgram.Parse).ToArray();
var air=docs.Select(doc=>doc.GetProperty("walk").GetProperty("animations").EnumerateArray().ToDictionary(a=>a.GetProperty("action").GetInt32())).ToArray();
int steps=0,walks=0,idle=0,draws=0,aux=0,transfers=0,rejects=0;
int[] Bank(int i){var a=new int[60];if(i==1){a[5]=6;a[7]=9;a[8]=a[9]=a[11]=a[12]=1;}return a;}
for(int swap=0;swap<2;swap++)for(int seed=1;seed<=4;seed++){
 int Owner(int seat)=>seat^swap;
 BattleSimulation Make()=>BattleSimulation.ForActualMixedNeutral(p[swap],p[1-swap],new StageDefinition(-600,600,0,60));
 var sim=Make();var initial=sim.CreateActualNeutralStart(-220,220,seed,Bank(swap),Bank(1-swap));var state=initial;
 for(int t=0;t<112;t++){
  int Dir(int seat)=>t<2||t>=88?0:((t+(seat==0?0:2))%28) switch{>=4 and <9=>1,>=17 and <22=>-1,_=>0};
  InputBits Raw(int seat)=>Dir(seat)==0?0:(Dir(seat)==1)==(seat==0)?InputBits.Right:InputBits.Left;
  var input=new FrameInput(t,Raw(0),Raw(1));var before=BattleCheckpoint.Write(state);
  var r=sim.Step(state,input);var replay=Make().Step(BattleCheckpoint.Read(before),input);
  Check(BattleCheckpoint.Write(r.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&r.Events.SequenceEqual(replay.Events),"mixed restore");
  Check(BattleCheckpoint.Write(state).SequenceEqual(before),"prior mutation");steps++;
  Check(JsonNode.Parse(BattleCheckpoint.Write(r.State))!["RootSchema"]!.GetValue<string>()=="Q58/C/ActualMixedNeutral","mixed schema");
  int frameDraws=0;
  for(int seat=0;seat<2;seat++){
   var own=Owner(seat);bool kyo=own==0;var prev=state.Fighter(seat).SourceActualNeutralHost!.Root;var f=r.State.Fighter(seat).SourceActualNeutralHost!.Root;
   bool walk=Dir(seat)!=0;int expectedState=walk?20:0;
   int clock=prev.State==expectedState?prev.Time:0;if(prev.State!=expectedState)transfers++;
   frameDraws+=kyo?(clock==1?28:27):(clock==1?3:1);
   float v=BitConverter.UInt32BitsToSingle(prev.VelocityX);
   float dx=walk?(Dir(seat)==1?(kyo?2.6f:2.8f):(kyo?-2.5f:-2.4f)):(clock==4||MathF.Abs(v)<2||!kyo&&(prev.State==20||prev.PreviousState==20)?0:v);
   float next=dx*.85f;if(MathF.Abs(next)<1)next=0;
   float oldX=BitConverter.UInt32BitsToSingle(prev.PositionX);
   Check(f.State==expectedState&&f.Time==clock+1&&f.Animation==(walk?(Dir(seat)==1?20:21):0),"owner state clock");
   var animation=air[own][f.Animation];var durations=animation.GetProperty("durations").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
   int total=durations.Sum();var loop=animation.GetProperty("loopStart");int start=loop.ValueKind==JsonValueKind.Null?0:durations.Take(loop.GetInt32()).Sum();
   int tick=prev.Animation!=f.Animation?1:prev.AirTime>=total?start+1:prev.AirTime+1;
   Check(f.AirTime==tick,"owner AIR clock");
   Check(f.PositionX==BitConverter.SingleToUInt32Bits(oldX+dx*f.Facing)&&f.VelocityX==BitConverter.SingleToUInt32Bits(next),"owner float motion at "+t+" seat "+seat);
   Check(r.State.Fighter(seat).Health==(kyo?1000:1200)&&r.State.Fighter(seat).Power==0,"carrier life");
   if(kyo)Check(f.Variables[22]==(t>=1?1000:0),"Kyo bank");else Check(f.Variables[20]==0&&f.Variables[5]==0&&f.Variables[7]==9&&new[]{8,9,11,12}.All(i=>f.Variables[i]==0),"Krizalid owned bank");
   if(walk)walks++;else idle++;
   var cues=r.Events.Where(e=>e.SourceFighterId==seat).Select(e=>e.ActualAux!.Value).ToArray();
   if(kyo){
    Check(cues.Select(c=>c.Kind).SequenceEqual(t%2==0?new[]{"debug","explod","noshadow","stopsnd","stopsnd","stopsnd","stopsnd"}:new[]{"debug","explod","stopsnd","stopsnd","stopsnd","stopsnd"}),"Kyo source cue ordering");
    var enemy=(seat==0?state:r.State).Fighter(1-seat).SourceActualNeutralHost!.Root;
    int dist=(int)((BitConverter.UInt32BitsToSingle(enemy.PositionX)-oldX)*f.Facing-34);
    Check(cues[0].A==dist&&cues[0].B==0&&cues[0].C==(int)(BitConverter.UInt32BitsToSingle(enemy.VelocityX)*20),"distinct owner debug body distance and seat order");
    aux+=cues.Length;
   }else Check(cues.Length==0,"foreign cues");
  }
  var random=new SourceRandomFrame(state.SourceRandom!.Value);for(int i=0;i<frameDraws;i++)random.Next();
  Check(r.State.SourceRandom==random.State,"mixed shared RNG t="+t+" expected "+frameDraws+" got "+(r.State.SourceRandom!.Value.Draws-state.SourceRandom!.Value.Draws));draws+=frameDraws;
  state=r.State;
 }
 void Reject(Action bad){try{bad();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}catch(InvalidOperationException){rejects++;return;}throw new Exception("unproved mixed owner accepted");}
 Reject(()=>sim.Step(state,new(112,0,0)));
 Reject(()=>sim.Step(initial,new(0,InputBits.LightPunch,0)));
 Reject(()=>sim.Step(initial,new(0,swap==0?InputBits.Right:0,swap==1?InputBits.Left:0)));
 Reject(()=>sim.CreateActualNeutralStart(-100,100,seed,Bank(swap),Bank(1-swap)));
 var close=sim.CreateActualNeutralStart(-120,120,seed,Bank(swap),Bank(1-swap));
 close=sim.Step(close,new(0,0,0)).State;close=sim.Step(close,new(1,0,0)).State;
 byte[] closeBefore=BattleCheckpoint.Write(close);
 Reject(()=>sim.Step(close,new(2,InputBits.Right,InputBits.Left)));
 Check(BattleCheckpoint.Write(close).SequenceEqual(closeBefore),"mixed contact rejection mutated prior");
 var wall=sim.CreateActualNeutralStart(-580,0,seed,Bank(swap),Bank(1-swap));
 wall=sim.Step(wall,new(0,0,0)).State;wall=sim.Step(wall,new(1,0,0)).State;
 if(swap==0){wall=sim.Step(wall,new(2,InputBits.Left,0)).State;Reject(()=>sim.Step(wall,new(3,InputBits.Left,0)));}
 else Reject(()=>sim.Step(wall,new(2,InputBits.Left,0)));
 Reject(()=>BattleSimulation.ForActualMixedNeutral(p[swap],p[swap],new StageDefinition(-600,600,0,60)));
 Reject(()=>BattleSimulation.ForActualMixedNeutral(p[1-swap],p[swap],new StageDefinition(-600,600,0,60)).Step(initial,new(0,0,0)));
 var node=JsonNode.Parse(BattleCheckpoint.Write(initial))!;
 node["Fighters"]![0]!["State"]!["SourceActualNeutralHost"]!["MixedNeutral"]=false;
 Reject(()=>sim.Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(node.ToJsonString())),new(0,0,0)));
}
Check(steps==896&&rejects==72&&walks==496&&idle==1296&&draws==25424&&aux==5824,"coverage");
Console.WriteLine(JsonSerializer.Serialize(new{steps,walks,idle,transfers,draws,aux,rejects}));
