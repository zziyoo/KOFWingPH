using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],wideNormalSet:d[5],wideGeometry:d[6],widePeer:d[7],wideCrouch:d[8],wideSettlement:true);
var stage=new StageDefinition(-500,500,0,0);
var host=BattleSimulation.ForRugalOwned(p,stage);
var old=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],wideNormalSet:d[5],wideGeometry:d[6],widePeer:d[7],wideCrouch:d[8]);
var oracle=SourceRugalFirstNormalContact.Parse(d[5],d[6],d[7]);
int cases=0,ticks=0,hits=0,trip=0,rejects=0,paid=0,freezeSteps=0;
var states=new HashSet<int>();
void Check(bool b,string m){if(!b)throw new Exception(m);}
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(Exception e)when(e is ArgumentException or JsonException){rejects++;}}
foreach(int seat in new[]{0,1})foreach(int seed in new[]{1,191702})
foreach(var button in new[]{InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick})
foreach(bool crouch in new[]{false,true})
foreach(float gap in new[]{40f,55.75f,70f,85f,104f,115f,140f})
{
 int face=seat==0?1:-1;
 var raw=button|(crouch?InputBits.Down:0);
 var expected=oracle.ObserveFirst(raw,gap,face,seed,100);
 if(expected==null)continue;
 float left=MathF.Floor(gap/2);
 var state=host.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,seed,3,80);
 var schema=JsonNode.Parse(BattleCheckpoint.Write(state))!;
 Check((string?)schema["RootSchema"]=="Q108/C/ActualRugalWideSettlement","explicit wide marker");
 schema["RootSchema"]="Q103/C/ActualRugalFarReturnHost";Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(schema)));
 void Tick(InputBits bits)
 {
   var input=new FrameInput(state.Frame,seat==0?bits:0,seat==1?bits:0);
   var wire=BattleCheckpoint.Write(state);var a=host.Step(state,input);var b=host.Step(BattleCheckpoint.Read(wire),input);
   Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&wire.SequenceEqual(BattleCheckpoint.Write(state)),"wide restore");
   Check(a.Events.Count==0&&a.State.Fighter(1-seat).Health==1200,"first-contact only");
   state=a.State;ticks++;
 }
 for(int n=0;n<30;n++)Tick(InputBits.None);
 if(crouch)for(int n=0;n<8;n++)Tick(InputBits.Down);
 for(int n=0;n<70;n++)
 {
   Tick(n==0?raw:crouch?InputBits.Down:InputBits.None);
   var f=state.Fighter(seat).SourceRugalOwnedHost!;
   if(f.WideNormalSet!.Pending is {} hit)
   {
     Check(hit.State==expected.State&&hit.ContactTime==expected.ContactTime&&hit.Element==expected.Element&&hit.AttackBox==expected.AttackBox&&
       hit.HurtBox==expected.HurtBox&&hit.OverlapX==expected.OverlapX&&hit.OverlapY==expected.OverlapY,"wide actual first overlap");
     if(hit.State==430){Check(hit.InitialClock==null,"no fake nonfalling trip");trip++;}
     else Check(hit.InitialClock!=null&&state.Fighter(1-seat).LogicState==FighterLogicState.Hitstun,"real receiver initial contact");
     Check(state.Fighter(seat).HitstopRemainingFrames==10,"actual source attacker freeze");
     Reject(()=>p.Step(f with{WideNormalSet=f.WideNormalSet with{Pending=null}},InputBits.None));
     Reject(()=>p.Step(f with{WideNormalSet=f.WideNormalSet with{Pending=hit with{OverlapX=999}}},InputBits.None));
     Reject(()=>p.Step(f with{WideNormalSet=f.WideNormalSet with{Cursor=f.WideNormalSet.Cursor! with{Time=999}}},InputBits.None));
     states.Add(hit.State);hits++;
     if(hit.State==430){Reject(()=>host.Step(state,FrameInput.Empty(state.Frame)));break;}
     Reject(()=>old.Step(f,crouch?InputBits.Down:InputBits.None));
     var latched=hit.Latch.Hit;
     int sourceTime=f.Motion.Time;var previous=state;
     for(int k=1;k<=10;k++){
       var input=new FrameInput(state.Frame,seat==0&&crouch?InputBits.Down:0,seat==1&&crouch?InputBits.Down:0);
       var bytes=BattleCheckpoint.Write(state);var a=host.Step(state,input);var b=host.Step(BattleCheckpoint.Read(bytes),input);
       Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State)),"wide freeze deterministic restore");
       Check(a.Events.Count==(k==1?1:0),"once-only actual hit event");
       Check(a.State.Fighter(1-seat).Health==1200-latched.Damage&&a.State.Fighter(seat).Power==latched.HitPower&&a.State.Fighter(1-seat).Power==latched.GivePower,"single exact source payment");
       Check(a.State.Fighter(seat).SourceRugalOwnedHost!.Motion.Time==sourceTime&&a.State.Fighter(seat).HitstopRemainingFrames==10-k,"actual attacker freeze");
       Check(a.State.Fighter(seat).PositionX==previous.Fighter(seat).PositionX&&a.State.Fighter(1-seat).PositionX==previous.Fighter(1-seat).PositionX,"frozen source positions");
       state=a.State;freezeSteps++;if(k==1)
       {
          paid++;
          var wire=BattleCheckpoint.Write(state);
          foreach(var field in new[]{"Life","Elapsed","AttackerPower"})
          {
              var tree=JsonNode.Parse(wire)!;
              tree["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]!["WideNormalSet"]!["Receiver"]![field]=999;
              Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)));
          }
          var forgedClock=JsonNode.Parse(wire)!;
          forgedClock["Fighters"]![seat]!["State"]!["SourceRugalOwnedHost"]!["WideNormalSet"]!["Receiver"]!["Clock"]!["Reaction"]!["Time"]=999;
          Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(forgedClock)));
          var current=state.Fighter(seat).SourceRugalOwnedHost!;
          var receiver=current.WideNormalSet!.Receiver!;
          var forged=receiver with{Clock=receiver.Clock with{Reaction=receiver.Clock.Reaction with{Time=999}}};
          Reject(()=>p.Step(current with{WideNormalSet=current.WideNormalSet with{Receiver=forged}},crouch?InputBits.Down:InputBits.None));
       }
     }
     Reject(()=>host.Step(state,new FrameInput(state.Frame,seat==0&&crouch?InputBits.Down:0,seat==1&&crouch?InputBits.Down:0)));
     break;
   }
 }
 Check(state.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!.Pending!=null,"expected real hit");
 cases++;
}
Check(states.Count==12,"all twelve source states");
Console.WriteLine($"wide settlement {cases} cases {ticks} first contact steps/restores {paid} once-only payments {freezeSteps} freeze restores {trip} Trip boundaries {rejects} rejects");
