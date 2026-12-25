using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// R19-E4 接触生命周期：同一攻击实例内的「接触组 → 接触纪元 → 清理」逐步核对。
/// 该用例锁定源 MoveHitReset 的逐帧纪元推进，避免后续改动悄悄改变重新发动时机。
/// </summary>
public sealed class R19E4ContactLifecycleTests
{
    private static readonly string Root =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));

    private static FighterDefinition Load(string source) => FighterDataLoader.LoadDocument(
        File.ReadAllText(Path.Combine(Root, "tests/fixtures/combat-import/generated", source, "fighter.json")),
        source).Definition;

    [Fact]
    public void ContactEpochAdvancesOnlyWhileTheResetControllerIsActive()
    {
        var fighter = Load("owned-c");
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0,
        [
            FighterState.Create(0, 1000, -30, Facing.Right),
            FighterState.Create(1, 1000, 30, Facing.Left),
        ], BattleState.CurrentStateVersion);
        var epochs = new List<int>();
        var damage = new List<int>();
        for (int tick = 0; tick < 30; tick++)
        {
            var press = tick == 0 ? InputBits.LightPunch : InputBits.None;
            state = sim.Step(state, new FrameInput(state.Frame, press, InputBits.None)).State;
            var source = state.Fighter(0).SourceAction;
            epochs.Add(source is { } s ? s.ContactEpoch : -1);
            damage.Add(state.Fighter(1).Health);
        }
        // 纪元只由 MoveHitReset 推进：首段命中前为 0，重置窗口内 +1、+2，之后保持。
        Assert.Equal(0, epochs[0]);
        Assert.Equal(0, epochs[2]);
        Assert.Equal(1, epochs[7]);
        Assert.Equal(2, epochs[8]);
        Assert.Equal(2, epochs[12]);
        // 两段各命中一次：11 + 13。
        Assert.Equal(1000 - 24, damage[^1]);
        Assert.Equal(2, damage.Zip(damage.Skip(1)).Count(x => x.First != x.Second));
    }

    [Fact]
    public void FinishedMoveClearsTheActivePayloadIdentity()
    {
        var fighter = Load("owned-c");
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0,
        [
            FighterState.Create(0, 1000, -30, Facing.Right),
            FighterState.Create(1, 1000, 30, Facing.Left),
        ], BattleState.CurrentStateVersion);
        for (int tick = 0; tick < 40; tick++)
            state = sim.Step(state, new FrameInput(state.Frame,
                tick == 0 ? InputBits.LightPunch : InputBits.None, InputBits.None)).State;
        // 动作结束后：招式清空、载荷身份复位，但接触记录保留在防御者身上（供下一次实例判别）。
        Assert.Null(state.Fighter(0).MoveId);
        Assert.NotNull(state.Fighter(0).SourceAction);
        Assert.Equal(-1, state.Fighter(0).SourceAction!.ActiveHitDef);
        Assert.Equal(3u, state.Fighter(1).LastHitContactGroups);
    }
}
