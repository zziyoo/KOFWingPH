using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public class R19F59EntryLifeTests
{
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/root-life-entry",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"tools/R19F/root_life_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    private static readonly Lazy<SourceObjectPlanDocument> Full=new(()=>Build("full")), Dead=new(()=>Build("dead")), One=new(()=>Build("one"));
    private static BattleState Birth(int maximum)=>new(0,[
        FighterState.Create(0,maximum,-100,Facing.Right) with {Health=Math.Max(1,maximum/3)},
        FighterState.Create(1,maximum==1?1:maximum+86,100,Facing.Left) with {Health=Math.Max(1,(maximum==1?1:maximum+86)/3)}],30,roundTimerRemainingFrames:60);

    [Theory][InlineData(false,137,false)][InlineData(true,777,true)][InlineData(false,1,true)]
    public void ActualMatchSeesZeroLifeButAliveAndKeepsIndexedEffectsAndResetsTheNextRound(bool red,int maximum,bool swap){
        var a=swap?Dead.Value:Full.Value;var b=swap?Full.Value:Dead.Value;var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var m=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,initialStateFactory:_=>Birth(maximum),
            sourceObjectsForRoster:_=>plan,sourceEntryLifeRules:new(red,true));m.StartMatch();
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:m.CurrentSourceRound);
        var birth=m.CurrentBattleState!;Assert.All(birth.Fighters,f=>{
            Assert.Equal(-2,f.SourceEntryLife!.GetHitPlayerNo);Assert.Equal(-1,f.SourceEntryLife.LastHitter);Assert.Equal(0,f.SourceEntryLife.WinType);
        });
        for(int i=0;i<12;i++){
            var snapshot=BattleCheckpoint.Read(BattleCheckpoint.Write(m.CurrentBattleState!));var input=FrameInput.Empty(i);
            m.StepExact(1,_=>input);var state=m.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(sim.Step(snapshot,input).State));
            Assert.All(state.Fighters,f=>{
                Assert.Equal(f.MaxHealth,f.Health);Assert.False(f.SourceEntryLife!.KnockedOut);
                Assert.Equal(red?0:f.MaxHealth,f.SourceEntryLife.RedLife);Assert.Equal(6,f.SourceEntryLife.WinType);
            });
            Assert.Equal(-2,state.Fighter(0).SourceEntryLife!.LastHitter);Assert.Equal(-1,state.Fighter(1).SourceEntryLife!.LastHitter);
            if(i==0){
                Assert.Equal(9902,state.Fighter(swap?1:0).SourceNeutral!.Animation);
                Assert.Equal(9901,state.Fighter(swap?0:1).SourceNeutral!.Animation); // !Alive is false at temporary zero
                Assert.False(state.Round.IsFinished);
            }
        }
        m.StepExact(48);Assert.Equal(MatchPhase.BetweenRounds,m.State.Phase);m.StartNextRound();
        // The custom factory still returns partial life; the actual later-round native reset restores maximum.
        Assert.All(m.CurrentBattleState!.Fighters,f=>{
            Assert.Equal(f.MaxHealth,f.Health);Assert.Equal(f.MaxHealth,f.SourceEntryLife!.RedLife);
            Assert.Equal(0,f.SourceEntryLife.WinType);Assert.Equal(-1,f.SourceEntryLife.LastHitter);
        });
        m.StepExact(1);Assert.All(m.CurrentBattleState!.Fighters,f=>{
            Assert.Equal(f.MaxHealth,f.Health);Assert.Equal(f.MaxHealth,f.SourceEntryLife!.RedLife);Assert.Equal(0,f.SourceEntryLife.WinType);
        });
    }

    [Fact] public void SourceLifeEqualsOneSurvivesTheFirstRoundGuardAndIsNotFoldedFalse(){
        var a=One.Value;var roster=new FightRoster(a.Fighter,a.Fighter);var plan=SourceObjectPlanLoader.Load(a,a)!.ForRoster(roster);
        var m=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,initialStateFactory:_=>Birth(1),sourceObjectsForRoster:_=>plan);
        m.StartMatch();m.StepExact(1);Assert.All(m.CurrentBattleState!.Fighters,f=>Assert.Equal(9901,f.SourceNeutral!.Animation));
        m.StepExact(59);m.StartNextRound();m.StepExact(1);
        Assert.All(m.CurrentBattleState!.Fighters,f=>Assert.Equal(9902,f.SourceNeutral!.Animation));
    }

    [Fact] public void PauseReplayPreservesCompletedOpeningEffectsAndBirthStopsAreRejected(){
        var a=Full.Value;var roster=new FightRoster(a.Fighter,a.Fighter);var plan=SourceObjectPlanLoader.Load(a,a)!.ForRoster(roster);
        var m=new MatchSession(new(),(_,_)=>roster,initialStateFactory:_=>Birth(137),sourceObjectsForRoster:_=>plan);m.StartMatch();
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:m.CurrentSourceRound);
        BattleState Pause(BattleState s)=>new(s.Frame,s.Fighters,s.StateVersion,s.Round,s.Projectiles,s.NextProjectileId,s.RoundTimerRemainingFrames,
            scriptedPause:new(1,1,true),sourceObjects:s.SourceObjects);
        Assert.Throws<ArgumentException>(()=>sim.Step(Pause(m.CurrentBattleState!),FrameInput.Empty(0)));
        m.StepExact(1);var state=Pause(m.CurrentBattleState!);var before=state.Fighters.Select(f=>f.SourceEntryLife).ToArray();
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));var next=sim.Step(state,FrameInput.Empty(1)).State;
        Assert.Equal(before,next.Fighters.Select(f=>f.SourceEntryLife));
        Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(sim.Step(restored,FrameInput.Empty(1)).State));
    }

    [Theory][InlineData("missing")][InlineData("origin")][InlineData("lastHitter")][InlineData("redLife")][InlineData("winType")]
    public void LifeSnapshotsRejectMissingAndImpossibleOpeningFacts(string defect){
        var a=Full.Value;var roster=new FightRoster(a.Fighter,a.Fighter);var plan=SourceObjectPlanLoader.Load(a,a)!.ForRoster(roster);
        var m=new MatchSession(new(),(_,_)=>roster,sourceObjectsForRoster:_=>plan);m.StartMatch();m.StepExact(1);
        var json=JsonNode.Parse(BattleCheckpoint.Write(m.CurrentBattleState!))!;var root=json["Fighters"]![1]!["State"]!;
        if(defect=="missing")root.AsObject().Remove("SourceEntryLife");
        else root["SourceEntryLife"]![defect switch {"origin"=>"GetHitPlayerNo","lastHitter"=>"LastHitter","redLife"=>"RedLife",_=>"WinType"}]=defect switch {"origin"=>-1,"lastHitter"=>-2,"redLife"=>-1,_=>99};
        Assert.ThrowsAny<Exception>(()=>BattleCheckpoint.Read(Encoding.UTF8.GetBytes(json.ToJsonString())));
    }

    [Fact] public void AnUnprovedHostOrChangedLifeOptionsCannotResumeNativeOpening(){
        var a=Full.Value;var roster=new FightRoster(a.Fighter,a.Fighter);var plan=SourceObjectPlanLoader.Load(a,a)!.ForRoster(roster);
        var m=new MatchSession(new(),(_,_)=>roster,sourceObjectsForRoster:_=>plan);m.StartMatch();
        foreach(var context in new[]{m.CurrentSourceRound with {EntryLifeRules=null},m.CurrentSourceRound with {EntryLifeRules=new(true)}}){
            var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:context);
            Assert.Throws<ArgumentException>(()=>sim.Step(m.CurrentBattleState!,FrameInput.Empty(0)));
        }
    }

    [Theory][InlineData("indexed")][InlineData("birth-win")][InlineData("birth-red")][InlineData("birth-hitter")][InlineData("mixed")][InlineData("unseeded")]
    public void DirectStepsRejectTheSameImpossibleLifeFactsAsCheckpoints(string defect){
        var a=Full.Value;bool mixed=defect=="mixed";
        var roster=new FightRoster(a.Fighter,mixed?new("legacy",[],[]):a.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,mixed?null:a)!.ForRoster(roster);
        var m=new MatchSession(new(),(_,_)=>roster,sourceObjectsForRoster:_=>plan);m.StartMatch();
        if(defect=="indexed")m.StepExact(1);
        var state=m.CurrentBattleState!;var roots=state.Fighters.ToArray();int seat=defect is "indexed" or "mixed"?1:0;
        var life=roots[seat].SourceEntryLife!;
        if(defect!="unseeded")roots[seat]=roots[seat] with {SourceEntryLife=defect switch {
            "indexed" or "birth-hitter"=>life with {LastHitter=-2},"birth-win" or "mixed"=>life with {WinType=6},_=>life with {RedLife=life.RedLife-1}}};
        var invalid=new BattleState(state.Frame,roots,defect=="unseeded"?BattleState.CurrentStateVersion:state.StateVersion,state.Round,roundTimerRemainingFrames:state.RoundTimerRemainingFrames,
            sourceObjects:defect=="unseeded"?null:state.SourceObjects);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:m.CurrentSourceRound);
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Write(invalid));
        Assert.Throws<ArgumentException>(()=>sim.Step(invalid,FrameInput.Empty(invalid.Frame)));
    }
}
