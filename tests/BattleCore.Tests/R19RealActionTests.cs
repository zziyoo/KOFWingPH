using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19RealActionTests
{
    private static string Read(string name) => File.ReadAllText(Path.Combine(
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../")),
        "tests/fixtures/real-action/generated",name));

    [Fact]
    public void GeneratedRealSourceUsesFormalLoaderAudioLayerAndDerivedMoveList()
    {
        var fighter=FighterDataLoader.LoadDocument(Read("fighter.json"),"real-action").Definition;
        Assert.True(FighterAuthoring.Load(Read("fighter.json"),"real-action").Ok);
        var move=Assert.Single(fighter.Moves);
        var binding=SpriteBinding.Parse(Read("binding.json"),"terry98-mvp-d-mode2");
        Assert.Equal(2,binding.Clips["source_160"].Layer);
        Assert.Equal(10,Assert.Single(binding.SoundsFor(move.MoveId)).Channel);
        Assert.Equal(33,move.ControlReturnsAt);
        Assert.Null(move.ActionBufferFrames);
        Assert.Empty(move.Attacks);
        var row=Assert.Single(MoveListBuilder.BuildRows(new FightRoster(fighter,fighter),0));
        Assert.Equal(33,row.RecoveryFrames);
        Assert.Equal(53,row.FrameData.TotalFrames);
        Assert.Equal(0,row.ActionBufferFrames);
    }

    [Theory]
    [InlineData(0,false)] [InlineData(1,false)]
    [InlineData(0,true)] [InlineData(1,true)]
    public void RealSourceActionTriggersOnBothSeatsAndReturnsControlAtItsSourceTick(int seat,bool interrupt)
    {
        var fighter=FighterDataLoader.LoadDocument(Read("fighter.json"),"real-action").Definition;
        var move=Assert.Single(fighter.Moves);
        var sim=new BattleSimulation(new FightRoster(fighter,fighter));
        var state=new BattleState(0,[FighterState.Create(0,1000,-70,Facing.Right),
            FighterState.Create(1,1000,70,Facing.Left)],BattleState.CurrentStateVersion);
        var forward=seat==0?InputBits.Right:InputBits.Left;
        void Step(InputBits input) => state=sim.Step(state,new FrameInput(state.Frame,
            seat==0?input:0,seat==1?input:0)).State;
        Step(InputBits.Taunt);
        Assert.Equal(move.MoveId,state.Fighter(seat).MoveId);
        for(int tick=1;tick<53;tick++)
        {
            Step(interrupt && tick>=32?forward:0);
            if(tick<33 || !interrupt)Assert.Equal(move.MoveId,state.Fighter(seat).MoveId);
            else Assert.Null(state.Fighter(seat).MoveId);
        }
        Step(0);
        Assert.Null(state.Fighter(seat).MoveId);
        Assert.Equal(FixedPoint.Zero,state.Fighter(seat).PositionY);
        Assert.Equal(1000,state.Fighter(0).Health);Assert.Equal(1000,state.Fighter(1).Health);
        Assert.Equal(0,state.Fighter(seat).Power);
    }

    [Theory]
    [InlineData("\"layer\": 2","\"layer\": 5000")]
    [InlineData("\"channel\": 10","\"channel\": -2")]
    public void PresentationPropertiesRejectOutOfRangeSourceValues(string oldValue,string newValue)
    {
        string json=Read("binding.json");
        Assert.Contains(oldValue,json);
        Assert.Throws<ArgumentException>(()=>SpriteBinding.Parse(json.Replace(oldValue,newValue),"terry98-mvp-d-mode2"));
    }
}
