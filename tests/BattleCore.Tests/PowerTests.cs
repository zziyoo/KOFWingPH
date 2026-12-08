using System.IO;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class PowerTests
{
    private static string Profile(string relative) =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", relative));

    private static FighterDefinition Load()
    {
        string path = Profile(Path.Combine("data", "characters", "terry98-stage32-default", "default.fighter.json"));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    private static BattleState Run(FighterDefinition fighter, InputBits p1, InputBits p2 = InputBits.None,
        int p1Power = 0, int frames = 24, int distance = 20)
    {
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        FighterState second = FighterState.Create(1, 1000, distance, Facing.Left);
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, -distance, Facing.Right) with { Power = p1Power },
            second,
        }, BattleState.CreateDefault().StateVersion);
        for (int frame = 0; frame < frames; frame++)
            state = sim.Step(state, new FrameInput(frame, frame == 0 ? p1 : InputBits.None,
                frame == 0 ? p2 : p2)).State;
        return state;
    }

    [Fact]
    public void LightPunchHit_GrantsOriginalGetAndGivePower()
    {
        FighterDefinition fighter = Load();
        BattleState state = Run(fighter, InputBits.LightPunch);
        Assert.True(state.Fighter(1).Health < 1000);
        Assert.Equal(46, state.Fighter(0).Power);
        Assert.Equal(15, state.Fighter(1).Power);
    }

    [Fact]
    public void CloseTwoHitHeavyPunch_GrantsSixPowerPerHit()
    {
        FighterDefinition fighter = Load();
        BattleState state = Run(fighter, InputBits.HeavyPunch);
        Assert.Equal("TerryStandHeavyPunch215", state.Fighter(0).MoveId);
        Assert.True(state.Fighter(1).Health < 1000);
        Assert.Equal(186, state.Fighter(0).Power);
        Assert.Equal(30, state.Fighter(1).Power);
    }

    [Fact]
    public void CrouchHeavyPunch_GrantsSixPower()
    {
        FighterDefinition fighter = Load();
        BattleState state = Run(fighter, InputBits.Down | InputBits.HeavyPunch, frames: 20);
        Assert.Equal("TerryCrouchHeavyPunch410", state.Fighter(0).MoveId);
        Assert.Equal(93, state.Fighter(0).Power);
        Assert.Equal(15, state.Fighter(1).Power);
    }

    [Fact]
    public void GuardedLightPunch_GrantsOriginalGuardPower()
    {
        FighterDefinition fighter = Load();
        BattleState state = Run(fighter, InputBits.LightPunch, InputBits.Right);
        Assert.Equal(FighterLogicState.Blockstun, state.Fighter(1).LogicState);
        Assert.Equal(46, state.Fighter(0).Power);
        Assert.Equal(15, state.Fighter(1).Power);
    }

    [Fact]
    public void WhiffedPunch_GrantsNoPower()
    {
        FighterDefinition fighter = Load();
        BattleState state = Run(fighter, InputBits.LightPunch, frames: 20, distance: 200);
        Assert.Equal(1000, state.Fighter(1).Health);
        Assert.Equal(0, state.Fighter(0).Power);
        Assert.Equal(0, state.Fighter(1).Power);
    }

    [Fact]
    public void PowerClampsAtOriginalMaximum()
    {
        FighterDefinition fighter = Load();
        BattleState state = Run(fighter, InputBits.LightPunch, p1Power: 2999);
        Assert.Equal(FighterState.MaxPower, state.Fighter(0).Power);
    }

    [Fact]
    public void ImportedPowerValues_MatchOriginalExpressions()
    {
        FighterDefinition fighter = Load();
        Assert.Equal(46, fighter.FindMoveById("TerryStandLightPunch200")!.Attacks[0].GetPowerHit);
        Assert.Equal(93, fighter.FindMoveById("TerryStandHeavyPunch210")!.Attacks[0].GetPowerHit);
        Assert.Equal(62, fighter.FindMoveById("TerryBackKnuckle300")!.Attacks[0].GetPowerHit);
        Assert.Equal(109, fighter.FindMoveById("TerryRisingUpper310")!.Attacks[0].GetPowerHit);
        Assert.Equal(150, fighter.FindMoveById("TerryAirBlowback650")!.Attacks[0].GetPowerHit);
        Assert.Equal(15, fighter.FindMoveById("TerryAirBlowback650")!.Attacks[0].GivePowerHit);
        Assert.All(fighter.FindMoveById("TerryStandHeavyPunch215")!.Attacks,
            attack => Assert.Equal(93, attack.GetPowerHit));
        Assert.Equal(109, fighter.FindMoveById("TerryPowerWave1000")!.Projectiles[0].Hit.GetPowerHit);
        Assert.Equal(15, fighter.FindMoveById("TerryPowerWave1000")!.Projectiles[0].Hit.GivePowerHit);
    }

    [Fact]
    public void PowerIsDeterministicAcrossRuns()
    {
        FighterDefinition fighter = Load();
        BattleState first = Run(fighter, InputBits.HeavyPunch);
        BattleState second = Run(fighter, InputBits.HeavyPunch);
        Assert.Equal(first.Fighter(0).Power, second.Fighter(0).Power);
        Assert.Equal(first.Fighter(1).Power, second.Fighter(1).Power);
    }
}
