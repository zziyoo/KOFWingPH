using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class MainRapidInputFollowupTests
{
    static FighterDefinition Load(string mode){
        string path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../data/characters",$"terry98-mvp-d-{mode}",$"{mode}.fighter.json"));
        return FighterDataLoader.Load(File.ReadAllText(path),path);
    }
    static FighterState Run(string mode,int seat,IEnumerable<InputBits> frames){
        var f=Load(mode);var sim=new BattleSimulation(new FightRoster(f,f,usePlayerRecoveryRules:true));
        var state=new BattleState(0,[FighterState.Create(0,1000,-240,Facing.Right),FighterState.Create(1,1000,240,Facing.Left)],BattleState.CurrentStateVersion);
        foreach(var bits in frames)state=sim.Step(state,new FrameInput(state.Frame,seat==0?bits:0,seat==1?bits:0)).State;
        return state.Fighter(seat);
    }
    static string Target(string mode,bool strong)=>mode switch{
        "default"=>strong?"TerryPowerCharge1510":"TerryPowerCharge1500",
        "mode1"=>strong?"TerryFireKick1610":"TerryFireKick1600",
        _=>strong?"TerryMowCharge1560":"TerryMowCharge1550"};
    public static IEnumerable<object[]> KickCases()=>
        from mode in new[]{"default","mode1","mode2"} from seat in new[]{0,1} from strong in new[]{false,true}
        from early in new[]{false,true} select new object[]{mode,seat,strong,early};
    [Theory]
    [MemberData(nameof(KickCases))]
    public void Physical426WithNoIsolatedDownDirectionStillStartsSpecial(string mode,int seat,bool strong,bool early){
        var forward=seat==0?InputBits.Right:InputBits.Left;var back=seat==0?InputBits.Left:InputBits.Right;
        var kick=strong?InputBits.HeavyKick:InputBits.LightKick;
        // Independently observable 4 -> 2 -> 6 key down edges. Left/right
        // overlap and the Down key never appears as a clean resolved cardinal.
        var result=Run(mode,seat,new InputBits[]{back,back|InputBits.Down|(early?kick:0),
            back|InputBits.Down|forward|kick,InputBits.Down|forward|kick,forward|kick,0,0});
        Assert.Equal(Target(mode,strong),result.MoveId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Incomplete426WithEarlyKickFallsBackToNormalWithinTwoTicks(bool strong){
        var kick=strong?InputBits.HeavyKick:InputBits.LightKick;
        var result=Run("default",0,new InputBits[]{InputBits.Left,InputBits.Left|InputBits.Down,
            InputBits.Down|kick,InputBits.Down,InputBits.Down,InputBits.Down});
        Assert.Equal(strong?"TerryCrouchHeavyKick440":"TerryCrouchLightKick430",result.MoveId);
    }

    [Theory]
    [InlineData(0,false)]
    [InlineData(1,false)]
    [InlineData(0,true)]
    [InlineData(1,true)]
    public void PhysicalEdgeFallbackDoesNotAcceptMissingDownOrAmbiguousBothKicks(int seat,bool both){
        var forward=seat==0?InputBits.Right:InputBits.Left;var back=seat==0?InputBits.Left:InputBits.Right;
        var bits=both?InputBits.LightKick|InputBits.HeavyKick:InputBits.HeavyKick;
        var result=Run("default",seat,both?new InputBits[]{back,back|InputBits.Down,back|InputBits.Down|forward|bits,forward,0}:
            new InputBits[]{back,back|forward|bits,forward,0});
        Assert.NotEqual(Target("default",true),result.MoveId);
        Assert.NotEqual(Target("default",false),result.MoveId);
    }

    public static IEnumerable<object[]> JumpCases()=>
        from mode in new[]{"default","mode1","mode2"} from seat in new[]{0,1} from back in new[]{false,true} select new object[]{mode,seat,back};
    [Theory]
    [MemberData(nameof(JumpCases))]
    public void HyperJumpReleaseOnLiftoffKeepsMostRecentHorizontal(string mode,int seat,bool back){
        var h=(seat==0)^back?InputBits.Right:InputBits.Left;
        // Current frame 7 releases horizontal; frame 6 still held it.
        var result=Run(mode,seat,new InputBits[]{InputBits.Down,h,h|InputBits.Up,h|InputBits.Up,h|InputBits.Up,h|InputBits.Up,h|InputBits.Up,InputBits.Up});
        Assert.Equal(FighterLogicState.Airborne,result.LogicState);
        Assert.Equal(JumpKind.SuperJump,result.JumpKind);
        Assert.True(h==InputBits.Right?result.VelocityX.RawValue>0:result.VelocityX.RawValue<0,
            $"direction={h}, vx={result.VelocityX}");
    }

    [Theory]
    [MemberData(nameof(JumpCases))]
    public void HyperJumpIgnoresEarlierOppositeTapBeforeNewDownPrefix(string mode,int seat,bool back){
        var h=(seat==0)^back?InputBits.Right:InputBits.Left;var other=h==InputBits.Right?InputBits.Left:InputBits.Right;
        var result=Run(mode,seat,new InputBits[]{other,InputBits.Down,h,InputBits.Up,InputBits.Up,InputBits.Up,InputBits.Up,InputBits.Up,InputBits.Up});
        Assert.Equal(JumpKind.SuperJump,result.JumpKind);
        Assert.True(h==InputBits.Right?result.VelocityX.RawValue>0:result.VelocityX.RawValue<0);
    }

    [Theory]
    [MemberData(nameof(JumpCases))]
    public void HyperJumpRetainsSimultaneousDownHorizontalDiagonal(string mode,int seat,bool back){
        var h=(seat==0)^back?InputBits.Right:InputBits.Left;
        var result=Run(mode,seat,new InputBits[]{InputBits.Down|h,InputBits.Up,InputBits.Up,InputBits.Up,InputBits.Up,InputBits.Up,InputBits.Up});
        Assert.Equal(JumpKind.SuperJump,result.JumpKind);
        Assert.True(h==InputBits.Right?result.VelocityX.RawValue>0:result.VelocityX.RawValue<0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ExplicitSocdOnLiftoffRemainsVertical(int seat){
        var h=seat==0?InputBits.Right:InputBits.Left;
        var result=Run("default",seat,new InputBits[]{InputBits.Down,h,InputBits.Up,InputBits.Up,InputBits.Up,InputBits.Up,InputBits.Up,InputBits.Up|InputBits.Left|InputBits.Right});
        Assert.Equal(JumpKind.SuperJump,result.JumpKind);
        Assert.Equal(0,result.VelocityX.RawValue);
    }
}
