using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>R9 实机反馈回归：普通攻击不得命中完全倒地的目标，合法空中追击保留。</summary>
public sealed class E5R9RecoveryTests
{
    public static TheoryData<string> Profiles => new()
    {
        Path.Combine("data", "characters", "terry98-mvp-d-default", "default.fighter.json"),
        Path.Combine("data", "characters", "terry98-mvp-d-mode2", "mode2.fighter.json"),
    };

    private static string Root => Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..");

    private static FighterDefinition Load(string relative)
    {
        string path = Path.GetFullPath(Path.Combine(Root, relative));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void AllFormalAttacksRejectLyingTargets(string relative)
    {
        FighterDefinition fighter = Load(relative);
        foreach (MoveDefinition move in fighter.Moves)
        {
            foreach (AttackDefinition attack in move.Attacks)
                Assert.True(attack.RejectsLyingTargets, $"{move.MoveId} attack misses the lying-target gate");
            foreach (ProjectileDefinition projectile in move.Projectiles)
            {
                Assert.True(projectile.Hit.RejectsLyingTargets, $"{move.MoveId} projectile misses the gate");
                if (projectile.Timeline is { } timeline)
                    foreach (ProjectileHitSpan span in timeline.HitSpans)
                        Assert.True(span.Hit.RejectsLyingTargets, $"{move.MoveId} projectile span misses the gate");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void StandingHeavyPunch_CannotHitFullyLyingTarget(string relative)
    {
        FighterDefinition fighter = Load(relative);
        AttackDefinition attack = fighter.FindMoveById("TerryStandHeavyPunch215")!.Attacks[0];

        Assert.False(HitDetection.CanHitTarget(attack, Target(FighterLogicState.Knockdown)));
        Assert.False(HitDetection.CanHitTarget(attack, Target(FighterLogicState.Wakeup)));
        Assert.True(HitDetection.CanHitTarget(attack, Target(FighterLogicState.AirHitstun)));
        Assert.True(HitDetection.CanHitTarget(attack, Target(FighterLogicState.Standing)));
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void CrouchingHeavyKick_CannotHitFullyLyingTarget(string relative)
    {
        FighterDefinition fighter = Load(relative);
        AttackDefinition attack = fighter.FindMoveById("TerryCrouchHeavyKick440")!.Attacks[0];
        Assert.False(HitDetection.CanHitTarget(attack, Target(FighterLogicState.Knockdown)));
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void StandingHeavyPunch_WhiffsOnFullyLyingOpponent(string relative)
    {
        FighterDefinition fighter = Load(relative);
        var sim = new NewKOF.BattleCore.Simulation.BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0, new[]
        {
            FighterState.Create(0, 1000, -35, Facing.Right),
            FighterState.Create(1, 1000, 35, Facing.Left) with
            {
                LogicState = FighterLogicState.Knockdown,
                StunRemainingFrames = 200,
                Health = 1000,
            },
        }, BattleState.CurrentStateVersion);

        var events = new List<BattleEvent>();
        bool sawMove = false;
        for (int frame = 0; frame <= 40; frame++)
        {
            InputBits bits = frame <= 3 ? InputBits.HeavyPunch : InputBits.None;
            var result = sim.Step(state, new FrameInput(frame, bits, InputBits.None));
            state = result.State;
            events.AddRange(result.Events);
            sawMove |= state.Fighter(0).MoveId == "TerryStandHeavyPunch210";
        }

        Assert.True(sawMove, "5C did not start");
        Assert.DoesNotContain(events, e => e.Type is NewKOF.BattleCore.Simulation.BattleEventType.Hit
            or NewKOF.BattleCore.Simulation.BattleEventType.Blocked);
        Assert.Equal(1000, state.Fighter(1).Health);
        Assert.Equal(0, state.Fighter(1).Combo.Count);
        Assert.Equal(0, state.Fighter(1).HitstopRemainingFrames);
    }

    private static FighterState Target(FighterLogicState state) =>
        FighterState.Create(1, 1000, 0, Facing.Left) with
        {
            LogicState = state,
            PositionY = state == FighterLogicState.AirHitstun ? FixedPoint.FromInt(40) : FixedPoint.Zero,
        };
}
