using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// R19-E4：接触实例的逐帧生命周期快照（用于回归比对，不做断言输出）。
/// 本用例固定「接触组生效帧 / 纪元推进帧 / 停顿帧不重复结算」的观测序列。
/// </summary>
public sealed class R19E4TraceTests
{
    private static readonly string Root =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));

    private static FighterDefinition Load(string source) => FighterDataLoader.LoadDocument(
        File.ReadAllText(Path.Combine(Root, "tests/fixtures/combat-import/generated", source, "fighter.json")),
        source).Definition;

    [Fact]
    public void Trace()
    {
        var fighter = Load("owned-c");
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0,
        [
            FighterState.Create(0, 1000, -30, Facing.Right),
            FighterState.Create(1, 1000, 30, Facing.Left),
        ], BattleState.CurrentStateVersion);
        var lines = new List<string>();
        for (int tick = 0; tick < 40; tick++)
        {
            var press = tick == 0 ? InputBits.LightPunch : InputBits.None;
            state = sim.Step(state, new FrameInput(state.Frame, press, InputBits.None)).State;
            var a = state.Fighter(0);var d = state.Fighter(1);
            lines.Add($"f{tick} move={a.MoveId} elapsed={a.MoveElapsedFrames} phase={a.PhaseRemainingFrames} " +
                $"act={(a.SourceAction is { } s ? s.ActiveHitDef : -99)} epoch={(a.SourceAction is { } s2 ? s2.ContactEpoch : -1)} " +
                $"dmg={d.Health} stop={a.HitstopRemainingFrames} lastStart={d.LastHitAttackStartFrame} " +
                $"mask={d.LastHitContactGroups} dep={d.LastHitContactEpoch}");
        }
        File.WriteAllLines(Path.Combine(Path.GetTempPath(), "r19e4-trace.txt"), lines);
        // 观测序列必须稳定：首段命中一次、第二段命中一次、停顿帧不追加伤害。
        Assert.Equal(976, state.Fighter(1).Health);
    }
}
