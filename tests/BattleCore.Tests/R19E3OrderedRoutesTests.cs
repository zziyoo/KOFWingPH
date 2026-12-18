using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19E3OrderedRoutesTests
{
    private static FixedPoint F(int n) => FixedPoint.FromInt(n);
    private static FighterDefinition Load() => FighterDataLoader.LoadDocument(File.ReadAllText(Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory,"../../../../../tests/fixtures/r19-e3/fighter.json"))),"owned routes").Definition;
    private static string Id(int n)=>"RoutePilotState"+n;
    private static BattleSimulation Sim(FighterDefinition f) => new(new FightRoster(f,f),
        new StageDefinition(F(-640),F(640),F(0),F(1)));
    private static Facing Face(int sign)=>sign>0?Facing.Right:Facing.Left;
    private static BattleState Start(int seat,int sign,int distance)
    {
        var fighters=new FighterState[2];
        fighters[seat]=FighterState.Create(seat,1000,0,Face(sign));
        fighters[1-seat]=FighterState.Create(1-seat,1000,sign*distance,Face(-sign));
        return new(0,fighters,BattleState.CurrentStateVersion);
    }
    private static BattleState Step(BattleSimulation sim,BattleState state,int seat,InputBits actor=0,InputBits other=0)=>
        sim.Step(state,new FrameInput(state.Frame,seat==0?actor:other,seat==1?actor:other)).State;
    private static BattleState Gap(BattleState state,int seat,int sign,int distance)
    {
        var fighters=state.Fighters.ToArray();
        fighters[1-seat]=fighters[1-seat] with {PositionX=fighters[seat].PositionX+F(sign*distance)};
        return new(state.Frame,fighters,state.StateVersion,state.Round);
    }

    [Theory]
    [InlineData(0,1,51,219)] [InlineData(1,-1,51,219)]
    [InlineData(1,1,52,108)] [InlineData(0,-1,52,108)]
    public void SourceNearFarAndDirectionalCompetitionAreConsumedByTheNativeEngine(int seat,int sign,int distance,int expected)
    {
        var f=Load();var sim=Sim(f);var initial=Start(seat,sign,distance);
        Assert.Equal(Id(expected),Step(sim,initial,seat,InputBits.LightPunch).Fighter(seat).MoveId);
        Assert.Equal(Id(702),Step(sim,initial,seat,InputBits.LightPunch|
            (sign>0?InputBits.Right:InputBits.Left)).Fighter(seat).MoveId);
        Assert.Null(Step(sim,initial,seat,InputBits.HeavyPunch).Fighter(seat).MoveId);
    }

    [Theory] [InlineData(0,1)] [InlineData(1,-1)]
    public void ProvenVelocityConstantDrivesTheExistingSourceLoop(int seat,int sign)
    {
        var f=Load();var sim=Sim(f);
        var state=Step(sim,Start(seat,sign,120),seat,InputBits.LightKick);
        Assert.Equal(Id(770),state.Fighter(seat).MoveId);
        Assert.Equal(FixedPoint.FromFraction(sign*5,2),state.Fighter(seat).PositionX);
        for(int i=0;i<20;i++)state=Step(sim,state,seat);
        Assert.Equal(FighterLogicState.Standing,state.Fighter(seat).LogicState);
        Assert.Null(state.Fighter(seat).MoveId);
        Assert.False(state.Fighter(seat).SourceVelocitySet);
    }

    [Theory] [InlineData(0,1)] [InlineData(1,-1)]
    public void RealAirWidthCanCrossTheSameLiveNearFarGate(int seat,int sign)
    {
        var f=Load();var sim=Sim(f);var initial=Start(seat,sign,52);
        Assert.Equal(Id(108),Step(sim,initial,seat,InputBits.LightPunch).Fighter(seat).MoveId);
        var planes=initial.Fighters.ToArray();
        planes[1-seat]=planes[1-seat] with {PositionY=F(20),VelocityY=-F(1),
            LogicState=FighterLogicState.Airborne,JumpKind=JumpKind.HighJump};
        Assert.Equal(Id(219),Step(sim,new BattleState(0,planes,initial.StateVersion),seat,
                                  InputBits.LightPunch).Fighter(seat).MoveId);
    }

    [Theory]
    [InlineData(0,1,"hit",3,49,true)] [InlineData(1,-1,"hit",3,49,true)]
    [InlineData(0,-1,"guard",4,49,true)] [InlineData(1,1,"guard",4,49,true)]
    [InlineData(0,1,"whiff",4,49,false)] [InlineData(1,-1,"whiff",4,49,false)]
    [InlineData(0,1,"hit",3,57,false)] [InlineData(1,-1,"hit",7,49,false)]
    public void CancelChecksRuntimeDistanceBufferAndConfirmAndRunsARealDerivation(int seat,int sign,
        string contact,int inputOn,int distanceOnInput,bool expectChain)
    {
        var f=Load();var sim=Sim(f);var state=Start(seat,sign,49);
        state=Step(sim,state,seat,InputBits.LightPunch);
        Assert.Equal(Id(219),state.Fighter(seat).MoveId);
        InputBits guard=contact=="guard"?(sign>0?InputBits.Right:InputBits.Left):0;
        if(contact=="whiff")state=Gap(state,seat,sign,160);
        bool pressed=false;
        var moves=new List<string>();
        var elapsed=new Dictionary<string,HashSet<int>>();
        var changed=new List<int>();
        for(int i=0;i<55;i++)
        {
            var actor=state.Fighter(seat);
            var before=state.Fighter(1-seat).Health;
            InputBits press=0;
            if(!pressed && actor.MoveId==Id(219) && actor.MoveElapsedFrames+1==inputOn && actor.HitstopRemainingFrames==0)
            {
                state=Gap(state,seat,sign,distanceOnInput);
                press=InputBits.HeavyPunch;pressed=true;
            }
            state=Step(sim,state,seat,press,guard);
            if(state.Fighter(1-seat).Health!=before)changed.Add(before-state.Fighter(1-seat).Health);
            var a=state.Fighter(seat);
            if(a.MoveId is { } id)
            {
                if(!moves.Contains(id))moves.Add(id);
                if(!elapsed.TryGetValue(id,out var ticks))elapsed[id]=ticks=[];
                ticks.Add(a.MoveElapsedFrames);
            }
        }
        Assert.True(pressed);
        Assert.Equal(expectChain?new[]{Id(219),Id(317),Id(401)}:new[]{Id(219)},moves);
        if(expectChain)
        {
            Assert.True(elapsed[Id(317)].SetEquals(Enumerable.Range(0,5)));
            Assert.True(elapsed[Id(401)].SetEquals(Enumerable.Range(0,8)));
        }
        Assert.Equal(contact switch {
            "hit" => expectChain?new[]{17,19,23}:new[]{17},
            "guard" => expectChain?new[]{2,2,2}:new[]{2},
            _ => Array.Empty<int>()
        },changed);
        Assert.Null(state.Fighter(seat).MoveId);
        Assert.Equal(FighterLogicState.Standing,state.Fighter(seat).LogicState);
    }
}
