using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class LocalMatchTimelineTests
{
    private static readonly LocalMatchHeader Header = new("A", "B", "stage", new string('A', 64), 5, 1, 1, 2, null);
    private static readonly FrameInput[] Opening = [new(0, InputBits.Left, InputBits.Right)];
    private static readonly FrameInput Input = new(1, InputBits.HeavyKick, InputBits.Down);
    private static readonly BattleEvent Hit = new(1, 16, BattleEventType.Hit, 0, 1, "A", 8);
    private static readonly BattleEvent Stun = new(1, 17, BattleEventType.HitstunStarted, 0, 1, "A", 3);
    private static readonly MatchState Score = MatchState.NotStarted(new MatchRules(1, 1, 2))
        .WithSelection("A", "B").StartRound();

    private static PresentationFrame Frame(int health, params BattleEvent[] events)
    {
        var fighters = BattleState.CreateDefault().Fighters.ToArray();
        var before = new BattleState(1, fighters, BattleState.CurrentStateVersion);
        fighters[1] = fighters[1] with { Health = health };
        return new(1, 1, before, new BattleState(2, fighters, BattleState.CurrentStateVersion), events);
    }

    [Fact]
    public void EachSeatOpeningEventOrderAmountScoreAndBattleStateAffectTheWitness()
    {
        var sample = Frame(992, Hit, Stun);
        byte[] Expected(PresentationFrame frame, FrameInput input, MatchState score, FrameInput[] opening) =>
            LocalMatchTimeline.Digest(frame, input, score, opening, input);
        var digest = Expected(sample, Input, Score, Opening);
        Assert.Equal(32, digest.Length);
        Assert.NotEqual(digest, LocalMatchTimeline.Digest(sample, Input, Score, Opening, FrameInput.Empty(1)));
        Assert.Equal(digest, Expected(Frame(992, Hit, Stun), Input, Score, Opening));
        Assert.NotEqual(digest, Expected(Frame(992, Stun, Hit), Input, Score, Opening));
        Assert.NotEqual(digest, Expected(Frame(992, Hit with { Amount = 9 }, Stun), Input, Score, Opening));
        Assert.NotEqual(digest, Expected(Frame(991, Hit, Stun), Input, Score, Opening));
        Assert.NotEqual(digest, Expected(sample, Input with { Player2 = 0 }, Score, Opening));
        Assert.NotEqual(digest, Expected(sample, Input with { Player1 = 0 }, Score, Opening));
        Assert.NotEqual(digest, Expected(sample, Input, Score, [FrameInput.Empty(0)]));
        Assert.NotEqual(digest, Expected(sample, Input, Score.WithRemainingTime(100), Opening));
    }

    [Fact]
    public void RemovalFactsAreBoundOnlyToTheLocalReplayWitness()
    {
        var frame = Frame(1000);
        var before = frame.StateBefore;
        var after = new BattleState(2, before.Fighters, before.StateVersion, nextProjectileId: 3);
        var clips = new ProjectileRemovalAnimations(new(300, 90), new(301, 3), null, new(303, 2));
        var a = new ProjectileRemoval(1, 0, "test", -16, 60, false, ProjectileRemovalReason.Cancel, 0, true, clips);
        var b = a with { ProjectileId = 2, DefinitionOwner = 1, Left = true, X = 16 };
        var clash = new BattleEvent(1, 16, BattleEventType.ProjectileClash, 0, 1, null, 0);
        byte[] Digest(params ProjectileRemoval[] rows) => LocalMatchTimeline.Digest(
            new(1, 1, before, after, [clash], projectileRemovals: rows), Input, Score, Opening, Input);
        var expected = Digest(a, b);
        Assert.NotEqual(expected, Digest());
        Assert.NotEqual(expected, Digest(a));
        Assert.NotEqual(expected, Digest(b, a));
        Assert.NotEqual(expected, Digest(a, a, b));
        Assert.NotEqual(expected, Digest(a with { X = -15 }, b));
        Assert.NotEqual(expected, Digest(a with { Left = true }, b));
        Assert.NotEqual(expected, Digest(a with { Reason = ProjectileRemovalReason.Expired }, b));
        Assert.NotEqual(expected, Digest(a with { FlightAge = 1 }, b));
        Assert.NotEqual(expected, Digest(a with { FreezeDuringSuperPause = false }, b));
        Assert.NotEqual(expected, Digest(a with { Animations = new(clips.Flight, clips.Hit, null, new(303, 3)) }, b));
        Assert.Equal(expected, Digest(a, b));
    }

    [Fact]
    public void AnIncompleteRecordingCannotBeSavedOrReplayedAsACompleteRound()
    {
        var capture = new LocalMatchTimeline(Header);
        capture.BeginRound(1, Opening);
        var frame = Frame(992, Hit, Stun);
        var hash = capture.Observe(frame, Input, Score, Input);
        Assert.Null(capture.Completed);
        var data = new LocalMatchFile(Header, [new(Opening, [new(Input, hash)])]);
        var playback = new LocalMatchTimeline(Header, data);
        playback.BeginRound(1, Opening);
        Assert.Equal(1, playback.RemainingInRound);
        Assert.Equal(Input, playback.Prepare(1));
        Assert.Throws<InvalidDataException>(() => playback.Observe(frame, Input, Score, Input));
        Assert.Null(playback.Completed);
        Assert.Throws<InvalidDataException>(() => playback.Prepare(2));
    }
}
