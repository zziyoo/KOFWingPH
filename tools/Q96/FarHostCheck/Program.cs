using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],farNormalSet:d[5]);
var legacy=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4]);
var stage=new StageDefinition(-500,500,0,40);
var host=BattleSimulation.ForRugalOwned(p,stage);
var oldHost=BattleSimulation.ForRugalOwned(legacy,stage);
int sessions=0,ticks=0,hits=0,returns=0,rejects=0;
void Check(bool b,string s){if(!b)throw new Exception(s);}
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(Exception e)when(e is ArgumentException or JsonException){rejects++;}}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})foreach(int palette in new[]{1,11})
{
 int face=seat==0?1:-1;var state=host.CreateRugalOwnedStart(seat,-170*face,170*face,false,seed,palette,80);
 var old=oldHost.CreateRugalOwnedStart(seat,-170*face,170*face,false,seed,palette,80);
 Reject(()=>oldHost.Step(state,FrameInput.Empty(state.Frame)));
 Reject(()=>host.Step(old,FrameInput.Empty(old.Frame)));
 var narrow=host.CreateRugalOwnedStart(seat,-110*face,110*face,false,seed,palette,80);
 Reject(()=>host.Step(narrow,new(narrow.Frame,seat==0?InputBits.HeavyPunch:0,seat==1?InputBits.HeavyPunch:0)));
 var exact=host.CreateRugalOwnedStart(seat,-117*face,117*face,false,seed,palette,80);
 // At 234 source gap, the authored three advances end exactly at 210.
 for(int i=0;i<=52;i++)
 {
    var bits=i==0?InputBits.HeavyPunch:InputBits.None;
    var input=new FrameInput(exact.Frame,seat==0?bits:0,seat==1?bits:0);
    exact=host.Step(exact,input).State;
 }
 Check(BitConverter.UInt32BitsToSingle(exact.Fighter(seat).SourceRugalOwnedHost!.Motion.PositionX)==-93*face,"exact gap floor");
 var initial=BattleCheckpoint.Write(state);var schema=JsonNode.Parse(initial)!;
 Check((string?)schema["RootSchema"]=="Q96/C/ActualRugalFarNormalHost","explicit root schema");
 schema["RootSchema"]="Q75/C/ActualRugalOwned";Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(schema)));
 void Tick(InputBits raw,Action<BattleStepResult>? test=null)
 {
  var input=new FrameInput(state.Frame,seat==0?raw:0,seat==1?raw:0);
  var wire=BattleCheckpoint.Write(state);var restored=BattleCheckpoint.Read(wire);
  var a=host.Step(state,input);var b=BattleSimulation.ForRugalOwned(p,stage).Step(restored,input);
  Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State)),"host restore");
  Check(wire.SequenceEqual(BattleCheckpoint.Write(state)),"immutable");
  Check(JsonSerializer.Serialize(a.RugalOwnedSchedule)==JsonSerializer.Serialize(b.RugalOwnedSchedule),"receipt");
  Check(a.State.Frame==state.Frame+1&&a.State.Fighter(1-seat).Health==1200&&a.Events.Count==0&&a.Contacts.Count==0,"no contacts, continuous tick");
  test?.Invoke(a);state=a.State;ticks++;
 }
 for(int t=0;t<39;t++)Tick(InputBits.None);
 foreach(var (raw,source,duration,hitCount) in new[]{(InputBits.LightPunch,200,20,1),(InputBits.HeavyPunch,210,52,1),(InputBits.LightKick,220,25,1),(InputBits.HeavyKick,230,46,2)})
 {
  int count=0;
  for(int t=0;t<=duration;t++)
  {
   Tick(t==0?raw:InputBits.None,a=>{
    var r=a.RugalOwnedSchedule!.Global.NormalSet??throw new Exception("missing actual body");
    Check(r.After.OriginalState==source,"raw selected source");
    count+=r.HitDefs.Count;
    Check(a.State.SourceRandom==r.After.Random,"shared stream");
    if(t==duration){Check(r.After.Returned&&r.After.State==0,"native return");returns++;}
   });
   if(t==0)
   {
    var current=state;
    Reject(()=>host.Step(current,new(current.Frame,seat==0?InputBits.HeavyKick:0,seat==1?InputBits.HeavyKick:0)));
    var f=current.Fighter(seat).SourceRugalOwnedHost!;
    Reject(()=>p.Step(f with{FarNormalSet=f.FarNormalSet! with{Cursor=f.FarNormalSet!.Cursor! with{Time=999}}},InputBits.None));
    Reject(()=>p.Step(f with{FarNormalSet=f.FarNormalSet! with{LightPunch=f.FarNormalSet!.LightPunch+1}},InputBits.None));
    Reject(()=>p.Step(f with{FarNormalSet=f.FarNormalSet! with{AnchorX=0}},InputBits.None));
   }
  }
  Check(count==hitCount,"all HitDef requests");hits+=count;
  for(int t=0;t<3;t++)Tick(InputBits.None);
 }
 Check(state.Fighter(seat).SourceRugalOwnedHost!.FarNormalSet!.Completed==4,"four completed");
 Check(BitConverter.UInt32BitsToSingle(state.Fighter(seat).SourceRugalOwnedHost!.Motion.PositionX)==-146*face,"real heavy forward movement");
 sessions++;
}
Console.WriteLine($"far host {sessions} sessions {ticks} BattleSimulation steps/restores {hits} HitDef requests {returns} returns {rejects} rejects");
