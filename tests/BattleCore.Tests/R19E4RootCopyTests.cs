using System.Diagnostics;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19E4RootCopyTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Owned = new(Generate);

    private static SourceObjectPlanDocument Generate()
    {
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e4",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/MugenImporter/tests/test_r19e4_root_copy.py","--emit",path}) info.ArgumentList.Add(arg);
        using var process=Process.Start(info)!;
        string output=process.StandardOutput.ReadToEnd();
        string error=process.StandardError.ReadToEnd();
        Assert.True(process.WaitForExit(90000));
        Assert.True(process.ExitCode==0,output+error);
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),
            File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"owned-root-copy");
    }

    private static (BattleSimulation Sim,BattleState State) Start(int seat)
    {
        var owned=Owned.Value;
        var rival=new FighterDefinition("CopyRival",[],[]);
        var roster=seat==0?new FightRoster(owned.Fighter,rival):new FightRoster(rival,owned.Fighter);
        var plan=(seat==0?SourceObjectPlanLoader.Load(owned,null):SourceObjectPlanLoader.Load(null,owned))!;
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster));
        var state=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
        return (sim,state);
    }

    private static int Slot(BattleState s,int seat,int slot) => s.SourceObjects!.RootVariables![seat][$"var({slot})"];
    private static BattleState Step(BattleSimulation sim,BattleState s,FrameInput input)
    {
        var next=sim.Step(s,input).State;
        var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State;
        Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(replay));
        return next;
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void CopiesConsumeActualSameSeatProviderInSourceOrder(int seat)
    {
        var (sim,s)=Start(seat);
        for(int tick=1;tick<=8;tick++){
            s=Step(sim,s,FrameInput.Empty(s.Frame));
            Assert.Equal(tick>=5?9:0,Slot(s,seat,30));
            Assert.Equal(tick>=6?9:0,Slot(s,seat,32));
            Assert.Equal(tick>=5?9:0,Slot(s,seat,33));
            Assert.Empty(s.SourceObjects!.RootVariables![1-seat]);
        }
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void RouteReadsCommittedCopyInsteadOfPreviousFrame(int seat)
    {
        var (sim,s)=Start(seat);
        for(int tick=0;tick<4;tick++)s=Step(sim,s,FrameInput.Empty(s.Frame));
        Assert.Equal(0,Slot(s,seat,33));
        var input=new FrameInput(s.Frame,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        var next=Step(sim,s,input);
        Assert.Equal(9,Slot(next,seat,33));
        Assert.EndsWith("State410",next.Fighter(seat).MoveId);
        var (earlySim,early)=Start(seat);
        early=Step(earlySim,early,new FrameInput(0,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0));
        Assert.Null(early.Fighter(seat).MoveId);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void HitPauseIsPerWriterAndFullSuperPauseFreezesAllCopies(int seat)
    {
        var (sim,s)=Start(seat);
        for(int t=0;t<4;t++)s=Step(sim,s,FrameInput.Empty(s.Frame));
        var fighters=s.Fighters.ToArray();
        fighters[seat]=fighters[seat] with {HitstopRemainingFrames=2};
        var hit=new BattleState(s.Frame,fighters,s.StateVersion,sourceObjects:s.SourceObjects);
        hit=Step(sim,hit,FrameInput.Empty(hit.Frame));
        Assert.Equal(9,Slot(hit,seat,30)); Assert.Equal(0,Slot(hit,seat,32)); Assert.Equal(0,Slot(hit,seat,33));
        hit=Step(sim,hit,FrameInput.Empty(hit.Frame));
        Assert.Equal(9,Slot(hit,seat,32)); Assert.Equal(0,Slot(hit,seat,33));
        hit=Step(sim,hit,FrameInput.Empty(hit.Frame));
        Assert.Equal(9,Slot(hit,seat,33));
        var frozen=new BattleState(s.Frame,s.Fighters,s.StateVersion,superPause:new SuperPauseState(1-seat,2,0),sourceObjects:s.SourceObjects);
        for(int t=0;t<2;t++){
            frozen=Step(sim,frozen,FrameInput.Empty(frozen.Frame));
            Assert.Equal(0,Slot(frozen,seat,30));
            Assert.Equal(0,Slot(frozen,seat,32));
            Assert.Equal(0,Slot(frozen,seat,33));
        }
        frozen=Step(sim,frozen,FrameInput.Empty(frozen.Frame));
        Assert.Equal(9,Slot(frozen,seat,33));
    }
}
