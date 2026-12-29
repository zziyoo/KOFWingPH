using System.Diagnostics;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F54RootIntegerTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Persistent=new(()=>Generate("persistent"));
    private static readonly Lazy<SourceObjectPlanDocument> Effect=new(()=>Generate("ko-explod"));
    private static readonly Lazy<SourceObjectPlanDocument> Terminal=new(()=>Generate("terminal"));
    private static readonly Lazy<SourceObjectPlanDocument> ResetAll=new(()=>Generate("default"));

    private static SourceObjectPlanDocument Generate(string variant,bool rebindActionSlot=false)
    {
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/f54",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"tools/R19F/root_integer_acceptance.py","--out",path,"--case",variant}) info.ArgumentList.Add(arg);
        using var process=Process.Start(info)!;
        string output=process.StandardOutput.ReadToEnd();
        string error=process.StandardError.ReadToEnd();
        Assert.True(process.WaitForExit(90000));
        Assert.True(process.ExitCode==0,output+error);
        string build=Path.Combine(path,"generated");
        var data=File.ReadAllText(Path.Combine(build,"fighter.json"));
        if(rebindActionSlot) data=data.Replace("\"var(05)\"","\"var(03)\"",StringComparison.Ordinal);
        var fighter=FighterDataLoader.Load(data);
        return new(fighter,File.ReadAllText(Path.Combine(build,"source-object-plan.json")),variant);
    }

    private static BattleState Init(int? timer=null)=>new(0,[
        FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],
        BattleState.CurrentStateVersion,roundTimerRemainingFrames:timer);

    private static int Slot(BattleState state,int seat,int id)=>
        state.SourceObjects!.RootVariables![seat][$"var({id})"];

    [Theory][InlineData(0)][InlineData(1)]
    public void TrueZeroBeforeAnyWriterThenActualOwnedSourceWritesCanSelectTheMode(int seat)
    {
        var owned=Persistent.Value;
        var empty=new FighterDefinition("legacy",[],[]);
        var roster=seat==0?new FightRoster(owned.Fighter,empty):new FightRoster(empty,owned.Fighter);
        var sidecar=(seat==0?SourceObjectPlanLoader.Load(owned,null):SourceObjectPlanLoader.Load(null,owned))!;
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:sidecar.ForRoster(roster));
        var s=Init();
        for(int t=1;t<=8;t++)
        {
            var input=FrameInput.Empty(s.Frame);
            var n=sim.Step(s,input).State;
            var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State;
            Assert.Equal(BattleCheckpoint.Write(n),BattleCheckpoint.Write(replay));
            Assert.Equal(t>=5?9:0,Slot(n,seat,30));
            Assert.Equal(t>=6?1:0,Slot(n,seat,31));
            Assert.Empty(n.SourceObjects!.RootVariables![1-seat]);
            Assert.Equal(t<8?9900:9902,n.Fighter(seat).SourceNeutral!.Animation);
            s=n;
        }
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void MatchRetainsAtBoundaryNotBelowAndFreshRematchResetsBoth(int seat)
    {
        var carry=Terminal.Value;var reset=ResetAll.Value;
        var p1=seat==0?carry:reset;var p2=seat==1?carry:reset;
        var roster=new FightRoster(p1.Fighter,p2.Fighter);
        var plan=SourceObjectPlanLoader.Load(p1,p2)!;
        var match=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>roster,
            initialStateFactory:r=>Init(r.RoundTimerFrames),sourceObjectsForRoster:plan.ForRoster);
        match.StartMatch();
        match.StepExact(55);
        Assert.Equal(9,Slot(match.CurrentBattleState!,seat,30));
        Assert.Equal(1,Slot(match.CurrentBattleState!,seat,31));
        Assert.Equal(1,Slot(match.CurrentBattleState!,1-seat,31));
        match.StepExact(5);
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        match.StartNextRound();
        Assert.Equal(0,Slot(match.CurrentBattleState!,seat,30));
        Assert.Equal(7,Slot(match.CurrentBattleState!,seat,31)); // final eligible -2 write was made on the timeout tick
        Assert.Equal(0,Slot(match.CurrentBattleState!,1-seat,30));
        Assert.Equal(0,Slot(match.CurrentBattleState!,1-seat,31));
        match.RestartMatch();
        Assert.Equal(0,Slot(match.CurrentBattleState!,seat,31));
        Assert.Equal(0,Slot(match.CurrentBattleState!,1-seat,31));
    }

    [Fact]
    public void PaddedSourceSlotUsesTheSameCanonicalOwnerInImportAndTypedLoad()
    {
        var owned=Generate("padded");
        var roster=new FightRoster(owned.Fighter,new FighterDefinition("legacy",[],[]));
        var sidecar=SourceObjectPlanLoader.Load(owned,null)!;
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:sidecar.ForRoster(roster));
        var s=Init();
        for(int t=0;t<5;t++)s=sim.Step(s,FrameInput.Empty(s.Frame)).State;
        Assert.Equal(0,Slot(s,0,3));
        Assert.Equal(9,Slot(s,0,30));
        Assert.DoesNotContain("var(03)",s.SourceObjects!.RootVariables![0].Keys);
    }

    [Theory][InlineData("replacement")][InlineData("changed-corpus")]
    public void MatchCarriesReloadedSameLogicalRootWithoutCarryingReplacedOpponent(string nextOpponent)
    {
        var first=Persistent.Value;
        var reloaded=Generate("persistent");
        var replacement=Generate(nextOpponent);
        Assert.NotSame(first.Fighter,reloaded.Fighter);
        Assert.Equal(first.Json,reloaded.Json);
        var opening=new FightRoster(first.Fighter,first.Fighter);
        var next=new FightRoster(reloaded.Fighter,replacement.Fighter);
        var openingPlan=SourceObjectPlanLoader.Load(first,first)!;
        var nextPlan=SourceObjectPlanLoader.Load(reloaded,replacement)!;
        int round=0;
        var match=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>++round==1?opening:next,
            initialStateFactory:r=>Init(r.RoundTimerFrames),sourceObjectsForRoster:r=>
                (ReferenceEquals(r,opening)?openingPlan:nextPlan).ForRoster(r));
        match.SelectFighters(first.Fighter.FighterId,first.Fighter.FighterId);
        match.StartMatch();
        match.StepExact(60);
        match.StartNextRound();
        Assert.Equal(1,Slot(match.CurrentBattleState!,0,31));
        Assert.Equal(0,Slot(match.CurrentBattleState!,1,31));
    }

    [Fact]
    public void OpeningInputDoesNotExecuteLiveNativeIntegerWriters()
    {
        var owned=Persistent.Value;
        var roster=new FightRoster(owned.Fighter,new FighterDefinition("legacy",[],[]));
        var sidecar=SourceObjectPlanLoader.Load(owned,null)!;
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:sidecar.ForRoster(roster));
        var session=new BattleSession(initialState:Init(),simulation:sim);
        session.Scheduler.Pause();
        session.PrimeOpeningInputs(Enumerable.Range(0,6).Select(FrameInput.Empty).ToArray(),new InputBuffer());
        var opened=session.CurrentState;
        Assert.Equal(6,opened.Frame);
        Assert.Equal(0,Slot(opened,0,31));
        Assert.Null(opened.Fighter(0).SourceNeutral);
        var live=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(opened)),FrameInput.Empty(opened.Frame)).State;
        Assert.Equal(1,Slot(live,0,31));
        Assert.NotNull(live.Fighter(0).SourceNeutral);
    }

    [Theory][InlineData(0,true)][InlineData(1,true)][InlineData(0,false)][InlineData(1,false)]
    public void ActualKoKeepsAlreadyExecutedRootWritesWithAnActiveExplod(int seat,bool showOutro)
    {
        var owned=Effect.Value;var rival=new FighterDefinition("RoundEnemy",[],[]);
        var roster=seat==0?new FightRoster(owned.Fighter,rival):new FightRoster(rival,owned.Fighter);
        var plan=(seat==0?SourceObjectPlanLoader.Load(owned,null):SourceObjectPlanLoader.Load(null,owned))!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),playRoundEndOutro:showOutro,sourceObjects:plan);
        var state=new BattleState(0,[FighterState.Create(0,1000,-24,Facing.Right) with {Health=seat==0?1000:1},
            FighterState.Create(1,1000,24,Facing.Left) with {Health=seat==1?1000:1}],BattleState.CurrentStateVersion);
        for(int t=0;t<24;t++) {
            var input=new FrameInput(state.Frame,seat==0 && t==2?InputBits.LightPunch:0,seat==1 && t==2?InputBits.LightPunch:0);
            var next=sim.Step(state,input).State;
            if(next.Fighter(1-seat).Health==0) {
                Assert.NotEmpty(state.SourceObjects!.Explods!.Instances);
                Assert.Equal(showOutro,next.RoundOutro.IsActive);
                Assert.Equal(!showOutro,next.Round.IsFinished);
                Assert.Equal(Slot(state,seat,32)+1,Slot(next,seat,32));
                var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State;
                Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(replay));
                if(showOutro) {
                    var tail=sim.Step(next,FrameInput.Empty(next.Frame)).State;
                    Assert.Equal(Slot(next,seat,32),Slot(tail,seat,32));
                }
                return;
            }
            state=next;
        }
        Assert.Fail("An ordinary owned strike should KO the one-HP defender.");
    }

    [Fact]
    public void SimultaneousActualKoPreservesBothAlreadyExecutedRootWrites()
    {
        var owned=Effect.Value;
        var roster=new FightRoster(owned.Fighter,owned.Fighter);
        var plan=SourceObjectPlanLoader.Load(owned,owned)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:plan);
        var state=new BattleState(0,[FighterState.Create(0,1000,-24,Facing.Right) with {Health=1},
            FighterState.Create(1,1000,24,Facing.Left) with {Health=1}],BattleState.CurrentStateVersion);
        for(int t=0;t<24;t++) {
            var buttons=t==2?InputBits.LightPunch:InputBits.None;
            var input=new FrameInput(state.Frame,buttons,buttons);
            var next=sim.Step(state,input).State;
            if(next.RoundOutro.IsActive) {
                Assert.Equal(0,next.Fighter(0).Health);
                Assert.Equal(0,next.Fighter(1).Health);
                Assert.Equal(2,state.SourceObjects!.Explods!.Instances.Count);
                Assert.Equal(Slot(state,0,32)+1,Slot(next,0,32));
                Assert.Equal(Slot(state,1,32)+1,Slot(next,1,32));
                return;
            }
            state=next;
        }
        Assert.Fail("Both ordinary strikes should produce an actual same-frame double KO.");
    }

    [Fact]
    public void TypedNativeRosterRejectsAnActionLocalAliasWithoutBanningAnUnrelatedSlot()
    {
        var valid=Generate("alias-control");var edited=Generate("alias-control",rebindActionSlot:true);
        var legacy=new FighterDefinition("legacy",[],[]);
        Assert.Contains(valid.Fighter.Moves,m=>m.SourceProgram?.InitialVariables.ContainsKey("var(05)")==true);
        Assert.Contains(edited.Fighter.Moves,m=>m.SourceProgram?.InitialVariables.ContainsKey("var(03)")==true);
        var good=new FightRoster(valid.Fighter,legacy);
        var goodPlan=SourceObjectPlanLoader.Load(valid,null)!.ForRoster(good);
        var sim=new BattleSimulation(good,new StageDefinition(-640,640,0,1),sourceObjects:goodPlan);
        var live=sim.Step(Init(),FrameInput.Empty(0)).State;
        Assert.Equal(0,Slot(live,0,3));
        var bad=new FightRoster(edited.Fighter,legacy);
        Assert.Contains("aliases the persistent root bank",Assert.Throws<ArgumentException>(()=>
            SourceObjectPlanLoader.Load(edited,null)!.ForRoster(bad)).Message);
    }
}
