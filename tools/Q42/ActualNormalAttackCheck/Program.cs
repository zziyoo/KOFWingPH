using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
var doc=JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
var program=SourceActualNeutralProgram.Parse(doc);
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(program,new StageDefinition(-600,600,0,60));
int steps=0,restores=0,starts=0,activations=0,returns=0,sounds=0,randomVoice=0,rejects=0,draws=0;
for(int seed=1;seed<=4;seed++)for(int seat=0;seat<2;seat++)
for(int held=0;held<2;held++)
{
 var bank=new int[60];var sim=Make();var state=sim.CreateActualNeutralStart(-220,220,seed,bank,bank);
 int start=3,secondStart=20;
 for(int t=0;t<34;t++)
 {
    bool press=t==start||t==secondStart||held==1&&(t>=start&&t<start+4||t>=secondStart&&t<secondStart+4);
    var input=new FrameInput(t,press&&seat==0?InputBits.LightPunch:0,press&&seat==1?InputBits.LightPunch:0);
    var bytes=BattleCheckpoint.Write(state);var result=sim.Step(state,input);var replay=Make().Step(BattleCheckpoint.Read(bytes),input);
    Check(BattleCheckpoint.Write(result.State).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay.State))&&result.Events.SequenceEqual(replay.Events),"source attack checkpoint/events");
    Check(bytes.AsSpan().SequenceEqual(BattleCheckpoint.Write(state)),"previous state mutated");steps++;restores++;
    var r=result.State.Fighter(seat).SourceActualNeutralHost!.Root;var e=result.State.Fighter(1-seat).SourceActualNeutralHost!.Root;
    Check(result.State.Fighter(seat).Health==1200&&result.State.Fighter(1-seat).Health==1200&&r.Power==0&&e.Power==0&&result.Contacts.Count==0,"whiff paid");
    int n=t>=secondStart?t-secondStart:t-start;
    if(n==0){Check(result.Events.Count(x=>x.Type==BattleEventType.MoveStarted)==1,"source start event");Check(r.State==200&&r.Time==1&&r.AirTime==1&&r.Attack?.HitDefActive==false,"owned action entry");starts++;}
    if(n==2){Check(result.Events.Count(x=>x.Type==BattleEventType.AttackActive)==1,"source contact activation event");Check(r.Attack?.HitDefActive==true&&r.Attack.ActivatedFrame==t,"actual AnimElem 2 site");activations++;}
    if(n>=0&&n<10){Check(r.State==200&&r.Time==n+1&&r.AirTime==n+1,"native attack AIR clock");}
    if(n==10){Check(r.State==0&&r.Animation==0&&r.Time==1&&r.AirTime==1&&r.Attack is null,"actual same-action return");returns++;}
    int expectedDraws=(state.Fighter(0).SourceActualNeutralHost!.Root.Time==1?3:1)+(state.Fighter(1).SourceActualNeutralHost!.Root.Time==1?3:1);
    Check(result.State.SourceRandom!.Value.Draws-state.SourceRandom!.Value.Draws==expectedDraws,"actual shared random clock");draws+=expectedDraws;
    sounds+=result.Events.Count(x=>x.Type==BattleEventType.SourceActualSoundRequested);
    randomVoice+=result.Events.Count(x=>x.Type==BattleEventType.SourceActualSoundRequested&&x.ActualSound?.Group==7);
    state=result.State;
 }
 var prior=sim.CreateActualNeutralStart(-220,220,seed,bank,bank);
 void Reject(Action a){try{a();}catch(ArgumentException){rejects++;return;}catch(JsonException){rejects++;return;}catch(InvalidOperationException){rejects++;return;}throw new Exception("unproved attack accepted");}
 Reject(()=>sim.Step(prior,new(0,InputBits.HeavyPunch,0)));
 Reject(()=>sim.Step(prior,new(0,InputBits.LightPunch|InputBits.Right,0)));
 var recent=sim.Step(prior,new(0,InputBits.Right,0)).State;
 Reject(()=>sim.Step(recent,new(1,InputBits.LightPunch,0)));
 var near=sim.CreateActualNeutralStart(-100,100,seed,bank,bank);
 Reject(()=>sim.Step(near,new(0,InputBits.LightPunch,0)));
 var entered=sim.Step(prior,new(0,InputBits.LightPunch,0)).State;
 var node=JsonNode.Parse(BattleCheckpoint.Write(entered))!;
 Check(node["RootSchema"]!.GetValue<string>()=="Q42/C/ActualNormalAttackHost","normal tag");
 var edited=node.DeepClone();edited["Fighters"]![0]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Attack"]!["HitDefActive"]=true;
 Reject(()=>{var s=BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(edited.ToJsonString()));Make().Step(s,new(s.Frame,0,0));});
 var released=sim.Step(entered,new(1,0,0)).State;
 Reject(()=>sim.Step(released,new(2,InputBits.LightPunch,0)));
}
Check(starts==32&&activations==32&&returns==32&&sounds>=32&&randomVoice>0,"full actual attack sequence");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores,starts,activations,returns,sounds,randomVoice,rejects,draws}));
