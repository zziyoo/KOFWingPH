using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F55OpeningInputTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Warm=new(()=>Generate("input-warm"));
    private static readonly Lazy<SourceObjectPlanDocument> Cool=new(()=>Generate("input-cool"));
    private static readonly Lazy<SourceObjectPlanDocument> PreWarm=new(()=>Generate("input-preintro"));
    private static readonly Lazy<SourceObjectPlanDocument> PreCool=new(()=>Generate("input-preintro-cool"));
    private static readonly Lazy<SourceObjectPlanDocument> Inert=new(()=>Generate("one"));
    private static readonly Lazy<SourceObjectPlanDocument> Zero=new(()=>Generate("input-zero-clock"));

    internal static SourceObjectPlanDocument Generate(string variant,bool dropOpeningControlProof=false)
    {
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/f55",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"tools/R19F/root_palette_bootstrap_acceptance.py","--out",path,"--case",variant})info.ArgumentList.Add(arg);
        using var p=Process.Start(info)!;
        string stdout=p.StandardOutput.ReadToEnd(),error=p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(90000));
        Assert.True(p.ExitCode==0,stdout+error);
        var result=Path.Combine(path,"generated");
        Assert.True(File.Exists(Path.Combine(result,"source-object-plan.json")),stdout+File.ReadAllText(Path.Combine(result,"import-report.json")));
        string fighterJson=File.ReadAllText(Path.Combine(result,"fighter.json"));
        string planJson=File.ReadAllText(Path.Combine(result,"source-object-plan.json"));
        if(dropOpeningControlProof) {
            var fighterNode=JsonNode.Parse(fighterJson)!;
            var planNode=JsonNode.Parse(planJson)!;
            fighterNode["sourceNeutral"]!["openingPaletteProvider"]!.AsObject().Remove("controlLockedOnEntry");
            planNode["rootPaletteBootstrap"]!.AsObject().Remove("controlLockedOnEntry");
            fighterJson=fighterNode.ToJsonString();planJson=planNode.ToJsonString();
        }
        return new(FighterDataLoader.Load(fighterJson),planJson,variant);
    }
    private static BattleState Start()=>new(0,[FighterState.Create(0,1000,-160,Facing.Right),
        FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion,roundTimerRemainingFrames:60);
    private static int Mode(BattleState s,int seat)=>s.SourceObjects!.RootVariables![seat]["var(31)"];
    private static InputBits Action(int seat,bool ownForward=true)=>
        InputBits.LightPunch|((seat==0)==ownForward?InputBits.Right:InputBits.Left);
    private static FrameInput Tick(int frame,int seat,InputBits bits)=>new(frame,seat==0?bits:0,seat==1?bits:0);
    private static BattleState Replay(BattleSimulation sim,BattleState s,FrameInput input)
    {
        var output=sim.SampleOpeningInput(s,input).State;
        Assert.Equal(BattleCheckpoint.Write(output),BattleCheckpoint.Write(sim.SampleOpeningInput(
            BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State));
        return output;
    }
    private static (FightRoster Roster,IsolatedSourceObjectPlan Plan,BattleSimulation Sim) Build(SourceObjectPlanDocument a,SourceObjectPlanDocument b)
    {
        var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!;
        return(roster,plan,new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster)));
    }

    [Theory]
    [InlineData(0,0,false)][InlineData(1,0,false)] // Only at birth: no command in newborn.
    [InlineData(0,1,true)][InlineData(1,1,true)]   // Held across birth becomes first helper sample.
    [InlineData(0,2,true)][InlineData(1,2,true)]   // Actual subsequent press.
    [InlineData(0,3,false)][InlineData(1,3,false)] // Same press with opponent-relative wrong way.
    [InlineData(0,4,true)][InlineData(1,4,true)]   // Diagonal forward still has held forward.
    [InlineData(0,5,false)][InlineData(1,5,false)] // NewKOF simultaneous horizontal neutral.
    [InlineData(0,6,true)][InlineData(1,6,true)]   // The last admitted local sample still applies.
    public void OpeningUsesFirstRealIndependentSampleAndBothActualSelectedPalettes(int seat,int shape,bool alternate)
    {
        var (roster,plan,sim)=Build(Warm.Value,Cool.Value);
        var b=Start();
        var history=Enumerable.Range(0,4).Select(f=>Tick(f,seat,shape switch {
            0=>f==0?Action(seat):0,
            1=>f<=1?Action(seat):0,
            2=>f==2?Action(seat):0,
            3=>f==2?Action(seat,false):0,
            4=>f==2?Action(seat)|InputBits.Down:0,
            5=>f==2?InputBits.Left|InputBits.Right|InputBits.LightPunch:0,
            _=>f==3?Action(seat):0
        })).ToArray();
        for(int f=0;f<history.Length;f++){
            b=Replay(sim,b,history[f]);
            Assert.Equal(60,b.RoundTimerRemainingFrames);
            Assert.All(b.Fighters,g=>{Assert.Equal(1000,g.Health);Assert.False(g.IsInMove);Assert.Null(g.SourceNeutral);});
            Assert.Equal(3,b.SourceObjects!.NextInstanceId);
            if(f<3){
                Assert.Equal(0,Mode(b,0));Assert.Equal(0,Mode(b,1));
                Assert.Equal(new[]{f+1,f+1},b.SourceObjects!.Instances.Select(o=>o.StateTicks));
                Assert.Contains("opening",Assert.Throws<ArgumentException>(()=>sim.Step(b,FrameInput.Empty(b.Frame))).Message);
                if(f==0)Assert.All(b.SourceObjects.Instances,o=>Assert.Equal(0,o.Execution.Variables["var(31)"]));
                if(f==2)Assert.Equal(alternate&&shape!=6?1:0,b.SourceObjects.Instances.Single(o=>o.OwnerSeat==seat).Execution.Variables["var(31)"]);
            }
        }
        Assert.Empty(b.SourceObjects!.Instances);
        Assert.Equal(seat==0&&alternate?6:4,Mode(b,0));
        Assert.Equal(seat==1&&alternate?8:5,Mode(b,1));
        var session=new BattleSession(initialState:Start(),simulation:sim);
        session.Scheduler.Pause();
        session.PrimeOpeningInputs(history,new InputBuffer());
        Assert.Equal(BattleCheckpoint.Write(b),BattleCheckpoint.Write(session.CurrentState));
        var live=sim.Step(b,FrameInput.Empty(b.Frame)).State;
        Assert.Equal(59,live.RoundTimerRemainingFrames);
        // The same human edge is still available to an independent buffered
        // root command. Source neutral reads actual mode on its first real
        // eligible tick, which can follow that ordinary root action.
        var seen=new List<int>[] {new(),new()};
        for(int f=0;f<36 && seen.Any(v=>v.Count==0);f++){
            for(int actor=0;actor<2;actor++)if(live.Fighter(actor).SourceNeutral is {} neutral)
                seen[actor].Add(neutral.Animation);
            live=sim.Step(live,FrameInput.Empty(live.Frame)).State;
        }
        Assert.NotEmpty(seen[0]);Assert.NotEmpty(seen[1]);
        Assert.Equal(seat==0&&alternate?9902:9901,seen[0][0]);
        Assert.Equal(seat==1&&alternate?9902:9901,seen[1][0]);
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void AuthoredFiniteBalancesSurviveOpeningAndUnthawableHostPauseFailsClosed(bool super)
    {
        var (_,_,sim)=Build(Warm.Value,Zero.Value);
        var start=Replay(sim,Start(),FrameInput.Empty(0));
        var warm=start.SourceObjects!.Instances.Single(i=>i.OwnerSeat==0);
        var zero=start.SourceObjects.Instances.Single(i=>i.OwnerSeat==1);
        Assert.Equal((2,int.MaxValue),(warm.PauseClock!.Value.PauseRemaining,warm.PauseClock.Value.SuperRemaining));
        Assert.Equal((0,0),(zero.PauseClock!.Value.PauseRemaining,zero.PauseClock.Value.SuperRemaining));
        var frozen=new BattleState(start.Frame,start.Fighters,start.StateVersion,start.Round,
            roundTimerRemainingFrames:60,scriptedPause:super?default:new(5,5,true),
            superPause:super?new(0,3,0):default,sourceObjects:start.SourceObjects);
        Assert.Contains("active global pause",Assert.Throws<NotSupportedException>(()=>
            sim.SampleOpeningInput(frozen,FrameInput.Empty(frozen.Frame))).Message);
        for(int f=1;f<=2;f++){
            start=Replay(sim,start,FrameInput.Empty(start.Frame));
            warm=start.SourceObjects!.Instances.Single(i=>i.OwnerSeat==0);
            zero=start.SourceObjects.Instances.Single(i=>i.OwnerSeat==1);
            Assert.Equal((f+1,f+1),(warm.StateTicks,zero.StateTicks));
            Assert.Equal((2,int.MaxValue),(warm.PauseClock!.Value.PauseRemaining,warm.PauseClock.Value.SuperRemaining));
            Assert.Equal((0,0),(zero.PauseClock!.Value.PauseRemaining,zero.PauseClock.Value.SuperRemaining));
        }
        start=Replay(sim,start,FrameInput.Empty(start.Frame));
        Assert.Empty(start.SourceObjects!.Instances);
        Assert.Equal(4,Mode(start,0));Assert.Equal(4,Mode(start,1));
        Assert.Equal(60,start.RoundTimerRemainingFrames);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void AuthoredAlternateModeCarriesIntoNextMatchRoundWithNoDuplicateOpening(int seat)
    {
        var (roster,plan,_)=Build(Warm.Value,Cool.Value);
        var match=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>roster,
            initialStateFactory:_=>Start(),sourceObjectsForRoster:plan.ForRoster);
        match.StartMatch();
        var round=match.CurrentRound!;
        round.Scheduler.Pause();
        round.PrimeOpeningInputs(Enumerable.Range(0,4).Select(f=>Tick(f,seat,f==1?Action(seat):0)).ToArray(),match.RoundInputBuffer);
        int chosen=seat==0?6:8;
        Assert.Equal(chosen,Mode(round.CurrentState,seat));
        round.Scheduler.Resume();
        match.StepExact(60);
        match.StartNextRound();
        round=match.CurrentRound!;
        Assert.Equal(chosen,Mode(round.CurrentState,seat));
        round.Scheduler.Pause();
        round.PrimeOpeningInputs([FrameInput.Empty(0)],match.RoundInputBuffer);
        Assert.Equal(1,round.CurrentState.SourceObjects!.NextInstanceId);
        Assert.Empty(round.CurrentState.SourceObjects.Instances);
        Assert.Equal(chosen,Mode(round.CurrentState,seat));
        round.Scheduler.Resume();
        match.StepExact(1);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void CompletedInertSeatCannotUnblockOtherOpeningAndLaterInputCannotChangeItsMode(int seat)
    {
        var (_,_,sim)=seat==0?Build(Warm.Value,Inert.Value):Build(Inert.Value,Warm.Value);
        var s=Replay(sim,Start(),FrameInput.Empty(0));
        Assert.Equal(4,Mode(s,1-seat));
        Assert.Equal(0,Mode(s,seat));
        Assert.Equal(seat,Assert.Single(s.SourceObjects!.Instances).OwnerSeat);
        Assert.Contains("opening",Assert.Throws<ArgumentException>(()=>sim.Step(s,FrameInput.Empty(1))).Message);
        for(int f=1;f<=3;f++)s=Replay(sim,s,FrameInput.Empty(f));
        Assert.Empty(s.SourceObjects!.Instances);
        var id=s.SourceObjects.NextInstanceId;
        s=Replay(sim,s,Tick(4,seat,Action(seat)));
        Assert.Equal(id,s.SourceObjects!.NextInstanceId);
        Assert.Empty(s.SourceObjects.Instances);
        Assert.Equal(4,Mode(s,seat));
        Assert.Equal(4,Mode(s,1-seat));
    }

    [Fact]
    public void TypedOpeningRejectsAnUnlinkedAlternateBranch()
    {
        var a=Warm.Value;
        var data=JsonNode.Parse(a.Json)!;
        var obj=data["definitions"]!.AsArray().Single(x=>x!["sourceId"]!.GetValue<int>()==77)!;
        obj["program"]!["controllers"]!.AsArray().RemoveAt(2);
        Assert.Contains("total",Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(
            a with {Json=data.ToJsonString()},null)).Message);
    }
    [Fact]
    public void TimedOpeningRejectsAnOldTypedDomainWithNoControlProof()
    {
        var timed=Generate("input-warm",dropOpeningControlProof:true);
        Assert.Contains("control",Assert.Throws<ArgumentException>(()=>
            SourceObjectPlanLoader.Load(timed,null)).Message,StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(SourceObjectPlanLoader.Load(Inert.Value,null));
    }

    [Theory]
    [InlineData("input-offstage-logic",1000)]
    [InlineData("input-offstage-y",0)]
    public void AuthoredOpeningLogicStartsAtIndependentUnclampedParentOffset(string variant,int sourceX)
    {
        var authored=Generate(variant);
        var (_,_,sim)=Build(authored,authored);
        var state=Start();
        for(int frame=0;frame<3;frame++){
            state=Replay(sim,state,FrameInput.Empty(state.Frame));
            Assert.Equal(2,state.SourceObjects!.Instances.Count);
            Assert.All(state.SourceObjects.Instances,helper=>{
                var x=helper.OwnerSeat==0 ? -160+sourceX : 160-sourceX;
                var world=Assert.IsType<SourceObjectSpace>(helper.WorldPose);
                Assert.Equal((x,-9999),(world.X.ToIntTruncated(),world.Y.ToIntTruncated()));
                Assert.Null(helper.Combat);
                Assert.Equal(helper.OwnerSeat==0?Facing.Right:Facing.Left,helper.Facing);
            });
            Assert.Equal(new[]{-160,160},state.Fighters.Select(f=>f.PositionX.ToIntTruncated()));
            Assert.Equal(60,state.RoundTimerRemainingFrames);
        }
        state=Replay(sim,state,FrameInput.Empty(state.Frame));
        Assert.Empty(state.SourceObjects!.Instances);
        Assert.All(state.SourceObjects.RootVariables!,bank=>Assert.Equal(4,bank["var(31)"]));
        Assert.Equal(59,sim.Step(state,FrameInput.Empty(state.Frame)).State.RoundTimerRemainingFrames);
    }

    [Fact]
    public void TypedOffstageOpeningUsesExistingIndependentSpace()
    {
        var inert=Warm.Value;
        var json=JsonNode.Parse(inert.Json)!;
        var helper=json["definitions"]!.AsArray().Single(d=>d!["sourceId"]!.GetValue<int>()==77)!;
        var site=json["spawnRules"]!.AsArray().Single(r=>r!["targetDefinitionId"]!.GetValue<string>()==helper["id"]!.GetValue<string>())!;
        site["space"]=new JsonObject{["basis"]="Parent",["x"]=0,["y"]=9999};
        var typed=inert with {Json=json.ToJsonString()};
        var (_,_,sim)=Build(typed,typed);
        var placed=Replay(sim,Start(),FrameInput.Empty(0));
        Assert.Equal(2,placed.SourceObjects!.Instances.Count);
        Assert.All(placed.SourceObjects.Instances,h=>Assert.Equal(-9999,h.WorldPose!.Value.Y.ToIntTruncated()));
        site["space"]!["facing"]=-1;
        var unsupported=typed with {Json=json.ToJsonString()};
        Assert.Contains("parent birth",Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(unsupported,null)).Message,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AuthoredPreIntroCannotBeRebrandedAsOrdinaryIntro()
    {
        var opening=PreWarm.Value;
        var (_,_,sim)=Build(opening,opening);
        var session=new BattleSession(initialState:Start(),simulation:sim);
        session.Scheduler.Pause();
        // Plain OpeningInput is phase 1, not a pre-intro entry.
        var error=Assert.Throws<ArgumentException>(()=>session.PrimeOpeningInputs(
            [FrameInput.Empty(0)],new InputBuffer()));
        Assert.Contains("pre-intro",error.Message,StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0,session.CurrentState.Frame);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void ActualFirstTeamPreIntroRecreatesAfterRetirementButNotAfterPhaseChange(int secondChoice)
    {
        var (roster,plan,_)=Build(PreWarm.Value,PreCool.Value);
        var bound=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),
            sourceObjects:plan.ForRoster(roster),sourceMatch:new SourceMatchContext(1,0,0,2,5){TeamRoundAges=new(0,0)});
        var state=Start();
        var schedule=bound.BuildTeamOpening(state,5,3);
        for(int t=0;t<8;t++){
            int selected=t==1?1-secondChoice:t==5?secondChoice:-1;
            var sample=selected<0?FrameInput.Empty(t):Tick(t,selected,Action(selected));
            var saved=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            var committed=bound.SampleOpeningInput(state,sample,schedule).State;
            Assert.Equal(BattleCheckpoint.Write(committed),
                BattleCheckpoint.Write(bound.SampleOpeningInput(saved,sample,schedule).State));
            state=committed;
            Assert.Equal(60,state.RoundTimerRemainingFrames);
            Assert.Equal(schedule,state.SourceOpening);
            Assert.Equal(t<4?3:5,state.SourceObjects!.NextInstanceId);
            if(t is 3 or 7)Assert.Empty(state.SourceObjects.Instances);
            else Assert.Equal(2,state.SourceObjects.Instances.Count);
            if(t==3){
                Assert.Equal(secondChoice==1?6:4,Mode(state,0));
                Assert.Equal(secondChoice==0?8:5,Mode(state,1));
                Assert.Contains("timeline",Assert.Throws<ArgumentException>(()=>bound.Step(state,FrameInput.Empty(4))).Message);
            }
            if(t==4){
                var live=state;
                Assert.Contains("context",Assert.Throws<ArgumentException>(()=>bound.SampleOpeningInput(
                    live,FrameInput.Empty(5),schedule with {IntroTicks=4})).Message);
            }
        }
        Assert.Equal(secondChoice==0?6:4,Mode(state,0));
        Assert.Equal(secondChoice==1?8:5,Mode(state,1));
        state=bound.Step(state,FrameInput.Empty(8)).State;
        Assert.Null(state.SourceOpening);
        Assert.Equal(59,state.RoundTimerRemainingFrames);
        Assert.Equal(5,state.SourceObjects!.NextInstanceId);
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void TeamSideAgeAdvancesOnDrawAndDoesNotResetWithRosterReplacement(bool replaceSeat)
    {
        var (roster,plan,_)=Build(PreWarm.Value,PreCool.Value);
        var (nextRoster,nextPlan,_)=Build(PreWarm.Value,Generate("input-preintro-replacement"));
        int entries=0;
        var match=new MatchSession(new MatchRules(roundTimeSeconds:1),
            (_,_)=>++entries==1 || !replaceSeat?roster:nextRoster,
            initialStateFactory:_=>Start(),
            sourceObjectsForRoster:r=>ReferenceEquals(r,roster)?plan.ForRoster(r):nextPlan.ForRoster(r));
        // Explicit selection avoids StartMatch's preliminary factory query.
        match.SelectFighters(roster.Fighter(0).FighterId,roster.Fighter(1).FighterId);
        match.StartMatch();
        var round=match.CurrentRound!;
        round.Scheduler.Pause();
        match.PrimeSourceOpeningInputs([FrameInput.Empty(0),Tick(1,0,Action(0))],
            [FrameInput.Empty(2),FrameInput.Empty(3)]);
        var s=round.CurrentState;
        Assert.Equal(3,s.SourceObjects!.NextInstanceId);
        Assert.Equal((6,5),(Mode(s,0),Mode(s,1)));
        Assert.Equal(4,round.Scheduler.TotalSteps);
        Assert.Equal(4,match.RoundInputBuffer.History.Count);
        round.Scheduler.Resume();
        match.StepExact(60);
        Assert.Equal(1,match.State.RoundsPlayed);
        Assert.Equal((0,0),(match.State.P1Wins,match.State.P2Wins));
        match.StartNextRound();
        round=match.CurrentRound!;
        if(!replaceSeat){
            Assert.Contains("timeline",Assert.Throws<ArgumentException>(()=>match.StepExact(1)).Message);
            Assert.Equal(0,round.CurrentState.Frame);
        }
        round.Scheduler.Pause();
        match.PrimeSourceOpeningInputs([Tick(0,1,Action(1)),FrameInput.Empty(1)],
            [FrameInput.Empty(2),FrameInput.Empty(3)]);
        s=round.CurrentState;
        Assert.Equal((1,1),(s.SourceOpening!.P1RoundsExisted,s.SourceOpening.P2RoundsExisted));
        Assert.Equal(1,s.SourceObjects!.NextInstanceId); // neither team side becomes "first" again
        Assert.Empty(s.SourceObjects.Instances);
        Assert.Equal(6,Mode(s,0));
        Assert.Equal(replaceSeat?0:5,Mode(s,1));
        round.Scheduler.Resume();
        if(replaceSeat)
            Assert.Contains("opening",Assert.Throws<ArgumentException>(()=>match.StepExact(1)).Message);
        else{
            match.StepExact(1);
            Assert.Null(round.CurrentState.SourceOpening);
            Assert.Equal(59,round.CurrentState.RoundTimerRemainingFrames);
        }
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void OpeningConfigCaptureReadsBothSeatsAfterActualEarlierControllerWrite(int flip)
    {
        var warm=Generate("input-preintro-config");
        var cool=Generate("input-preintro-config-cool");
        var (roster,plan,_)=flip==0?Build(warm,cool):Build(cool,warm);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster),
            sourceMatch:new SourceMatchContext(1,0,0,2,5){TeamRoundAges=new(0,0)});
        var state=Start();
        var schedule=sim.BuildTeamOpening(state,1,3);
        for(int tick=0;tick<4;tick++){
            var input=FrameInput.Empty(tick);
            var before=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            state=sim.SampleOpeningInput(state,input,schedule).State;
            Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(sim.SampleOpeningInput(before,input,schedule).State));
            for(int seat=0;seat<2;seat++){
                var objects=state.SourceObjects!.Instances.Where(i=>i.OwnerSeat==seat).ToArray();
                var cfg=Assert.Single(objects,i=>i.SourceId==94);
                int expected=seat==flip?(tick<2?3:7):(tick<2?0:11);
                Assert.Equal(expected,cfg.Execution.Variables["var(4)"]);
                if(tick==3){Assert.Single(objects);continue;}
                var reader=Assert.Single(objects,i=>i.SourceId==77);
                Assert.True(cfg.InstanceId<reader.InstanceId);
                Assert.Equal(expected,reader.Execution.Variables["var(6)"]);
            }
            Assert.Equal(60,state.RoundTimerRemainingFrames);
        }
        Assert.Equal(flip==0?(4,5):(5,4),(Mode(state,0),Mode(state,1)));
        var live=sim.Step(state,FrameInput.Empty(4)).State;
        Assert.Equal(59,live.RoundTimerRemainingFrames);
        Assert.All(live.SourceObjects!.Instances,i=>Assert.Equal(94,i.SourceId));
        Assert.Equal(2,live.SourceObjects.Instances.Count);
    }

    [Fact]
    public void ConfigurationStillCreatesAndRunsForTheMatureTeamWhenThePaletteReaderIsIneligible()
    {
        var (roster,plan,_)=Build(Generate("input-preintro-config"),Generate("input-preintro-config-cool"));
        var match=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>roster,
            initialStateFactory:_=>Start(),sourceObjectsForRoster:r=>plan.ForRoster(r));
        match.StartMatch();
        var first=match.CurrentRound!;
        first.Scheduler.Pause();
        match.PrimeSourceOpeningInputs([FrameInput.Empty(0)],
            [FrameInput.Empty(1),FrameInput.Empty(2),FrameInput.Empty(3)]);
        first.Scheduler.Resume();
        match.StepExact(60);
        Assert.Equal(1,match.State.RoundsPlayed);
        match.StartNextRound();
        var second=match.CurrentRound!;
        second.Scheduler.Pause();
        match.PrimeSourceOpeningInputs([], [FrameInput.Empty(0)]);
        var opening=second.CurrentState;
        Assert.Equal((1,1),(opening.SourceOpening!.P1RoundsExisted,opening.SourceOpening.P2RoundsExisted));
        Assert.Equal((4,5),(Mode(opening,0),Mode(opening,1)));
        Assert.Equal(new[]{3,0},opening.SourceObjects!.Instances.Select(i=>i.Execution.Variables["var(4)"]));
        Assert.All(opening.SourceObjects.Instances,i=>Assert.Equal(94,i.SourceId));
        second.Scheduler.Resume();
        match.StepExact(2);
        Assert.Equal(new[]{7,11},second.CurrentState.SourceObjects!.Instances.Select(i=>i.Execution.Variables["var(4)"]));
        Assert.All(second.CurrentState.SourceObjects.Instances,i=>Assert.Equal(94,i.SourceId));
    }

    [Theory][InlineData("second capture writer")][InlineData("padded provider slot")][InlineData("padded capture alias")]
    public void TypedConfigurationRefusesUnprovedLocalWriterScoping(string variation)
    {
        var existing=Generate("input-preintro-config");
        var root=JsonNode.Parse(existing.Json)!.AsObject();
        var definitions=root["definitions"]!.AsArray();
        var consumer=definitions.Single(d=>d!["sourceId"]!.GetValue<int>()==77)!["program"]!.AsObject();
        var config=definitions.Single(d=>d!["sourceId"]!.GetValue<int>()==94)!["program"]!.AsObject();
        var captures=consumer["controllers"]!.AsArray();
        var observed=captures[1]!.AsObject();
        if(variation=="second capture writer"){
            var extra=observed.DeepClone();
            extra["values"]!["var(6)"]=JsonNode.Parse("{\"kind\":\"number\",\"value\":\"3\",\"args\":[]}");
            captures.Insert(2,extra);
        } else if(variation=="padded provider slot"){
            var writes=config["controllers"]!.AsArray();
            var extra=writes[^1]!.DeepClone();
            var values=extra["values"]!.AsObject();
            values["var(04)"]=values["var(4)"]!.DeepClone();
            values.Remove("var(4)");
            config["initialVariables"]!["var(04)"]=0;
            writes.Add(extra);
        } else {
            var values=observed["values"]!.AsObject();
            values["var(031)"]=values["var(6)"]!.DeepClone();
            values.Remove("var(6)");
            var initial=consumer["initialVariables"]!.AsObject();
            initial.Remove("var(6)");
            initial["var(031)"]=0;
        }
        var edited=new SourceObjectPlanDocument(existing.Fighter,root.ToJsonString(),variation);
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(edited,null));
    }

    [Theory][InlineData(0,false)][InlineData(1,false)][InlineData(0,true)][InlineData(1,true)]
    public void NativeOpeningRetirementUsesPriorCounterAndOwnIndependentStart(int slowSeat,bool start)
    {
        var warm=Generate("input-preintro-config-exit");
        var cool=Generate("input-preintro-config-exit-cool");
        var (roster,plan,_)=slowSeat==1?Build(warm,cool):Build(cool,warm);
        var m=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>roster,initialStateFactory:_=>Start(),
            sourceObjectsForRoster:r=>plan.ForRoster(r));
        m.StartMatch();
        var battle=m.CurrentRound!;
        battle.Scheduler.Pause();
        int tail=start?2:62;
        var intro=Enumerable.Range(1,tail).Select(t=>Tick(t,
            t==2||start?slowSeat:1-slowSeat,t==1?InputBits.Start:t==2?InputBits.Taunt:InputBits.None)).ToArray();
        m.PrimeSourceOpeningInputs([FrameInput.Empty(0)],intro);
        var state=battle.CurrentState;
        Assert.All(state.SourceObjects!.Instances,o=>Assert.Equal(94,o.SourceId));
        Assert.Equal(slowSeat==1?(4,5):(5,4),(Mode(state,0),Mode(state,1)));
        Assert.Equal(60,state.RoundTimerRemainingFrames);
        battle.Scheduler.Resume();
        m.StepExact(1);
        Assert.Null(battle.CurrentState.SourceOpening);
        Assert.Equal(59,battle.CurrentState.RoundTimerRemainingFrames);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void HeldStartAndPhaseCounterRestoreBeforeTheActualLaterEdge(int slowSeat)
    {
        var warm=Generate("input-preintro-config-exit");
        var cool=Generate("input-preintro-config-exit-cool");
        var (roster,plan,_)=slowSeat==1?Build(warm,cool):Build(cool,warm);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster),
            sourceMatch:new SourceMatchContext(1,0,0,2,5){TeamRoundAges=new(0,0)});
        var state=Start();
        var schedule=sim.BuildTeamOpening(state,3,8);
        for(int t=0;t<schedule.TotalTicks;t++) {
            var bits=t is 1 or 2 or 3 or 5?InputBits.Start:t==4?InputBits.Taunt:InputBits.None;
            var input=Tick(t,slowSeat,bits);
            var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            state=sim.SampleOpeningInput(state,input,schedule).State;
            Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(sim.SampleOpeningInput(restored,input,schedule).State));
            var reader=state.SourceObjects!.Instances.SingleOrDefault(i=>i.OwnerSeat==slowSeat&&i.SourceId==77);
            if(t<5) {
                Assert.NotNull(reader);
                Assert.Equal(Math.Max(0,t-2),reader.Execution.Variables["var(7)"]);
                Assert.Equal(t is 1 or 2 or 3,reader.Input!.Value.HeldNativeStart);
                Assert.Equal(0,Mode(state,slowSeat));
            } else {
                Assert.Null(reader);
                Assert.Equal(5,Mode(state,slowSeat));
            }
            if(t==3)Assert.Equal(0,Mode(state,1-slowSeat)); // exact prior counter 0 is tested before increment
            if(t==4)Assert.Equal(4,Mode(state,1-slowSeat));
        }
        Assert.Equal(59,sim.Step(state,FrameInput.Empty(schedule.TotalTicks)).State.RoundTimerRemainingFrames);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void OpeningConfigWritesActualSameSeatParentAcrossNativeRoundReset(int flip)
    {
        var warm=Generate("input-preintro-config-parent");
        var cool=Generate("input-preintro-config-parent-cool");
        var (roster,plan,_)=flip==0?Build(warm,cool):Build(cool,warm);
        var m=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>roster,initialStateFactory:_=>Start(),
            sourceObjectsForRoster:r=>plan.ForRoster(r));
        m.StartMatch();
        var first=m.CurrentRound!;
        first.Scheduler.Pause();
        m.PrimeSourceOpeningInputs([FrameInput.Empty(0)],
            [FrameInput.Empty(1),FrameInput.Empty(2),FrameInput.Empty(3)]);
        int Get(BattleSession b,int seat,int slot)=>b.CurrentState.SourceObjects!.RootVariables![seat][$"var({slot})"];
        for(int seat=0;seat<2;seat++){
            Assert.Equal(seat==flip?41:52,Get(first,seat,28));
            Assert.Equal(seat==flip?43:54,Get(first,seat,33));
            var cfg=Assert.Single(first.CurrentState.SourceObjects!.Instances,i=>i.OwnerSeat==seat&&i.SourceId==94);
            Assert.DoesNotContain("var(28)",cfg.Execution.Variables.Keys);
            Assert.DoesNotContain("var(33)",cfg.Execution.Variables.Keys);
        }
        first.Scheduler.Resume();m.StepExact(60);m.StartNextRound();
        var second=m.CurrentRound!;
        for(int seat=0;seat<2;seat++){
            Assert.Equal(0,Get(second,seat,28));
            Assert.Equal(seat==flip?43:54,Get(second,seat,33));
        }
        second.Scheduler.Pause();
        m.PrimeSourceOpeningInputs([], [FrameInput.Empty(0)]);
        for(int seat=0;seat<2;seat++){
            Assert.Equal(seat==flip?41:52,Get(second,seat,28));
            Assert.Equal(seat==flip?43:54,Get(second,seat,33));
        }
        var checkpoint=BattleCheckpoint.Write(second.CurrentState);
        Assert.Equal(checkpoint,BattleCheckpoint.Write(BattleCheckpoint.Read(checkpoint)));
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void OpeningConfigExecutesRealDialectIntegerPowerAndTheOtherSeatsFalseComparison(int trueSeat)
    {
        var yes=Generate("input-preintro-config-power-true");
        var no=Generate("input-preintro-config-power-false");
        var (roster,plan,_)=trueSeat==0?Build(yes,no):Build(no,yes);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster),
            sourceMatch:new SourceMatchContext(1,0,0,2,5){TeamRoundAges=new(0,0)});
        var state=Start();
        var schedule=sim.BuildTeamOpening(state,1,3);
        for(int frame=0;frame<schedule.TotalTicks;frame++){
            var input=FrameInput.Empty(frame);
            var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            state=sim.SampleOpeningInput(state,input,schedule).State;
            Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(sim.SampleOpeningInput(restored,input,schedule).State));
            for(int seat=0;seat<2;seat++){
                int expected=frame<2&&seat==trueSeat?1:0;
                var provider=Assert.Single(state.SourceObjects!.Instances,o=>o.OwnerSeat==seat&&o.SourceId==94);
                Assert.Equal(expected,provider.Execution.Variables["var(4)"]);
                if(frame>=3)continue;
                var reader=Assert.Single(state.SourceObjects.Instances,o=>o.OwnerSeat==seat&&o.SourceId==77);
                Assert.Equal(expected,reader.Execution.Variables["var(6)"]);
            }
        }
        Assert.Equal((trueSeat==0?4:5,trueSeat==0?5:4),(Mode(state,0),Mode(state,1)));
        Assert.Equal(59,sim.Step(state,FrameInput.Empty(schedule.TotalTicks)).State.RoundTimerRemainingFrames);
    }

    [Theory]
    [InlineData("exact",true)]
    [InlineData("comparison",false)]
    [InlineData("cadence",false)]
    [InlineData("unproved range",false)]
    public void OpeningTypedConfigOnlyAdmitsTheProvedLocalIntegerPowerEquality(string variant,bool accepted)
    {
        var existing=Generate("input-preintro-config");
        var root=JsonNode.Parse(existing.Json)!.AsObject();
        var cfg=root["definitions"]!.AsArray().Single(d=>d!["sourceId"]!.GetValue<int>()==94)!["program"]!;
        var rows=cfg["controllers"]!.AsArray();
        var expr=JsonNode.Parse("""
            {"kind":"binary","value":"=","args":[{"kind":"binary","value":"**","args":[
            {"kind":"number","value":"3","args":[]},{"kind":"number","value":"5","args":[]}]},
            {"kind":"number","value":"243","args":[]}]}
            """)!;
        if(variant=="comparison")expr["value"]="!=";
        if(variant=="cadence")
            rows[0]!["condition"]=JsonNode.Parse("""
                {"kind":"binary","value":"=","args":[{"kind":"symbol","value":"time","args":[]},{"kind":"number","value":"0","args":[]}]}
                """);
        if(variant=="unproved range")
            rows[1]!["values"]!["var(4)"]=JsonNode.Parse("""{"kind":"number","value":"0","args":[]}""");
        rows[0]!["values"]!["var(4)"]=expr;
        var typed=new SourceObjectPlanDocument(existing.Fighter,root.ToJsonString(),variant);
        if(accepted)Assert.NotNull(SourceObjectPlanLoader.Load(typed,null));
        else Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(typed,null));
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void SourceOwnedOpeningPairKeepsActualConfigButDoesNotProjectItsBody(int hiddenSeat)
    {
        var hidden=Generate("input-preintro-config-projection-pair");
        var ordinary=Generate("input-preintro-config-cool");
        var (roster,domain,_)=hiddenSeat==0?Build(hidden,ordinary):Build(ordinary,hidden);
        var plan=domain.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,
            sourceMatch:new SourceMatchContext(1,0,0,2,5){TeamRoundAges=new(0,0)});
        var state=Start();
        var schedule=sim.BuildTeamOpening(state,1,3);
        for(int frame=0;frame<schedule.TotalTicks;frame++){
            state=sim.SampleOpeningInput(state,FrameInput.Empty(frame),schedule).State;
            var cfg=Assert.Single(state.SourceObjects!.Instances,p=>p.SourceId==94&&p.OwnerSeat==hiddenSeat);
            Assert.Equal(frame+1,cfg.StateTicks);
            Assert.DoesNotContain(plan.VisualPoses(state),p=>p.InstanceId==cfg.InstanceId);
            var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(restored));
            Assert.DoesNotContain(plan.VisualPoses(restored),p=>p.InstanceId==cfg.InstanceId);
        }
        Assert.Equal(59,sim.Step(state,FrameInput.Empty(schedule.TotalTicks)).State.RoundTimerRemainingFrames);
    }

    [Theory][InlineData(0,"default")][InlineData(1,"explicit")][InlineData(0,"mixed")][InlineData(1,"mixed")]
    public void SourceOpeningConfigRunsTheOwnedNegativeSlotThroughTypedLoadAndRestore(int protectedSeat,string variant)
    {
        var protectedConfig=Generate("input-preintro-config-not-hit-by-"+variant);
        var ordinary=Generate("input-preintro-config-cool");
        var (roster,domain,_)=protectedSeat==0?Build(protectedConfig,ordinary):Build(ordinary,protectedConfig);
        var plan=domain.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,
            sourceMatch:new SourceMatchContext(1,0,0,2,5){TeamRoundAges=new(0,0)});
        var state=Start();
        var schedule=sim.BuildTeamOpening(state,1,3);
        for(int frame=0;frame<schedule.TotalTicks;frame++){
            var input=FrameInput.Empty(frame);
            var restore=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            state=sim.SampleOpeningInput(state,input,schedule).State;
            Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(sim.SampleOpeningInput(restore,input,schedule).State));
            var config=Assert.Single(state.SourceObjects!.Instances,p=>p.SourceId==94&&p.OwnerSeat==protectedSeat);
            var mask=Assert.IsType<SourceOwnHitMask>(plan.ActiveOwnHitFilter(config));
            Assert.Equal(variant=="mixed"?(1,266):(7,511),(mask.StateMask,mask.ClassMask));
            if(variant=="mixed") {
                Assert.True(mask.Excludes("S","C,NA")); // live posture only, not declared HitDef posture
                Assert.True(mask.Excludes("A","S,SA")); // special attack only
                Assert.True(mask.Excludes("C","C,NT")); // normal throw identity only (not a contact test)
                Assert.True(mask.Excludes("A","S,HP")); // hyper projectile identity only (not a contact test)
                Assert.False(mask.Excludes("A","S,ST"));
            }
            Assert.Equal(frame+1,config.StateTicks);
            Assert.Null(config.Combat);
            var other=Assert.Single(state.SourceObjects!.Instances,p=>p.SourceId==94&&p.OwnerSeat!=protectedSeat);
            Assert.Null(plan.ActiveOwnHitFilter(other));
            Assert.DoesNotContain(plan.VisualPoses(state),p=>p.InstanceId==config.InstanceId);
        }
        Assert.Equal(4,Mode(state,protectedSeat));
        Assert.Equal(5,Mode(state,1-protectedSeat));
        var live=sim.Step(state,FrameInput.Empty(schedule.TotalTicks)).State;
        Assert.Equal(59,live.RoundTimerRemainingFrames);
        var retained=Assert.Single(live.SourceObjects!.Instances,p=>p.SourceId==94&&p.OwnerSeat==protectedSeat);
        Assert.NotNull(plan.ActiveOwnHitFilter(retained));
        Assert.Null(retained.Combat);
    }

}
