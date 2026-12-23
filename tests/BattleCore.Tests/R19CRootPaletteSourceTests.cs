using System.Diagnostics;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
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
        var sim=new BattleSimulation(roster,sourceObjects:plan);var s=BattleState.CreateDefault();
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
    [Theory][InlineData(false)][InlineData(true)]
    public void CompleteOriginalSourceToActualRootColorClockAndRosterBinding(bool swapped){
        var a=Amber.Value;var b=Cobalt.Value;
        var roster=new FightRoster(swapped?b.Fighter:a.Fighter,swapped?a.Fighter:b.Fighter);
        var plan=SourceObjectPlanLoader.Load(swapped?b:a,swapped?a:b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,sourceObjects:plan);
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
