using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class FollowMetricsTests
{
    private static readonly Lazy<FightRoster> Terry = new(() => TrainingArena.Load(
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"))));

    private static CombatMetrics Fight(Func<int, InputBits> player, Func<int, InputBits> rival,
        int seat = 0, int halfDistance = 70)
    {
        var arena = new TrainingArena(Terry.Value, 2, ArenaStage.Galaxy with { StartHalfDistance = halfDistance });
        var metrics = new CombatMetrics(arena.Roster, seat, traceProbes: true);
        while (!arena.Done)
        {
            var before = arena.State;
            var a = Vision.Mirror(player(before.Frame), seat);
            var b = Vision.Mirror(rival(before.Frame), seat);
            if (seat == 0) arena.Step(a, b);
            else arena.Step(b, a);
            metrics.Add(before, a, arena.State, arena.Events);
        }
        var air = new[] { metrics.AirEarly, metrics.AirOnTime, metrics.AirLate, metrics.AirNoPress };
        Assert.Equal(metrics.AntiAirOpportunities, air.Sum(b => b.Opportunities));
        Assert.Equal(metrics.AntiAirs, air.Sum(b => b.Hits));
        Assert.Equal(metrics.Probes.Count, metrics.AfterHit.Opportunities
            + metrics.AfterBlock.Opportunities + metrics.AfterWhiff.Opportunities);
        return metrics;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FollowRequiresANewAttackAndCountsOnlyItsFirstHit(int seat)
    {
        var heavy = Fight(f => f < 22 ? Right : f == 22 ? HeavyPunch : None,
            f => f < 22 ? Left : None, seat);
        Assert.Equal(2, heavy.Hits);
        Assert.Equal(CombatMetrics.ProbeResult.Hit, Assert.Single(heavy.Probes).Result);
        Assert.Equal(0, heavy.AfterHit.Starts);
        Assert.Equal(0, heavy.AfterHit.Hits);

        var chain = Fight(f => f switch
        {
            < 22 => Right, 22 => LightPunch, 40 => LightKick, _ => None
        }, f => f < 22 ? Left : None, seat);
        Assert.Equal(2, chain.AfterHit.Opportunities);
        Assert.Equal(1, chain.AfterHit.Starts);
        Assert.Equal(1, chain.AfterHit.Hits);
        Assert.InRange(chain.Probes[0].Frame, 22, 39);
    }

    [Fact]
    public void AZeroDamageBlockIsNotAMissAndIdleGapsEndFollowCredit()
    {
        var blocked = Fight(f => f == 12 ? Down | LightPunch : None, _ => Right | Down, halfDistance: 18);
        Assert.Equal(0, blocked.HitDamage + blocked.ChipDamage);
        Assert.Equal(CombatMetrics.ProbeResult.Block, Assert.Single(blocked.Probes).Result);
        Assert.Equal(1, blocked.AfterBlock.Opportunities);
        Assert.Equal(0, blocked.AfterWhiff.Opportunities);
        var misses = Fight(f => f is 0 or 30 or 105 ? LightPunch : None, _ => None);
        Assert.Equal(3, misses.AfterWhiff.Opportunities);
        Assert.Equal(1, misses.AfterWhiff.Starts);
        Assert.Equal(0, misses.AfterWhiff.Hits);
    }

    [Theory]
    [InlineData(8, 0)]
    [InlineData(25, 1)]
    [InlineData(33, 2)]
    [InlineData(-1, 3)]
    public void OneTimingBinPerJumpEvenWithRepeatedEdges(int pressFrame, int expectedBin)
    {
        var m = Fight(f => pressFrame >= 0 && (f == pressFrame || f == pressFrame + 9) ? LightPunch : None,
            f => f < 12 ? Up : None);
        var bins = new[] { m.AirEarly, m.AirOnTime, m.AirLate, m.AirNoPress };
        Assert.Equal(1, m.AntiAirOpportunities);
        Assert.Equal(1, bins[expectedBin].Opportunities);
    }

    [Fact]
    public void AlreadyLaunchedAntiAirGetsNoFictitiousReactionEdge()
    {
        var m = Fight(f => f switch
        {
            0 => Right, 1 => Down, 2 => Down | Right | HeavyPunch, _ => None
        }, f => f < 7 ? Up | Left : None);
        Assert.Equal(1, m.AirNoPress.Opportunities);
        Assert.Equal(1, m.AirNoPress.Hits);
        Assert.Empty(m.Probes);
    }
}
