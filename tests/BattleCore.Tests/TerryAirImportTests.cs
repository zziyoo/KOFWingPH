using System.IO;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class TerryAirImportTests
{
    private static string Root => Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..");

    public static TheoryData<string> Profiles => new()
    {
        Path.Combine("data", "characters", "terry98-stage32-default", "default.fighter.json"),
        Path.Combine("data", "characters", "terry98-stage33-mode2", "mode2.fighter.json"),
    };

    [Theory]
    [MemberData(nameof(Profiles))]
    public void ImportedProfile_LoadsAirAttacksAndDodges(string relative)
    {
        string path = Path.GetFullPath(Path.Combine(Root, relative));
        if (!File.Exists(path))
            return;
        FighterDefinition fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
        Assert.Equal(MoveAllowedStates.Airborne,
            fighter.FindMoveById("TerryAirLightPunch600")!.AllowedFrom);
        Assert.Equal(4, fighter.FindMoveById("TerryAirLightPunch600")!.StartupFrames);
        Assert.Equal(7, fighter.FindMoveById("TerryAirLightPunch600")!.ActiveFrames);
        Assert.Equal(16, fighter.FindMoveById("TerryAirBlowback650")!.StartupFrames);
        Assert.True(fighter.FindMoveById("TerryAirBlowback650")!.Attacks[0].KnockdownFrames > 0);
        // D1 original contract: normal dodge only disables PlayerPush; it is not strike-invincible.
        Assert.Equal(0, fighter.FindMoveById("TerryDodgeForward700")!.InvulnerableFrames);
        Assert.Equal(0, fighter.FindMoveById("TerryDodgeBack710")!.InvulnerableFrames);
        Assert.Equal(17, fighter.FindMoveById("TerryDodgeForward700")!.PositionSteps.Count);
        // Original AIR 630 keeps Clsn1 for ~14 ticks (seven 2-tick elements).
        Assert.Equal(14, fighter.FindMoveById("TerryAirHeavyPunch630")!.ActiveFrames);
        Assert.Equal(13, fighter.FindMoveById("TerryAirHeavyPunch630")!.Attacks[0].LastActiveFrame);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void GroundCd_AcceptSplitPressAndOutranksSingleKick(string relative)
    {
        string path = Path.GetFullPath(Path.Combine(Root, relative));
        if (!File.Exists(path))
            return;
        FighterDefinition fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 40, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);

        state = sim.Step(state, new FrameInput(0,
            InputBits.HeavyPunch | InputBits.HeavyKick, InputBits.None)).State;
        Assert.Equal("TerryGroundBlowback250", state.Fighter(0).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void Dodge_BackAndForward_UseOriginalStateMoves(string relative)
    {
        string path = Path.GetFullPath(Path.Combine(Root, relative));
        if (!File.Exists(path))
            return;
        FighterDefinition fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 40, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);

        // 原版 x+a 组合：同一帧按下（快捷键也必须在输入层生成等价组合位）。
        state = sim.Step(state, new FrameInput(0,
            InputBits.Left | InputBits.LightPunch | InputBits.LightKick, InputBits.None)).State;
        Assert.Equal("TerryDodgeBack710", state.Fighter(0).MoveId);

        var forward = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 40, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
        forward = sim.Step(forward, new FrameInput(0,
            InputBits.LightPunch | InputBits.LightKick, InputBits.None)).State;
        Assert.Contains(forward.Fighter(0).MoveId, new[] { "TerryDodgeForward700", "TerryDodgeForward700N" });
        FixedPoint startX = forward.Fighter(0).PositionX;
        for (int frame = 1; frame <= 12; frame++)
            forward = sim.Step(forward, new FrameInput(frame, InputBits.None, InputBits.None)).State;
        Assert.True(forward.Fighter(0).PositionX > startX);

        // Neutral held for a long time must still allow the AB chord (gameplay path).
        var idleState = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 40, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
        for (int frame = 0; frame < 60; frame++)
            idleState = sim.Step(idleState, new FrameInput(frame, InputBits.None, InputBits.None)).State;
        idleState = sim.Step(idleState, new FrameInput(60,
            InputBits.LightPunch | InputBits.LightKick, InputBits.None)).State;
        Assert.Contains(idleState.Fighter(0).MoveId,
            new[] { "TerryDodgeForward700", "TerryDodgeForward700N" });

        var back = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 40, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
        back = sim.Step(back, new FrameInput(0,
            InputBits.Left | InputBits.LightPunch | InputBits.LightKick, InputBits.None)).State;
        Assert.Equal("TerryDodgeBack710", back.Fighter(0).MoveId);
        FixedPoint backStart = back.Fighter(0).PositionX;
        for (int frame = 1; frame <= 12; frame++)
            back = sim.Step(back, new FrameInput(frame, InputBits.Left, InputBits.None)).State;
        Assert.True(back.Fighter(0).PositionX < backStart);

        // Holding back for a long time must still classify as back evade.
        var heldBack = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 40, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
        for (int frame = 0; frame < 60; frame++)
            heldBack = sim.Step(heldBack, new FrameInput(frame, InputBits.Left, InputBits.None)).State;
        heldBack = sim.Step(heldBack, new FrameInput(60,
            InputBits.Left | InputBits.LightPunch | InputBits.LightKick, InputBits.None)).State;
        Assert.Equal("TerryDodgeBack710", heldBack.Fighter(0).MoveId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void ImportedProfile_JumpsAndAirAttacksWithWorldDirection(string relative)
    {
        string path = Path.GetFullPath(Path.Combine(Root, relative));
        if (!File.Exists(path))
            return;
        FighterDefinition fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, 120, Facing.Left),
            FighterState.Create(1, 1000, -120, Facing.Right),
        }, BattleState.CreateDefault().StateVersion);

        // P1 faces left and jumps toward screen left (away from P2).
        for (int frame = 0; frame < 6; frame++)
        {
            InputBits bits = frame == 0 ? InputBits.Up | InputBits.Left : InputBits.Left;
            state = sim.Step(state, new FrameInput(frame, bits, InputBits.None)).State;
        }
        Assert.Equal(FighterLogicState.Airborne, state.Fighter(0).LogicState);
        Assert.True(state.Fighter(0).VelocityX < FixedPoint.Zero);

        state = sim.Step(state, new FrameInput(state.Frame, InputBits.LightPunch, InputBits.None)).State;
        Assert.Equal(FighterLogicState.AirAttack, state.Fighter(0).LogicState);
        Assert.Equal("TerryAirLightPunch600", state.Fighter(0).MoveId);
    }
}
