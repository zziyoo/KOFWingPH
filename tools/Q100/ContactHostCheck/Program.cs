using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Select(File.ReadAllBytes).ToArray();
var p=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],farNormalSet:d[5],farGeometry:d[6],farPeer:d[7]);
var old=SourceRugalOwnedSession.Parse(d[0],d[1],d[2],d[3],d[4],farNormalSet:d[5]);
var stage=new StageDefinition(-500,500,0,40);
var host=BattleSimulation.ForRugalOwned(p,stage);
var oldHost=BattleSimulation.ForRugalOwned(old,stage);
var oracle=SourceRugalFirstNormalContact.Parse(d[5],d[6],d[7]);
int cases=0,ticks=0,hits=0,misses=0,pendingRejects=0,rejects=0;
void Check(bool b,string m){if(!b)throw new Exception(m);}
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(Exception e)when(e is ArgumentException or JsonException){rejects++;}}
foreach(int z in new[]{0,1})foreach(int seed in new[]{1,191702})
foreach(var raw in new[]{InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick})
foreach(float gap in new[]{104f,110f,115f,116f,125f,140f,180f,220f,280f})
{
 int face=z==0?1:-1;
 var state=host.CreateRugalOwnedStart(z,-MathF.Floor(gap/2)*face,(gap-MathF.Floor(gap/2))*face,false,seed,3,80);
 Check((string?)JsonNode.Parse(BattleCheckpoint.Write(state))!["RootSchema"]=="Q100/C/ActualRugalFarContactHost","explicit contact schema");
 var expected=oracle.ObserveFirst(raw,gap,face,seed,100);
 for(int t=0;t<30;t++)state=host.Step(state,FrameInput.Empty(state.Frame)).State;
 SourceRugalScheduledContact? got=null;
 for(int t=0;t<60;t++)
 {
  var bits=t==0?raw:InputBits.None;
  var input=new FrameInput(state.Frame,z==0?bits:0,z==1?bits:0);
  var wire=BattleCheckpoint.Write(state);var a=host.Step(state,input);
  var b=BattleSimulation.ForRugalOwned(p,stage).Step(BattleCheckpoint.Read(wire),input);
  Check(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&wire.SequenceEqual(BattleCheckpoint.Write(state)),"actual restore");
  Check(JsonSerializer.Serialize(a.RugalOwnedSchedule)==JsonSerializer.Serialize(b.RugalOwnedSchedule),"receipt restore");
  Check(a.State.Fighter(1-z).Health==1200&&a.Events.Count==0&&a.State.Fighter(z).Power==0,"no payment before pending");
  state=a.State;ticks++;
  var f=state.Fighter(z).SourceRugalOwnedHost!;
  got=f.FarNormalSet!.Pending;
  if(got!=null)
  {
   Check(expected!=null&&got.Frame==30+expected.ContactTime&&got.ContactTime==expected.ContactTime&&got.Element==expected.Element&&got.AttackBox==expected.AttackBox&&got.HurtBox==expected.HurtBox&&got.OverlapX==expected.OverlapX&&got.OverlapY==expected.OverlapY,"actual first contact frame");
   int rng=got.Latch.Before.Random.Seed;
   int Next(){rng=(int)((long)rng*16807%int.MaxValue);return rng/(int.MaxValue/1000+1);}
   Next();int scale=95+rng/(int.MaxValue/11+1);Next();Next();
   bool light=raw is InputBits.LightPunch or InputBits.LightKick;
   if(light)Next();
   int sample=Next()%2==1?(raw switch{InputBits.LightPunch=>0,InputBits.HeavyPunch=>1,InputBits.LightKick=>2,_=>3}):(raw switch{InputBits.LightPunch=>10,InputBits.HeavyPunch=>11,InputBits.LightKick=>12,_=>13});
   int baseDamage=raw switch{InputBits.LightPunch=>78,InputBits.HeavyPunch=>142,InputBits.LightKick=>58,_=>142};
   Check(got.Latch.Scale==scale&&got.Latch.Hit.Damage==baseDamage*scale/100&&got.Latch.Hit.SoundGroup==5&&got.Latch.Hit.SoundSample==sample&&
      got.Latch.Hit.HitPower==(light?59:100)&&got.Latch.Hit.GivePower==15&&got.InitialClock.Reaction.State==5000&&got.AttackerFreeze==10&&
      got.InitialClock.Shake==(light?11:12)&&got.InitialClock.Hit==(light?10:18),"actual activation, source shared draw and receiver parameters");
   Check(state.Fighter(z).HitstopRemainingFrames==10&&state.Fighter(1-z).LogicState==FighterLogicState.Hitstun,"contact projection");
   Reject(()=>host.Step(state,FrameInput.Empty(state.Frame)));pendingRejects++;
   Reject(()=>p.Step(f with{FarNormalSet=f.FarNormalSet with{Pending=got with{OverlapX=999}}},InputBits.None));
   Reject(()=>p.Step(f with{FarNormalSet=f.FarNormalSet with{Pending=null}},InputBits.None));
   var forged=got.Latch with{Hit=got.Latch.Hit with{Damage=999}};
   Reject(()=>p.Step(f with{FarNormalSet=f.FarNormalSet with{Latch=forged,Pending=got with{Latch=forged}}},InputBits.None));
   break;
  }
  if(f.FarNormalSet.Completed>0)break;
 }
 Check((got!=null)==(expected!=null),"first contact scope result");
 if(got!=null)hits++;else misses++;
 if(gap==280)
 {
   Reject(()=>oldHost.Step(state,FrameInput.Empty(state.Frame)));
   var legacy=oldHost.CreateRugalOwnedStart(z,-140*face,140*face,false,seed,3,80);
   Reject(()=>host.Step(legacy,FrameInput.Empty(legacy.Frame)));
 }
 cases++;
}
Console.WriteLine($"far contact host {cases} cases {ticks} BattleSimulation steps/restores {hits} pending contact {misses} whiffs {pendingRejects} gated continuations {rejects} rejects");
