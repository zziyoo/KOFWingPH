using System.Diagnostics;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public class R19CRootPaletteSourceTests
{
    private static SourceObjectPlanDocument Build(string variant,bool independent=false){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/root-palette-source",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B",independent?"tools/R19F/root_palette_independent_helper_acceptance.py":"tools/R19F/root_palette_source_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;
        var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        using(var j=JsonDocument.Parse(Read("import-report.json"))){
            var r=j.RootElement;Assert.Equal(0,r.GetProperty("gaps").GetArrayLength());
            Assert.Equal("required-at-roster-load",r.GetProperty("rootIdentityPairing").GetString());
            Assert.False(r.GetProperty("rootPaletteCoverage").GetProperty("finalLinked").GetBoolean());
            Assert.Equal(2,r.GetProperty("rootPaletteCoverage").GetProperty("locallyGenerated").GetInt32());
        }
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    private static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")),Cobalt=new(()=>Build("cobalt"));
    private static readonly Lazy<SourceObjectPlanDocument> IndependentAmber=new(()=>Build("amber",true)),IndependentCobalt=new(()=>Build("cobalt",true));
    [Theory][InlineData(false)][InlineData(true)]
    public void ActualSourceIndependentHelpersCoexistWithBothRootColorsAndRestore(bool swapped){
        var a=IndependentAmber.Value;var b=IndependentCobalt.Value;
        var roster=new FightRoster(swapped?b.Fighter:a.Fighter,swapped?a.Fighter:b.Fighter);
        var plan=SourceObjectPlanLoader.Load(swapped?b:a,swapped?a:b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:new SourceMatchContext(1,0,0,2,5){SourceGameTimeBase=0});var s=BattleState.CreateDefault();
        int[] max=[0,0];bool[] colored=[false,false];int spawned=0;
        for(int i=0;i<60;i++){
            var snapshot=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
            var input=i==0?new FrameInput(s.Frame,InputBits.LightPunch,InputBits.HeavyPunch):FrameInput.Empty(s.Frame);
            s=sim.Step(s,input).State;
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(sim.Step(snapshot,input).State));
            var poses=plan.VisualPoses(s);spawned=Math.Max(spawned,poses.Count);
            for(int k=0;k<2;k++){
                var count=poses.Count(p=>p.OwnerSeat==k);max[k]=Math.Max(max[k],count);
                if(count>0&&s.Fighter(k).SourceLocalPaletteFx is not null)colored[k]=true;
            }
        }
        Assert.Equal(new[]{2,1},max);Assert.True(spawned>=3);
        Assert.All(colored,v=>Assert.True(v));
        Assert.Empty(plan.VisualPoses(s));Assert.Null(s.Fighter(0).SourceLocalPaletteFx);Assert.Null(s.Fighter(1).SourceLocalPaletteFx);
    }
    [Fact]
    public void ExactGameTimeRequiresAnExplicitHostAndCheckpointOrigin(){
        var a=Amber.Value;var b=Cobalt.Value;var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(roster,sourceObjects:plan));
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceGameTimeOrigin:7);
        match.StartMatch();var initial=match.CurrentBattleState!;
        Assert.Equal(7,initial.SourceGameTimeBase);
        match.StepExact(1);var state=match.CurrentBattleState!;
        Assert.Null(state.Fighter(0).SourceLocalPaletteFx);Assert.Null(state.Fighter(1).SourceLocalPaletteFx);
        Assert.All(state.SourceObjects!.RootVariables!,bank=>Assert.Equal(0,bank["var(23)"]));
        Assert.Equal(7,state.SourceGameTimeBase);Assert.Equal(7,match.CurrentSourceRound.SourceGameTimeBase);
        var bytes=BattleCheckpoint.Write(state);
        var snapshot=BattleCheckpoint.Read(bytes);Assert.Equal(7,snapshot.SourceGameTimeBase);
        var right=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        match.StepExact(1);
        Assert.Equal(BattleCheckpoint.Write(match.CurrentBattleState!),BattleCheckpoint.Write(right.Step(snapshot,FrameInput.Empty(snapshot.Frame)).State));
        var wrong=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound with {SourceGameTimeBase=8});
        Assert.Throws<ArgumentException>(()=>wrong.Step(snapshot,FrameInput.Empty(snapshot.Frame)));
        Assert.Throws<ArgumentException>(()=>right.Step(snapshot with {SourceGameTimeBase=null},FrameInput.Empty(snapshot.Frame)));
        var tree=System.Text.Json.Nodes.JsonNode.Parse(bytes)!;tree.AsObject().Remove("SourceGameTimeBase");
        Assert.ThrowsAny<Exception>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(tree.ToJsonString())));
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Write(snapshot with {SourceGameTimeBase=int.MaxValue}));
        match.StepExact(58);match.StartNextRound();Assert.Equal(67,match.CurrentBattleState!.SourceGameTimeBase);
        match.RestartMatch();Assert.Equal(7,match.CurrentBattleState!.SourceGameTimeBase);
    }
    [Fact]
    public void FrozenHostTickAdvancesGameTimeWithoutRunningTheFrozenPaletteWriter(){
        var a=Amber.Value;var b=Cobalt.Value;var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:new SourceMatchContext(1,0,0,2,5){SourceGameTimeBase=0});
        var start=BattleState.CreateDefault();
        var frozen=new BattleState(start.Frame,start.Fighters,start.StateVersion,start.Round,scriptedPause:new(1,1,true));
        var s=sim.Step(frozen,FrameInput.Empty(0)).State;
        Assert.Equal(1,s.Frame);Assert.Equal(0,s.SourceGameTimeBase);
        Assert.Null(s.Fighter(0).SourceLocalPaletteFx);Assert.Null(s.Fighter(1).SourceLocalPaletteFx);
        s=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),FrameInput.Empty(1)).State;
        Assert.Equal(new SourceLocalPaletteFx(0,new(0,40,0),new(256,256,256)),s.Fighter(0).SourceLocalPaletteFx);
        Assert.Null(s.Fighter(1).SourceLocalPaletteFx);

        var opening=new BattleSession(start,new FixedStepScheduler(),simulation:sim);
        opening.Scheduler.Pause();opening.PrimeOpeningInputs([FrameInput.Empty(0)],new InputBuffer());
        var primed=BattleCheckpoint.Read(BattleCheckpoint.Write(opening.CurrentState));
        Assert.Equal(1,primed.Frame);Assert.Equal(0,primed.SourceGameTimeBase);
        Assert.Null(primed.Fighter(0).SourceLocalPaletteFx);
        var after=sim.Step(primed,FrameInput.Empty(1)).State;
        Assert.Equal(new SourceLocalPaletteFx(0,new(0,40,0),new(256,256,256)),after.Fighter(0).SourceLocalPaletteFx);
        Assert.Null(after.Fighter(1).SourceLocalPaletteFx);
    }
    [Fact]
    public void SourceGameTimeDoesNotRepeatItsOriginalGuardOnASecondRound(){
        var a=Amber.Value;var b=Cobalt.Value;var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();match.StepExact(1);
        Assert.NotNull(match.CurrentBattleState!.Fighter(0).SourceLocalPaletteFx);
        Assert.All(match.CurrentBattleState.SourceObjects!.RootVariables!,bank=>Assert.Equal(9,bank["var(23)"]));
        match.StepExact(59);Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        match.StartNextRound();Assert.Equal(60,match.CurrentSourceRound.SourceGameTimeBase);match.StepExact(1);
        Assert.Null(match.CurrentBattleState!.Fighter(0).SourceLocalPaletteFx);
        Assert.Null(match.CurrentBattleState.Fighter(1).SourceLocalPaletteFx);
        Assert.All(match.CurrentBattleState.SourceObjects!.RootVariables!,bank=>Assert.Equal(0,bank["var(23)"]));
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void CompleteOriginalSourceToActualRootColorClockAndRosterBinding(bool swapped){
        var a=Amber.Value;var b=Cobalt.Value;
        var roster=new FightRoster(swapped?b.Fighter:a.Fighter,swapped?a.Fighter:b.Fighter);
        var plan=SourceObjectPlanLoader.Load(swapped?b:a,swapped?a:b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:new SourceMatchContext(1,0,0,2,5){SourceGameTimeBase=0});
        var s=BattleState.CreateDefault();
        for(int i=0;i<5;i++){
            var snapshot=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
            var input=FrameInput.Empty(s.Frame);s=sim.Step(s,input).State;
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(sim.Step(snapshot,input).State));
            var amber=s.Fighter(swapped?1:0).SourceLocalPaletteFx;var cobalt=s.Fighter(swapped?0:1).SourceLocalPaletteFx;
            if(i==0){
                Assert.Equal(new SourceLocalPaletteFx(1,new(20,-30,40),new(128,256,64)),amber);
                Assert.Equal(new SourceLocalPaletteFx(1,new(-10,15,25),new(256,128,128)),cobalt);
            }else if(i==1){
                Assert.Equal(new SourceLocalPaletteFx(0,new(0,40,0),new(256,256,256)),amber);
                Assert.Equal(new SourceLocalPaletteFx(0,new(-10,15,25),new(256,128,128)),cobalt);
            }else{Assert.Null(amber);Assert.Null(cobalt);}
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a,null));
    }
}
