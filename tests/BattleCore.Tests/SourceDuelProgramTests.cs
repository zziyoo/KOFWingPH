using System.Text.Json;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class SourceDuelProgramTests
{
    public sealed class DuelTheoryAttribute : TheoryAttribute
    {
        public DuelTheoryAttribute()
        {
            if (Environment.GetEnvironmentVariable("NEWKOF_S3_PROGRAM") == null)
                Skip = "Generate the private S3 program from the authorized package.";
        }
    }

    private static byte[] Read(string variable) => File.ReadAllBytes(Environment.GetEnvironmentVariable(variable)!);
    private static readonly Lazy<SourceDuelProgram> Program = new(() =>
        SourceDuelProgram.Link(Read("NEWKOF_S3_PROGRAM"), hidden: true));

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
        Assert.Throws<InvalidDataException>(() => SourceDuelProgram.Link(data, hidden));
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

    [DuelTheory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void FormalStepOwnsBothBodiesAndPhysicalContacts(int seat, bool block)
    {
        var sim = BattleSimulation.CreateSourceDuel(Program.Value, hidden: true);
        var state = sim.BeginSourceDuel();
        Assert.Equal(BattleState.SourceDuelVersion, state.StateVersion);
        Assert.All(state.Fighters, f => {
            Assert.Equal(FighterLogicState.SourceControlled, f.LogicState);
            Assert.Equal(5900, f.SourceDuel!.Number);
            Assert.Equal(1500, f.Health);
        });
        var advance = seat == 0 ? InputBits.Right : InputBits.Left;
        FrameInput Keys(int frame, InputBits a, InputBits b = 0) =>
            seat == 0 ? new(frame, a, b) : new(frame, b, a);
        for (int f = 0; f < 158; ++f) {
            var input = Keys(f, f is >= 130 and < 157 ? advance : 0, block && f == 157 ? advance : 0);
            BattleStepResult step = sim.Step(state, input);
            Assert.True(step.AdvancedExactlyOneFrame);
            Assert.NotSame(state, step.State);
            Assert.Equal(input, step.Input);
            Assert.Equal(f, state.Frame);
            Assert.Equal(f + 1, step.State.Frame);
            Assert.Equal(step.State.SourceDuel!.Scene.Timer, step.State.RoundTimerRemainingFrames);
            state = step.State;
        }
        string before = state.SourceDuel!.Fingerprint;
        var def = block ? advance : InputBits.None;
        var start = sim.Step(state, Keys(158, InputBits.LightPunch, def));
        Assert.Contains(start.Events, e => e.Type == BattleEventType.MoveStarted && e.SourceFighterId == seat);
        Assert.Contains(start.SourceDuelEvents!, e => e.Kind == "init" && e.Seat == seat && e.State == 205);
        Assert.Equal(205, start.State.Fighter(seat).SourceDuel!.Number);
        Assert.Equal(200, start.State.Fighter(seat).SourceDuel!.Animation);
        var kick = sim.Step(state, Keys(158, InputBits.LightKick, def));
        Assert.Equal(225, kick.State.Fighter(seat).SourceDuel!.Number);
        Assert.Equal(before, state.SourceDuel.Fingerprint);
        Assert.Equal(start.State.SourceDuel!.Fingerprint,
            sim.Step(state, start.Input).State.SourceDuel!.Fingerprint);

        BattleStepResult hit = start;
        for (int f = 159; f <= 161; ++f)
            hit = sim.Step(hit.State, Keys(f, 0, def));
        Assert.Equal(1500, hit.State.Fighter(1 - seat).Health);
        var target = hit.State.Fighter(1 - seat).SourceDuel!;
        Assert.Equal(block ? 150 : 5000, target.Number);
        Assert.True(target.Pending);
        Assert.Equal(block ? 0 : 56, target.PendingDamage);
        var contact = Assert.Single(hit.Contacts);
        Assert.Equal(seat, contact.AttackerId);
        Assert.Equal(1 - seat, contact.TargetId);
        var box = Assert.Single(hit.ContactBoxes);
        Assert.Equal(block, box.Blocked);
        Assert.Equal(contact.MoveId, box.MoveId);
        var ev = Assert.Single(hit.Events, e => e.Type == (block ? BattleEventType.Blocked : BattleEventType.Hit));
        Assert.Equal(contact.MoveId, ev.MoveId);
        Assert.Equal(target.PendingDamage, ev.Amount);
        Assert.Equal(161, ev.Frame);
        Assert.Contains(hit.EventAnchors, a => a.EventId == ev.EventId);
        var settled = sim.Step(hit.State, Keys(162, 0, def));
        Assert.Equal(block ? 1500 : 1444, settled.State.Fighter(1 - seat).Health);
        Assert.True(settled.State.Fighter(seat).Power > 0);
        Assert.Empty(settled.Contacts);
        Assert.DoesNotContain(settled.Events, e => e.Type is BattleEventType.Hit or BattleEventType.Blocked);
    }

    [DuelTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void HiddenDispatchRejectsForeignOrModifiedStateAndWrongClock(int seat)
    {
        Assert.Throws<ArgumentException>(() => BattleSimulation.CreateSourceDuel(Program.Value, false));
        var sim = BattleSimulation.CreateSourceDuel(Program.Value, true);
        var other = BattleSimulation.CreateSourceDuel(Program.Value, true);
        var ordinary = new BattleSimulation();
        var state = sim.BeginSourceDuel();
        var input = FrameInput.Empty(0);
        string fingerprint = state.SourceDuel!.Fingerprint;
        Assert.Throws<NotSupportedException>(() => ordinary.Step(state, input));
        Assert.Throws<InvalidOperationException>(() => ordinary.BeginSourceDuel());
        Assert.Throws<ArgumentException>(() => other.Step(state, input));
        Assert.Throws<ArgumentException>(() => sim.Step(BattleState.CreateDefault(), input));
        Assert.Throws<ArgumentException>(() => sim.Step(state with { SourceGameTimeBase = 5 }, input));
        Assert.Throws<ArgumentException>(() => new BattleState(0, state.Fighters, BattleState.CurrentStateVersion));
        Assert.Throws<ArgumentException>(() => BattleState.CreateDefault(BattleState.SourceDuelVersion));
        Assert.Throws<InvalidOperationException>(() => sim.Step(state, FrameInput.Empty(1)));
        foreach (InputBits bad in new[] { InputBits.SourceC, InputBits.SourceZ, InputBits.Taunt, (InputBits)32768 })
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                sim.Step(state, seat == 0 ? new(0, bad, 0) : new(0, 0, bad)));
        var view = state.SourceDuel.Scene;
        view.Roots[seat].Vars.Clear();
        view.Wins[seat] = 2;
        Assert.Equal(fingerprint, state.SourceDuel.Fingerprint);
        var first = sim.Step(state, input);
        Assert.Equal(190, first.State.Fighter(seat).SourceDuel!.Number);
        Assert.Equal(5900, state.Fighter(seat).SourceDuel!.Number);
    }

    [DuelTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void FormalHostRunsFeedbackDrivenRoundsAndReplaysTheTransition(int seat)
    {
        var sim = BattleSimulation.CreateSourceDuel(Program.Value, true);
        var state = sim.BeginSourceDuel();
        int verdicts = 0, knockouts = 0, rounds = 0, hits = 0;
        var seen = new HashSet<int>();
        while (!state.SourceDuel!.Done && state.Frame < 5000) {
            var a = state.Fighter(seat);
            var b = state.Fighter(1 - seat);
            var root = a.SourceDuel!;
            var other = b.SourceDuel!;
            var key = InputBits.None;
            if (state.SourceDuel.Phase == 2 && root.Control && other.Life > 0)
                key = Math.Abs(other.X - root.X) > 40
                    ? (other.X > root.X ? InputBits.Right : InputBits.Left)
                    : other.Control ? InputBits.HeavyPunch : InputBits.None;
            var input = seat == 0 ? new FrameInput(state.Frame, key, 0) : new FrameInput(state.Frame, 0, key);
            var step = sim.Step(state, input);
            var next = step.State;
            Assert.Equal(state.Frame + 1, next.Frame);
            Assert.Equal(next.SourceDuel!.RoundNumber, state.SourceDuel.RoundNumber + (state.Round.IsFinished ? 1 : 0));
            Assert.All(next.Fighters, f => {
                Assert.Equal(FighterLogicState.SourceControlled, f.LogicState);
                var source = f.SourceDuel!;
                Assert.Equal(source.Life, f.Health);
                Assert.Equal(source.Power, f.Power);
                Assert.Equal((long)(source.X * 65536), f.PositionX.RawValue);
                Assert.Equal((long)(-source.Y * 65536), f.PositionY.RawValue);
                Assert.Equal((long)(source.Vx * source.FacingSign * 65536), f.VelocityX.RawValue);
                Assert.Equal((long)(-source.Vy * 65536), f.VelocityY.RawValue);
                Assert.Equal(source.Kind == "A", f.IsAirborne);
                Assert.Equal(source.Move == "A", f.IsInMove);
            });
            if (state.Round.IsFinished) {
                ++rounds;
                Assert.Equal(1, rounds);
                Assert.False(next.Round.IsFinished);
                Assert.All(next.Fighters, f => Assert.Equal(1500, f.Health));
                Assert.Equal(a.Power, next.Fighter(seat).Power);
                Assert.Equal(b.Power, next.Fighter(1 - seat).Power);
                var replay = sim.Step(state, input);
                Assert.Equal(next.SourceDuel.Fingerprint, replay.State.SourceDuel!.Fingerprint);
                Assert.Equal(step.SourceDuelEvents, replay.SourceDuelEvents);
            } else {
                Assert.Equal(b.Health - other.PendingDamage, next.Fighter(1 - seat).Health);
            }
            foreach (var e in step.Events) {
                Assert.True(seen.Add(e.EventId));
                Assert.Equal(state.Frame, e.Frame);
                Assert.Equal(seat, e.SourceFighterId);
                if (e.Type == BattleEventType.Hit) {
                    ++hits;
                    Assert.Equal(next.Fighter(1 - seat).SourceDuel!.PendingDamage, e.Amount);
                } else if (e.Type == BattleEventType.Knockout) {
                    Assert.False(next.Round.IsFinished);
                    Assert.Equal(0, next.Fighter(1 - seat).Health);
                    ++knockouts;
                } else if (e.Type == BattleEventType.RoundEnded) {
                    ++verdicts;
                    Assert.Equal(knockouts, verdicts);
                    Assert.Equal(seat, next.Round.WinnerFighterId);
                    Assert.Equal((int)next.Round.Outcome, e.Amount);
                }
            }
            state = next;
        }
        Assert.True(state.SourceDuel!.Done);
        Assert.Equal(2, verdicts);
        Assert.Equal(2, knockouts);
        Assert.Equal(1, rounds);
        Assert.True(hits > 2);
        Assert.Throws<InvalidOperationException>(() => sim.Step(state, FrameInput.Empty(state.Frame)));
        Assert.Throws<NotSupportedException>(() => BattleCheckpoint.Write(state));
    }

    [DuelTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void HistoricalCodecsRejectEveryLiveDuelDomain(bool fields)
    {
        var options = fields ? O2.ReplayV29.Fields : O2.ReplayV29.Trace;
        var host = BattleSimulation.CreateSourceDuel(Program.Value, true);
        var result = host.Step(host.BeginSourceDuel(), FrameInput.Empty(0));
        var original = BattleState.CreateDefault();
        var ordinary = new BattleStepResult(0, 1, FrameInput.Empty(0), original);
        _ = JsonSerializer.SerializeToUtf8Bytes(ordinary, options);
        Assert.DoesNotContain("SourceDuel", JsonSerializer.Serialize(ordinary, options));
        Assert.DoesNotContain("SourceDuel", JsonSerializer.Serialize(ordinary));
        void Reject(object value) => Assert.Throws<NotSupportedException>(() =>
            JsonSerializer.SerializeToUtf8Bytes(value, options));
        Reject(result);
        Reject(result.State);
        Reject(result.State.Fighter(0));
        Reject(result.State.Fighter(1));
        Reject(original with { SourceDuel = result.State.SourceDuel });
        Reject(ordinary with { SourceDuelEvents = result.SourceDuelEvents });
    }

    [DuelTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void HelperBirthRetainsItsOwnSlotInputAndClock(int seat)
    {
        var duel = Program.Value.Open();
        var born = duel.Step(0, 0).End;
        var root = born.Roots[seat];
        Assert.Equal(1, born.Tick);
        Assert.Equal(BitConverter.SingleToInt32Bits(1), born.TickBits);
        Assert.Equal(BitConverter.SingleToInt32Bits(100), born.NextBits);
        Assert.Equal(0, root.Index);
        Assert.Equal(-1, root.Parent);
        Assert.Equal(seat == 1, root.Flip);
        Assert.Equal(new[] {58 + seat * 2, 59 + seat * 2}, root.Children);
        var helpers = born.Helpers.Where(h => h.Seat == seat).ToArray();
        Assert.Equal(new[] {1, 2}, helpers.Select(h => h.Index));
        Assert.All(helpers, h => {
            Assert.Equal(root.Id, h.Parent);
            Assert.False(h.Flip);
            Assert.Equal(h.PauseMove, h.SuperMove);
        });
        Assert.Equal(new[] {false, false, false, true}, helpers[0].KeyCtrl);
        Assert.Equal(new[] {true, false, false, true}, helpers[1].KeyCtrl);
        Assert.Equal(99999999, helpers[0].PauseMove);
        Assert.Equal(int.MaxValue, helpers[1].SuperMove);
        Assert.All(duel.Step(0, 0).End.Helpers, h => Assert.Equal(h.Seat == 1, h.Flip));
    }

    [DuelTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void ContactRetainsBothTargetDirectionsAndTheSparkExpiresOnItsAirBoundary(int seat)
    {
        var duel = Walk(seat, 27);
        Press(duel, seat);
        Press(duel, seat, 128);
        Press(duel, seat);
        Press(duel, seat);
        var frame = Press(duel, seat).End;
        var a = frame.Roots[seat];
        var b = frame.Roots[1 - seat];
        Assert.Equal(162, frame.Tick);
        Assert.Equal(BitConverter.SingleToInt32Bits(201), frame.TickBits);
        Assert.True(a.ContactFrame && b.GetHit.Frame);
        Assert.Equal(1, a.ContactTime);
        Assert.Equal(1, frame.Combo[seat]);
        Assert.Equal(0, b.Hit);
        Assert.Equal(65, a.HitDef.Attr);
        Assert.Equal(65, b.GetHit.Attr);
        Assert.Equal(3, a.HitDef.GuardFlag);
        Assert.Equal(56, b.GetHit.Damage);
        Assert.Equal(1500, b.RedLife);
        Assert.Equal(a.Id, b.GetHit.Source);
        Assert.Equal(b.Id, Assert.Single(a.Targets));
        Assert.Equal(new[] {a.Id, 1}, Assert.Single(b.GetHit.TargetedBy));
        var spark = Assert.Single(frame.Explods, e => e.Id == -1);
        Assert.Equal(7000, spark.Anim);
        Assert.Equal(a.Id, spark.Owner);
        Assert.Equal(a.PosBits, spark.PosBits);
        Assert.Equal(1, spark.Time);
        var cut = duel.Save();
        spark.PosBits[0] = 0;
        b.GetHit.TargetedBy[0][0] = -1;
        for (int age = 2; age <= 13; ++age) {
            frame = Press(duel, seat).End;
            var current = Assert.Single(frame.Explods, e => e.Id == -1);
            Assert.Equal(age, current.Time);
            Assert.Equal(a.PosBits, current.PosBits);
            Assert.False(frame.Roots[seat].ContactFrame);
            Assert.False(frame.Roots[1 - seat].GetHit.Frame);
            Assert.Equal(1458, frame.Roots[1 - seat].RedLife);
            Assert.Equal(0, frame.Roots[1 - seat].GetHit.Damage);
        }
        Assert.DoesNotContain(Press(duel, seat).End.Explods, e => e.Id == -1);
        duel.Restore(cut);
        Assert.Equal(a.PosBits, Assert.Single(duel.Current.Explods, e => e.Id == -1).PosBits);
        Assert.Equal(a.Id, duel.Current.Roots[1-seat].GetHit.TargetedBy[0][0]);
    }

    [DuelTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void LowGuardKeepsRawDamageSeparateFromLossAndCombo(int seat)
    {
        var duel = Walk(seat, 27);
        for (int i = 0; i < 35; i++) {
            var scene = Press(duel, seat, i == 1 ? 34 : 0, 10).End;
            var a = scene.Roots[seat];
            if (!a.ContactFrame) continue;
            var b = scene.Roots[1-seat];
            Assert.Equal(430, a.State);
            Assert.Equal(2, a.HitDef.GuardFlag);
            Assert.Equal(1, a.ContactType);
            Assert.Equal(152, b.State);
            Assert.Equal(66, b.GetHit.Attr);
            Assert.Equal(118, b.GetHit.Damage);
            Assert.Equal(0, b.PendingDamage);
            Assert.Equal(0, scene.Combo[seat]);
            Assert.Contains(scene.Explods, e => e.Anim == 7101 && e.Owner == a.Id);
            var after = Press(duel, seat, 0, 10).End.Roots[1-seat];
            Assert.Equal(1500, after.Life);
            Assert.Equal(1500, after.RedLife);
            return;
        }
        Assert.Fail("The crouching guard never reached its contact frame.");
    }
}
