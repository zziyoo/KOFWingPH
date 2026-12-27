using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
var doc=JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
var p=SourceActualNeutralProgram.Parse(doc);
float friction=BitConverter.UInt32BitsToSingle(doc.GetProperty("profiles")[0].GetProperty("normalAttack").GetProperty("settlement").GetProperty("standFriction").GetUInt32());
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(p,new StageDefinition(-600,600,0,30));
int manifestRejects=0;
int hits=0,pays=0,whiffs=0,steps=0,restores=0,rejects=0,returns=0,attackerReturns=0,freezeTicks=0,motionSteps=0,voices=0,afterimages=0,rolls=0,draws=0;
foreach(float gap in new[]{33f,40f,49.5f,50f,60f,71f,71.5f,100f,240f})for(int seat=0;seat<2;seat++)for(int seed=1;seed<=4;seed++)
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
  Check(JsonNode.Parse(BattleCheckpoint.Write(step.State))!["RootSchema"]!.GetValue<string>()=="Q56/C/ActualQuietNearFarSource","wrong root tag");
  if(gap<=71&&t>=5)
  {
    Check(dr.Hit!=null,"lost contact identity");
    Check(d.Health==(t==5?1000:977)&&a.Power==(t==5?0:16)&&d.Power==(t==5?0:13),"wrong life/power");
    if(t==5){int selected=gap<50?205:200;Check(ar.State==selected,"source selected near/far state");
      int site=doc.GetProperty("profiles")[gap<50?1:0].GetProperty("states").EnumerateArray().Single(row=>row.GetProperty("state").GetInt32()==selected).GetProperty("controllers")[0].GetProperty("line").GetInt32();
      Check(dr.Hit!.Boundary.SourceSite==site&&dr.Hit.Boundary.Frame==5&&ar.Attack?.ActivatedFrame==3,"profile source receipt");Check(dr.State==5000&&ar.ContactFreeze==8&&events==0,"pending");hits++;}
    else if(t==6){Check(events==1&&dr.Hit!.Paid&&step.Events.Single(e=>e.Type==BattleEventType.Hit).MoveId=="source-state-"+(gap<50?205:200),"payment");pays++;}
    else Check(events==0,"duplicate payment");
    Check(dr.State==(t<=15?5000:t<=26?5001:0),"source body timeline");
    if(t<=26)
    {
     int n=t-5;
     Check(dr.Hit!.Clock.ActiveTicks==n&&dr.Hit.Clock.Shake==Math.Max(0,10-n)&&dr.Hit.Clock.Hit==Math.Max(-1,11-Math.Max(0,n-9)),"source hit/shake clock");
    }
    if(t>=16&&t<=26)
    {
     int bodyTime=t-16;if(bodyTime==0)localVelocity=gap<50?-4f:-4.5f;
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
void RejectManifest(Action bad)
{
 try{bad();}catch(ArgumentException){manifestRejects++;return;}catch(JsonException){manifestRejects++;return;}catch(InvalidOperationException){manifestRejects++;return;}throw new Exception("tampered near/far source accepted");
}
var source=JsonNode.Parse(doc.GetRawText())!;
var swap=source.DeepClone();var profiles=swap["profiles"]!.AsArray();var firstProfile=profiles[0]!.DeepClone();profiles[0]=profiles[1]!.DeepClone();profiles[1]=firstProfile;
RejectManifest(()=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(swap.ToJsonString()).RootElement));
var wrongInput=source.DeepClone();wrongInput["profiles"]![1]!["quietInput"]!["carrier"]!["power"]=3000;
RejectManifest(()=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(wrongInput.ToJsonString()).RootElement));
var wrongBank=source.DeepClone();wrongBank["profiles"]![1]!["normalAttack"]!["settlement"]!["crouchFriction"]=0;
RejectManifest(()=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(wrongBank.ToJsonString()).RootElement));
var wrongMark=source.DeepClone();wrongMark["profiles"]![1]!["quietInput"]!["scope"]="human-stationary-normal-recovery-v1";
RejectManifest(()=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(wrongMark.ToJsonString()).RootElement));
var wrongCmd=source.DeepClone();
var nearCmd=wrongCmd["profiles"]![1]!["states"]!.AsArray().Single(r=>r!["state"]!.GetValue<int>()==-1)!["controllers"]!.AsArray().Single(c=>c!["kind"]!.GetValue<string>()=="changestate"&&c["effect"]?["value"]?.GetValue<int>()==205);
nearCmd!["all"]!.AsArray().Last()!["args"]![1]!["value"]="17";
RejectManifest(()=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(wrongCmd.ToJsonString()).RootElement));
var initial=Make().CreateActualNeutralStart(-25,25,1,new int[60],new int[60]);
var foreign=JsonNode.Parse(BattleCheckpoint.Write(initial))!;foreign["Fighters"]![0]!["State"]!["SourceActualNeutralHost"]!["AttackProfile"]=205;
RejectManifest(()=>Make().Step(BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(foreign.ToJsonString())),new(0,0,0)));
var standalone=SourceActualNeutralProgram.Parse(doc.GetProperty("profiles")[0]);
RejectManifest(()=>BattleSimulation.ForActualNeutral(standalone,new StageDefinition(-600,600,0,30)).Step(initial,new(0,0,0)));
Check(hits==48&&pays==48&&whiffs==24&&returns==48&&attackerReturns==48&&freezeTicks==384&&motionSteps==432&&rolls==48&&afterimages==1056&&voices==42&&rejects==288&&draws==85044&&manifestRejects==7,"matrix");
Console.WriteLine(JsonSerializer.Serialize(new{hits,pays,whiffs,steps,restores,rejects,returns,attackerReturns,freezeTicks,motionSteps,voices,rolls,afterimages,draws,manifestRejects}));
