using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class MainCancelInputRegressionTests
{
    static FighterDefinition Load(string mode) {
        string path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../data/characters",$"terry98-mvp-d-{mode}",$"{mode}.fighter.json"));
        return FighterDataLoader.Load(File.ReadAllText(path),path);
    }
    static (BattleSimulation,BattleState) Duel(FighterDefinition f) =>
        (new BattleSimulation(new FightRoster(f,f,usePlayerRecoveryRules:true)),
            new BattleState(0,[FighterState.Create(0,1000,-240,Facing.Right),FighterState.Create(1,1000,240,Facing.Left)],BattleState.CurrentStateVersion));
    static BattleState Step(BattleSimulation sim,BattleState s,int seat,InputBits bits)=>
        sim.Step(s,new FrameInput(s.Frame,seat==0?bits:0,seat==1?bits:0)).State;
    public static IEnumerable<object[]> Cases() => from mode in new[]{"default","mode1","mode2"} from seat in new[]{0,1} select new object[]{mode,seat};

    [Theory]
    [MemberData(nameof(Cases))]
    public void SixAThenQuarterCircleChoosesWaveNotStaleForwardDragonPunch(string mode,int seat){
        var f=Load(mode);var (sim,s)=Duel(f);var forward=seat==0?InputBits.Right:InputBits.Left;
        foreach(var bits in new[]{forward,forward|InputBits.LightPunch,forward})s=Step(sim,s,seat,bits);
        Assert.Equal("TerryBackKnuckle300",s.Fighter(seat).MoveId);
        // Only 236 is physically entered after the normal. The old held 6
        // must not turn it into a new DP motion.
        foreach(var bits in new[]{InputBits.Down,InputBits.Down|forward,forward|InputBits.LightPunch})s=Step(sim,s,seat,bits);
        for(int i=0;i<8 && s.Fighter(seat).MoveId=="TerryBackKnuckle300";i++)s=Step(sim,s,seat,0);
        Assert.Equal(mode=="default"?"TerryPowerWave1000":"TerryPowerWave1050",s.Fighter(seat).MoveId);
    }

    public static IEnumerable<object[]> DpCases()=>Cases().Where(c=>(string)c[0]!="mode2");
    [Theory]
    [MemberData(nameof(DpCases))]
    public void FreshDragonPunchAfterSixANeutralReleaseStillCancels(string mode,int seat){
        var f=Load(mode);var (sim,s)=Duel(f);var forward=seat==0?InputBits.Right:InputBits.Left;
        foreach(var bits in new[]{forward,forward|InputBits.LightPunch,forward})s=Step(sim,s,seat,bits);
        Assert.Equal("TerryBackKnuckle300",s.Fighter(seat).MoveId);
        foreach(var bits in new[]{InputBits.None,forward,InputBits.Down,InputBits.Down|forward|InputBits.LightPunch})s=Step(sim,s,seat,bits);
        for(int i=0;i<8 && s.Fighter(seat).MoveId=="TerryBackKnuckle300";i++)s=Step(sim,s,seat,0);
        Assert.Equal(mode=="default"?"TerryRisingTackle1200":"TerryDoubleKong1700",s.Fighter(seat).MoveId);
    }

    public static IEnumerable<object[]> KickCases()=> from mode in new[]{"default","mode1","mode2"} from seat in new[]{0,1} from strong in new[]{false,true} select new object[]{mode,seat,strong};
    [Theory]
    [MemberData(nameof(KickCases))]
    public void Wing426AcceptsShortNeutralGapsAndLateKick(string mode,int seat,bool strong){
        var f=Load(mode);var (sim,s)=Duel(f);var forward=seat==0?InputBits.Right:InputBits.Left;var back=seat==0?InputBits.Left:InputBits.Right;
        var kick=strong?InputBits.HeavyKick:InputBits.LightKick;
        foreach(var bits in new[]{back,back,InputBits.None,InputBits.None,InputBits.None,InputBits.Down,InputBits.Down,
            InputBits.None,InputBits.None,InputBits.None,forward,forward,forward,forward,forward|kick})s=Step(sim,s,seat,bits);
        var expected=mode switch{"default"=>strong?"TerryPowerCharge1510":"TerryPowerCharge1500",
            "mode1"=>strong?"TerryFireKick1610":"TerryFireKick1600",_=>strong?"TerryMowCharge1560":"TerryMowCharge1550"};
        Assert.Equal(expected,s.Fighter(seat).MoveId);
    }

    [Theory]
    [InlineData(5,0)]
    [InlineData(0,6)]
    public void Wing426StillRejectsOutsideItsGapAndButtonWindows(int neutralGap,int late){
        var f=Load("default");var (sim,s)=Duel(f);
        var inputs=new List<InputBits>{InputBits.Left};
        inputs.AddRange(Enumerable.Repeat(InputBits.None,neutralGap));
        inputs.Add(InputBits.Down);inputs.Add(InputBits.Right);
        inputs.AddRange(Enumerable.Repeat(InputBits.Right,Math.Max(0,late-1)));
        inputs.Add(InputBits.Right|InputBits.LightKick);
        foreach(var bits in inputs)s=Step(sim,s,0,bits);
        for(int i=0;i<6;i++)s=Step(sim,s,0,0);
        Assert.NotEqual("TerryPowerCharge1500",s.Fighter(0).MoveId);
    }
}
