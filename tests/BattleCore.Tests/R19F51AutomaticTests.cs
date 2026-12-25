using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;
public class R19F51AutomaticTests
{
    private static readonly Dictionary<string,(SourceObjectPlanDocument Product,string FighterJson)> Products=new();
    static string Raw(string key){lock(Products){Build(key);return Products[key].FighterJson;}}
    static SourceObjectPlanDocument Build(string key) {
        lock(Products){
            if(Products.TryGetValue(key,out var cached))return cached.Product;
            string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
            string output=Path.Combine(root,"build/validation/f51",Guid.NewGuid().ToString("N"));
            var psi=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
            foreach(var arg in new[]{"tools/R19F/root_neutral_acceptance.py","--out",output,"--fault","f51-"+key})psi.ArgumentList.Add(arg);
            using var p=Process.Start(psi)!;var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();
            Assert.True(p.WaitForExit(90000)&&p.ExitCode==0,stdout.Result+stderr.Result);
            string d=Path.Combine(output,"generated");
            var raw=File.ReadAllText(Path.Combine(d,"fighter.json"));
            var product=new SourceObjectPlanDocument(FighterDataLoader.LoadDocument(raw,"F51").Definition,
                File.ReadAllText(Path.Combine(d,"source-object-plan.json")),"F51");
            Products[key]=(product,raw);return product;
        }
    }
    [Theory][InlineData(0,"live")][InlineData(1,"live")][InlineData(0,"prefix")][InlineData(1,"prefix")]
    public void CurrentSeatMinusTwoWriteAtThisTickInterruptsBeforeOutgoingOwnerRuns(int seat,string mode){
        var doc=Build(mode);var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var s=R19F44C1ObjectHitStatesTests.Start(seat);
        for(int t=0;t<12;t++){
            var i=R19F44C1ObjectHitStatesTests.Input(s,seat,t==1?InputBits.LightPunch:0);
            var next=sim.Step(s,i).State;
            Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i).State));
            s=next;
            if(t==3){Assert.Equal(0,s.SourceObjects!.RootVariables![seat]["var(24)"]); Assert.EndsWith("410",s.Fighter(seat).MoveId);}
            if(t==4){
                Assert.Equal(1,s.SourceObjects!.RootVariables![seat]["var(24)"]);
                if(mode=="prefix")Assert.Equal(1,s.SourceObjects.RootVariables[seat]["var(26)"]);
                Assert.Null(s.Fighter(seat).MoveId);Assert.Equal(1,s.Fighter(seat).SourceNeutral!.Ticks);
                Assert.Equal(1810,s.Fighter(seat).SourceNeutral!.Animation);
                Assert.NotEqual(1,s.Fighter(1-seat).SourceNeutral!.Ticks);
            }
        }
    }
    [Theory][InlineData(0,true)][InlineData(0,false)][InlineData(1,true)][InlineData(1,false)]
    public void EarlierCommandOrEarlierAutomaticWinsByActualSourceOrder(int seat,bool autoFirst){
        var doc=Build(autoFirst?"first":"last");var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var s=R19F44C1ObjectHitStatesTests.Start(seat);bool tested=false;
        for(int t=0;t<40;t++){
            var f=s.Fighter(seat);bool simultaneous=!tested && f.MoveId?.EndsWith("410")==true && f.MoveElapsedFrames==7 && f.HitstopRemainingFrames==0;
            var i=R19F44C1ObjectHitStatesTests.Input(s,seat,t==1?InputBits.LightPunch:simultaneous?InputBits.HeavyPunch:0);
            var step=sim.Step(s,i);
            Assert.Equal(BattleCheckpoint.Write(step.State),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i).State));
            s=step.State;
            if(simultaneous){tested=true;if(autoFirst){Assert.Null(s.Fighter(seat).MoveId);Assert.Equal(1,s.Fighter(seat).SourceNeutral!.Ticks);}
                else Assert.EndsWith("411",s.Fighter(seat).MoveId);}
        }Assert.True(tested);
    }

    [Theory][InlineData(0,false)][InlineData(1,false)][InlineData(0,true)][InlineData(1,true)]
    public void ExistingStopDoesNotApplyOrReplayMissedAutomaticAndPrefixWrites(int seat,bool super){
        var doc=Build("prefix");var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var s=R19F44C1ObjectHitStatesTests.Start(seat);
        for(int t=0;t<4;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==1?InputBits.LightPunch:0)).State;
        var fs=s.Fighters.ToArray();if(!super)fs[seat]=fs[seat] with {HitstopRemainingFrames=2};
        s=new BattleState(s.Frame,fs,s.StateVersion,s.Round,s.Projectiles,s.NextProjectileId,s.RoundTimerRemainingFrames,
            s.PendingThrow,s.ScriptedPause,s.ThrowLock,super?new SuperPauseState(1-seat,2,0):s.SuperPause,s.RoundOutro,s.SourceObjects);
        int prior=s.Fighter(seat).MoveElapsedFrames;
        for(int t=4;t<=6;t++){
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat);
            var next=sim.Step(s,input).State;
            Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State));
            s=next;
            Assert.Equal(0,s.SourceObjects!.RootVariables![seat]["var(26)"]);
            Assert.EndsWith("410",s.Fighter(seat).MoveId);Assert.Null(s.Fighter(seat).SourceNeutral);
            Assert.Equal(t<6?prior:prior+1,s.Fighter(seat).MoveElapsedFrames);
        }
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void CrossedSideAndHeldDirectionDoNotReorientOrWalkOnAutomaticEntry(int seat){
        var doc=Build("live");var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var s=R19F44C1ObjectHitStatesTests.Start(seat);
        for(int t=0;t<4;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==1?InputBits.LightPunch:0)).State;
        // Start from an incoming action whose opponent has crossed behind its still locked facing.
        var fs=s.Fighters.ToArray();var old=fs[seat];var rival=fs[1-seat];
        fs[1-seat]=rival with {PositionX=old.PositionX+((old.Facing==Facing.Right?-1:1)*120)};
        s=new BattleState(s.Frame,fs,s.StateVersion,s.Round,s.Projectiles,s.NextProjectileId,s.RoundTimerRemainingFrames,
            s.PendingThrow,s.ScriptedPause,s.ThrowLock,s.SuperPause,s.RoundOutro,s.SourceObjects);
        var input=R19F44C1ObjectHitStatesTests.Input(s,seat,old.Facing==Facing.Right?InputBits.Right:InputBits.Left);
        var n=sim.Step(s,input).State;
        Assert.Equal(BattleCheckpoint.Write(n),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State));
        Assert.Equal(1,n.Fighter(seat).SourceNeutral!.Ticks);Assert.Equal(old.PositionX,n.Fighter(seat).PositionX);
        Assert.Equal(old.Facing,n.Fighter(seat).Facing); // old ctrl=0; ChangeState's ctrl=1 is assigned after its turn check
    }

    [Fact]public void TypedLoaderRefusesTwoDistinctCmdTargetsFromOneAutomaticPredecessor(){
        var data=JsonNode.Parse(Raw("competing-baseline"))!;
        // The same genuine CLI document loads with both native cancels but without F51.
        var from=data["moves"]!.AsArray().Single(n=>n!["moveId"]!.GetValue<string>().EndsWith("410"))!;
        Assert.Equal(2,from["cancels"]!.AsArray().Count);
        var valid=JsonNode.Parse(Raw("last"))!;
        data["sourceNeutral"]!["automaticEntries"]=valid["sourceNeutral"]!["automaticEntries"]!.DeepClone();
        var error=Assert.Throws<FighterDataException>(()=>FighterDataLoader.LoadDocument(data.ToJsonString(),"F51 typed competing cancels"));
        Assert.Contains("CMD cancel",error.ToString(),StringComparison.OrdinalIgnoreCase);
    }

    [Fact]public void MidActionRejectsDifferentAutomaticProgramWithTheSameMovesAndRootSlots(){
        var x=Build("first");var y=Build("last");
        BattleSimulation Sim(SourceObjectPlanDocument d){var r=new FightRoster(d.Fighter,d.Fighter);
            return new(r,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(d,d)!.ForRoster(r));}
        var sim=Sim(x);var s=R19F44C1ObjectHitStatesTests.Start(0);
        foreach(var key in new[]{InputBits.None,InputBits.LightPunch})s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,0,key)).State;
        Assert.NotNull(s.Fighter(0).MoveId);
        Assert.Throws<ArgumentException>(()=>Sim(y).Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),R19F44C1ObjectHitStatesTests.Input(s,0)));
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(new FightRoster(x.Fighter,x.Fighter)));
    }
}
