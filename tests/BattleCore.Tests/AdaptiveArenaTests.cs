using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class AdaptiveArenaTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
    private static readonly Lazy<FightRoster> Terry = new(() => TrainingArena.Load(Root));

    [Fact]
    public void UsesReleasedRosterStageAndRecovery()
    {
        var roster = Terry.Value;
        Assert.Equal("TerryStrongRisingTackle", roster.Player1.FighterId);
        Assert.Same(roster.Player1, roster.Player2);
        Assert.True(roster.UsePlayerRecoveryRules);
        var rb2 = TrainingArena.Load(Root, p2: "TerryStrongRisingTackleMode1");
        Assert.NotEqual(rb2.Player1.FighterId, rb2.Player2.FighterId);
        Assert.Throws<InvalidDataException>(() => TrainingArena.Load(Root, "../myfighter.json"));
        var stage = ArenaStage.Load(Root, "00-wing-galaxy.json");
        Assert.Equal(ArenaStage.Galaxy.Bounds.MinX, stage.Bounds.MinX);
        Assert.Equal(ArenaStage.Galaxy.Bounds.MaxX, stage.Bounds.MaxX);
        Assert.Equal(ArenaStage.Galaxy.Bounds.MaximumFighterSeparation, stage.Bounds.MaximumFighterSeparation);
        Assert.Equal(ArenaStage.Galaxy.StartHalfDistance, stage.StartHalfDistance);
        Assert.NotEqual(stage.Bounds.MinX, ArenaStage.Load(Root, "stage1.json").Bounds.MinX);
    }

    [Fact]
    public void ChordSpaceHasExactlyNineDirectionsTimesSixteenButtonSets()
    {
        Assert.Equal(144, Vision.Legal.Count);
        foreach (var value in Vision.Legal)
        {
            Assert.True(PolicyActions.TryEncode(value, out int direction, out int buttons));
            Assert.Equal(value, PolicyActions.Decode(direction, buttons));
            Assert.Equal(value, Vision.Mirror(Vision.Mirror(value, 1), 1));
            Assert.Equal(value, Vision.Mirror(value, 0));
        }
        var env = new TrainingArena(Terry.Value);
        Assert.Throws<ArgumentOutOfRangeException>(() => env.Step(Left | Right, None));
        Assert.Throws<ArgumentOutOfRangeException>(() => env.Step(None, Down | Up));
        Assert.Throws<ArgumentOutOfRangeException>(() => env.Step((InputBits)0x8000, None));
        Assert.Throws<ArgumentOutOfRangeException>(() => env.Step(None, Taunt));
        Assert.Empty(env.Inputs);
        Assert.Equal(0, env.State.Frame);
    }

    [Fact]
    public void FairViewsUseOwnPreviousInputButNotSeedOpponentKeysOrFuture()
    {
        var first = new TrainingArena(Terry.Value);
        var second = new TrainingArena(Terry.Value);
        first.Reset(7);
        second.Reset(91);
        Assert.NotEqual(first.State.Fighter(0).DamageScript.RandomState, second.State.Fighter(0).DamageScript.RandomState);
        Assert.Equal(first.Observe(0), second.Observe(0));
        Assert.Equal(first.Observe(0), first.Observe(1));
        var start = first.State;
        Assert.Throws<ArgumentException>(() => Vision.Read(start, 0, None, start));
        for (int i = 0; i < 4; i++) first.Step(Right, Left);
        Assert.Equal(first.Observe(0), first.Observe(1));
        Assert.Equal(1, first.Observe(0)[3]);
        Assert.Equal(1, first.Observe(1)[^5]); // previous left reflected to right
        Assert.Equal(Vision.Size, first.Observe(1).Length);
        Assert.All(first.Observe(1), v => Assert.InRange(v, -1, 1));
        first.Reset(91);
        Assert.Equal(second.Observe(0), first.Observe(0));

        // During the same ongoing move, changing only P2's attempted buffered chord must not
        // affect P1's observation. P2 can still see the buttons they themselves pressed.
        first.Step(None, LightPunch);
        second.Step(None, LightPunch);
        // Let the normal chord recognition window expire before trying an unrelated button.
        for (int f = 0; f < 8 && !first.State.Fighter(1).IsInMove; f++)
        {
            first.Step(None, None);
            second.Step(None, None);
        }
        Assert.True(first.State.Fighter(1).IsInMove);
        first.Step(None, None);
        second.Step(None, HeavyPunch);
        Assert.Equal(first.Observe(0), second.Observe(0));
        Assert.False(first.Observe(1).SequenceEqual(second.Observe(1)));
        Assert.Contains(first.Observe(0)[50..58], x => x != 0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void TrueQuarterCircleDealsRealDamageAndReplaysFromBothSeats(int seat)
    {
        var env = new TrainingArena(Terry.Value, 3);
        env.Reset(2026);
        float total = 0;
        var events = new List<BattleEvent>();
        void Send(InputBits chord)
        {
            total += seat == 0 ? env.Step(chord, None) : -env.Step(None, Vision.Mirror(chord, 1));
            events.AddRange(env.Events);
        }
        Send(Down);
        Send(Down | Right);
        Send(Right | LightPunch);
        while (!env.Done) Send(None);
        Assert.Contains(events, e => e.Type == BattleEventType.MoveStarted && e.MoveId == "TerryPowerWave1000");
        Assert.Contains(events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal(seat, env.Winner);
        Assert.True(env.State.Round.IsTimeOver);
        float damage = 1000 - env.State.Fighter(1 - seat).Health;
        Assert.True(damage > 0);
        Assert.Equal(.95f + .25f * damage / 1000, total, 5);

        var replay = env.Replay();
        Assert.Equal(env.Seed, replay.Seed);
        Assert.Equal(env.State.Round, replay.State.Round);
        Assert.Equal(env.State.Frame, replay.State.Frame);
        Assert.Equal(env.State.Fighters.ToArray(), replay.State.Fighters.ToArray());
        Assert.Equal(env.State.Projectiles.ToArray(), replay.State.Projectiles.ToArray());
        Assert.Equal(env.Observe(seat), replay.Observe(seat));
        Assert.Throws<InvalidOperationException>(() => env.Step(None, None));
        env.Reset(2026);
        Assert.Empty(env.Inputs);
        Assert.Empty(env.Events);
        Assert.False(env.Done);
    }

    [Fact]
    public void SameCommittedInputsAsPlayerSessionIncludingBlockedContacts()
    {
        var roster = Terry.Value;
        var env = new TrainingArena(roster, 4);
        const uint seed = 9182;
        env.Reset(seed);
        var stage = ArenaStage.Load(Root, "00-wing-galaxy.json");
        var match = new MatchSession(new MatchRules(1, 1, 4), (_, _) => roster,
            initialStateFactory: rules => new BattleState(0, [
                FighterState.Create(0, 1000, -70, Facing.Right) with { DamageScript = DamageScriptState.FromSeed(seed, 0) },
                FighterState.Create(1, 1000, 70, Facing.Left) with { DamageScript = DamageScriptState.FromSeed(seed, 1) }
            ], BattleState.CurrentStateVersion, roundTimerRemainingFrames: rules.RoundTimerFrames),
            stageFactory: _ => stage.Bounds, roundEndOutro: true);
        match.StartMatch();
        bool blocked = false;
        float total = 0;
        while (!env.Done)
        {
            int f = env.State.Frame;
            InputBits p1 = f == 22 ? LightPunch : f < 22 ? Right : None;
            InputBits p2 = f < 22 ? Left : Right;
            match.RoundInputBuffer.Sample(p1, p2);
            match.StepExact(1);
            total += env.Step(p1, p2);
            var official = match.CurrentBattleState!;
            Assert.Equal(official.Frame, env.State.Frame);
            Assert.Equal(official.Fighter(0), env.State.Fighter(0));
            Assert.Equal(official.Fighter(1), env.State.Fighter(1));
            Assert.Equal(official.RoundTimerRemainingFrames, env.State.RoundTimerRemainingFrames);
            Assert.Equal(match.LastEvents.Select(x => x.RoundEvent), env.Events);
            blocked |= env.Events.Any(x => x.Type == BattleEventType.Blocked);
        }
        Assert.True(blocked);
        Assert.Equal(0f, total);
        Assert.Equal(match.CurrentBattleState!.Round, env.State.Round);
    }

    [Fact]
    public void KnockoutRewardUsesLostHealthIncludingOverkillAndMatchesPlayerOutcome()
    {
        var env = new TrainingArena(Terry.Value, 60, ArenaStage.Load(Root, "stage1.json"));
        env.Reset(912);
        var initial = env.State;
        var live = new MatchSession(new MatchRules(1, 1, 60), (_, _) => env.Roster,
            initialStateFactory: _ => initial, stageFactory: _ => env.Stage.Bounds, roundEndOutro: true);
        live.StartMatch();
        float total = 0;
        while (!env.Done)
        {
            InputBits p1 = (env.State.Frame % 84) switch
            {
                0 => Down, 1 => Down | Right, 2 => Right | LightPunch,
                >= 35 and <= 60 when env.Observe(0)[0] * 320 > 94 => Right,
                _ => None
            };
            live.StepExact(1, frame => new FrameInput(frame, p1, None));
            total += env.Step(p1, None);
        }
        Assert.Equal(RoundEndReason.Knockout, env.State.Round.Reason);
        Assert.Equal(0, env.Winner);
        Assert.Equal(0, env.State.Fighter(1).Health);
        Assert.Equal(1.25f, total, 5);
        // Only the managed match continues to play its no-input KO presentation.
        live.StepExact(300);
        Assert.Equal(live.CurrentBattleState!.Round, env.State.Round);
    }

    [Fact]
    public void NoTimeOrSpamFarming()
    {
        var env = new TrainingArena(Terry.Value, 2);
        while (!env.Done) Assert.Equal(0f, env.Step(None, None));
        Assert.Equal(-1, env.Winner);
        env.Reset(81);
        float reward = env.Step(LightPunch, None);
        while (!env.Done) reward += env.Step(None, None);
        Assert.Equal(-1, env.Winner);
        Assert.Equal(-.001f, reward);
    }
}
