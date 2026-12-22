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
public class R19F59EntryAnimationTests
{
    private static SourceObjectPlanDocument Build(string variant) {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/root-air-entry",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"tools/R19F/root_animation_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    private static readonly Lazy<SourceObjectPlanDocument> Before=new(()=>Build("before")), After=new(()=>Build("after")), Reset=new(()=>Build("reset"));
    [Theory][InlineData(false)][InlineData(true)]
    public void FirstControllerSeesModeBeforeResetAndTargetHeaderOwnsAnimationClock(bool flip) {
        var a=Before.Value;var b=flip?Reset.Value:After.Value;
        var left=flip?b:a;var right=flip?a:b;
        var roster=new FightRoster(left.Fighter,right.Fighter);
        var p=SourceObjectPlanLoader.Load(left,right)!.ForRoster(roster);
        var m=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>p);m.StartMatch();
        var sim=new BattleSimulation(roster,sourceObjects:p,sourceMatch:m.CurrentSourceRound);
        for(int i=0;i<12;i++){
            var snapshot=BattleCheckpoint.Read(BattleCheckpoint.Write(m.CurrentBattleState!));
            var input=FrameInput.Empty(i);m.StepExact(1,_=>input);var s=m.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(sim.Step(snapshot,input).State));
            var f=s.Fighter(flip?1:0).SourceNeutral!;var other=s.Fighter(flip?0:1).SourceNeutral!;
            if(i==0){
                Assert.Equal((9901,0,1),(f.Animation,f.AnimationTick,f.AirControlTick));
                Assert.Equal((9900,0,1),(other.Animation,other.AnimationTick,other.AirControlTick));
                Assert.All(s.SourceObjects!.RootVariables!,v=>Assert.Equal(0,v["var(23)"]));
            }
        }
        m.StepExact(48);m.StartNextRound();m.StepExact(1);
        // Neither first-team-round range runs now. A controller placed after it
        // still runs and sees the -2 writer; the explicit target header still wins.
        // Both roots also retain mode var(31)=1; the authored second target
        // controller sees just-selected 9901 with AnimTime=-4 and selects 9902.
        Assert.All(m.CurrentBattleState!.SourceObjects!.RootVariables!,v=>{
            Assert.Equal(7,v["var(23)"]);Assert.Equal(1,v["var(31)"]);
        });
        Assert.Equal(9902,m.CurrentBattleState.Fighter(flip?1:0).SourceNeutral!.Animation);
        Assert.Equal(flip?9900:9902,m.CurrentBattleState.Fighter(flip?0:1).SourceNeutral!.Animation);
    }
    [Fact] public void TwoChangesAtTheSameWriterBoundaryRunInOriginalOrder() {
        var a=Build("stack");var r=new FightRoster(a.Fighter,a.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,a)!.ForRoster(r);
        var m=new MatchSession(new(),(_,_)=>r,sourceObjectsForRoster:_=>plan);m.StartMatch();m.StepExact(1);
        Assert.All(m.CurrentBattleState!.Fighters,f=>Assert.Equal((9183,0,1),
            (f.SourceNeutral!.Animation,f.SourceNeutral.AnimationTick,f.SourceNeutral.AirControlTick)));
    }
    [Fact] public void TargetCanReadTheNewUnadvancedAirClockAndANewResourceLoopsFromItsFirstFrame() {
        var a=Build("clock");var b=Build("new");var r=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(r);
        var m=new MatchSession(new(),(_,_)=>r,sourceObjectsForRoster:_=>plan);m.StartMatch();
        for(int i=0;i<9;i++){
            m.StepExact(1);var state=m.CurrentBattleState!;
            var p1=state.Fighter(0).SourceNeutral!;var p2=state.Fighter(1).SourceNeutral!;
            if(i==0)Assert.Equal((9902,0,1),(p1.Animation,p1.AnimationTick,p1.AirControlTick));
            Assert.Equal((9183,i%4,i%4+1),(p2.Animation,p2.AnimationTick,p2.AirControlTick));
        }
    }
    [Theory][InlineData("insertion")][InlineData("owner")][InlineData("animation")]
    public void UnprovedWireCoordinatesAndAssetsReject(string which) {
        var a=Before.Value;var x=JsonNode.Parse(a.Json)!;var step=x["nativeRoundEntry"]!["animationSteps"]![0]!;
        if(which=="insertion")step["beforeWrite"]=99;
        if(which=="owner")step["slot"]=90;
        if(which=="animation")step["animation"]=38973;
        Assert.ThrowsAny<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with{Json=x.ToJsonString()},null));
    }
}
