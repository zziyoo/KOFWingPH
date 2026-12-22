using System.Diagnostics;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.Input;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public sealed class R19F59RootRoundHostTests
{
    private static SourceObjectPlanDocument Generate(string name)
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        string path=Path.Combine(root,"build/validation/native-round",Guid.NewGuid().ToString("N"));
        var p=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string item in new[]{"tools/R19F/root_round_host_acceptance.py","--out",path,"--case",name})p.ArgumentList.Add(item);
        using var run=Process.Start(p)!;string stdout=run.StandardOutput.ReadToEnd(),stderr=run.StandardError.ReadToEnd();
        Assert.True(run.WaitForExit(90000)&&run.ExitCode==0,stdout+stderr);
        string read(string f)=>File.ReadAllText(Path.Combine(path,"generated",f));
        return new(FighterDataLoader.Load(read("fighter.json")),read("source-object-plan.json"),name);
    }
    private static readonly Lazy<SourceObjectPlanDocument> Persist=new(()=>Generate("persistent")),Reset=new(()=>Generate("default"));
    [Theory][InlineData(0)][InlineData(1)]
    public void OwnRootBanksResetAfterBothSeatsFinishAndBeforeTheNextRoundTicks(int retained)
    {
        var left=retained==0?Persist.Value:Reset.Value;var right=retained==1?Persist.Value:Reset.Value;
        var roster=new FightRoster(left.Fighter,right.Fighter);var plan=SourceObjectPlanLoader.Load(left,right)!;
        var match=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:plan.ForRoster);
        int slot(int seat,string k)=>match.CurrentBattleState!.SourceObjects!.RootVariables![seat][k];
        match.StartMatch();Assert.Equal(0,slot(retained,"fvar(19)"));match.StepExact(56);
        for(int seat=0;seat<2;seat++){Assert.Equal(13,slot(seat,"fvar(18)"));Assert.Equal(17,slot(seat,"fvar(19)"));}
        match.StepExact(4);match.StartNextRound();
        Assert.Equal(0,slot(retained,"fvar(18)"));Assert.Equal(17,slot(retained,"fvar(19)"));Assert.Equal(1,slot(retained,"var(31)"));Assert.Equal(0,slot(1-retained,"fvar(19)"));
        var state=match.CurrentBattleState!;
        var saved=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        Assert.Equal(17,saved.SourceObjects!.RootVariables![retained]["fvar(19)"]);
        var sim=new BattleSimulation(roster,sourceObjects:plan.ForRoster(roster),sourceMatch:match.CurrentSourceRound,winnerRoundNumber:match.State.RoundNumber);
        for(int i=0;i<12;i++){
            saved=sim.Step(saved,FrameInput.Empty(saved.Frame)).State;
            match.StepExact(1);
            Assert.Equal(BattleCheckpoint.Write(match.CurrentBattleState!),BattleCheckpoint.Write(saved));
        }
        match.RestartMatch();Assert.Equal(0,slot(retained,"fvar(19)"));
    }
}
