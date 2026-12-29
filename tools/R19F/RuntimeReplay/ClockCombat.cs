using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
namespace NewKOF.F42Probe {
internal static class ClockDuels
{
    // Inject only the named one-tick freeze schedule, not a source command, saved meter,
    // root variable, object or contact. The other player's health comes from a real HitDef.
    internal static void Run(string path,FightRoster roster,SourceObjectPlan plan) {
        var receipts=new List<object>();
        foreach(int seat in new[]{0,1})foreach(bool enabled in new[]{false,true}){
            var sim=new BattleSimulation(roster,sourceObjects:plan);
            var state=new BattleState(0,[FighterState.Create(0,1000,-40,Facing.Right),FighterState.Create(1,1000,40,Facing.Left)],30);
            BattleState? twin=null;int contact=-1,restored=0;
            BattleState Pause(BattleState s)=>new(s.Frame,s.Fighters,s.StateVersion,s.Round,s.Projectiles,s.NextProjectileId,s.RoundTimerRemainingFrames,s.PendingThrow,new ScriptedPauseState(1,0,true){BufferSourceCommandsThisTick=enabled},s.ThrowLock,s.SuperPause,s.RoundOutro,s.SourceObjects);
            for(int i=0;i<100;i++){
                var bits=i==6?InputBits.HeavyKick:i==7?InputBits.LightKick:0;
                var f=new FrameInput(state.Frame,seat==0?bits:0,seat==1?bits:0);
                if(i is >=7 and <=11){state=Pause(state);if(twin!=null)twin=Pause(twin);}
                var result=sim.Step(state,f);state=result.State;
                if(i==12)Check(state.SourceObjects!.RootVariables![seat]["var(41)"]==(enabled?6:5),"wrong first thawed CMD");
                if(result.ObjectContacts.Any(x=>!x.Incoming && !x.Blocked && x.AttackerSeat==seat))contact=i;
                if(twin!=null){twin=sim.Step(twin,f).State;Check(BattleCheckpoint.Write(twin).SequenceEqual(BattleCheckpoint.Write(state)),"restored combat differs");restored++;}
                if(i==8)twin=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            }
            int lost=1000-state.Fighter(1-seat).Health;
            Check(contact>=12 && lost==(enabled?23:22),$"actual seat={seat} end={enabled} contact={contact} loss={lost}");
            receipts.Add(new{seat,qualifiedEnd=enabled,lost,contact,firstThaw=12,press=7,release=8,restored});
        }
        foreach(int seat in new[]{0,1}){
            var sim=new BattleSimulation(roster,sourceObjects:plan);
            var s=new BattleState(0,[FighterState.Create(0,1000,-40,Facing.Right),FighterState.Create(1,1000,40,Facing.Left)],30);
            int hit=-1,tap=-1,thaw=-1;
            for(int i=0;i<80;i++){
                InputBits own=0,other=i==10?InputBits.HeavyKick:0;
                if(tap<0 && s.Fighter(seat).HitstopRemainingFrames>=4){tap=i;own=InputBits.LightKick;}
                if(tap>=0&&thaw<0&&s.Fighter(seat).HitstopRemainingFrames==0)thaw=i;
                var step=sim.Step(s,new(s.Frame,seat==0?own:other,seat==1?own:other));s=step.State;
                if(step.ObjectContacts.Any(c=>!c.Incoming && !c.Blocked && c.AttackerSeat==1-seat))hit=i;
                if(i==thaw)Check(s.SourceObjects!.RootVariables![seat]["var(41)"]==6,"actual defender hitstop tap dropped");
            }
            Check(hit>=0 && tap==hit+1 && thaw-tap==5 && 1000-s.Fighter(seat).Health==22,"expected actual opponent-hit stop");
            receipts.Add(new{seat,actualContact=hit,tap,thaw,lost=22});
        }
        File.WriteAllText(Path.Combine(path,"clock-combat.json"),JsonSerializer.Serialize(receipts));
    }
    static void Check(bool b,string why){if(!b)throw new InvalidOperationException(why);}
}}
