using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.R19F44C1ObjectHitStatesTests;
using static NewKOF.BattleCore.Tests.R19F45ATargetSelectionTests;
using static NewKOF.BattleCore.Tests.R19F45BTargetReadsTests;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F45CTargetDropTests
{
    internal static object Drop(object condition,int exclude=-1,bool? keep=null)=>new{
        kind="targetdrop",condition,persistent=1,ignoreHitPause=false,values=keep is null?
        new Dictionary<string,object>():new Dictionary<string,object>{{"excludeid",N(exclude)},{"keepone",N(keep.Value?1:0)}}};

    [Theory] [InlineData(0)] [InlineData(1)]
    public void DefaultDropIsVisibleToNextSourceControllerAndClearsBothDirections(int seat)
    {
        var sim=Sim(27,Plan(1-seat,exit:false,copies:2),
            C("varset",N(1),"var(0)",Count()),Drop(B("=",S("time"),N(2))),
            C("varset",N(1),"var(1)",Count()));
        var s=Start(seat);bool hit=false,dropped=false;
        for(int t=0;t<10;t++){
            var step=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0));s=step.State;
            if(s.SourceTargets?.Count==3)hit=true;
            if(s.Fighter(seat).SourceAction is {} a && a.Variables["var(0)"]==3){
                Assert.Equal(0,a.Variables["var(1)"]);Assert.Empty(s.SourceTargets!);Assert.Empty(s.SourceTargetedBy!);dropped=true;
                Assert.All(s.SourceObjects!.Instances,i=>Assert.Equal("H",i.Execution.MoveType));
            }
        }
        Assert.True(hit);Assert.True(dropped);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void ExcludedHitIdKeepsActualObjectWhileReleasingRootAndPreservingOrder(int seat)
    {
        var controls=new object[]{C("hitdef",B("=",S("time"),N(0)),"id",N(9)),
            C("movehitreset",B("=",S("time"),N(4))),C("hitdef",B("=",S("time"),N(4)),"id",N(10)),
            C("varset",N(1),"var(0)",Count()),Drop(B("=",S("time"),N(6)),9,false),
            C("varset",N(1),"var(1)",Count()),C("varset",B(">",Count(9),N(0)),"var(2)",Read("stateno",9))};
        var p=SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(new{format=1,state=123,animation=123,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
            initialVariables=new Dictionary<string,int>{{"var(0)",0},{"var(1)",0},{"var(2)",0}},attackOwners=new[]{0,2},controllers=controls}),2,35);
        var f=new FighterDefinition("filter",[new("strike",[],InputBits.LightPunch)],[new("strike","strike",1,29,5,
            attacks:[new(28,28,26,26,0,3,damage:1,hitstunFrames:20,hitstopFrames:0,groundKnockback:0,contactGroup:1),
                new(400,28,12,26,4,8,damage:2,hitstunFrames:20,hitstopFrames:0,groundKnockback:0,contactGroup:2)],sourceProgram:p)],allowStrikeClash:false);
        var sim=new BattleSimulation(new(f,f),new StageDefinition(-640,640,0,1),sourceObjects:Plan(1-seat,exit:false,spawnX:358));
        var s=R19F44C3ContactResultsTests.Far(seat);bool two=false,one=false;
        for(int t=0;t<13;t++){
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0);
            var step=sim.Step(s,input);var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input);
            Assert.Equal(BattleCheckpoint.Write(step.State),BattleCheckpoint.Write(replay.State));s=step.State;
            if(s.SourceTargets!.Count==2){Assert.Equal(new[]{9,10},SourceTargetRelations.Ordered(s,SourceTargetRelations.Identity(s,seat)).Select(r=>r.HitId!.Value));two=true;}
            if(s.Fighter(seat).SourceAction is {} a && a.Variables["var(0)"]==2 && a.Variables["var(1)"]==1){
                var target=Assert.Single(s.SourceTargets);Assert.Equal(1,target.TargetInstanceId);Assert.Equal(9,target.HitId);Assert.Equal(0,target.SelectionOrder);
                Assert.Equal(5000,a.Variables["var(2)"]);R19F44C2TargetRelationsTests.BothDirections(s);one=true;
            }
        }
        Assert.True(two);Assert.True(one);
    }

    [Fact]
    public void PositiveIdKeepOneCannotSilentlyChooseOrClearAll()
    {
        Assert.Contains("random",Assert.ThrowsAny<ArgumentException>(()=>Attacker(27,Drop(N(1),27,true))).Message);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void IndependentDropOnlyReleasesThatInstanceAndLeavesOtherAttackerBacklink(int seat)
    {
        SourceObjectDefinition Def(string name,bool drop) {
            var controls=new List<object>{C("varset",N(1),"var(0)",Count())};
            if(drop)controls.Add(Drop(B("=",S("time"),N(3))));
            controls.Add(C("varset",N(1),"var(1)",Count()));
            return new(name,711,Program(80,"S","I",controls.ToArray()),combat:new SourceObjectCombatProfile(40,[
                new(0,80,80,[],[new(28,28,26,26,1,2,damage:7,hitstunFrames:20,hitstopFrames:0,contactGroup:1)])]));
        }
        var plan=new SourceObjectPlan([Def("drop",true),Def("hold",false)],
            [SourceObjectSpawnRule.OnRoundStart(seat,"drop"),SourceObjectSpawnRule.OnRoundStart(seat,"hold")]);
        var sim=new BattleSimulation(new(Fighter(),Fighter()),new StageDefinition(-640,640,0,1),sourceObjects:plan);
        var s=Start(seat);bool both=false,isolated=false;
        for(int t=0;t<8;t++){
            s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)).State;
            if(s.SourceTargets!.Count==2)both=true;
            var obj=s.SourceObjects!.Instances.Single(i=>i.DefinitionId=="drop");
            if(obj.Execution.Variables["var(0)"]==1 && obj.Execution.Variables["var(1)"]==0){
                var row=Assert.Single(s.SourceTargets);Assert.Equal(2,row.AttackerInstanceId);
                Assert.Single(SourceTargetRelations.TargetedBy(s,SourceTargetRelations.Identity(s,1-seat)));
                Assert.Empty(SourceTargetRelations.RetainedBy(s,SourceTargetRelations.Identity(s,seat,1)));isolated=true;
            }
        }
        Assert.True(both);Assert.True(isolated);
    }
}
