using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public class R19CNativeEntryPaletteTests
{
    private static SourceObjectPlanDocument Build(string variant){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-entry-local-palette",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/R19F/native_entry_palette_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        using(var j=JsonDocument.Parse(Read("import-report.json"))){
            var r=j.RootElement;Assert.Equal(0,r.GetProperty("gaps").GetArrayLength());
            Assert.False(r.GetProperty("releaseAccepted").GetBoolean());
        }
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    private static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")),Cobalt=new(()=>Build("cobalt"));
    [Fact]
    public void IndependentlyProvedNativeEntryScreenColorWireCanShareTheRootClock(){
        // Actual static source control has ownpal=1 on its Helper creators
        // and screen Explod. Inject only the candidate typed wire to isolate
        // loader/runtime admission. Real complete source proof follows separately.
        var a=Build("wire-control");var p=JsonNode.Parse(a.Json)!;
        foreach(var birth in p["spawnRules"]!.AsArray())birth!["paletteOwnership"]="independent";
        p["rootPaletteControllers"]=JsonNode.Parse("""
        [{"order":1000,"condition":{"kind":"binary","value":"=","args":[{"kind":"symbol","value":"sourcegametime","args":[]},{"kind":"number","value":"0","args":[]}]},"time":2,"add":[20,0,0],"mul":[128,256,256],"ignoreHitPause":false}]
        """);
        var b=a with {Json=p.ToJsonString()};
        var roster=new FightRoster(b.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(b,b)!.ForRoster(roster);
        var match=new MatchSession(new(),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();match.StepExact(1);
        var state=match.CurrentBattleState!;
        Assert.All(state.Fighters,f=>Assert.Equal(new SourceLocalPaletteFx(1,new(20,0,0),new(128,256,256)),f.SourceLocalPaletteFx));
        Assert.Equal(2,state.SourceObjects!.Explods!.Instances.Count);
        Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(BattleCheckpoint.Read(BattleCheckpoint.Write(state))));
        var legacy=p.DeepClone();
        legacy["rootPaletteControllers"]![0]!["condition"]!["args"]![0]!["value"]="gametime";
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(b with {Json=legacy.ToJsonString()},b));
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void RealNativeBankColorAndIndependentEffectsUseSourceOrderAndRoundClock(bool swapped){
        var a=swapped?Cobalt.Value:Amber.Value;var b=swapped?Amber.Value:Cobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        for(int i=0;i<5;i++){
            var before=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));
            match.StepExact(1);var s=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(sim.Step(before,FrameInput.Empty(i)).State));
            var bank=s.SourceObjects!.RootVariables!;
            for(int seat=0;seat<2;seat++){
                Assert.Equal(i==0?0:9,bank[seat]["var(30)"]);
                Assert.Equal(i==0?0:59,bank[seat]["fvar(59)"]);
            }
            var pink=s.Fighter(swapped?1:0).SourceLocalPaletteFx;var blue=s.Fighter(swapped?0:1).SourceLocalPaletteFx;
            if(i==0){
                Assert.Equal(new SourceLocalPaletteFx(1,new(20,-30,40),new(128,256,64)),pink);
                Assert.Equal(new SourceLocalPaletteFx(1,new(-10,15,25),new(256,128,128)),blue);
                using var json=JsonDocument.Parse(BattleCheckpoint.Write(s));
                Assert.True(json.RootElement.GetProperty("Format").GetInt64()>int.MaxValue);
            }else if(i==1){
                Assert.Equal(new SourceLocalPaletteFx(0,new(0,40,0),new(256,256,256)),pink);
                Assert.Equal(new SourceLocalPaletteFx(0,new(-30,0,0),new(256,256,256)),blue);
            }else {Assert.Null(pink);Assert.Null(blue);}
            if(i<2){
                var e=Assert.Single(s.SourceObjects.Explods!.Instances);
                Assert.Equal(swapped?1:0,e.Owner.Seat);Assert.NotNull(e.ScreenLeftTop);
                Assert.Equal(i,e.AnimationTick);
            }else Assert.Empty(s.SourceObjects.Explods!.Instances);
        }
        match.StepExact(55);Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        match.StartNextRound();Assert.Equal(60,match.CurrentSourceRound.SourceGameTimeBase);
        var fresh=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));
        var secondSim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        match.StepExact(1);var next=match.CurrentBattleState!;
        Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(secondSim.Step(fresh,FrameInput.Empty(0)).State));
        Assert.All(next.Fighters,f=>Assert.Null(f.SourceLocalPaletteFx));
        Assert.Equal(swapped?0:1,Assert.Single(next.SourceObjects!.Explods!.Instances).Owner.Seat);
    }
    [Fact]
    public void NativeRootPaletteDoesNotInferAZeroPrematchClockOrColorItsPeer(){
        var a=Amber.Value;var roster=new FightRoster(a.Fighter,new FighterDefinition("PlainNativePeer",[],[]));
        var plan=SourceObjectPlanLoader.Load(a,null)!.ForRoster(roster);
        var match=new MatchSession(new(),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceGameTimeOrigin:7);
        match.StartMatch();match.StepExact(1);
        var state=match.CurrentBattleState!;
        Assert.Equal(7,state.SourceGameTimeBase);
        Assert.All(state.Fighters,f=>Assert.Null(f.SourceLocalPaletteFx));
        Assert.Equal(0,Assert.Single(state.SourceObjects!.Explods!.Instances).Owner.Seat);
    }
}
