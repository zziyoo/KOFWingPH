using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class AdaptiveMetricsTests
{
    private static readonly Lazy<FightRoster> Terry = new(() => TrainingArena.Load(
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"))));

    private static (CombatMetrics Player, CombatMetrics Rival) Fight(Func<int, InputBits> own,
        Func<int, InputBits> other, int seat = 0, bool events = true)
    {
        var arena = new TrainingArena(Terry.Value, 2);
        var a = new CombatMetrics(arena.Roster, seat);
        var b = new CombatMetrics(arena.Roster, 1 - seat);
        while (!arena.Done)
        {
            var before = arena.State;
            var p = Vision.Mirror(own(before.Frame), seat);
            var q = Vision.Mirror(other(before.Frame), seat);
            if (seat == 0) arena.Step(p, q);
            else arena.Step(q, p);
            a.Add(before, p, arena.State, events ? arena.Events : null);
            b.Add(before, q, arena.State, events ? arena.Events : null);
        }
        return (a, b);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void HeldWaveCountsOnceAndConnects(int seat, bool events)
    {
        var (player, _) = Fight(f => f switch
        {
            0 => Down, 1 => Down | Right, >= 2 and <= 24 => Right | LightPunch, _ => None
        }, _ => None, seat, events);
        Assert.Equal(1, player.CommandAttempts);
        Assert.Equal(1, player.CommandStarts);
        Assert.Equal(1, player.AttemptsByCommand["236A"]);
        Assert.Equal(1, player.StartsByCommand["236A"]);
        Assert.Equal(1, player.Attacks);
        Assert.Equal(1, player.Hits);
        Assert.Equal(1, player.EffectiveAttacks);
        Assert.Equal(0, player.Whiffs);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void InputFollowsCurrentFacingAfterJumpingOverTheRival(int seat)
    {
        var (player, _) = Fight(f => f switch
        {
            < 22 => Right, < 36 => Up | Right, 80 => Down,
            81 => Down | Left, 82 => Left | LightPunch, _ => None
        }, f => f < 22 ? Left : None, seat);
        Assert.Equal(1, player.AttemptsByCommand["236A"]);
        Assert.Equal(1, player.StartsByCommand["236A"]);
        Assert.Equal(1, player.EffectiveAttacks);
    }

    [Fact]
    public void RepeatedMotionDuringLockoutIsAnAttemptAndChipIsNotAHit()
    {
        var (player, rival) = Fight(f => f switch
        {
            0 or 5 => Down, 1 or 6 => Down | Right, 2 or 3 or 7 or 8 => Right | LightPunch, _ => None
        }, _ => Right);
        Assert.Equal(2, player.CommandAttempts);
        Assert.Equal(1, player.CommandStarts);
        Assert.Equal(1, rival.Blocks);
        Assert.Equal(0, player.Hits);
        Assert.Equal(0, player.EffectiveAttacks);
        Assert.Equal(0, player.Whiffs);
    }

    [Fact]
    public void SingleMultiHitNormalAndTwoLinkedNormalsHaveDistinctMetrics()
    {
        var (heavy, _) = Fight(f => f < 22 ? Right : f == 22 ? HeavyPunch : None, f => f < 22 ? Left : None);
        Assert.Equal(2, heavy.Hits);
        Assert.Equal(1, heavy.EffectiveAttacks);
        Assert.Equal(1, heavy.Combos);
        Assert.Equal(2, heavy.MaxCombo);
        Assert.Equal(0, heavy.NormalCombos);
        Assert.Equal(0, heavy.CommandAttempts);
        var (chain, _) = Fight(f => f switch
        {
            < 22 => Right, 22 => LightPunch, 40 => LightKick, _ => None
        }, f => f < 22 ? Left : None);
        Assert.Equal(2, chain.Hits);
        Assert.Equal(2, chain.EffectiveAttacks);
        Assert.Equal(1, chain.Combos);
        Assert.Equal(1, chain.NormalCombos);
    }

    [Fact]
    public void OneRisingAttackAgainstOneJumpDoesNotFarmJuggleHits()
    {
        var (player, _) = Fight(f => f switch
        {
            0 => Right, 1 => Down, 2 => Down | Right | HeavyPunch, _ => None
        }, f => f < 7 ? Up | Left : None);
        Assert.Equal(1, player.CommandAttempts);
        Assert.Equal(1, player.CommandStarts);
        Assert.Equal(1, player.AntiAirOpportunities);
        Assert.Equal(1, player.AntiAirs);
        Assert.True(player.Hits > 1);
        Assert.Equal(1, player.EffectiveAttacks);
        Assert.Equal(0, player.NormalCombos);
    }

    [Fact]
    public void AirborneSpecialDoesNotCreateAnExtraJumpOpportunity()
    {
        var (_, rival) = Fight(f => f switch
        {
            0 => Right, 1 => Down, 2 => Down | Right | HeavyPunch, _ => None
        }, _ => None);
        Assert.Equal(0, rival.AntiAirOpportunities);
    }

    [Fact]
    public void JumpDrillCanResolveAStartWithoutAnAttackId()
    {
        // This matchup yielded MoveStarted(null) during a landing. A consumed input
        // with no remaining move must not be looked up as an attack definition.
        const uint seed = 298718;
        var arena = new TrainingArena(Terry.Value, 15);
        arena.Reset(seed);
        var teacher = new TemporalController(null, AiDifficulty.Normal, seed ^ 0xBAC5397Du);
        var jumper = new TemporalController(null, AiDifficulty.Normal, seed ^ 0xA511E9B3u, 2);
        var first = new CombatMetrics(arena.Roster, 0);
        var second = new CombatMetrics(arena.Roster, 1);
        while (!arena.Done)
        {
            var before = arena.State;
            var a = teacher.Tick(arena.Observe(0));
            var b = Vision.Mirror(jumper.Tick(arena.Observe(1)), 1);
            arena.Step(a, b);
            first.Add(before, a, arena.State, arena.Events);
            second.Add(before, b, arena.State, arena.Events);
        }
        Assert.True(first.AntiAirOpportunities > 0);
        Assert.InRange(first.AntiAirs, 0, first.AntiAirOpportunities);
        Assert.InRange(second.EffectiveAttacks + second.Whiffs, 0, second.Attacks);
    }

    [Fact]
    public void OutOfRangeJabDoesNotBuyEffectiveAttackOrMotionCredit()
    {
        var (jab, _) = Fight(f => f < 15 ? LightPunch : None, _ => None);
        Assert.Equal(1, jab.Whiffs);
        Assert.Equal(0, jab.EffectiveAttacks);
        Assert.Equal(0, jab.CommandAttempts);
        Assert.Equal(0, jab.CommandStarts);
        Assert.Equal(0, jab.AntiAirs);
    }
}
