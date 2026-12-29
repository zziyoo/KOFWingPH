using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// R19-E4：统一的攻击接触实例。
///
/// <para>接触实例身份 = 攻击实例（发动帧）+ 接触组 + 接触纪元。接触组区分同一招式的
/// 不同攻击载荷；接触纪元由源 <c>MoveHitReset</c> 推进，代表一次明确的重新发动。</para>
///
/// <para>来源数据为本仓库原创测试数据 <c>owned-c</c>：两个 HitDef 载荷之间夹一个
/// <c>MoveHitReset</c>，用于验证「同一判定不重复伤害 / 新攻击段可再次命中 /
/// 停顿不产生额外伤害 / 防御后连续结算 / 取消结束后清理 / 两席独立 / 快照一致」。</para>
/// </summary>
public sealed class R19E4ContactInstanceTests
{
    private static readonly string Root =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));

    private static FighterDefinition Load(string source) => FighterDataLoader.LoadDocument(
        File.ReadAllText(Path.Combine(Root, "tests/fixtures/combat-import/generated", source, "fighter.json")),
        source).Definition;

    /// <summary>运行一整段战斗并返回逐帧体力、硬直与命中停顿采样。</summary>
    private static (List<int> Health, List<int> Stun, int HitstopFrames, BattleState State)
        Run(FighterDefinition fighter, int attackerSeat, int distance, bool guard, int ticks,
            int pressTick = 0, BattleState? seed = null)
    {
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        int sign = attackerSeat == 0 ? 1 : -1;
        var state = seed ?? new BattleState(0,
        [
            FighterState.Create(0, 1000, attackerSeat == 0 ? -distance : distance, attackerSeat == 0 ? Facing.Right : Facing.Left),
            FighterState.Create(1, 1000, attackerSeat == 0 ? distance : -distance, attackerSeat == 0 ? Facing.Left : Facing.Right),
        ], BattleState.CurrentStateVersion);
        var health = new List<int>();
        var stun = new List<int>();
        int hitstop = 0;
        for (int tick = 0; tick < ticks; tick++)
        {
            var press = tick == pressTick ? InputBits.LightPunch : InputBits.None;
            var block = guard
                ? (state.Fighter(1 - attackerSeat).Facing == Facing.Left ? InputBits.Right : InputBits.Left)
                : InputBits.None;
            state = sim.Step(state, new FrameInput(state.Frame,
                attackerSeat == 0 ? press : block, attackerSeat == 1 ? press : block)).State;
            health.Add(state.Fighter(1 - attackerSeat).Health);
            stun.Add(state.Fighter(1 - attackerSeat).StunRemainingFrames);
            hitstop += state.Fighter(attackerSeat).HitstopRemainingFrames;
        }
        return (health, stun, hitstop, state);
    }

    private static int DamageSteps(List<int> health) =>
        health.Zip(health.Skip(1)).Count(x => x.First != x.Second);

    [Fact]
    public void NewAttackSegmentHitsAgainWhileOnePersistentJudgementDoesNotRepeat()
    {
        var fighter = Load("owned-c");
        var move = Assert.Single(fighter.Moves);
        // 两个载荷各有三个生效判定框：接触组去重后只应各命中一次。
        Assert.Equal(2, move.Attacks.Select(a => a.ContactGroup).Distinct().Count());
        Assert.Equal(3, move.Attacks.Count(a => a.ContactGroup == 1));
        Assert.Equal(3, move.Attacks.Count(a => a.ContactGroup == 2));

        var (health, stun, hitstop, state) = Run(fighter, 0, 30, guard: false, ticks: 90);
        // 11 + 13 = 24；两段各命中一次，不因判定框持续存在而重复伤害。
        Assert.Equal(1000 - 24, state.Fighter(1).Health);
        Assert.Equal(2, DamageSteps(health));
        Assert.Equal(move.Attacks[0].HitstunFrames, stun.Max());
        // 命中停顿确实发生，且停顿帧没有产生额外伤害。
        Assert.True(hitstop > 0);
        Assert.Equal(2, DamageSteps(health));
    }

    [Fact]
    public void GuardedConsecutiveSegmentsSettleAsTwoSeparateContacts()
    {
        var fighter = Load("owned-c");
        var move = Assert.Single(fighter.Moves);
        var (health, stun, _, state) = Run(fighter, 0, 30, guard: true, ticks: 90);
        // 每次防御只结算一次削血（各 1 点），共两次接触。
        Assert.Equal(1000 - 2, state.Fighter(1).Health);
        Assert.Equal(2, DamageSteps(health));
        Assert.Equal(move.Attacks[0].BlockstunFrames, stun.Max());
    }

    [Fact]
    public void SinglePayloadAttackStillDealsExactlyOneHit()
    {
        // 回归：已通过的普通攻击（owned-a，单载荷三个判定框）不得因接触机制调整而重复伤害。
        var fighter = Load("owned-a");
        var (health, _, _, state) = Run(fighter, 0, 30, guard: false, ticks: 90);
        Assert.Equal(1000 - 29, state.Fighter(1).Health);
        Assert.Equal(1, DamageSteps(health));
    }

    /// <summary>把双方位置复位，但保留接触记录：用于验证「新的攻击实例不受旧实例记录抑制」。</summary>
    private static BattleState ResetPositions(BattleState state) => new(state.Frame,
    [
        state.Fighter(0) with { PositionX = FixedPoint.FromInt(-30) },
        state.Fighter(1) with { PositionX = FixedPoint.FromInt(30) },
    ], state.StateVersion, state.Round);

    [Fact]
    public void ContactInstanceIsClearedWhenTheMoveEndsSoTheNextInstanceHitsAgain()
    {
        var fighter = Load("owned-c");
        var (health, _, _, first) = Run(fighter, 0, 30, guard: false, ticks: 90);
        Assert.Equal(2, DamageSteps(health));
        Assert.Null(first.Fighter(0).MoveId);
        Assert.Equal(-1, first.Fighter(0).SourceAction!.ActiveHitDef);
        // 保留上一实例的接触记录（组掩码与纪元），只把双方位置复位：
        // 新的攻击实例必须能重新结算两段，而不是被旧实例的接触记录吞掉。
        var seed = ResetPositions(first);
        Assert.NotEqual(0u, seed.Fighter(1).LastHitContactGroups);
        var (health2, _, _, second) = Run(fighter, 0, 30, guard: false, ticks: 90, seed: seed);
        Assert.Equal(1000 - 48, second.Fighter(1).Health);
        Assert.Equal(2, DamageSteps(health2));
    }

    [Fact]
    public void BothSeatsKeepIndependentContactInstances()
    {
        var fighter = Load("owned-c");
        var (first, _, _, afterFirst) = Run(fighter, 0, 30, guard: false, ticks: 90);
        Assert.Equal(2, DamageSteps(first));
        // 换边再打一次：第二席的接触实例与第一席互不影响。
        var seed = ResetPositions(afterFirst);
        var (second, _, _, afterSecond) = Run(fighter, 1, 30, guard: false, ticks: 90, seed: seed);
        Assert.Equal(1000 - 24, afterSecond.Fighter(0).Health);
        Assert.Equal(2, DamageSteps(second));
        Assert.Equal(1000 - 24, afterSecond.Fighter(1).Health);
    }

    [Fact]
    public void ReplayAndSnapshotAreDeterministicAcrossIdenticalRuns()
    {
        var fighter = Load("owned-c");
        var (healthA, _, _, stateA) = Run(fighter, 0, 30, guard: false, ticks: 90);
        var (healthB, _, _, stateB) = Run(fighter, 0, 30, guard: false, ticks: 90);
        Assert.Equal(healthA, healthB);
        Assert.Equal(stateA.Fighter(0), stateB.Fighter(0));
        Assert.Equal(stateA.Fighter(1), stateB.Fighter(1));
        Assert.Equal(stateA.StateVersion, stateB.StateVersion);
        // 快照携带接触纪元：防御者记录攻击实例最后一次命中时的纪元，攻击者保留自己的纪元。
        Assert.Equal(stateA.Fighter(1).LastHitContactEpoch, stateB.Fighter(1).LastHitContactEpoch);
        Assert.Equal(stateA.Fighter(1).LastHitContactEpoch, stateA.Fighter(0).SourceAction!.ContactEpoch);
        Assert.True(stateA.Fighter(1).LastHitContactEpoch > 0);
        Assert.Equal(stateA.Fighter(0).SourceAction, stateB.Fighter(0).SourceAction);
    }

    [Fact]
    public void WhiffKeepsBothPayloadsUnsettled()
    {
        var fighter = Load("owned-c");
        var (health, _, _, state) = Run(fighter, 0, 240, guard: false, ticks: 90);
        Assert.Equal(1000, state.Fighter(1).Health);
        Assert.Equal(0, DamageSteps(health));
    }
}
