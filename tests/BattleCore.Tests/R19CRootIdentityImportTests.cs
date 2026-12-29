using System.Diagnostics;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public class R19CRootIdentityImportTests
{
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/root-identity",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/R19F/root_identity_acceptance.py","--out",dir,"--case",variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        using(var j=JsonDocument.Parse(Read("import-report.json"))){
            var report=j.RootElement;
            Assert.Equal(0,report.GetProperty("gaps").GetArrayLength());
            if(variant!="provider"){
                Assert.Equal("required-at-roster-load",report.GetProperty("rootIdentityPairing").GetString());
                Assert.Equal(0,report.GetProperty("phaseCoverage").GetProperty("finalLinked").GetProperty("root").GetArrayLength());
                Assert.False(report.GetProperty("releaseAccepted").GetBoolean());
            }
        }
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    private static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")), Cobalt=new(()=>Build("cobalt")),
        Provider=new(()=>Build("provider"));
    static BattleState Next(BattleSimulation sim,BattleState state)=>sim.Step(state,FrameInput.Empty(state.Frame)).State;
    static BattleSimulation Sim(SourceObjectPlanDocument a,SourceObjectPlanDocument b)
    {
        var roster=new FightRoster(a.Fighter,b.Fighter);
        return new BattleSimulation(roster,sourceObjects:SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster));
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void AuthoredZipOutputsLinkAtRosterBindingAndRunBothSeats(bool swapped)
    {
        var a=Amber.Value;var b=Cobalt.Value;var sim=swapped?Sim(b,a):Sim(a,b);
        var s=Next(sim,BattleState.CreateDefault());
        var bank=s.SourceObjects!.RootVariables!;
        Assert.Equal(7,bank[swapped?1:0]["var(20)"]);
        Assert.Equal(9,bank[swapped?1:0]["var(21)"]);
        Assert.Equal(4,bank[swapped?1:0]["var(22)"]);
        Assert.All(bank[swapped?0:1].Values,v=>Assert.Equal(0,v));
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        for(int i=0;i<30;i++){
            s=Next(sim,s);restored=Next(sim,restored);
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
        }
    }
    [Fact]
    public void MissingPeerRejectsButPeerThatOnlyProvidesItsRealMetadataWorks()
    {
        var a=Amber.Value;
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a,null));
        var sim=Sim(a,Provider.Value);
        var s=Next(sim,BattleState.CreateDefault());
        Assert.Equal(7,s.SourceObjects!.RootVariables![0]["var(20)"]);
        Assert.Empty(s.SourceObjects.RootVariables[1]);
    }
}
