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
        Func<int, InputBits> other, int seat = 0, bool events = true, int halfDistance = 70)
    {
        var arena = new TrainingArena(Terry.Value, 2, ArenaStage.Galaxy with { StartHalfDistance = halfDistance });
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
        CheckRound(a, 1 - seat);
        CheckRound(b, seat);
        return (a, b);

        void CheckRound(CombatMetrics metrics, int target)
        {
            var fighter = arena.State.Fighter(target);
            Assert.Equal(fighter.MaxHealth - fighter.Health, metrics.HitDamage + metrics.ChipDamage);
            Assert.InRange(metrics.DamagingAttacks, 0, metrics.Connected);
            Assert.InRange(metrics.Connected + metrics.Whiffs, 0, metrics.Attacks);
            Assert.Equal(metrics.CommandFailures, metrics.FailureContexts.Values.Sum());
            Assert.Equal(metrics.CommandFailures, metrics.FailedCommands.Values.Sum());
            Assert.Equal(metrics.OwnJumps, metrics.Takeoffs.Values.Sum(band => band.Jumps));
            Assert.Equal(metrics.AirWhiffs, metrics.Takeoffs.Values.Sum(band => band.Whiffs));
        }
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
        Assert.Equal(1, player.CommandFailures);
        // The second edge completes 236236A. The independent parser ranks that
        // longer command above a second 236A even while the first wave is locked.
        Assert.Equal("BusterWolfA", Assert.Single(player.FailedCommands).Key);
        Assert.Equal(1, player.FailureContexts[nameof(FighterLogicState.Startup)]);
        Assert.Equal(2, player.PressEdges);
        Assert.Equal(1, player.UnusedPressEdges);
        Assert.Equal(1, rival.Blocks);
        Assert.Equal(1, player.Connected);
        Assert.Equal(1, player.BlockedAttacks);
        Assert.Equal(1, player.DamagingAttacks);
        Assert.True(player.ChipDamage > 0);
        Assert.Equal(0, player.HitDamage);
        Assert.Equal(0, player.Hits);
        Assert.Equal(0, player.EffectiveAttacks);
        Assert.Equal(0, player.Whiffs);
    }

    [Fact]
    public void SingleMultiHitNormalAndTwoLinkedNormalsHaveDistinctMetrics()
    {
        var (heavy, _) = Fight(f => f < 22 ? Right : f == 22 ? HeavyPunch : None, f => f < 22 ? Left : None);
        Assert.Equal(2, heavy.Hits);
        Assert.Equal(1, heavy.Connected);
        Assert.Equal(1, heavy.DamagingAttacks);
        Assert.Equal(0, heavy.ChipDamage);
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

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void OwnTakeoffsAreCountedSeparatelyFromAntiAirOpportunities(int seat)
    {
        var (hop, rival) = Fight(f => f == 0 ? Up : None, _ => None, seat);
        Assert.Equal(1, hop.OwnJumps);
        Assert.Equal(1, hop.ShortHops);
        Assert.Equal(0, hop.AntiAirOpportunities);
        Assert.Equal(0, rival.OwnJumps);
        Assert.Equal(1, rival.AntiAirOpportunities);
        var (jump, _) = Fight(f => f < 12 ? Up : None, _ => None, seat);
        Assert.Equal(1, jump.OwnJumps);
        Assert.Equal(0, jump.ShortHops);
        var (uppercut, _) = Fight(f => f switch
        {
            0 => Right, 1 => Down, 2 => Down | Right | HeavyPunch, _ => None
        }, _ => None, seat);
        Assert.Equal(1, uppercut.CommandStarts);
        Assert.Equal(0, uppercut.OwnJumps);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ActualCancelsExcludeBufferedStartsAtNaturalRecovery(int seat)
    {
        var (cancel, _) = Fight(f => f switch
        {
            0 or 2 => Right, 1 or 5 => Right | LightPunch,
            3 => Down, 4 => Down | Right, _ => None
        }, _ => None, seat);
        Assert.Equal(2, cancel.Attacks);
        Assert.Equal(1, cancel.Cancels);
        Assert.Equal(0, cancel.GuardCancels);
        Assert.Equal(1, cancel.StartsByCommand["236A"]);

        // This second attack starts on the tick the first one's recovery expires.
        var (buffered, _) = Fight(f => f switch
        {
            0 => LightPunch, 7 => HeavyKick, _ => None
        }, _ => None, seat);
        Assert.Equal(2, buffered.Attacks);
        Assert.Equal(0, buffered.Cancels);
    }

    [Fact]
    public void HoldsUsePerKeyEdgesAndDoNotInventRoundEndReleases()
    {
        var (keys, _) = Fight(f => f switch
        {
            0 => LightPunch,
            1 => Right | LightPunch,
            2 => Right | LightPunch | HeavyPunch,
            3 => Right | HeavyPunch,
            4 or 5 => HeavyPunch,
            >= 117 => HeavyKick,
            _ => None
        }, _ => None);
        Assert.Equal(3, keys.Presses);
        Assert.Equal(2, keys.Releases);
        Assert.Equal(1, keys.ShortHolds);
        Assert.Equal(1, keys.LongHolds);
        Assert.Equal(7, keys.ReleasedHoldFrames);
    }

    [Fact]
    public void PausesAreMeasuredOnceAfterAttackingAndPokesUseActualLightMoves()
    {
        var (jab, idle) = Fight(f => f == 0 ? LightPunch : None, _ => None);
        Assert.Equal(1, jab.Pokes);
        Assert.Equal(1, jab.Stops);
        Assert.Equal(0, idle.Stops);
        var (held, _) = Fight(_ => LightPunch, _ => None);
        Assert.Equal(0, held.Stops);
        Assert.Equal(1, held.Pokes);
        Assert.Equal(0, held.Releases);
        var (heavy, _) = Fight(f => f == 0 ? HeavyPunch : None, _ => None);
        Assert.Equal(0, heavy.Pokes);
    }

    [Theory]
    [InlineData(0, 36, "near")]
    [InlineData(1, 38, "mid")]
    [InlineData(0, 74, "mid")]
    [InlineData(1, 75, "far")]
    public void TakeoffDistanceUsesInitialSeparationAndEmptyJumpsAreNotWhiffs(int seat, int half, string band)
    {
        var (player, _) = Fight(f => f == 0 ? Up : None, _ => None, seat, halfDistance: half);
        Assert.Equal(1, player.Takeoffs[band].Jumps);
        Assert.Equal(1, player.Takeoffs.Values.Sum(b => b.Jumps));
        Assert.Equal(1, player.Landings);
        Assert.Equal(0, player.LandingRecoveries);
        Assert.Equal(0, player.AirWhiffs);
        Assert.Equal(0, player.JumpIns);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AirMissStaysInItsTakeoffBandAndRepeatUsesThePreviousLanding(int seat)
    {
        var (player, _) = Fight(f => f switch
        {
            < 7 or >= 62 and < 69 => Right | Up, 10 => LightPunch, _ => None
        }, _ => None, seat, halfDistance: 110);
        Assert.Equal(2, player.JumpIns);
        Assert.Equal(1, player.RepeatJumpIns);
        Assert.Equal(0, player.QuickRepeatJumpIns);
        Assert.Equal(1, player.Takeoffs["far"].Attacks);
        Assert.Equal(1, player.Takeoffs["far"].Whiffs);
        Assert.Equal(1, player.AirWhiffs);
        Assert.Equal(1, player.LandingRecoveries);
        Assert.Equal(5, player.LandingRecoveryFrames);
        Assert.Equal(0, player.LandingPunishes);
    }

    [Fact]
    public void JabDuringAirAttackLandingRecoveryIsAPunish()
    {
        var arena = new TrainingArena(Terry.Value, 2, ArenaStage.Galaxy with { StartHalfDistance = 20 });
        var player = new CombatMetrics(arena.Roster, 0);
        while (!arena.Done)
        {
            var before = arena.State;
            var p = before.Frame switch { < 12 => Up, 16 => LightPunch, _ => None };
            // Account for the normal button's input buffer and startup. A jab keyed
            // after the first Landing snapshot resolves after control has returned.
            var airborne = before.Fighter(0);
            var q = airborne.LogicState == FighterLogicState.AirAttack && airborne.VelocityY < 0 &&
                airborne.PositionY < 20 ? LightPunch : None;
            arena.Step(p, q);
            player.Add(before, p, arena.State, arena.Events);
        }
        Assert.Equal(1, player.LandingRecoveries);
        Assert.Equal(1, player.LandingPunishes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void DownBackDurationUsesOwnPhysicalKeysAndNoDamageBlockIsStillContact(int seat)
    {
        var (idle, _) = Fight(f => f < 12 || f is >= 20 and < 25 ? Left | Down : None, _ => None, seat);
        Assert.Equal(17, idle.LowGuardFrames);
        Assert.Equal(2, idle.LowGuardRuns);
        Assert.Equal(1, idle.LongLowGuards);
        Assert.Equal(12, idle.MaxLowGuardFrames);
        Assert.Equal(0, idle.LowBlocks);

        var (guard, jab) = Fight(_ => Left | Down, f => f == 12 ? Down | LightPunch : None, seat, halfDistance: 18);
        Assert.Equal(1, guard.LowBlocks);
        Assert.Equal(1, jab.BlockedAttacks);
        Assert.Equal(1, jab.Connected);
        Assert.Equal(0, jab.EffectiveAttacks);
        Assert.Equal(0, jab.DamagingAttacks);
        Assert.Equal(0, jab.HitDamage + jab.ChipDamage);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ThrowCaptureAndDelayedDamageBelongToOneAttack(int seat)
    {
        var (thrower, _) = Fight(f => f < 2 ? Right | HeavyPunch : None, _ => None, seat, halfDistance: 17);
        Assert.Equal(1, thrower.ThrowAttempts);
        Assert.Equal(1, thrower.ThrowHits);
        Assert.Equal(1, thrower.Hits);
        Assert.Equal(1, thrower.Connected);
        Assert.Equal(1, thrower.DamagingAttacks);
        Assert.True(thrower.ThrowDamage > 0);
        Assert.Equal(thrower.ThrowDamage, thrower.HitDamage);
        Assert.Equal(0, thrower.ChipDamage);
    }

    [Fact]
    public void ShortWalksRequireDisplacementAndLatePressWindowsAreCensored()
    {
        var (player, _) = Fight(f => f switch
        {
            < 5 => Right, >= 20 and < 32 => Left, 116 => HeavyKick, 119 => LightPunch, _ => None
        }, _ => None);
        Assert.Equal(17, player.WalkFrames);
        Assert.Equal(1, player.ShortWalks);
        Assert.Equal(2, player.PressEdges);
        Assert.Equal(1, player.PendingPressEdges);
        Assert.Equal(0, player.UnusedPressEdges);
    }

    [Fact]
    public void MoveDiversityAccountsForConcentrationAndAnEmptyRound()
    {
        Assert.Equal((0d, 0d), CombatMetrics.MoveDiversity([]));
        Assert.Equal((0d, 1d), CombatMetrics.MoveDiversity([15]));
        Assert.Equal((2d, 4d), CombatMetrics.MoveDiversity([2, 2, 2, 2]));
        var skewed = CombatMetrics.MoveDiversity([3, 1]);
        Assert.Equal(.811278, skewed.EntropyBits, 6);
        Assert.Equal(1.754765, skewed.EffectiveKinds, 6);
    }
}
