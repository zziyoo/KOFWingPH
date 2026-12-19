using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static class PauseClockChainCases
{
    // Only the pre-existing world-pause stimulus is scheduled by the harness.
    // Both seats create their own object, interpret input, select a real move
    // and settle a real HitDef through the generated character and sidecar.
    private static BattleState Pause(BattleState s, bool super) => new(
        s.Frame, s.Fighters, s.StateVersion, s.Round, s.Projectiles, s.NextProjectileId,
        s.RoundTimerRemainingFrames, s.PendingThrow,
        super ? default : new ScriptedPauseState(1,0,true), s.ThrowLock,
        super ? new SuperPauseState(0,1,0) : default, s.RoundOutro, s.SourceObjects);

    public static void Run(FightRoster roster, SourceObjectPlan plan)
    {
        static void Check(bool value,string detail) {
            if(!value)throw new InvalidOperationException("F10 chain: "+detail);
        }
        foreach(int seat in new[]{0,1}) foreach(bool super in new[]{false,true}) {
            var sim = new BattleSimulation(roster,sourceObjects:plan);
            BattleState s=new(0,[FighterState.Create(0,1000,-30,Facing.Right),
                FighterState.Create(1,1000,30,Facing.Left)],BattleState.CurrentStateVersion);
            var press=(seat==0?InputBits.Right:InputBits.Left)|InputBits.LightPunch;
            FrameInput Input(int frame, InputBits own)=>
                new(frame,seat==0?own:0,seat==1?own:0);
            for(int i=0;i<5;i++)s=sim.Step(s,Input(s.Frame,0)).State;
            int latch(BattleState state,int who) {
                var read=state.SourceObjects!.ReadUnique(who,61,"var(2)");
                Check(read.Kind==SourceObjectReadKind.Found,"helper instance and slot must exist");
                return read.Value!.Value;
            }
            Check(latch(s,seat)==0 && s.SourceObjects!.Instances.Count==2,"authored two-seat continuous creation");
            int budget=super?1:2, restoredFrames=0;
            BattleState? resumed=null;
            for(int i=0;i<3;i++){
                s=Pause(s,super);
                var input=Input(s.Frame,i==0?press:0);
                s=sim.Step(s,input).State;
                Check(latch(s,seat)==(i==0 || budget==1 ? 3 : 2) && latch(s,1-seat)==0,
                      $"budget={budget}, step={i}, latch={latch(s,seat)}");
                Check(s.Fighter(seat).MoveId is null,"frozen root cannot start direct command");
                if(resumed is null)resumed=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
                else {
                    resumed=sim.Step(Pause(resumed,super),input).State;
                    Check(BattleCheckpoint.Write(s).SequenceEqual(BattleCheckpoint.Write(resumed)),"frozen replay");
                    restoredFrames++;
                }
            }
            bool entered=false;int changes=0, damage=0;
            for(int i=0;i<18;i++){
                int before=s.Fighter(1-seat).Health;
                var input=Input(s.Frame,0);
                s=sim.Step(s,input).State;resumed=sim.Step(resumed!,input).State;
                Check(BattleCheckpoint.Write(s).SequenceEqual(BattleCheckpoint.Write(resumed)),"resumed replay");
                restoredFrames++;
                entered|=s.Fighter(seat).MoveId=="F6OwnedState188";
                if(s.Fighter(1-seat).Health<before){changes++;damage=before-s.Fighter(1-seat).Health;}
            }
            Check(entered && changes==1 && damage==(super?14:13),"one real dynamic hit after release, damage="+damage);
            Console.WriteLine($"F10 source chain seat={seat} freeze={(super?"Super":"Pause")} finiteBudget={budget} damage={damage} checkpointFrames={restoredFrames}");
        }
        Console.WriteLine("4/4 generated-clock frozen input / dynamic root settlement cases; no Windows claims.");
    }
}
