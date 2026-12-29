using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.State;

internal static class GlobalChainCases
{
    static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    public static void Run(string root,string fighter,string canonical) {
        foreach(int seat in new[]{0,1}) foreach(string variant in new[]{"missing","ambiguous","closed","cross","multi"}) {
            var sign=seat==0?1:-1;
            string cfg=variant=="cross"?fighter:File.ReadAllText(Path.Combine(root,variant,"fighter.json"));
            string side=variant=="cross"?canonical:File.ReadAllText(Path.Combine(root,variant,"source-object-plan.json"));
            var f=FighterDataLoader.LoadDocument(cfg,"F9 authored").Definition;
            var scoped=SourceObjectPlanLoader.Load(new(f,side,"seat 0"),new(f,side,"seat 1"))!;
            Facing Face(int d)=>d==1?Facing.Right:Facing.Left;
            InputBits Dir(int d)=>d==1?InputBits.Right:InputBits.Left;
            var roots=new FighterState[2];
            roots[seat]=FighterState.Create(seat,1000,0,Face(sign));
            roots[1-seat]=FighterState.Create(1-seat,1000,(variant=="cross"?70:42)*sign,Face(-sign));
            if(variant=="cross")roots[1-seat]=roots[1-seat] with { LogicState=FighterLogicState.Airborne,PositionY=150,
                VelocityX=-50*sign,JumpKind=JumpKind.HighJump};
            var m=new MatchSession(new(),(_,_)=>new FightRoster(f,f), _=>new BattleState(0,roots,BattleState.CurrentStateVersion),
                sourceObjectsForRoster:scoped.ForRoster);
            m.StartMatch();
            var entered=new HashSet<string>();var faults=new HashSet<SourceHitDefFault>();bool split=false,armed=false;var events=new List<(int damage,int atkStop,int defStop)>();
            BattleState? restored=null;var replay=new NewKOF.BattleCore.Simulation.BattleSimulation(new FightRoster(f,f),sourceObjects:scoped.ForRoster(new FightRoster(f,f)));
            int restoredFrames=0;
            for(int tick=0;tick<34;tick++){
                InputBits input=0;
                var prev=m.CurrentBattleState!;
                if(variant=="cross") {
                    if(tick==0)input=InputBits.LightKick;
                    if(!armed && prev.SourceObjects is {} os && os.Instances.Single(x=>x.OwnerSeat==seat && x.SourceId==61).Facing!=prev.Fighter(seat).Facing) {
                        split=true;var helper=os.Instances.Single(x=>x.OwnerSeat==seat && x.SourceId==61);
                        input=Dir(helper.Facing==Facing.Right?1:-1)|InputBits.LightPunch;armed=true;
                    }
                } else if(tick==4)input=Dir(sign)|InputBits.LightPunch;
                m.StepExact(1,i=>new(i,seat==0?input:0,seat==1?input:0));
                var state=m.CurrentBattleState!;
                if(variant=="multi"){
                    foreach(var e in m.LastEvents.Select(x=>x.RoundEvent).Where(e=>e.Type==BattleEventType.Hit))
                        events.Add((e.Amount,state.Fighter(seat).HitstopRemainingFrames,state.Fighter(1-seat).HitstopRemainingFrames));
                    if(restored is not null){ restored=replay.Step(restored,new FrameInput(restored.Frame,seat==0?input:0,seat==1?input:0)).State;
                        Check(BattleCheckpoint.Write(restored).SequenceEqual(BattleCheckpoint.Write(state)),"restored multi-hit diverged");restoredFrames++; }
                    else if(events.Count==1)restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
                }
                if(state.Fighter(seat).MoveId is {} move)entered.Add(move);
                if(state.Fighter(seat).SourceAction?.EvaluatedHitDef is {} hit)faults.Add(hit.Fault);
                if(variant=="ambiguous" && tick>=3)Check(state.SourceObjects!.ReadUnique(seat,61,"var(2)").Kind==SourceObjectReadKind.Ambiguous,"duplicate source IDs are distinct instances");
                if(variant=="missing")Check(state.SourceObjects!.ReadUnique(seat,61,"var(2)").Kind==SourceObjectReadKind.Missing,"delayed creator did not run prematurely");
            }
            if(variant=="cross")Check(split && armed && entered.SetEquals(["F6OwnedState181","F6OwnedState188"]),"real side switch: helper-relative world edge opens later action: "+string.Join(",",entered));
            else if(variant=="multi")Check(events.SequenceEqual([(15,3,3),(9,1,2)]) && m.CurrentBattleState!.Fighter(1-seat).Health==976 && restoredFrames>15,
                "two exact activations, no contact repeated in hitstop and same mid-attack replay: "+string.Join(",",events));
            else if(variant=="closed")Check(!entered.Contains("F6OwnedState188") && m.CurrentBattleState!.Fighter(1-seat).Health==1000,"authored command guard blocked both candidates");
            else Check(entered.Contains("F6OwnedState188") && faults.Contains(variant=="missing"?SourceHitDefFault.MissingObject:SourceHitDefFault.AmbiguousObject) &&
                m.CurrentBattleState!.Fighter(1-seat).Health==1000,"faulted activation cannot produce damage: "+variant+"/"+string.Join(",",faults));
            Console.WriteLine($"seat={seat} F9={variant} faults={string.Join(",",faults)} entered={string.Join(",",entered)} splitFacing={split} multiRestoredFrames={restoredFrames}");
        }
        Console.WriteLine("10/10 additional generated missing/ambiguous/gate/cross/multi MatchSession cases.");
    }
}
