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

public sealed class R19GenericImportTests
{
    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
    private static string Read(string file) => File.ReadAllText(Path.Combine(Root,"tests/fixtures/generic-import/generated",file));

    [Fact]
    public void GeneratedDocumentsUseTheRuntimeLoaderAndEditorInterface()
    {
        var result=FighterDataLoader.LoadDocument(Read("fighter.json"),"generic-import");
        Assert.Equal("ImportedFixture",result.FighterId);
        var binding=SpriteBinding.Parse(Read("binding.json"),"imported-fixture");
        var fighter=result.Definition;
        var move=Assert.Single(fighter.Moves);
        Assert.Equal((3,2,4),(move.StartupFrames,move.ActiveFrames,move.RecoveryFrames));
        Assert.Equal(5,move.ActionBufferFrames);
        Assert.Equal(58,move.Attacks[0].Damage);
        Assert.Equal(30,move.Attacks[0].GetPowerHit);
        Assert.Single(MoveListBuilder.BuildRows(new FightRoster(fighter,fighter),0));
        Assert.True(FighterAuthoring.Load(Read("fighter.json"),"generic-import").Ok);
        Assert.Equal("state_200",binding.ResolveMoveClip("idle",move.MoveId,"Active",4).Clip);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void ImportedHitOccursOnceWithMirroredRealInput(int seat)
    {
        var fighter=FighterDataLoader.LoadDocument(Read("fighter.json"),"generic-import").Definition;
        var sim=new BattleSimulation(new FightRoster(fighter,fighter));
        var state=new BattleState(0,[FighterState.Create(0,1000,-24,Facing.Right),
            FighterState.Create(1,1000,24,Facing.Left)],BattleState.CurrentStateVersion);
        var forward=seat==0?InputBits.Right:InputBits.Left;
        void Step(InputBits bits) => state=sim.Step(state,new FrameInput(state.Frame,
            seat==0?bits:0,seat==1?bits:0)).State;
        Step(InputBits.Down);Step(InputBits.Down|forward);Step(forward|InputBits.LightPunch);
        Assert.Equal("ImportedFixtureState200",state.Fighter(seat).MoveId);
        for(int i=0;i<25;i++)Step(0);
        Assert.Equal(942,state.Fighter(1-seat).Health);
        Assert.Null(state.Fighter(seat).MoveId);
        Assert.Equal(FixedPoint.Zero,state.Fighter(seat).PositionY);
    }

    [Theory]
    [InlineData("cancel")] [InlineData("transition")] [InlineData("projectile")]
    public void GeneratedAdvancedMechanismsUseTheFormalLoader(string scenario)
    {
        string folder=Path.Combine(Root,"tests/fixtures/generic-import/advanced",scenario);
        var fighter=FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(folder,"fighter.json")),scenario).Definition;
        SpriteBinding.Parse(File.ReadAllText(Path.Combine(folder,"binding.json")),"imported-fixture");
        Assert.NotEmpty(MoveListBuilder.BuildRows(new FightRoster(fighter,fighter),0));
        if(scenario=="cancel") Assert.Single(fighter.Moves[0].Cancels);
        if(scenario=="transition") Assert.NotNull(fighter.Moves[0].ContactTransition);
        if(scenario=="projectile") Assert.Single(fighter.Moves[0].Projectiles);
    }

    [Fact]
    public void ImportedProjectileIsAnAuthoritativeEntityWithItsOwnLifetime()
    {
        string path=Path.Combine(Root,"tests/fixtures/generic-import/advanced/projectile/fighter.json");
        var fighter=FighterDataLoader.LoadDocument(File.ReadAllText(path),path).Definition;
        var sim=new BattleSimulation(new FightRoster(fighter,fighter));
        var state=new BattleState(0,[FighterState.Create(0,1000,-120,Facing.Right),
            FighterState.Create(1,1000,120,Facing.Left)],BattleState.CurrentStateVersion);
        var seen=new Dictionary<int,List<FixedPoint>>();
        void Step(InputBits bits)
        {
            state=sim.Step(state,new FrameInput(state.Frame,bits,0)).State;
            foreach(var entity in state.Projectiles)
            {
                if(!seen.ContainsKey(entity.ProjectileId))seen[entity.ProjectileId]=new();
                seen[entity.ProjectileId].Add(entity.PositionX);
            }
        }
        Step(InputBits.Down);Step(InputBits.Down|InputBits.Right);Step(InputBits.Right|InputBits.LightPunch);
        for(int i=0;i<25;i++)Step(0);
        var positions=Assert.Single(seen).Value;
        Assert.True(positions.Count>=2);
        Assert.Equal(FixedPoint.FromInt(3),positions[1]-positions[0]);
        Assert.Empty(state.Projectiles);
        Assert.Equal(1000,state.Fighter(1).Health);
    }
}
