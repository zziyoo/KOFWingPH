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

public class R19CNativeEntryIdentityImportTests
{
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-entry-source-identity",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/R19F/root_entry_identity_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;
        var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        using(var j=JsonDocument.Parse(Read("import-report.json"))){
            var r=j.RootElement;Assert.Equal(0,r.GetProperty("gaps").GetArrayLength());
            if(variant=="amber"){
                Assert.Equal("required-at-roster-load",r.GetProperty("rootIdentityPairing").GetString());
                Assert.False(r.GetProperty("nativePositiveEntryCoverage").GetProperty("finalLinked").GetBoolean());
                Assert.False(r.GetProperty("releaseAccepted").GetBoolean());
            }
        }
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    private static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")),
        Cobalt=new(()=>Build("cobalt")), Wrong=new(()=>Build("wrong-peer"));
    static BattleState Birth(bool swapped)=>new(0,[
        FighterState.Create(0,swapped?223:137,-100,Facing.Right) with {Health=23},
        FighterState.Create(1,swapped?137:223,100,Facing.Left) with {Health=31}],30,roundTimerRemainingFrames:60);
    [Theory][InlineData(false,true)][InlineData(true,true)][InlineData(false,false)]
    public void TrueSourceEntryExecutesBothSeatsAndActualGuardBranches(bool swapped,bool matches)
    {
        var a=Amber.Value;var b=matches?Cobalt.Value:Wrong.Value;
        var roster=new FightRoster(swapped?b.Fighter:a.Fighter,swapped?a.Fighter:b.Fighter);
        var plan=SourceObjectPlanLoader.Load(swapped?b:a,swapped?a:b)!.ForRoster(roster);
        var m=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,initialStateFactory:_=>Birth(swapped),sourceObjectsForRoster:_=>plan);
        m.StartMatch();var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:m.CurrentSourceRound);
        for(int i=0;i<10;i++){
            var s=BattleCheckpoint.Read(BattleCheckpoint.Write(m.CurrentBattleState!));
            m.StepExact(1);var next=m.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(sim.Step(s,FrameInput.Empty(i)).State));
            var bank=next.SourceObjects!.RootVariables!;
            // The first native pass follows the source's earlier -2 writes and
            // range reset. On later ticks this original fixture's actual ongoing -2
            // writes assign 9 and 1 again: 5900 must not execute a second time.
            Assert.Equal(i==0?(matches?42:0):9,bank[swapped?1:0]["var(30)"]);
            Assert.Equal(i==0?(matches?19:0):1,bank[swapped?1:0]["var(31)"]);
            Assert.Equal(i==0?0:9,bank[swapped?0:1]["var(30)"]);
            Assert.Equal(i==0?0:1,bank[swapped?0:1]["var(31)"]);
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a,null));
    }
}
