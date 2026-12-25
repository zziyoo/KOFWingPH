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
public class R19F59PersistentRootWindowTests
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string,string> RawFighters=new();
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/root-window",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"tools/R19F/root_window_acceptance.py",dir,variant})info.ArgumentList.Add(arg);
        using var proc=Process.Start(info)!;var std=proc.StandardOutput.ReadToEnd();var err=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,std+err);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        RawFighters[variant]=Read("fighter.json");
        return new(FighterDataLoader.Load(RawFighters[variant]),Read("source-object-plan.json"),variant);
    }
    private static readonly Lazy<SourceObjectPlanDocument> Full=new(()=>Build("full")), Small=new(()=>Build("sparse"));
    [Theory][InlineData("var(2٣)")][InlineData("fvar(3٩)")][InlineData("var(2３)")]
    public void RawExtendedScopeCannotSmuggleADigitSpellingRejectedByTheSource(string spelling)
    {
        var c=Small.Value;var j=JsonNode.Parse(c.Json)!;
        j["rootVariableSlots"]!.AsArray().Add(spelling);
        var writers=j["globalControllers"]!.AsArray();var w=writers[0]!.DeepClone();w["order"]=77;w["slot"]=spelling;writers.Add(w);
        Assert.ThrowsAny<ArgumentException>(()=>SourceObjectPlanLoader.Load(c with{Json=j.ToJsonString()},null));
    }
    [Theory][InlineData("var(2٣)")][InlineData("fvar(3٩)")][InlineData("var(2３)")][InlineData("var(23)\n")]
    public void RawRootMoveCannotBypassTheExtendedRootScope(string spelling)
    {
        var c=Small.Value;var fighter=JsonNode.Parse(RawFighters["sparse"])!;
        fighter["moves"]![0]!["sourceProgram"]!["initialVariables"]![spelling]=432;
        var raw=FighterDataLoader.LoadDocument(fighter.ToJsonString(),"authored fixture").Definition;
        var doc=c with{Fighter=raw}; var roster=new FightRoster(raw,raw);
        Assert.ThrowsAny<ArgumentException>(()=>SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
    }
    [Fact] public void HitstopDoesNotRefillOrAdvanceTheOtherRootsWindow()
    {
        var c=Full.Value;var ro=new FightRoster(c.Fighter,c.Fighter);var p=SourceObjectPlanLoader.Load(c,c)!.ForRoster(ro);
        var m=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>ro,sourceObjectsForRoster:_=>p);m.StartMatch();m.StepExact(1);
        var sim=new BattleSimulation(ro,sourceObjects:p,sourceMatch:m.CurrentSourceRound);
        var raw=JsonNode.Parse(BattleCheckpoint.Write(m.CurrentBattleState!))!;
        raw["Fighters"]![0]!["State"]!["HitstopRemainingFrames"]=2;
        var s=BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(raw.ToJsonString()));
        for(int i=1;i<=3;i++){
            var again=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
            s=sim.Step(s,FrameInput.Empty(i)).State;
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(sim.Step(again,FrameInput.Empty(i)).State));
            Assert.Equal(i<=2?0:59,s.SourceObjects!.RootVariables![0]["fvar(59)"]);
            Assert.Equal(59,s.SourceObjects.RootVariables[1]["fvar(59)"]);
        }
    }
    [Fact] public void SparsePresenceAndOwningPlanCannotBeForgedByInsertingAZero()
    {
        var c=Full.Value;var small=Small.Value;var ro=new FightRoster(c.Fighter,small.Fighter);var p=SourceObjectPlanLoader.Load(c,small)!.ForRoster(ro);
        var m=new MatchSession(new MatchRules(),(_,_)=>ro,sourceObjectsForRoster:_=>p);m.StartMatch();
        var seed=BattleCheckpoint.Write(m.CurrentBattleState!);
        var raw=JsonNode.Parse(seed)!;raw["SourceObjects"]!["RootVariables"]![0]!["fvar(59)"]=0;
        Assert.Throws<System.Text.Json.JsonException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(raw.ToJsonString())));
        var ghost=JsonNode.Parse(seed)!;ghost["SourceObjects"]!["RootVariables"]![1]!["var(2٣)"]=2783;
        Assert.ThrowsAny<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(ghost.ToJsonString())));
        var missing=JsonNode.Parse(seed)!;var mask=missing["SourceObjects"]!["RootPresence"]![0]!;
        mask["FloatCells"]="7FFFFFFFFFFFFFF";
        var loaded=BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(missing.ToJsonString()));
        var sim=new BattleSimulation(ro,sourceObjects:p,sourceMatch:m.CurrentSourceRound);
        Assert.ThrowsAny<ArgumentException>(()=>sim.Step(loaded,FrameInput.Empty(0)));
        var swapped=JsonNode.Parse(seed)!;var pair=swapped["SourceObjects"]!["RootPresence"]!.AsArray();
        var a=pair[0]!.DeepClone();pair[0]=pair[1]!.DeepClone();pair[1]=a;
        var wrong=BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(swapped.ToJsonString()));
        Assert.ThrowsAny<ArgumentException>(()=>sim.Step(wrong,FrameInput.Empty(0)));
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void ActualFirstRoundRangesCoverBothBanksLaterRoundsOnlyClearBelowThreshold(bool flip)
    {
        var a=Full.Value;var b=Small.Value;
        var ro=flip?new FightRoster(b.Fighter,a.Fighter):new FightRoster(a.Fighter,b.Fighter);
        var p=SourceObjectPlanLoader.Load(flip?b:a,flip?a:b)!.ForRoster(ro);
        var m=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>ro,sourceObjectsForRoster:_=>p);
        m.StartMatch();
        for(int round=1;round<=2;round++){
            if(round==2)m.StartNextRound();
            int f=flip?1:0,t=1-f;
            var born=m.CurrentBattleState!;var banks=born.SourceObjects!.RootVariables!;
            Assert.Equal(120,banks[f].Count);Assert.Equal(64,banks[t].Count);
            Assert.False(banks[t].ContainsKey("fvar(58)"));
            Assert.Equal(0,banks[f]["fvar(29)"]);Assert.Equal(round==1?0:30,banks[f]["fvar(30)"]);
            Assert.Equal(round==1?0:59,banks[f]["fvar(59)"]);Assert.Equal(round==1?0:7,banks[f]["var(23)"]);
            var image=BattleCheckpoint.Write(born);
            var wire=JsonNode.Parse(image)!["SourceObjects"]!;
            Assert.NotNull(wire["RootPresence"]);Assert.Null(wire["RootVariables"]![f]!["fvar(29)"]);
            var s=BattleCheckpoint.Read(image);
            var sim=new BattleSimulation(ro,sourceObjects:p,sourceMatch:m.CurrentSourceRound,winnerRoundNumber:round);
            for(int i=0;i<8;i++){
                var input=FrameInput.Empty(i);s=sim.Step(s,input).State;m.StepExact(1,_=>input);
                var actual=m.CurrentBattleState!;var live=actual.SourceObjects!.RootVariables!;
                Assert.Equal(BattleCheckpoint.Write(actual),BattleCheckpoint.Write(s));
                if(i==0 && round==1){
                    Assert.All(live[f].Values,v=>Assert.Equal(0,v));Assert.Equal(59,live[t]["fvar(59)"]);
                }
                if(i==1){Assert.Equal(59,live[f]["fvar(59)"]);Assert.Equal(7,live[f]["var(23)"]);}
                if(i==4)s=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
            }
            m.StepExact(52);
        }
    }
}
