using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19ImportedThrowTests
{
    internal static RootThrowPackage Load() => RootThrowPackage.Read(File.ReadAllBytes(
        Path.GetFullPath("../../../../../tools/R19RootThrowImport/fixtures/linked.json", AppContext.BaseDirectory)));

    private static BattleStepResult Step(BattleSession session, int seat = -1, InputBits keys = InputBits.HeavyKick)
    {
        session.StepExact(1, t => new FrameInput(t, seat == 0 ? keys : 0, seat == 1 ? keys : 0));
        return session.LastCommittedStep!;
    }

    [Theory]
    [InlineData(0, 381)]
    [InlineData(1, 663)]
    public void ActualThrowOwnsAndPaysOnceThenReleases(int seat, int expected)
    {
        var pair = Load();
        var session = pair.Open(true);
        var replay = pair.Open(true);
        var events = new List<BattleEvent>();
        for (int i = 0; i < 32; i++)
        {
            int key = i == 0 ? seat : -1;
            var step = Step(session, key);
            var twin = Step(replay, key);
            events.AddRange(step.Events);
            Assert.Equal(step.Events.ToArray(), twin.Events.ToArray());
            var bytes = BattleCheckpoint.Write(step.State);
            Assert.Equal(bytes, BattleCheckpoint.Write(twin.State));
            replay = pair.Open(true, BattleCheckpoint.Read(bytes));
        }
        Assert.Single(events, e => e.Type == BattleEventType.ThrowHit && e.Amount == 0);
        Assert.Single(events, e => e.Type == BattleEventType.ThrowDamage);
        Assert.Single(events, e => e.Type == BattleEventType.ThrowRelease);
        Assert.Equal(expected, session.CurrentState.Fighter(1-seat).Health);
        Assert.Null(session.CurrentState.SourceTargets);
        Assert.All(session.CurrentState.Fighters, f => Assert.Equal(FighterLogicState.Standing, f.LogicState));
    }

    [Fact]
    public void WhiffDoesNotMintReceipt()
    {
        var pair = Load() with { Spawn = 105 };
        var battle = pair.Open(true);
        for (int i = 0; i < 16; i++)
            Assert.Null(Step(battle, i == 0 ? 0 : -1).State.SourceTargets);
    }

    private static BattleStepResult[] Play(RootThrowPackage pair, int seat, int ticks = 30)
    {
        var battle = pair.Open(true);
        var results = new List<BattleStepResult>();
        while (results.Count < ticks && !battle.CurrentState.Round.IsFinished)
            results.Add(Step(battle, results.Count == 0 ? seat : -1));
        return results.ToArray();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SameNumberMeansDifferentBodiesAfterSelfState(int seat)
    {
        var pair = Load();
        var a = pair.Bank(seat);
        var b = pair.Bank(1-seat);
        Assert.Equal(a.Entry.P2, b.Own.Rise);
        Assert.Equal(a.Entry.P1, b.Own.Landing);
        var rows = Play(pair, seat);
        int hit = a.Entry.Startup;
        var g = rows[hit].State.ImportedThrow!.Body!;
        Assert.Equal(BorrowPhase.Pending, g.Phase);
        Assert.Equal(new ThrowAddress(seat, a.Entry.P2, 0), g.Victim);
        Assert.Equal(new ThrowAddress(seat, a.Entry.P1, 0), g.Actor);
        Assert.Equal(a.Entry.HitId, g.Contact.HitId);
        Assert.Equal(pair.Round, g.Contact.Round);
        Assert.Equal(b.Life, g.Contact.Before);
        Assert.Equal(0, g.BindRemaining);
        int start = hit + 1;
        int pay = start + a.Sequence.Debit.At;
        int transfer = start + a.Sequence.TargetAt + a.Sequence.Debit.Pause;
        int returned = transfer + a.Transfer.ReturnAt;
        int release = returned + b.Own.Down;
        ImportedThrowBody Body(int frame) => rows[frame].State.ImportedThrow!.Body!;
        Assert.Equal(new ThrowAddress(seat, a.Transfer.Number, 0), Body(transfer).Victim);
        Assert.Equal(new ThrowAddress(1-seat, b.Own.Landing, 0), Body(returned).Victim);
        Assert.Equal(new ThrowAddress(1-seat, b.Own.Rise, 0), Body(release).Victim);
        Assert.Null(Body(returned).Actor);
        Assert.Null(Body(pay-1).Paid);
        Assert.Equal(pay, Body(pay).Paid!.Frame);
        Assert.Equal(a.Sequence.Debit.Request, Body(pay).Paid!.Request);
        Assert.Equal(b.Defense, Body(pay).Paid!.Defense);
        for (int i = hit; i < release; i++)
        {
            var state = rows[i].State;
            var link = Assert.Single(state.SourceTargets!);
            Assert.Equal(link, Assert.Single(state.SourceTargetedBy!));
            Assert.Equal(g.Contact.HitId, link.HitId);
            Assert.Equal(seat, link.AttackerSeat);
            Assert.Equal(1-seat, link.TargetSeat);
            Assert.Equal(hit, link.AcquiredFrame);
        }
        Assert.Null(rows[release].State.SourceTargetedBy);
        Assert.Null(rows[release].State.SourceTargets);
        Assert.Null(rows[release+b.Own.RiseTicks].State.ImportedThrow!.Body);
        Assert.Equal(FighterLogicState.Standing, rows[release+b.Own.RiseTicks].State.Fighter(1-seat).LogicState);
        var bind = a.Sequence.Bind;
        var initial = Body(start);
        Assert.Equal(bind.Duration, initial.BindRemaining);
        Assert.Equal(bind.X, (initial.X - g.Contact.From).ToDouble() * (seat == 0 ? 1 : -1));
        Assert.Equal(bind.Y, initial.Y.ToDouble());
        Assert.Equal(0, Body(transfer).Y.ToDouble());
        for (int j = 1; j <= a.Sequence.Debit.Pause; j++)
        {
            var held = Body(pay+j);
            Assert.Equal(Body(pay) with { PauseRemaining = a.Sequence.Debit.Pause-j }, held);
            Assert.Empty(rows[pay+j].Events);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AlternateIssuersAndRestoreAtEveryEdge(int first)
    {
        var pair = Load();
        var normal = pair.Open(true);
        var replay = pair.Open(true);
        int count = 0, payments = 0, releases = 0;
        for (int i = 0; i < 100; i++)
        {
            int seat = i is 0 or 30 or 60 ? (i == 30 ? 1-first : first) : -1;
            var step = Step(normal, seat);
            var mirror = Step(replay, seat);
            var bytes = BattleCheckpoint.Write(step.State);
            Assert.Equal(bytes, BattleCheckpoint.Write(mirror.State));
            Assert.Equal(step.Events.ToArray(), mirror.Events.ToArray());
            replay = pair.Open(true, BattleCheckpoint.Read(bytes));
            foreach (var e in step.Events)
            {
                if (e.Type == BattleEventType.ThrowHit)
                {
                    Assert.Equal(count == 1 ? 1-first : first, e.SourceFighterId);
                    count++;
                }
                if (e.Type == BattleEventType.ThrowDamage) payments++;
                if (e.Type == BattleEventType.ThrowRelease) releases++;
            }
        }
        Assert.Equal((3, 3, 3), (count, payments, releases));
        Assert.Equal(736 - (first == 0 ? 1 : 2) * 73, normal.CurrentState.Fighter(0).Health);
        Assert.Equal(431 - (first == 0 ? 2 : 1) * 50, normal.CurrentState.Fighter(1).Health);
    }

    [Theory]
    [InlineData(0, 1, false, 0)]
    [InlineData(1, 2, false, 1)]
    [InlineData(0, 60, false, 59)]
    [InlineData(1, 60, true, 60)]
    [InlineData(0, 1, true, 1)]
    public void NeutralScalingMatchesKillBudgetAndRollback(int seat, int life, bool kill, int expected)
    {
        var p = Load();
        var a = p.Bank(seat);
        var b = p.Bank(1-seat) with { Defense = 100, Life = life };
        var debit = a.Sequence.Debit with { Kill = kill, Request = -100 };
        a = a with { Sequence = a.Sequence with { Debit = debit } };
        var pair = p with { Left = seat == 0 ? a : b, Right = seat == 0 ? b : a };
        var steps = Play(pair, seat);
        var paid = Assert.Single(steps, row => row.Events.Any(e => e.Type == BattleEventType.ThrowDamage));
        Assert.Equal(expected, Assert.Single(paid.Events).Amount);
        Assert.Equal(100, paid.State.ImportedThrow!.Body!.Paid!.NativeDamage);
        Assert.Equal(life - expected, steps[^1].State.Fighter(1-seat).Health);
        Assert.Equal(kill, steps[^1].State.Round.IsFinished);
        Assert.Null(steps[^1].State.SourceTargets);
        if (kill)
        {
            Assert.Equal(new ThrowAddress(1-seat, b.Own.KO, 0), steps[^1].State.ImportedThrow!.Body!.Victim);
            Assert.Equal(0, paid.State.ImportedThrow!.Body!.PauseRemaining);
            Assert.Equal(1, steps.Count(r => r.Events.Any(e => e.Type == BattleEventType.Knockout)));
        }
        foreach (var tick in steps)
        {
            var snapshot = BattleCheckpoint.Read(BattleCheckpoint.Write(tick.State));
            var session = pair.Open(true, snapshot);
            if (snapshot.Frame == steps.Length) continue;
            var next = Step(session);
            Assert.Equal(steps[snapshot.Frame].Events.ToArray(), next.Events.ToArray());
            Assert.Equal(BattleCheckpoint.Write(steps[snapshot.Frame].State), BattleCheckpoint.Write(next.State));
        }
    }

    [Fact]
    public void RejectsWrongRouteWrongLibraryEarlyReturnAndRepaidLife()
    {
        var pair = Load();
        var step = Play(pair, 0)[4].State;
        var match = step.ImportedThrow!;
        var body = match.Body!;
        Assert.NotNull(body.Paid);
        void Bad(ImportedThrowBody wrong) => Assert.Throws<ArgumentException>(() =>
            BattleCheckpoint.Write(step with { ImportedThrow = match with { Body = wrong } }));
        Bad(body with { Contact = body.Contact with { HitId = 0 } });
        Bad(body with { Contact = body.Contact with { Issuer = 1 } });
        Bad(body with { Victim = body.Victim! with { Library = 1 } });
        Bad(body with { Phase = BorrowPhase.Returned, Victim = new(1, pair.Right.Own.Landing, 0) });
        Bad(body with { BindRemaining = 0 });
        Bad(body with { Paid = null });
        Bad(body with { Paid = body.Paid! with { Applied = body.Paid.Applied * 2 } });
        Bad(body with { Paid = body.Paid! with { Frame = step.Frame } });
        Bad(body with { PauseRemaining = 0 });
        var wire = JsonNode.Parse(BattleCheckpoint.Write(step))!;
        wire["ImportedThrow"]!["Body"]!["Paid"] = null;
        Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire)));
        Assert.Throws<ArgumentException>(() => BattleCheckpoint.Write(step with { SourceTargets = null, SourceTargetedBy = null }));
        Assert.Throws<ArgumentException>(() => (pair with { Round = 99 }).Open(true, step));
        Assert.Throws<ArgumentException>(() => (pair with { Left = pair.Right, Right = pair.Left }).Open(true, step));
        Assert.Throws<NotSupportedException>(() => new BattleSimulation().Step(step, FrameInput.Empty(step.Frame)));
    }

    [Fact]
    public void RenumberedLocalRoutesIncludeZeroAndNonDefaultLifeAndStage()
    {
        var p = Load();
        var a = p.Left;
        var b = p.Right;
        var pair = p with {
            Edge = 950, Spawn = 44, Round = 811,
            Left = a with {
                Key = "unnamed_A", Entry = a.Entry with { Number = 0, P1 = 991, P2 = 17 },
                Sequence = a.Sequence with {
                    Hold = 17, Action = 991, Bind = new(1, 1, 99, 12), Target = 440
                },
                Transfer = a.Transfer with { Number = 440 }
            },
            Right = b with {
                Key = "unnamed_B", MaxLife = 5417, Life = 3286,
                Own = b.Own with { Landing = 17, Rise = 991 }
            }
        };
        var steps = Play(pair, 0);
        Assert.Equal(0, steps[3].State.ImportedThrow!.Body!.BindRemaining);
        Assert.Equal(1, steps[4].State.ImportedThrow!.Body!.BindRemaining);
        Assert.Equal(3236, steps[^1].State.Fighter(1).Health);
        Assert.Contains(steps, r => r.State.ImportedThrow!.Body?.Victim == new ThrowAddress(1, 17, 0));
    }

    [Fact]
    public void RejectsMalformedGraphAndForgedHiddenSwitch()
    {
        var p = Load();
        var a = p.Left;
        Assert.Throws<ArgumentException>(() => p.Open(false));
        Assert.Throws<ArgumentException>(() => (p with { Hidden = false }).Open(true));
        Assert.Throws<ArgumentException>(() => (p with { Right = a }).Open(true));
        void Bad(ThrowBank bank) => Assert.Throws<ArgumentException>(() => (p with { Left = bank }).Open(true));
        Bad(a with { Transfer = a.Transfer with { Slot = "missing" } });
        Bad(a with { Entry = a.Entry with { P1 = 23 } });
        Bad(a with { Entry = a.Entry with { P2 = p.Right.Entry.P2 } });
        Bad(a with { Sequence = a.Sequence with { Target = 998 } });
        Bad(a with { Sequence = a.Sequence with { Bind = new(0, 5, 21, 0) } });
        Bad(a with { Own = a.Own with { Landing = a.Entry.P1 } });
        foreach (string key in new[] { "Helper", "Projectile", "Third", "Escape" })
        {
            var image = JsonSerializer.SerializeToNode(p)!;
            image[key] = 42;
            Assert.Throws<JsonException>(() => RootThrowPackage.Read(JsonSerializer.SerializeToUtf8Bytes(image)));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void NoControllerCanStealAnActiveBody(int seat)
    {
        var pair = Load();
        var hit = Play(pair, seat)[pair.Bank(seat).Entry.Startup].State;
        foreach (int interrupt in new[] { seat, 1-seat })
        {
            var session = pair.Open(true, hit);
            Assert.Throws<NotSupportedException>(() => Step(session, interrupt));
            Assert.Equal(hit.Frame, session.CurrentState.Frame);
        }
    }

    [Fact]
    public void InitialRestoreCannotBorrowTheCloserSpawnOfAnotherPackage()
    {
        var pair = Load();
        var state = pair.Open(true).CurrentState;
        _ = pair.Open(true, BattleCheckpoint.Read(BattleCheckpoint.Write(state)));
        var far = pair with { Spawn = 105 };
        var forged = state with { ImportedThrow = new(far) };
        Assert.Throws<ArgumentException>(() => far.Open(true, forged));
    }

    [Fact]
    public void CannotDeleteOwnRiseToBecomeActionableOnRelease()
    {
        var pair = Load();
        var state = Play(pair, 0)[16].State;
        Assert.Equal(BorrowPhase.Rising, state.ImportedThrow!.Body!.Phase);
        var b = state.Fighter(1) with { LogicState = FighterLogicState.Standing, StunRemainingFrames = 0 };
        var forged = new BattleState(state.Frame, [state.Fighter(0), b], state.StateVersion) {
            ImportedThrow = state.ImportedThrow with { Body = null }
        };
        Assert.Throws<ArgumentException>(() => pair.Open(true, forged));
    }

    [Fact]
    public void PendingReceiptCannotScheduleAnObstructedBind()
    {
        var pair = Load();
        var state = Play(pair, 0)[2].State;
        var body = state.ImportedThrow!.Body!;
        Assert.Equal(BorrowPhase.Pending, body.Phase);
        var forged = new BattleState(state.Frame, [
            state.Fighter(0) with { PositionX = 236 }, state.Fighter(1) with { PositionX = 259 }
        ], state.StateVersion) {
            ImportedThrow = state.ImportedThrow with { Body = body with {
                Contact = body.Contact with { From = 236, To = 259 }, X = 259 } },
            SourceTargets = state.SourceTargets, SourceTargetedBy = state.SourceTargetedBy,
            SourceTargetRoundSerial = pair.Round, SourceTargetSelection = true
        };
        Assert.Throws<ArgumentException>(() => pair.Open(true, forged));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RealObstructedBindFailsOnContactBeforePublishingOwnership(int seat)
    {
        var p = Load() with { Edge = 64, Spawn = 18 };
        var bank = p.Bank(seat);
        var wide = bank with { Sequence = bank.Sequence with { Bind = new(0, 1, 100, 0) } };
        var pair = seat == 0 ? p with { Left = wide } : p with { Right = wide };
        var session = pair.Open(true);
        Step(session, seat);
        for (int i = 1; i < bank.Entry.Startup; i++) Step(session);
        Assert.Throws<NotSupportedException>(() => Step(session));
        Assert.Null(session.CurrentState.SourceTargets);
        Assert.Null(session.CurrentState.ImportedThrow!.Body);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void WalkBackIntoRangeAfterWhiff(int seat)
    {
        var pair = Load() with { Spawn = 62 };
        var battle = pair.Open(true);
        Step(battle, seat);
        for (int t = 1; t < 16; t++) Assert.Null(Step(battle).State.SourceTargets);
        int walked = 0;
        while (battle.CurrentState.Fighter(1).PositionX - battle.CurrentState.Fighter(0).PositionX >
               pair.Bank(seat).Entry.Range && walked++ < 64)
            Step(battle, seat, seat == 0 ? InputBits.Right : InputBits.Left);
        Assert.InRange(walked, 1, 64);
        Step(battle);
        Step(battle, seat);
        for (int i = 0; i < pair.Bank(seat).Entry.Startup; i++) Step(battle);
        Assert.Equal(seat, Assert.Single(battle.CurrentState.SourceTargets!).AttackerSeat);
    }
}
