using System.Diagnostics;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;
public sealed class R19F59NativeRoundEntryTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Owned=new(()=>{
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        string path=Path.Combine(root,"build/validation/native-prelude",Guid.NewGuid().ToString("N"));
        var p=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"tools/R19F/root_entry_acceptance.py","--out",path})p.ArgumentList.Add(arg);
        using var proc=Process.Start(p)!;var sout=proc.StandardOutput.ReadToEnd();var err=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,sout+err);
        string read(string f)=>File.ReadAllText(Path.Combine(path,"generated",f));
        return new(FighterDataLoader.Load(read("fighter.json")),read("source-object-plan.json"),"root entry");
    });
    [Fact]
    public void DeclaredRoundSelectionCannotUseAnUnownedAgeOrAnOpeningShortcut()
    {
        var owned=Owned.Value;var ro=new FightRoster(owned.Fighter,owned.Fighter);
        var plan=SourceObjectPlanLoader.Load(owned,owned)!.ForRoster(ro);
        var state=new BattleState(0,[FighterState.Create(0,1000,-90,Facing.Right),FighterState.Create(1,1000,90,Facing.Left)],BattleState.CurrentStateVersion);
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(ro,sourceObjects:plan).Step(state,FrameInput.Empty(0)));
        var m=new MatchSession(new MatchRules(),(_,_)=>ro,sourceObjectsForRoster:_=>plan);
        m.StartMatch();var born=m.CurrentBattleState!;
        var raw=System.Text.Json.Nodes.JsonNode.Parse(BattleCheckpoint.Write(born))!;
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(ro,sourceObjects:plan).Step(born,FrameInput.Empty(0)));
        raw["Format"]=raw["Format"]!.GetValue<int>()-81920000;
        Assert.Throws<System.Text.Json.JsonException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(raw.ToJsonString())));
    }
    [Theory][InlineData("RoundStart")][InlineData("GlobalTick")]
    public void UntestedEarlyCreationCannotBeSmuggledInTheWirePlan(string phase)
    {
        var c=Owned.Value;var raw=System.Text.Json.Nodes.JsonNode.Parse(c.Json)!;
        var r=raw["spawnRules"]![0]!.DeepClone().AsObject();r.Remove("rootMoveId");r.Remove("controllerSite");r["phase"]=phase;
        if(phase=="GlobalTick"){r["order"]=99;r["ignoreHitPause"]=false;r["condition"]=System.Text.Json.Nodes.JsonNode.Parse("""{"kind":"number","value":"1","args":[]}""");}
        raw["spawnRules"]!.AsArray().Add(r);
        Assert.ThrowsAny<ArgumentException>(()=>SourceObjectPlanLoader.Load(c with {Json=raw.ToJsonString()},null));
    }
    [Fact] public void PendingCheckpointMatchesActualTeamAgesAndNonTrainingHost()
    {
        var c=Owned.Value;var ro=new FightRoster(c.Fighter,c.Fighter);var plan=SourceObjectPlanLoader.Load(c,c)!.ForRoster(ro);
        var m=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>ro,sourceObjectsForRoster:_=>plan);
        m.StartMatch();var first=BattleCheckpoint.Read(BattleCheckpoint.Write(m.CurrentBattleState!));
        Assert.ThrowsAny<ArgumentException>(()=>new BattleSimulation(ro,sourceObjects:plan,sourceMatch:m.CurrentSourceRound,
              training:new TrainingRules()).Step(first,FrameInput.Empty(0)));
        m.StepExact(60);m.StartNextRound();
        Assert.ThrowsAny<ArgumentException>(()=>new BattleSimulation(ro,sourceObjects:plan,sourceMatch:m.CurrentSourceRound,
              winnerRoundNumber:2).Step(first,FrameInput.Empty(0)));
    }
    [Theory][InlineData(0,false)][InlineData(1,false)][InlineData(0,true)]
    public void NativeRootIsSelectedAtBirthNotDispatchedUntilItsFirstOrdinaryTick(int seat,bool both)
    {
        var c=Owned.Value;var no=new FighterDefinition("ordinary",[],[]);
        var l=both||seat==0?c:null;var r=both||seat==1?c:null;
        var ro=new FightRoster(l?.Fighter??no,r?.Fighter??no);var plan=SourceObjectPlanLoader.Load(l,r)!;
        var match=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>ro,sourceObjectsForRoster:plan.ForRoster);
        match.StartMatch();
        for(int round=1;round<=2;round++){
            if(round==2)match.StartNextRound();
            var first=match.CurrentBattleState!;Assert.Equal(0,first.Fighter(seat).PendingNativeRoundAir);
            Assert.Null(first.Fighter(seat).SourceNeutral);
            Assert.Equal(0,first.SourceObjects!.RootVariables![seat]["var(30)"]);
            var replay=BattleCheckpoint.Read(BattleCheckpoint.Write(first));
            var sim=new BattleSimulation(ro,sourceObjects:plan.ForRoster(ro),sourceMatch:match.CurrentSourceRound,winnerRoundNumber:round);
            for(int i=0;i<10;i++){
                var buttons=i==0?InputBits.LightPunch|InputBits.LightKick|InputBits.HeavyPunch|InputBits.HeavyKick|InputBits.Up|InputBits.Right:0;
                var cmd=new FrameInput(i,seat==0?buttons:0,seat==1?buttons:0);
                replay=sim.Step(replay,cmd).State;match.StepExact(1,_=>cmd);
                var s=match.CurrentBattleState!;
                Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(replay));
                if(i==0){
                    Assert.Null(s.Fighter(seat).PendingNativeRoundAir);Assert.Equal(FighterLogicState.Standing,s.Fighter(seat).LogicState);
                    Assert.Equal(9900,s.Fighter(seat).SourceNeutral!.Animation);
                    Assert.Equal(12,s.SourceObjects!.RootVariables![seat]["var(30)"]);
                    Assert.Equal(round==1?42:1,s.SourceObjects.RootVariables[seat]["var(31)"]);
                    Assert.Equal(round==1?23:17,s.SourceObjects.RootVariables[seat]["fvar(19)"]);
                    Assert.Equal(first.Fighter(seat).PositionX,s.Fighter(seat).PositionX);
                }
                if(i==4)replay=BattleCheckpoint.Read(BattleCheckpoint.Write(replay));
            }
            match.StepExact(50);
        }
    }
}
