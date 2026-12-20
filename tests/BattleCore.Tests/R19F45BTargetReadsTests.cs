using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
using Xunit;
using static NewKOF.BattleCore.Tests.R19F44C1ObjectHitStatesTests;
using static NewKOF.BattleCore.Tests.R19F45ATargetSelectionTests;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F45BTargetReadsTests
{
    internal static object Count(int id=-1)=>E("numtarget","",N(id));
    internal static object Read(string property,int id=-1,int index=0)=>E("targetread",property,N(id),N(index));

    [Theory] [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void RootSourceControllersReadPreCollisionThenNextFrameActualTargets(int seat,bool guard)
    {
        var sim=Sim(27,Plan(1-seat,exit:false,copies:2),
            C("varset",N(1),"var(0)",Count()),
            C("varset",B(">",Count(27),N(0)),"var(1)",Read("life")),
            C("varset",B(">",Count(),N(1)),"var(2)",Read("stateno",27,1)),
            C("varset",B(">",Count(),N(1)),"var(3)",B("=",Read("movetype",27,1),E("string","H"))));
        var s=Start(seat);bool hit=false,read=false;
        for(int t=0;t<12;t++){
            var a=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0,guard?(seat==0?InputBits.Right:InputBits.Left):0));
            var b=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),a.Input);
            Assert.Equal(BattleCheckpoint.Write(a.State),BattleCheckpoint.Write(b.State));s=a.State;
            if(s.Fighter(seat).SourceAction is not {} action)continue;
            if(a.ObjectContacts.Any(c=>c.Incoming)) {Assert.Equal(0,action.Variables["var(0)"]);hit=true;}
            else if(hit && action.Variables["var(0)"]>0) {
                Assert.Equal(3,action.Variables["var(0)"]);Assert.Equal(guard?1000:989,action.Variables["var(1)"]);
                Assert.Equal(guard?150:5000,action.Variables["var(2)"]);Assert.Equal(1,action.Variables["var(3)"]);read=true;
            }
        }
        Assert.True(hit);Assert.True(read);
    }

    [Theory] [InlineData("stateno")] [InlineData("posx")]
    public void MissingSourceAttributeIsAnExplicitFailureAfterGenuineAcquisition(string property)
    {
        var sim=Sim(27,null,C("varset",B(">",Count(),N(0)),"var(0)",Read(property)));
        var s=Start(0);
        for(int t=0;t<4;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,0,t==2?InputBits.LightPunch:0)).State;
        Assert.Single(s.SourceTargets!);
        var error=Assert.ThrowsAny<InvalidOperationException>(()=>sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,0)));
        Assert.Contains("Target",error.Message);
    }

    [Fact]
    public void TargetReadWithoutBoundBattleDomainDoesNotReturnZeroOrOpponent()
    {
        var program=Attacker(27,C("varset",N(1),"var(0)",Count())).Moves.Single().SourceProgram!;
        var s=Start(0);var f=s.Fighter(0) with {MoveId="strike",MoveStartedFrame=0};
        var error=Assert.ThrowsAny<InvalidOperationException>(()=>program.Advance(f,s.Fighter(1),false));
        Assert.Contains("Target",error.Message);
    }

    [Theory] [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void IndependentSourceConsumerCannotReadSameCollisionOrBorrowRootTargets(int seat,bool guard)
    {
        var p=Program(80,"S","I",C("varset",N(1),"var(0)",Count()),
            C("varset",B(">",Count(),N(0)),"var(1)",Read("life")));
        var def=new SourceObjectDefinition("reader",711,p,combat:new SourceObjectCombatProfile(40,[
            new(0,80,80,[],[new(28,28,26,26,1,4,damage:7,guardDamage:0,hitstunFrames:15,blockstunFrames:15,hitstopFrames:0,contactGroup:1)])]));
        var plan=new SourceObjectPlan([def],[SourceObjectSpawnRule.OnRoundStart(seat,"reader")]);
        var sim=new BattleSimulation(new(Fighter(),Fighter()),new StageDefinition(-640,640,0,1),sourceObjects:plan);
        var s=Start(seat);bool hit=false,observed=false;
        for(int t=0;t<8;t++){
            var step=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,0,guard?(seat==0?InputBits.Right:InputBits.Left):0));s=step.State;
            var obj=Assert.Single(s.SourceObjects!.Instances);
            if(step.ObjectContacts.Any(c=>!c.Incoming)){Assert.Equal(0,obj.Execution.Variables["var(0)"]);hit=true;}
            else if(hit){Assert.Equal(1,obj.Execution.Variables["var(0)"]);Assert.Equal(guard?1000:993,obj.Execution.Variables["var(1)"]);observed=true;}
            Assert.Equal(0,SourceTargetRelations.Count(s,SourceTargetRelations.Identity(s,seat)));
        }
        Assert.True(hit);Assert.True(observed);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void AirObjectPositionReadUsesActualSelectedBodyAndSourceDownAxis(int seat)
    {
        var sim=Sim(27,Plan(1-seat,air:true,exit:false),
            C("varset",B(">",Count(),N(1)),"var(0)",Read("posy",27,1)),
            C("varset",B(">",Count(),N(1)),"var(1)",B("=",Read("statetype",27,1),E("string","A"))));
        var s=Start(seat);
        for(int t=0;t<8;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0)).State;
        Assert.Equal(2,s.SourceTargets!.Count);Assert.Equal(-15,s.Fighter(seat).SourceAction!.Variables["var(0)"]);
        Assert.Equal(1,s.Fighter(seat).SourceAction!.Variables["var(1)"]);
    }
}
