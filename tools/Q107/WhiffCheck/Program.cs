using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],wideNormalSet:d[5],wideGeometry:d[6],widePeer:d[7],wideCrouch:d[8]);
var host=BattleSimulation.ForRugalOwned(p,new StageDefinition(-500,500,0,0));
var oracle=SourceRugalFirstNormalContact.Parse(d[5],d[6],d[7]);
int cases=0,ticks=0,standing=0,duck=0,rejects=0;
HashSet<int> states=[];
void Check(bool b,string m){if(!b)throw new Exception(m);}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})
foreach(var button in new[]{InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick})
foreach(bool crouch in new[]{false,true})
foreach(float gap in new[]{40f,55.75f,70f,85f,104f,115f,140f,170f,220f,280f,340f})
{
 int face=seat==0?1:-1;var raw=button|(crouch?InputBits.Down:0);
 if(oracle.ObserveFirst(raw,gap,face,seed,100)!=null)continue;
 float left=MathF.Floor(gap/2);
 var state=host.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80);
 void Tick(InputBits bits)
 {
   var input=new FrameInput(state.Frame,seat==0?bits:0,seat==1?bits:0);
   var wire=BattleCheckpoint.Write(state);var a=host.Step(state,input);var b=host.Step(BattleCheckpoint.Read(wire),input);
   Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&wire.SequenceEqual(BattleCheckpoint.Write(state)),"whiff restore");
   Check(a.Events.Count==0&&a.State.Fighter(1-seat).Health==1200&&a.State.Fighter(seat).HitstopRemainingFrames==0,"whiff no hit");
   Check(a.State.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!.Pending==null,"whiff has no contact");
   state=a.State;ticks++;
 }
 for(int n=0;n<30;n++)Tick(InputBits.None);
 if(crouch)for(int n=0;n<8;n++)Tick(InputBits.Down);
 Tick(raw);
 var source=state.Fighter(seat).SourceRugalOwnedHost!.Motion.State;
 int duration=source switch{200=>20,205=>15,210=>52,215=>34,220=>25,225=>13,230=>46,235=>50,400=>14,410=>36,420=>13,430=>40,_=>throw new Exception("unexpected source")};
 for(int i=0;i<duration;i++)Tick(crouch?InputBits.Down:InputBits.None);
 var f=state.Fighter(seat).SourceRugalOwnedHost!;
 Check(f.Motion.State==(crouch?11:0)&&f.Motion.Animation==f.Motion.State&&f.Motion.Time==1&&f.Motion.AirTime==1&&f.PreviousState==source,"actual return state/clock from source "+source);
 Check(f.WideNormalSet!.Cursor?.Returned==true,"returned exact source cursor");
 states.Add(source);cases++;if(crouch)duck++;else standing++;
 var terminalWire=BattleCheckpoint.Write(state);
 Check(terminalWire.SequenceEqual(BattleCheckpoint.Write(BattleCheckpoint.Read(terminalWire))),"terminal checkpoint roundtrip");
 foreach(string property in new[]{"PreviousState","Clock","Displacement"})
 {
     var node=JsonNode.Parse(terminalWire)!;
     var owner=node["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]!;
     if(property=="PreviousState")owner["PreviousState"]=999;
     else if(property=="Clock")owner["WideNormalSet"]!["Cursor"]!["Time"]=999;
     else owner["WideNormalSet"]!["Cursor"]!["Position"]=999;
     try{BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(node));throw new Exception("tamper accepted");}
     catch(Exception e)when(e is ArgumentException or JsonException){rejects++;}
 }
 try{p.Step(f,InputBits.None);throw new Exception("unproved successor accepted");}catch(ArgumentException){rejects++;}
}
Check(standing>0&&duck>0,"standing and crouch real whiffs");
Console.WriteLine($"wide whiff {cases} scenarios {ticks} real steps/restores {standing} standing {duck} crouch {rejects} tamper rejects; states {string.Join(',',states.Order())}");
