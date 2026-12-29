using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19RootReversalTests
{
    internal static BattleState Birth() => new(0, [FighterState.Create(0, 1000, -40, Facing.Right),
        FighterState.Create(1, 1000, 40, Facing.Left)], BattleState.CurrentStateVersion);

    private static FrameInput Buttons(int t, int seat, InputBits actor, InputBits peer) =>
        seat == 0 ? new(t, actor, peer) : new(t, peer, actor);

    private static FightRoster Duel(int seat, int damage = 10, int stop = 11, int step = 0)
    {
        var strike = new MoveDefinition("Jab", "Jab", 6, 1, 24, MoveAllowedStates.Standing,
            [new AttackDefinition(60, 40, 32, 30, damage: damage, hitstopFrames: 10)],
            positionSteps: step == 0 ? [] : [new(1, step)]);
        var counter = new MoveDefinition("Catch", "Catch", 1, 1, 19, MoveAllowedStates.Standing,
            reversals: [new MoveReversal(1, 1, [new FixedRect(-50, 50, 0, 110)], stop, stop)]);
        var a = new FighterDefinition("North", [new CommandDefinition("Jab", [], InputBits.HeavyPunch)], [strike]);
        var b = new FighterDefinition("South", [new CommandDefinition("Catch", [], InputBits.LightPunch)], [counter]);
        return seat == 0 ? new(a, b) : new(b, a);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RealReversalMustReachAPendingOwnHeaderOnTheNextFrozenTick(int seat)
    {
        var sim = BattleSimulation.ForRootReversal(Original(seat));
        var s = Birth();
        for (int t = 0; t <= 15; t++)
        {
            var step = sim.Step(s, Buttons(t, seat, t == 8 ? InputBits.HeavyPunch : 0,
                t == 13 ? InputBits.LightPunch : 0));
            if (t == 14)
            {
                var e = Assert.Single(step.Events, e => e.Type == BattleEventType.Reversed);
                Assert.Equal((1-seat, seat), (e.SourceFighterId, e.TargetFighterId));
                Assert.Equal(11, step.State.Fighter(seat).HitstopRemainingFrames);
            }
            s = BattleCheckpoint.Read(BattleCheckpoint.Write(step.State));
        }
        var root = JsonNode.Parse(BattleCheckpoint.Write(s))!["Fighters"]![seat]!["State"]!["RootReversal"];
        Assert.True(root != null, "Missing pending root after the verified collision");
        Assert.True(root["Pending"]!.GetValue<bool>());
        Assert.Equal(810, root["Number"]!.GetValue<int>());
        Assert.Equal(1, root["Contact"]!["Count"]!.GetValue<int>());
        Assert.Null(s.Fighter(seat).MoveId);
    }

    internal static RootReversalPlan Original(int seat, int palette = 12, int damage = 10, int stop = 11, int step = 0,
        RootHeader[]? headers = null, RootRule[]? minus2 = null, RootRule[]? minus1 = null)
    {
        var a = new RootBank(palette, [new("Jab", 710, 712)],
            headers ?? [new(810, true), new(820, true), new(830, true), new(840, true, 712)],
            [new RootRead(0, Query: RootQuery.MoveHit), new RootRead(1, Query: RootQuery.MoveGuarded),
             new RootRead(2, Query: RootQuery.MoveContact), new RootRead(7)],
            minus2 ?? [new RootRead(0, false), new RootSelf(7, 12, 810, 820, 830), new RootRead(8)],
            minus1 ?? [new RootRead(0, false), new RootOverride(1, InputBits.HeavyKick, 840)]);
        var b = new RootBank(3, [new("Catch", 610, 615)], []);
        var roster = Duel(seat, damage, stop, step);
        return seat == 0 ? new(roster, a, b) : new(roster, b, a);
    }

    private static BattleStepResult Step(RootReversalPlan plan, BattleSimulation sim, BattleState state, FrameInput input)
    {
        var saved = BattleCheckpoint.Write(state);
        var restored = BattleCheckpoint.Read(saved);
        var a = sim.Step(state, input);
        Assert.Equal(saved, BattleCheckpoint.Write(state));
        var b = BattleSimulation.ForRootReversal(plan).Step(restored, input);
        Assert.Equal(a.Events.ToArray(), b.Events.ToArray());
        Assert.Equal(JsonSerializer.Serialize(a.RootTraces), JsonSerializer.Serialize(b.RootTraces));
        Assert.Equal(BattleCheckpoint.Write(a.State), BattleCheckpoint.Write(b.State));
        return a;
    }

    // Only the labels in this second authored duel use the native numbering.
    // The root program receives no CSV, timepoint table, or contact history.
    private static RootReversalPlan Projection(int seat, string sample, int followUpDamage = 1)
    {
        bool pause = sample is "pause" or "super";
        MoveDefinition Move(string id, int startup, MoveAllowedStates from) =>
            new(id, id, startup, 1, 24, from, [new AttackDefinition(60, 40, 32, 30, damage: 10, hitstopFrames: 10)]);
        var striker = new FighterDefinition("Orchid",
            [new("High", [], InputBits.HeavyPunch), new("Low", [], InputBits.LightKick),
             new("Dive", [], InputBits.HeavyKick)],
            [Move("High", 6, MoveAllowedStates.Standing), Move("Low", 4, MoveAllowedStates.Crouching),
             Move("Dive", 5, MoveAllowedStates.Airborne)], new MovementDefinition(2, 2, 3, 12, 23, 1, 2));
        var catchMove = new MoveDefinition("Counter", "Counter", 3, 1, 20, MoveAllowedStates.Standing,
            pause ? [] : [new AttackDefinition(60, 140, 48, 180, damage: followUpDamage, hitstunFrames: 12, blockstunFrames: 12)],
            reversals: [new(0, 1, [new FixedRect(-60, 60, 0, 450)], pause ? 0 : 11, pause ? 6 : 11)]);
        var responding = new FighterDefinition("Slate", [new("Counter", [], InputBits.LightPunch)], [catchMove]);
        var a = new RootBank(sample == "p11" ? 11 : 12,
            [new("High", 200, 200), new("Low", 400, 400), new("Dive", 620, 620)],
            [new(150, false, ChangeAnimation: 155, Next: 151, ExceptPrevious: 140),
             new(151, false, Next: 130), new(130, false, ChangeAnimation: 135, Next: 140),
             new(152, false, ChangeAnimation: 151, Next: 153),
             new(153, false, Next: 131), new(131, false, ChangeAnimation: 131, Next: 140),
             new(140, true, ChangeAnimation: 145, Alternate: new(131, 141)),
             new(154, false, Next: 50), new(50, true, ChangeAnimation: 41)],
            [new RootRead(7)], [new RootRead(0, false), new RootSelf(7, 12, 150, 152, 154), new RootRead(8)],
            [new RootRead(0, false)], singleHolds: [155]);
        var b = new RootBank(1, [pause ? new("Counter", 250, 250) : new("Counter", 250, 250, 251, 150)],
            [new(251, false, ChangeAnimation: 251)], minus2: pause ?
                [new RootFreeze(0, InputBits.LightKick, 7, false), new RootFreeze(1, InputBits.HeavyKick, 7, true)] : []);
        return seat == 0 ? new(new(striker, responding), a, b) : new(new(responding, striker), b, a);
    }

    private static FrameInput ProjectionInput(int seat, string sample, int t)
    {
        var own = sample switch {
            "jump" => t is >= 8 and <= 14 ? InputBits.Up : t == 38 ? InputBits.HeavyKick : 0,
            "low" when t == 8 => InputBits.Down | InputBits.LightKick,
            _ => t == 8 ? InputBits.HeavyPunch : InputBits.None
        };
        // The two later guard entries are driven by an actual guard in this duel.
        if (sample == "stand" && t == 27 || sample == "low" && t == 25)
            own = seat == 0 ? InputBits.Left : InputBits.Right;
        int catchAt = sample switch { "jump" => 43, "late" => 15, "low" => 11, _ => 13 };
        var other = t == catchAt ? InputBits.LightPunch :
            t == 15 && sample == "pause" ? InputBits.LightKick :
            t == 15 && sample == "super" ? InputBits.HeavyKick : InputBits.None;
        return Buttons(t, seat, own, other);
    }

    [Theory]
    [InlineData(0, "stand", 29)]
    [InlineData(1, "stand", 29)]
    [InlineData(0, "low", 27)]
    [InlineData(1, "low", 27)]
    [InlineData(0, "jump", 58)]
    [InlineData(1, "jump", 58)]
    [InlineData(0, "late", 28)]
    [InlineData(1, "late", 28)]
    [InlineData(0, "p11", 29)]
    [InlineData(1, "p11", 29)]
    [InlineData(0, "pause", 31)]
    [InlineData(1, "pause", 31)]
    [InlineData(0, "super", 31)]
    [InlineData(1, "super", 31)]
    public void NativeRootProjectionBothSeats(int seat, string sample, int last)
    {
        var plan = Projection(seat, sample);
        var sim = BattleSimulation.ForRootReversal(plan);
        var s = Birth();
        var frames = new List<(BattleState Before, BattleStepResult Step)>();
        for (int t = 0; t <= last; t++)
        {
            var step = Step(plan, sim, s, ProjectionInput(seat, sample, t));
            frames.Add((s, step));
            s = step.State;
        }
        int impact = sample switch { "low" => 12, "jump" => 43, _ => 14 };
        var contact = frames[impact].Step.State.Fighter(seat).RootReversal!.Contact;
        Assert.Equal((-1, 1, impact), (contact.Raw, contact.Count, contact.Frame));
        Assert.Equal(sample == "late" ? (1, 1, 0) : (0, 0, 1),
            (contact.MoveHit, contact.MoveContact, contact.MoveReversed));
        if (sample != "late")
        {
            Assert.Equal(1, frames[impact].Step.State.Fighter(1-seat).RootReversal!.Contact.MoveHit);
            Assert.Single(frames.SelectMany(row => row.Step.Events), e => e.Type == BattleEventType.Reversed);
        }
        else Assert.DoesNotContain(frames.SelectMany(row => row.Step.Events), e => e.Type == BattleEventType.Reversed);

        // The oracle is opened only after every frame has committed and replayed.
        string path = Path.Combine(AppContext.BaseDirectory,
            "../../../../../docs/r19-global-literal-movereversed/cycles.csv");
        var rows = File.ReadAllLines(path).Skip(1).Select(line => line.Split(',')).Where(r => r[0] == sample).ToArray();
        Assert.Equal(Enumerable.Range(impact - 1, last - impact + 2), rows.Select(r => int.Parse(r[1])));
        string clocks = Path.Combine(AppContext.BaseDirectory,
            "../../../../../docs/r19-root-reversal-state-runtime/clocks.csv");
        var timeline = File.ReadAllLines(clocks).Skip(1).Select(line => line.Split(','))
            .Where(r => r[0] == sample).ToDictionary(r => int.Parse(r[1]));
        string Owners(RootReversalState root) =>
            (root.CodeOwner == seat ? "O" : "P") + (root.AnimationOwner == seat ? "O" : "P") + "O";
        Assert.Equal(rows.Length, timeline.Count);
        foreach (var row in rows)
        {
            int t = int.Parse(row[1]);
            var (before, result) = frames[t];
            var incoming = before.Fighter(seat);
            var prev = incoming.RootReversal!;
            var actor = result.State.Fighter(seat);
            var root = actor.RootReversal!;
            var trace = result.RootTraces?[seat];
            var g8 = trace?.Gates.SingleOrDefault(g => g.List == -2 && g.Index == 7);
            var g9 = trace?.Gates.SingleOrDefault(g => g.List == -2 && g.Index == 8);
            int pause = before.ScriptedPause.ForSeat(1-seat);
            string[] actual = [sample, t.ToString(), prev.CodeOwner == seat ? "own" : "peer",
                $"{prev.Number}", $"{prev.Time}", $"{incoming.HitstopRemainingFrames}", $"{pause}",
                $"{before.SuperPause.RemainingFrames}", $"{prev.Contact.MoveReversed}",
                g8?.Read?.ToString() ?? "-", g8?.Result ?? "-", g9?.Read?.ToString() ?? "-"];
            Assert.Equal(string.Join(',', row.Take(12)), string.Join(',', actual));
            string dispatch = string.Join('|', row[16].Split('|').Where(token => token is not ("-4" or "-10")));
            Assert.Equal($"{sample}/{t} {dispatch}", $"{sample}/{t} {string.Join('|', trace?.Path ?? [])}");
            Assert.Equal(string.Join(',', timeline[t]),
                $"{sample},{t},{Owners(prev)},{prev.Animation},{prev.AnimationTime},{string.Join('|', trace?.Clocks ?? [])}," +
                $"{Owners(root)},{root.Animation},{root.AnimationTime}");
            int[] end = [root.Number, root.Pending ? 1 : 0, root.Animation, root.Ctrl ? 1 : 0,
                actor.HitstopRemainingFrames, root.Contact.Count, root.Contact.MoveReversed];
            Assert.Equal($"{sample}/{t} {string.Join(',', row.Skip(17))}", $"{sample}/{t} {string.Join(',', end)}");
            if (root.Pending)
            {
                Assert.Equal(0, root.Time);
                Assert.Empty(trace?.Headers ?? []);
            }
            if (g8?.Result == "repeat")
            {
                Assert.Equal(7, prev.HitPauseJumpIndex);
                Assert.Contains(trace!.Gates, g => g.List == -3 && g.Index == 7 && g.Result == "repeat");
            }
            if (actor.HitstopRemainingFrames == 0) Assert.Equal(-1, root.HitPauseJumpIndex);
            if (incoming.HitstopRemainingFrames > 0)
                Assert.Equal(prev.AnimationTime, root.AnimationTime);
            if (trace?.Headers.Count > 0)
            {
                var first = trace.Headers.First();
                Assert.Equal(0, first.Contact.Count);
                Assert.Equal(1, root.Time);
                Assert.Equal(1, root.AnimationTime);
                Assert.Equal(prev.CodeOwner, first.Owner);
                Assert.Equal((prev.Animation, prev.AnimationTime), (first.Animation, first.Clock));
            }
        }
    }

    private static List<BattleStepResult> OriginalRun(int seat, RootReversalPlan plan, int last,
        bool change = false, bool retry = false, bool late = false)
    {
        var sim = BattleSimulation.ForRootReversal(plan);
        var s = Birth();
        var result = new List<BattleStepResult>();
        for (int t = 0; t <= last; t++)
        {
            var a = t == 8 || retry && t == 51 ? InputBits.HeavyPunch :
                t == 26 && change ? InputBits.HeavyKick : InputBits.None;
            var b = t == (late ? 15 : 13) || retry && t == 56 ? InputBits.LightPunch : InputBits.None;
            var step = Step(plan, sim, s, Buttons(t, seat, a, b));
            result.Add(step);
            s = step.State;
        }
        return result;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void MinusOneSeesTheSelectionAndOnlyTheWinnerInitializes(int seat)
    {
        var plan = Original(seat);
        var keep = OriginalRun(seat, plan, 27);
        var replace = OriginalRun(seat, plan, 27, change: true);
        Assert.Equal(BattleCheckpoint.Write(keep[25].State), BattleCheckpoint.Write(replace[25].State));
        Assert.Equal(new[] { "-3", "-2", "S-2>810", "-1", "S-1>840", "I840", "840" },
            replace[26].RootTraces![seat].Path);
        var prior = keep[25].State.Fighter(seat).RootReversal!;
        Assert.Equal((712, 7, 0, false, 1), (prior.Animation, prior.AnimationTime, prior.Time, prior.Ctrl, prior.Contact.Count));
        for (int t = 26; t <= 27; t++)
        {
            var a = keep[t].State.Fighter(seat).RootReversal!;
            var b = replace[t].State.Fighter(seat).RootReversal!;
            Assert.Equal((810, 712, t - 18), (a.Number, a.Animation, a.AnimationTime));
            Assert.Equal((840, 712, t - 25), (b.Number, b.Animation, b.AnimationTime));
            Assert.Equal(RootContactKind.Reversed, a.Contact.Kind);
            Assert.Equal((0, 0), (a.Contact.MoveReversed, b.Contact.MoveReversed));
            Assert.Equal(t - 25, a.Time);
            Assert.True(b.Ctrl);
        }
        Assert.Equal(7, Assert.Single(keep[26].RootTraces![seat].Headers).Clock);
        Assert.Equal(0, Assert.Single(replace[26].RootTraces![seat].Headers).Clock);
        Assert.Empty(replace[27].RootTraces![seat].Headers);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ReenterSameMoveWithNewCollisionAndComparePersistedHeader(int seat)
    {
        var again = OriginalRun(seat, Original(seat), 69, retry: true);
        Assert.Equal(new[] { 14, 57 }, again.Where(x => x.Events.Any(e => e.Type == BattleEventType.Reversed))
            .Select(x => x.FrameBefore));
        foreach (int t in new[] { 14, 57 })
        {
            var before = again[t - 1].State.Fighter(seat).RootReversal!;
            Assert.Equal((710, 712, 0), (before.Number, before.Animation, before.Contact.Count));
            Assert.Equal(t, again[t].State.Fighter(seat).RootReversal!.Contact.Frame);
            var selected = again[t + 1].State.Fighter(seat);
            Assert.Null(selected.MoveId);
            Assert.Null(selected.ReversedStrike);
            Assert.Equal(7, selected.RootReversal!.HitPauseJumpIndex);
            Assert.Equal(1, selected.RootReversal.Contact.MoveReversed);
            Assert.Equal(0, again[t + 12].State.Fighter(seat).RootReversal!.Contact.Count);
        }

        var keep = Original(seat, headers: [new(810, true, MoveHitPersist: true), new(820, true),
            new(830, true), new(840, true)]);
        var p = OriginalRun(seat, keep, 27);
        Assert.Equal(1, Assert.Single(p[26].RootTraces![seat].Headers).Contact.MoveReversed);
        Assert.Equal(2, p[26].State.Fighter(seat).RootReversal!.Contact.MoveReversed);
        Assert.Equal(3, p[27].State.Fighter(seat).RootReversal!.Contact.MoveReversed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void KoFreezesTheCommittedResultAndFreshRoundsStartEmpty(int seat)
    {
        var plan = Original(seat, damage: 1000);
        var frames = OriginalRun(seat, plan, 18, late: true);
        var end = frames[14].State;
        Assert.True(end.Round.IsFinished);
        Assert.Equal(0, end.Fighter(1-seat).Health);
        Assert.Equal(1, end.Fighter(seat).RootReversal!.Contact.MoveHit);
        Assert.All(frames.Skip(15), tick => {
            Assert.Empty(tick.Events);
            Assert.Equal(end.Fighter(seat).RootReversal, tick.State.Fighter(seat).RootReversal);
        });
        // A real reversal followed by lethal damage must not dispatch
        // the borrowed header, or carry the old contact into another round.
        var lethal = Projection(seat, "p11", followUpDamage: 1000);
        var sim = BattleSimulation.ForRootReversal(lethal);
        var actor = Birth();
        for (int t = 0; t <= 30; t++)
        {
            var tick = Step(lethal, sim, actor, ProjectionInput(seat, "p11", t));
            actor = tick.State;
            if (t < 27) continue;
            Assert.True(actor.Round.IsFinished);
            var ko = actor.Fighter(seat);
            Assert.Equal(0, ko.Health);
            Assert.False(ko.RootReversal!.Pending);
            Assert.Equal((seat, 3), (ko.RootReversal.CodeOwner, ko.RootReversal.Contact.MoveReversed));
        }
        var next = Step(lethal, sim, Birth(), FrameInput.Empty(0));
        Assert.All(next.State.Fighters, f => {
            Assert.Equal(RootContact.Fresh, f.RootReversal!.Contact);
            Assert.Equal((-1, false, f.Id), (f.RootReversal.HitPauseJumpIndex,
                f.RootReversal.Pending, f.RootReversal.CodeOwner));
        });
    }

    [Fact]
    public void RejectBrokenBanksMissingHistoryWrongModeAndInvalidSignedAge()
    {
        Assert.Throws<ArgumentException>(() => Original(0, headers: [new(810, true)]));
        Assert.Throws<ArgumentException>(() => Original(0, headers: [new(810, true), new(810, false)]));
        Assert.Throws<ArgumentException>(() => Original(0, headers: [new(810, true, Next: 810)]));
        Assert.Throws<ArgumentException>(() => Original(0, minus2: [new RootRead(8), new RootSelf(7, 12, 810, 820, 830)]));
        var plan = Original(0);
        var original = OriginalRun(0, plan, 16);
        var idle = JsonNode.Parse(BattleCheckpoint.Write(original[1].State))!;
        var history = idle["Fighters"]![0]!["State"]!["RootReversal"]!["Contact"]!;
        // Damage a copy of the idle wire. It must be rejected before any controller runs.
        history["Frame"] = 0;
        history["Kind"] = (int)RootContactKind.Reversed;
        history["Raw"] = 1;
        history["Count"] = 1;
        Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(idle)));
        var pending = original[16].State;
        var saved = BattleCheckpoint.Write(pending);
        Assert.Throws<ArgumentException>(() => new BattleSimulation(plan.Roster).Step(pending, FrameInput.Empty(17)));
        Assert.Throws<ArgumentException>(() => BattleSimulation.ForRootReversal(Original(0, palette: 11))
            .Step(pending, FrameInput.Empty(17)));
        Assert.Throws<ArgumentException>(() => BattleSimulation.ForRootReversal(plan)
            .Step(new BattleSimulation(plan.Roster).Step(Birth(), FrameInput.Empty(0)).State, FrameInput.Empty(1)));
        foreach (var key in new[] { "Contact", "CodeOwner", "Pending", "HitPauseJumpIndex", "AnimationTime" })
        {
            var tree = JsonNode.Parse(saved)!;
            Assert.True(tree["Fighters"]![0]!["State"]!["RootReversal"]!.AsObject().Remove(key));
            var e = Record.Exception(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)));
            Assert.True(e is JsonException or ArgumentException);
        }
        Assert.Throws<ArgumentException>(() => BattleSimulation.ForRootReversal(Original(0, step: 2))
            .Step(pending, FrameInput.Empty(17)));
        var old = JsonNode.Parse(saved)!;
        var aged = old["Fighters"]![0]!["State"]!["RootReversal"]!["Contact"]!;
        aged["Raw"] = 2;
        aged["Count"] = 2;
        Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(old)));
        var wrong = JsonNode.Parse(saved)!;
        wrong["Fighters"]![0]!["State"]!["RootReversal"]!["HitPauseJumpIndex"] = 3;
        Assert.Throws<ArgumentException>(() => BattleSimulation.ForRootReversal(plan).Step(
            BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wrong)), FrameInput.Empty(17)));
        var bad = JsonNode.Parse(saved)!;
        bad["Fighters"]![0]!["State"]!["RootReversal"]!["Contact"]!["Count"] = 99;
        Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(bad)));
        var format = JsonNode.Parse(saved)!;
        format["Format"] = 1;
        Assert.Throws<JsonException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(format)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SameGlobalsReadGuardAndHitHistoryDuringStop(int seat)
    {
        var plan = Original(seat);
        foreach (bool block in new[] { false, true })
        {
            var sim = BattleSimulation.ForRootReversal(plan);
            var s = Birth();
            for (int t = 0; t <= 25; t++)
            {
                var b = block && t == 14 ? (seat == 0 ? InputBits.Right : InputBits.Left) : InputBits.None;
                var result = Step(plan, sim, s, Buttons(t, seat, t == 8 ? InputBits.HeavyPunch : 0, b));
                if (t == 14)
                    Assert.Single(result.Events, e => e.Type == (block ? BattleEventType.Blocked : BattleEventType.Hit));
                s = result.State;
                if (t is >= 14 and <= 24) Assert.False(s.Fighter(1 - seat).RootReversal!.Ctrl);
                var c = s.Fighter(seat).RootReversal!.Contact;
                if (t < 14) Assert.Equal(0, c.MoveContact);
                else
                {
                    int n = t == 25 ? 2 : 1;
                    Assert.Equal((block ? 0 : n, block ? n : 0, n, 0),
                        (c.MoveHit, c.MoveGuarded, c.MoveContact, c.MoveReversed));
                }
                var samples = result.RootTraces![seat].Gates.Where(g => g.List == -3).Select(g => g.Read).ToArray();
                int age = t <= 14 ? 0 : 1;
                Assert.Equal(new int?[] { block ? 0 : age, block ? age : 0, age, 0 }, samples);
            }
        }
    }
}
