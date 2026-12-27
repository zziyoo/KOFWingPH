using System.Text.Json;
using NewKOF.BattleCore.Simulation;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class SourceDuelProgramTests
{
    public sealed class DuelTheoryAttribute : TheoryAttribute
    {
        public DuelTheoryAttribute()
        {
            if (new[] { "NEWKOF_S0_PROGRAM", "NEWKOF_S1_PROGRAM", "NEWKOF_S3_PROGRAM" }
                .Any(name => Environment.GetEnvironmentVariable(name) == null))
                Skip = "Generate the private S0, S1 and S3 programs from the authorized package.";
        }
    }

    private static byte[] Read(string variable) => File.ReadAllBytes(Environment.GetEnvironmentVariable(variable)!);
    private static readonly Lazy<SourceMotionProgram> Motion = new(() =>
        SourceMotionProgram.Link(Read("NEWKOF_S1_PROGRAM"),
            SourceIntroProgram.Link(Read("NEWKOF_S0_PROGRAM"), true), true));
    private static readonly Lazy<SourceDuelProgram> Program = new(() =>
        SourceDuelProgram.Link(Read("NEWKOF_S3_PROGRAM"), Motion.Value, hidden: true));

    private static DuelFrame Press(SourceDuelProgram.Session duel, int seat, int a = 0, int b = 0)
    {
        static int Mirror(int key) => (key & ~12) | ((key & 4) << 1) | ((key & 8) >> 1);
        return seat == 0 ? duel.Step(a, b) : duel.Step(Mirror(b), Mirror(a));
    }

    private static SourceDuelProgram.Session Walk(int seat, int frames)
    {
        var duel = Program.Value.Open();
        for (int i = 0; i < 130; ++i) duel.Step(0, 0);
        for (int i = 0; i < frames; ++i) Press(duel, seat, 8);
        return duel;
    }

    [DuelTheory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public void RejectsVisibleAndUnboundImages(bool hidden, int mutation)
    {
        byte[] data = Read("NEWKOF_S3_PROGRAM");
        if (mutation == 1) data[data.Length / 2] ^= 1;
        if (mutation == 2) data = data[..^1];
        Assert.Throws<InvalidDataException>(() => SourceDuelProgram.Link(data, Motion.Value, hidden));
    }

    [DuelTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void RealOpeningRunsBeforeHumanCommands(int seat)
    {
        var session = Program.Value.Open();
        for (int f = 0; f < 130; ++f) {
            var frame = session.Step(0, 0);
            Assert.Equal(f + 1, frame.Frame);
            var actor = frame.End.Roots[seat];
            Assert.Equal(f >= 123, actor.Ctrl);
            Assert.Equal(f < 116 ? 190 : 0, actor.State);
            Assert.Equal(f < 116 ? 190 : 0, actor.Anim);
            Assert.Equal(seat == 0 ? -60f : 60f, actor.X);
            Assert.Equal(1500, actor.Life);
        }
    }

    [DuelTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void ContactAccruesBeforeLifeAndBothPowerAwards(int seat)
    {
        var duel = Walk(seat, 27);
        Press(duel, seat);
        var cut = duel.Save();
        var start = Press(duel, seat, 128);
        Assert.Equal(205, start.End.Roots[seat].State);
        Assert.Equal(200, start.End.Roots[seat].Anim);
        var second = Press(duel, seat);
        Assert.Equal(0, second.End.Roots[seat].Contact);
        var third = Press(duel, seat);
        Assert.Equal(0, third.End.Roots[seat].Contact);
        var hit = Press(duel, seat);
        var victim = hit.End.Roots[1 - seat];
        Assert.Equal(5000, victim.State);
        Assert.True(victim.Pending);
        Assert.Equal(1500, victim.Life);
        Assert.Equal(56, victim.PendingDamage);
        Assert.Equal(20, victim.GivenPower);
        Assert.Equal(62, hit.End.Roots[seat].EarnedPower);
        var settled = Press(duel, seat);
        Assert.Equal(1444, settled.End.Roots[1 - seat].Life);
        Assert.Equal(20, settled.End.Roots[1 - seat].Power);
        Assert.Equal(62, settled.End.Roots[seat].Power);
        duel.Restore(cut);
        Assert.Equal(225, Press(duel, seat, 16).End.Roots[seat].State);
        duel.Restore(cut);
        Assert.Equal(JsonSerializer.Serialize(start), JsonSerializer.Serialize(Press(duel, seat, 128)));
    }

    [DuelTheory]
    [InlineData(0, 256, 8, 150)]
    [InlineData(1, 256, 8, 150)]
    [InlineData(0, 34, 10, 152)]
    [InlineData(1, 34, 10, 152)]
    [InlineData(0, 34, 8, 5070)]
    [InlineData(1, 34, 8, 5070)]
    public void GuardIsPostureSensitiveAndSweepGetsUp(int seat, int attack, int defence, int reaction)
    {
        var duel = Walk(seat, 27);
        var states = new List<int>();
        for (int i = 0; i < 116; ++i) {
            var end = Press(duel, seat, i == 1 ? attack : 0, i < 48 ? defence : 0).End;
            states.Add(end.Roots[1 - seat].State);
        }
        Assert.Contains(reaction, states);
        if (reaction == 5070) {
            Assert.Contains(5071, states);
            Assert.Contains(5110, states);
            Assert.Contains(5120, states);
        } else Assert.Contains(reaction + 1, states);
        var victim = Press(duel, seat).End.Roots[1 - seat];
        Assert.True(victim.Ctrl);
        Assert.Equal(reaction == 5070 ? 1382 : 1500, victim.Life);
    }

    [DuelTheory]
    [InlineData(0, 1000, 653)]
    [InlineData(1, 1000, 653)]
    [InlineData(0, 800, 708)]
    [InlineData(1, 800, 708)]
    [InlineData(0, 700, 755)]
    [InlineData(1, 700, 755)]
    public void UnsupportedFirstWinnerDoesNotCommitAnyPartOfTheStep(int seat, int state, int line)
    {
        var duel = Walk(seat, state == 800 ? 28 : 0);
        int[] sequence = state switch { 1000 => [2, 10, 136], 800 => [0, 264], _ => [144] };
        foreach (int k in sequence[..^1]) Press(duel, seat, k);
        var cut = duel.Save();
        var refused = Assert.Throws<SourceDuelDeniedException>(() => Press(duel, seat, sequence[^1]));
        Assert.Equal((seat, state, line), (refused.Seat, refused.State, refused.Line));
        Assert.Equal(cut.Fingerprint, duel.Save().Fingerprint);
        for (int f = 0; f < 18; ++f)
            Assert.InRange(Press(duel, seat).End.Roots[seat].State, 0, 199);
    }

    [DuelTheory]
    [InlineData(-1, 0)]
    [InlineData(64, 0)]
    [InlineData(0, 512)]
    [InlineData(0, 2048)]
    public void RejectsUnknownKeysAndForeignCutsWithoutMutation(int a, int b)
    {
        var duel = Walk(0, 0);
        var cut = duel.Save();
        Assert.Throws<ArgumentOutOfRangeException>(() => duel.Step(a, b));
        Assert.Throws<ArgumentException>(() => duel.Restore(Program.Value.Open().Save()));
        Assert.Equal(cut.Fingerprint, duel.Save().Fingerprint);
    }

    private static DuelFrame Fight(SourceDuelProgram.Session duel, int seat)
    {
        int f = duel.Frame;
        if (f < 130) return duel.Step(0, 0);
        if (f < 470) {
            int a = f < 157 ? 8 : f == 158 ? 256 : f is >= 380 and < 385 ? 9 : f == 400 ? 32 : 0;
            int b = f is >= 157 and < 205 ? 8 : f is >= 220 and < 253 ? 4 : f == 254 ? 34 : 0;
            return Press(duel, seat, a, b);
        }
        var end = duel.Current;
        var attacker = end.Roots[seat];
        var defender = end.Roots[1 - seat];
        int key = 0;
        if (end.Phase == 2 && attacker.Ctrl && defender.Life > 0)
            key = MathF.Abs(attacker.X - defender.X) > 40 ? 8 : defender.Ctrl ? 256 : 0;
        return Press(duel, seat, key);
    }

    [DuelTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void KnockoutScoreResetAndTerminalAreSeparateRestorableSteps(int seat)
    {
        var duel = Program.Value.Open();
        var cuts = new List<SourceDuelProgram.Checkpoint>();
        for (int f = 0; f < 3478; f++) {
            var frame = Fight(duel, seat);
            var scene = frame.End;
            var winner = scene.Roots[seat];
            var loser = scene.Roots[1 - seat];
            Assert.Equal(f + 1, frame.Frame);
            Assert.Equal(f >= 1944 ? 2 : 1, scene.Round);
            Assert.Equal(f == 3477, frame.Done);
            Assert.Equal(f < 1482 ? 0 : f < 3016 ? 1 : 2, scene.Wins[seat]);
            Assert.Equal(0, scene.Wins[1 - seat]);
            if (f is 1471 or 3005) {
                Assert.True(loser.Pending);
                Assert.Equal(loser.Life, loser.PendingDamage);
                Assert.True(loser.Life > 0);
            }
            if (f is 1472 or 3006) {
                Assert.Equal(0, loser.Life);
                Assert.True(loser.KO);
                Assert.Equal(0, scene.Finish);
            }
            if (f is 1473 or 3007) Assert.Equal((1, seat), (scene.Finish, scene.Winner));
            if (f is 1567 or 3101) Assert.Equal(5150, loser.State);
            if (f == 1944) {
                Assert.Equal((1500, 1500), (winner.Life, loser.Life));
                Assert.Equal((1770, 405), (winner.Power, loser.Power));
                Assert.Equal((5900, 5900), (winner.State, loser.State));
            }
            if (f is 1471 or 1943 or 3005) cuts.Add(duel.Save());
        }
        Assert.True(duel.Done);
        var expected = duel.Save().Fingerprint;
        Assert.Throws<InvalidOperationException>(() => duel.Step(0, 0));
        Assert.Equal(expected, duel.Save().Fingerprint);
        foreach (var cut in cuts) {
            duel.Restore(cut);
            Assert.False(duel.Done);
            while (!duel.Done && duel.Frame < 3478) Fight(duel, seat);
            Assert.Equal(expected, duel.Save().Fingerprint);
        }
    }

    [DuelTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void ReturnedArraysAndDictionariesCannotRewriteTheNextTickOrTheCut(int seat)
    {
        var duel = Walk(seat, 27);
        var frame = Press(duel, seat);
        var cut = duel.Save();
        string before = cut.Fingerprint;
        var root = frame.End.Roots[seat];
        root.Buffer.Ages[0] = int.MaxValue;
        root.HitDef.HitPause[0] = 9999;
        root.Vars[59] = 1;
        frame.End.Wins[seat] = 2;
        frame.End.Roots[seat] = frame.End.Roots[1 - seat];
        var current = duel.Current;
        current.Roots[seat].FloatBits.Clear();
        current.Roots[seat].SysVars[6] = 812;
        Assert.Equal(before, duel.Save().Fingerprint);
        Assert.Equal(205, Press(duel, seat, 128).End.Roots[seat].State);
        Assert.Equal(before, cut.Fingerprint);
    }

    [DuelTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void TapsCarryAReleaseClockAndRestoreToTheWindowBoundary(int seat)
    {
        var duel = Walk(seat, 0);
        var held = Press(duel, seat, 8).End.Roots[seat];
        Assert.Contains("fwd", held.Commands);
        Assert.Contains("holdfwd", held.Commands);
        var released = Press(duel, seat).End.Roots[seat];
        var tap = Assert.Single(released.Buffer.Active, x => x.Group == 59);
        Assert.Equal(new[] { false, true, false }, tap.Completed);
        Assert.Equal(1, tap.Age);
        for (int i = 0; i < 8; ++i) Press(duel, seat);
        var cut = duel.Save();
        tap = Assert.Single(duel.Current.Roots[seat].Buffer.Active, x => x.Group == 59);
        Assert.Equal(new[] { 0, 8, 0 }, tap.Timers);
        tap.Timers[1] = 1000;
        var run = Press(duel, seat, 8).End.Roots[seat];
        Assert.Contains("FF", run.Commands);
        Assert.Equal(100, run.State);
        duel.Restore(cut);
        Press(duel, seat);
        var walk = Press(duel, seat, 8).End.Roots[seat];
        Assert.DoesNotContain("FF", walk.Commands);
        Assert.Equal(20, walk.State);
    }

    [DuelTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void UnverifiedIntroSkipAndLastMomentSwapAreAtomic(int seat)
    {
        var duel = Program.Value.Open();
        for (int i = 0; i < 64; i++) duel.Step(0, 0);
        var cut = duel.Save();
        Assert.Throws<InvalidOperationException>(() => Press(duel, seat, 1024));
        Assert.Equal(cut.Fingerprint, duel.Save().Fingerprint);
        for (int i = 64; i < 130; i++) duel.Step(0, 0);
        for (int i = 0; i < 27; i++) Press(duel, seat, 8);
        Press(duel, seat);
        var launch = duel.Save();
        for (int i = 0; i < 51; ++i) Press(duel, seat, i < 5 ? 9 : 0);
        Assert.Equal(0, duel.Current.Roots[seat].State);
        Assert.True(duel.Current.Roots[0].X < duel.Current.Roots[1].X);

        duel.Restore(launch);
        bool refused = false;
        for (int i = 0; i < 51; i++) {
            var before = duel.Save();
            try { Press(duel, seat, i < 15 ? 9 : 0); }
            catch (InvalidOperationException error) {
                Assert.Contains("side exchange", error.Message);
                Assert.Equal(before.Fingerprint, duel.Save().Fingerprint);
                refused = true;
                break;
            }
        }
        Assert.True(refused);
    }
}
