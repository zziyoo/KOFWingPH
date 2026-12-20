using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F50RootNeutralTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Product = new(()=>Build(""));
    private static readonly Lazy<SourceObjectPlanDocument> CancelProduct = new(()=>Build("cancel"));
    private static SourceObjectPlanDocument Build(string variant) {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        string output=Path.Combine(root,"build/validation/f50",Guid.NewGuid().ToString("N"));
        var psi=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"tools/R19F/root_neutral_acceptance.py","--out",output})psi.ArgumentList.Add(arg);
        if(variant.Length>0){psi.ArgumentList.Add("--fault");psi.ArgumentList.Add(variant);}
        using var proc=Process.Start(psi)!;var stdout=proc.StandardOutput.ReadToEndAsync();var stderr=proc.StandardError.ReadToEndAsync();
        Assert.True(proc.WaitForExit(90000));Assert.True(proc.ExitCode==0,stdout.Result+stderr.Result);
        string generated=Path.Combine(output,"generated");
        Assert.True(File.Exists(Path.Combine(generated,"source-object-plan.json")),File.ReadAllText(Path.Combine(generated,"import-report.json")));
        return new(FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(generated,"fighter.json")),"F50 authored").Definition,
            File.ReadAllText(Path.Combine(generated,"source-object-plan.json")),"F50 authored");
    }

    private static JsonNode? Neutral(BattleState state,int seat)=>
        JsonNode.Parse(BattleCheckpoint.Write(state))!["Fighters"]![seat]!["State"]!["SourceNeutral"];

    [Theory] [InlineData(0,false)] [InlineData(1,false)]
    [InlineData(0,true)] [InlineData(1,true)]
    public void SameTickOrderedAnimationAndAuthenticAttackReturn(int seat,bool near)
    {
        var doc=Product.Value;var roster=new FightRoster(doc.Fighter,doc.Fighter);
        BattleSimulation Simulation()=>new(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var sim=Simulation();
        var s=near?R19F44C1ObjectHitStatesTests.Start(seat):new BattleState(0,
            [FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
        var observedMove=false;var returned=false;var laterAnim=false;var sawFrozenMove=false;
        for(int t=0;t<60;t++){
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat,t==1?InputBits.LightPunch:0);
            var observed=sim.Step(s,input);var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input);
            Assert.Equal(BattleCheckpoint.Write(observed.State),BattleCheckpoint.Write(replay.State));s=observed.State;
            var root=s.Fighter(seat);var neutral=Neutral(s,seat);
            if(t==0){
                Assert.Equal(1,s.SourceObjects!.RootVariables![seat]["var(20)"]);
                Assert.NotNull(neutral);Assert.Equal(17,(int)neutral["State"]!);
                Assert.Equal(9901,(int)neutral["Animation"]!);Assert.Equal(1,(int)neutral["Ticks"]!);
                Assert.Null(root.MoveId);
            }
            if(root.MoveId is not null){observedMove=true;Assert.Null(neutral);sawFrozenMove|=root.HitstopRemainingFrames>0;}
            else if(observedMove&&!returned){
                returned=true;Assert.NotNull(neutral);
                Assert.Equal(1810,(int)neutral["Animation"]!);Assert.Equal(1,(int)neutral["Ticks"]!);
            }else if(returned && (int?)neutral?["Animation"]==9902)laterAnim=true;
        }
        Assert.True(observedMove&&returned&&laterAnim);Assert.Equal(near,sawFrozenMove);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void SourceCancelDoesNotReenterNeutralUntilTheActualSuccessorFinishes(int seat)
    {
        var doc=CancelProduct.Value;var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var s=R19F44C1ObjectHitStatesTests.Start(seat);bool seenFirst=false,seenCancel=false,returned=false;
        for(int t=0;t<60;t++) {
            var before=s.Fighter(seat);
            var command=t==1?InputBits.LightPunch:
                !seenCancel && before.MoveId?.EndsWith("410")==true && before.MoveElapsedFrames==7?InputBits.HeavyPunch:InputBits.None;
            var i=R19F44C1ObjectHitStatesTests.Input(s,seat,command);
            var next=sim.Step(s,i);
            Assert.Equal(BattleCheckpoint.Write(next.State),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i).State));
            s=next.State;var f=s.Fighter(seat);
            if(f.MoveId?.EndsWith("410")==true)seenFirst=true;
            if(f.MoveId?.EndsWith("411")==true){Assert.True(seenFirst);seenCancel=true;Assert.Null(f.SourceNeutral);}
            if(seenFirst && !seenCancel)Assert.Null(f.SourceNeutral);
            if(seenCancel && f.SourceNeutral is {} idle && !returned){returned=true;Assert.Equal(1811,idle.Animation);}
        }
        Assert.True(seenFirst&&seenCancel&&returned);
    }

    [Fact]
    public void RootReturnMustReferenceTheActuallyLoadedNeutralProgram()
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        string output=Path.Combine(root,"build/validation/f50",Guid.NewGuid().ToString("N"));
        var psi=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"tools/R19F/root_neutral_acceptance.py","--out",output})psi.ArgumentList.Add(arg);
        using var proc=Process.Start(psi)!;var stdout=proc.StandardOutput.ReadToEndAsync();var stderr=proc.StandardError.ReadToEndAsync();
        Assert.True(proc.WaitForExit(90000));Assert.True(proc.ExitCode==0,stdout.Result+stderr.Result);
        var rootDoc=JsonNode.Parse(File.ReadAllText(Path.Combine(output,"generated","fighter.json")))!;
        rootDoc["moves"]![0]!["sourceProgram"]!["initialVelocity"]=new JsonObject {["x"]=65536,["y"]=0};
        Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(rootDoc.ToJsonString()));
        rootDoc["moves"]![0]!["sourceProgram"]!.AsObject().Remove("initialVelocity");
        rootDoc["moves"]![0]!["sourceProgram"]!["rootNeutralReturn"]=18;
        Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(rootDoc.ToJsonString()));
        rootDoc["moves"]![0]!["sourceProgram"]!["rootNeutralReturn"]=17;
        rootDoc.AsObject().Remove("sourceNeutral");
        Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(rootDoc.ToJsonString()));
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void OpponentsSuperPauseOnTheExactAuthoredReturnRetainsInheritedAir(int seat)
    {
        var doc=Product.Value;
        var legacy=new FighterDefinition("FrozenRival",
            [new NewKOF.BattleCore.Commands.CommandDefinition("Pause",[],InputBits.HeavyPunch)],
            [new MoveDefinition("Pause","Pause",5,1,2,MoveAllowedStates.GroundIdle,
                superPause:new SuperPauseDefinition(3,0))]);
        var roster=seat==0?new FightRoster(doc.Fighter,legacy):new FightRoster(legacy,doc.Fighter);
        var plan=(seat==0?SourceObjectPlanLoader.Load(doc,null):SourceObjectPlanLoader.Load(null,doc))!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan);
        var s=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
        for(int t=0;t<=18;t++){
            var i=R19F44C1ObjectHitStatesTests.Input(s,seat,t==1?InputBits.LightPunch:0,t==13?InputBits.HeavyPunch:0);
            var next=sim.Step(s,i);
            Assert.Equal(BattleCheckpoint.Write(next.State),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i).State));
            s=next.State;
            if(t is >=13 and <=17) {
                var idle=s.Fighter(seat).SourceNeutral;Assert.NotNull(idle);
                Assert.Equal(1810,idle.Animation);Assert.Equal(11,idle.AnimationTick);
                Assert.Equal(13,idle.EntryFrame);Assert.Equal(t==17?1:0,idle.Ticks);
                Assert.Equal(t<=15,s.SuperPause.IsActive);
            }
            if(t==18)Assert.Equal(9902,s.Fighter(seat).SourceNeutral!.Animation);
        }
    }

    [Fact]
    public void NeutralCannotBePairedWithBorrowedReceiverDomain()
    {
        var doc=Product.Value;var j=JsonNode.Parse(doc.Json)!;
        j["targetStateDomain"]=new JsonObject {
            ["localCoord"]=new JsonArray(320,240),["emptyReceiverAnimations"]=new JsonArray(),
            ["receiverHurtboxes"]=new JsonArray(),["bindings"]=new JsonArray() };
        var paired=doc with {Json=j.ToJsonString()};
        var e=Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(paired,paired));
        Assert.Contains("root-neutral",e.Message);
        Assert.NotNull(SourceObjectPlanLoader.Load(doc,doc));
    }

    [Fact]
    public void SnapshotNeutralTicksCannotExceedTheElapsedEntryFrames()
    {
        var doc=Product.Value;var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var s=R19F44C1ObjectHitStatesTests.Start(0);
        s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,0)).State;
        var j=JsonNode.Parse(BattleCheckpoint.Write(s))!;
        j["Fighters"]![0]!["State"]!["SourceNeutral"]!["Ticks"]=s.Frame+1;
        var e=Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(j.ToJsonString())));
        Assert.Contains("entry frame",e.Message);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void FullPausePreservesNeutralClockAndCheckpointFeature(int seat)
    {
        var doc=Product.Value;var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var s=R19F44C1ObjectHitStatesTests.Start(seat);s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)).State;
        var original=s.Fighter(seat).SourceNeutral;Assert.NotNull(original);
        s=new BattleState(s.Frame,s.Fighters,s.StateVersion,s.Round,s.Projectiles,s.NextProjectileId,s.RoundTimerRemainingFrames,
            s.PendingThrow,s.ScriptedPause,s.ThrowLock,new SuperPauseState(seat,3,0),s.RoundOutro,s.SourceObjects);
        for(int t=0;t<3;t++){
            var i=R19F44C1ObjectHitStatesTests.Input(s,seat);
            var next=sim.Step(s,i);
            Assert.Equal(BattleCheckpoint.Write(next.State),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i).State));
            s=next.State;
            Assert.Equal(original,s.Fighter(seat).SourceNeutral);
        }
        var restored=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)).State;var idle=restored.Fighter(seat).SourceNeutral;
        Assert.NotNull(idle);Assert.Equal(original.Ticks+1,idle.Ticks);Assert.Equal(9902,idle.Animation);
        var node=JsonNode.Parse(BattleCheckpoint.Write(restored))!;
        Assert.True((int)node["Format"]!>=1280000);
        node["Format"]=(int)node["Format"]!-1280000;
        Assert.Throws<System.Text.Json.JsonException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(node.ToJsonString())));
    }
}
