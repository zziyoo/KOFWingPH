using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var doc=JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
var p=SourceActualNeutralProgram.Parse(doc);
float friction=BitConverter.UInt32BitsToSingle(doc.GetProperty("normalAttack").GetProperty("settlement").GetProperty("standFriction").GetUInt32());
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(p,new StageDefinition(-600,600,0,30));
int hits=0,pays=0,whiffs=0,steps=0,restores=0,rejects=0,returns=0,attackerReturns=0,freezeTicks=0,motionSteps=0,voices=0,afterimages=0,rolls=0,draws=0;
foreach(float gap in new[]{50,60,71,71.5f,100,240})for(int seat=0;seat<2;seat++)for(int seed=1;seed<=4;seed++)
{
 var sim=Make();var state=sim.CreateActualNeutralStart(-gap/2f,gap/2f,seed,new int[60],new int[60]);
 int first=3;bool returned=false,attackReturned=false;int hitsInCase=0;
 float receiverX=seat==0?gap/2f:-gap/2f,localVelocity=0;
 void Reject(Action test){try{test();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}catch(InvalidOperationException){rejects++;return;}throw new Exception("unproved recovery accepted");}
 for(int t=0;t<(gap<=71?80:15);t++)
 {
  var inp=new FrameInput(t,t==first&&seat==0?InputBits.LightPunch:0,t==first&&seat==1?InputBits.LightPunch:0);
  var bytes=BattleCheckpoint.Write(state);var step=sim.Step(state,inp);var again=Make().Step(BattleCheckpoint.Read(bytes),inp);
  Check(BattleCheckpoint.Write(step.State).SequenceEqual(BattleCheckpoint.Write(again.State))&&step.Events.SequenceEqual(again.Events),"step restore");
  Check(BattleCheckpoint.Write(state).SequenceEqual(bytes),"prior mutated");steps++;restores++;
  var a=step.State.Fighter(seat);var d=step.State.Fighter(1-seat);var ar=a.SourceActualNeutralHost!.Root;var dr=d.SourceActualNeutralHost!.Root;
  var previousA=state.Fighter(seat).SourceActualNeutralHost!.Root;var previousD=state.Fighter(1-seat).SourceActualNeutralHost!.Root;
  int events=step.Events.Count(x=>x.Type==BattleEventType.Hit);hitsInCase+=events;
  Check(JsonNode.Parse(BattleCheckpoint.Write(step.State))!["RootSchema"]!.GetValue<string>()=="Q55/C/ActualQuietRecoverySource","wrong root tag");
  if(gap<=71&&t>=5)
  {
    Check(dr.Hit!=null,"lost contact identity");
    Check(d.Health==(t==5?1000:977)&&a.Power==(t==5?0:16)&&d.Power==(t==5?0:13),"wrong life/power");
    if(t==5){Check(dr.State==5000&&ar.ContactFreeze==8&&events==0,"pending");hits++;}
    else if(t==6){Check(events==1&&dr.Hit!.Paid,"payment");pays++;}
    else Check(events==0,"duplicate payment");
    Check(dr.State==(t<=15?5000:t<=26?5001:0),"source body timeline");
    if(t<=26)
    {
     int n=t-5;
     Check(dr.Hit!.Clock.ActiveTicks==n&&dr.Hit.Clock.Shake==Math.Max(0,10-n)&&dr.Hit.Clock.Hit==Math.Max(-1,11-Math.Max(0,n-9)),"source hit/shake clock");
    }
    if(t>=16&&t<=26)
    {
     int bodyTime=t-16;if(bodyTime==0)localVelocity=-4.5f;
     if(bodyTime>=8)localVelocity*=.6f;
     receiverX+=localVelocity*dr.Facing;
     localVelocity*=friction;if(MathF.Abs(localVelocity)<1)localVelocity=0;
     Check(dr.VelocityX==BitConverter.SingleToUInt32Bits(localVelocity),"source float friction");
    }
    Check(dr.PositionX==BitConverter.SingleToUInt32Bits(receiverX),"source float displacement");
    var trail=step.Events.Where(e=>e.ActualAux?.Kind=="afterimage").ToArray();
    Check(trail.Length==(t>=6?1:0)&&trail.All(e=>e.SourceFighterId==1-seat&&e.ActualAux?.A==1),"receiver afterimage cue");
    afterimages+=trail.Length;
    if(t==7)
    {
      // The prior ordered source triggers consume 30 draws before the
      // range roll; independently replay the pinned RandI and voice gate.
      var sourceRandom=new SourceRandomFrame(state.SourceRandom!.Value);
      for(int i=0;i<30;i++)sourceRandom.Next();
      int roll=sourceRandom.NextRange(0,30);
      Check(dr.Variables[4]==roll,"receiver ranged source RNG");
      int? group=roll>=17?0:5000;
      int? sample=roll<=3?0:roll<=7?1:roll<=11?(sourceRandom.Next()>900?2:null):roll<=16?3:99;
      var voice=step.Events.Where(e=>e.SourceFighterId==1-seat&&e.ActualSound!=null).ToArray();
      Check(voice.Length==(sample.HasValue?1:0)&&voice.All(e=>e.ActualSound?.Group==group&&e.ActualSound?.Sample==sample&&e.ActualSound?.Channel==-1),"receiver source voice routing");
      Check(step.State.SourceRandom!.Value.Draws-state.SourceRandom!.Value.Draws==(roll is >=8 and <=11?33:32),"receiver RNG gate clock");
      rolls++;
    }
    if(t>=8)Check(dr.Variables[4]==previousD.Variables[4],"voice bank persistence");
    if(t==17)
    {
      var node=JsonNode.Parse(BattleCheckpoint.Write(step.State))!;
      var forged=node.DeepClone();forged["Fighters"]![1-seat]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Hit"]!["Origin"]!["InitialFreeze"]=2;
      Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forged.ToJsonString())),new(t+1,0,0)));
      var forgedSite=node.DeepClone();forgedSite["Fighters"]![1-seat]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Hit"]!["Boundary"]!["SourceSite"]=1;
      Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forgedSite.ToJsonString())),new(t+1,0,0)));
      Reject(()=>Make().Step(step.State,new(t+1,InputBits.Right,0)));
      var forgedVoice=node.DeepClone();forgedVoice["Fighters"]![1-seat]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Variables"]![4]=31;
      Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forgedVoice.ToJsonString())),new(t+1,0,0)));
      var forgedActivation=node.DeepClone();forgedActivation["Fighters"]![seat]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Attack"]!["ActivatedFrame"]=5;
      Reject(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(forgedActivation.ToJsonString())),new(t+1,0,0)));
    }
    if(t>=6&&t<=13){
      Check(ar.Time==previousA.Time&&ar.AirTime==previousA.AirTime&&ar.ContactFreeze==13-t,"native attacker pause");freezeTicks++;
    }
    if(dr.PositionX!=previousD.PositionX){
      float x=BitConverter.UInt32BitsToSingle(dr.PositionX),old=BitConverter.UInt32BitsToSingle(previousD.PositionX);
      Check((x-old)*dr.Facing<0,"motion not away");motionSteps++;
    }
    if(t>6&&ar.State==0&&!attackReturned){Check(t==19&&ar.Time==1&&ar.Animation==0,"attacker same-action return");attackReturned=true;attackerReturns++;}
    if(dr.State==0){
      Check(attackReturned&&dr.Hit!.Clock.Reaction.TerminalRequested&&d.StunRemainingFrames==0&&d.Health==977,"full source return");
      Check(dr.Time==1&&dr.Animation==0&&dr.VelocityX==0,"state 0 body ran in same action");
      returns++;returned=true;
      try{Make().Step(BattleCheckpoint.Read(BattleCheckpoint.Write(step.State)),new(t+1,0,0));throw new Exception("unproved second route accepted");}catch(ArgumentException){rejects++;}
    }
  }
  else Check(d.Health==1000&&a.Power==0&&d.Power==0,"false debit");
  draws+=(int)(step.State.SourceRandom!.Value.Draws-state.SourceRandom!.Value.Draws);
  voices+=step.Events.Count(x=>x.Type==BattleEventType.SourceActualSoundRequested&&x.MoveId=="source-state-5000");
  state=step.State;if(returned)break;
 }
 if(gap<=71)Check(returned&&hitsInCase==1,"return incomplete");else {Check(hitsInCase==0,"whiff hit");whiffs++;}
}
Check(hits==24&&pays==24&&whiffs==24&&returns==24&&attackerReturns==24&&freezeTicks==192&&motionSteps==216&&rolls==24&&afterimages==528&&voices==21&&rejects==144&&draws==52590,"matrix");
Console.WriteLine(JsonSerializer.Serialize(new{hits,pays,whiffs,steps,restores,rejects,returns,attackerReturns,freezeTicks,motionSteps,voices,rolls,afterimages,draws}));
