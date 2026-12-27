using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19CommandShotTests
{
    private const int Opening = 385;
    private static readonly string Docs = Path.Combine(AppContext.BaseDirectory,
        "../../../../../docs/r19-root-command-projectile");
    private static byte[] Shot() => File.ReadAllBytes(Environment.GetEnvironmentVariable("NEWKOF_D11_SLICE")
        ?? Path.Combine(Docs, "shot.json"));

    private static RootReversalPlan Plan(int seat, bool launch = true, bool close = false) =>
        R19CommandBirthTests.Plan(seat, launch: launch ? Shot() : null,
            knockback: close ? FixedPoint.Zero : FixedPoint.FromFraction(15, 2));

    private static BattleState Start()
    {
        // Same 80-unit gap as D10. The authored jab moves the peer via normal
        // ground knockback. No native post-hit transform is supplied to Step.
        const int left = -60;
        return new(0, [FighterState.Create(0, 1000, left, Facing.Right),
            FighterState.Create(1, 1000, left + 80, Facing.Left)], BattleState.CurrentStateVersion);
    }

    private static BattleState Through(BattleSimulation sim, int seat, int t)
    {
        var state = Start();
        for (int frame = 0; frame <= Opening + t; frame++)
            state = sim.Step(state, R19CommandBirthTests.Input(frame, frame-Opening, seat, true)).State;
        return state;
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void StopDefersWholeLaunchWhileBothChildrenAdvance(int seat, bool super)
    {
        var plan = Plan(seat);
        var sim = BattleSimulation.ForRootReversal(plan);
        var before = Through(sim, seat, 51);
        var pause = new ScriptedPauseState(seat == 0 ? 0 : 7, seat == 0 ? 7 : 0, true);
        var stop = new SuperPauseState(1-seat, 7, 0) { EndCommandBufferFrames = 2 };
        // External host stop at the same boundary as the native control.
        // No launch or character-variable history is supplied to Step.
        var state = new BattleState(before.Frame, before.Fighters, before.StateVersion, before.Round,
            roundTimerRemainingFrames: before.RoundTimerRemainingFrames,
            scriptedPause: super ? default : pause, superPause: super ? stop : default);
        var original = before.Fighter(seat).RootReversal!;
        var born = original.SourceCommands!.Objects.Instances;
        for (int elapsed = 1; elapsed <= 7; elapsed++)
        {
            var input = FrameInput.Empty(state.Frame);
            var replay = BattleSimulation.ForRootReversal(plan).Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)), input);
            var next = sim.Step(state, input);
            Assert.Empty(next.Events);
            Assert.Equal(BattleCheckpoint.Write(next.State), BattleCheckpoint.Write(replay.State));
            state = next.State;
            var root = state.Fighter(seat).RootReversal!;
            var cmd = root.SourceCommands!;
            Assert.Equal((1100, 13, 13), (root.Number, root.Time, root.AnimationTime));
            Assert.Equal(new CommandLaunchHold(super, elapsed), cmd.LaunchHold);
            Assert.Null(cmd.Launch);
            Assert.Equal(0, cmd.Parent(seat));
            for (int i = 0; i < 2; ++i)
            {
                var child = cmd.Objects.Instances[i];
                Assert.Equal(born[i].StateTicks + elapsed, child.StateTicks);
                var grant = born[i].PauseClock!.Value;
                Assert.Equal(new SourceHelperClock(grant.PauseRemaining - (super ? 0 : elapsed),
                    grant.SuperRemaining - (super ? elapsed : 0)), child.PauseClock);
            }
        }
        var resumed = sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)), FrameInput.Empty(state.Frame));
        Assert.Equal(new RootSoundRequest(seat, 1100, 2, 4, 5, -1), resumed.RootTraces![seat].Sound);
        Assert.Equal(1, resumed.State.Fighter(seat).RootReversal!.SourceCommands!.Launch!.Age);
        Assert.Null(sim.Step(resumed.State, FrameInput.Empty(resumed.State.Frame)).RootTraces![seat].Sound);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void OpeningThroughFlightRestoresEveryPhysicalTick(int seat, bool motion)
    {
        var plan = Plan(seat);
        var sim = BattleSimulation.ForRootReversal(plan);
        var state = Start();
        var rows = new List<object>();
        for (int i = 0; i <= Opening + 58; i++)
        {
            int t = i - Opening;
            var input = R19CommandBirthTests.Input(i, t, seat, motion);
            var snapshot = BattleCheckpoint.Write(state);
            var replay = BattleSimulation.ForRootReversal(plan).Step(BattleCheckpoint.Read(snapshot), input);
            var next = sim.Step(state, input);
            Assert.Equal(BattleCheckpoint.Write(next.State), BattleCheckpoint.Write(replay.State));
            Assert.Equal(next.Events, replay.Events);
            Assert.Equal(JsonSerializer.Serialize(next.RootTraces), JsonSerializer.Serialize(replay.RootTraces));

            var trace = next.RootTraces![seat];
            var actor = next.State.Fighter(seat);
            var root = actor.RootReversal!;
            var cmd = root.SourceCommands!;
            var flight = cmd.Launch;
            Assert.Null(next.State.Fighter(1-seat).RootReversal!.SourceCommands);
            Assert.Empty(next.State.Projectiles);
            Assert.Equal(state.NextProjectileId, next.State.NextProjectileId);
            if (t == 14) Assert.Contains(next.Events, e => e.Type == BattleEventType.Hit);
            if (motion && t == 39)
            {
                Assert.Contains(new RootGate(-1, 19, "command-expired", 30), trace.Gates);
                Assert.Equal(0, cmd.Parent(seat));
                Assert.Equal(new RootSoundRequest(seat, 1100, 1, 1, 3, -1), trace.Sound);
            }
            else if (motion && t == 52)
            {
                Assert.Equal(new RootSoundRequest(seat, 1100, 2, 4, 5, -1), trace.Sound);
                Assert.Equal(new[] { "1100#2", "1100#3", "1100#4", "helper:10000",
                    "helper:31250", "projectile:check" }, trace.Path.TakeLast(6));
            }
            else Assert.Null(trace.Sound);
            Assert.Equal(motion && t >= 52, flight != null);
            Assert.Equal(flight == null ? 0 : 1, trace.Path.Count(p => p == "projectile:check"));
            Assert.Equal(flight != null, trace.LaunchCheck.HasValue);
            if (flight != null)
            {
                Assert.Equal(new CommandLaunchCheck(1-seat, flight.Projectile.X, false), trace.LaunchCheck);
                Assert.Equal((seat, seat, 385 + 52, t - 51),
                    (flight.Projectile.Owner, flight.Effect.Owner, flight.Projectile.Born, flight.Age));
                Assert.Equal(actor.Facing, flight.Projectile.Facing);
                Assert.Equal((27 * (int)actor.Facing, 4), (flight.Effect.OffsetX, flight.Effect.OffsetY));
                Assert.Equal(0, root.Contact.MoveContact);
                Assert.Equal(state.Fighter(1-seat).Health, next.State.Fighter(1-seat).Health);
            }
            if (t >= 39)
            {
                Assert.Equal((i+1, i+1-29), (cmd.Objects.Instances[0].StateTicks, cmd.Objects.Instances[1].StateTicks));
                Assert.Equal(motion ? 1100 : 0, root.Number);
                Assert.Equal(0, cmd.CommandRemaining);
                if (motion && t == 39)
                    Assert.Equal(new RootParentWrite(10000, 0), Assert.Single(trace.ParentWrites!));
                else Assert.Empty(trace.ParentWrites!);
                rows.Add(Project(t, actor, trace, next));
            }
            state = next.State;
        }
        if (motion)
        {
            var error = RejectStep(sim, state);
            Assert.Contains("Contact requires", error.Message);
        }
        CheckWitness(motion ? "parent" : "late", seat, rows);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Q3FlightIsDistinctFromAnImpact(int seat)
    {
        var plan = Plan(seat);
        var flight = Through(BattleSimulation.ForRootReversal(plan), seat, 52);
        QCheckpointTests.Check(flight, "Q3/D/Launch",
            state => BattleSimulation.ForRootReversal(plan).Step(state, FrameInput.Empty(state.Frame)),
            historicalFormat: 17448304640001L);
    }

    private static NotSupportedException RejectStep(BattleSimulation sim, BattleState state)
    {
        var bytes = BattleCheckpoint.Write(state);
        var failure = Assert.Throws<NotSupportedException>(() => sim.Step(state, FrameInput.Empty(state.Frame)));
        Assert.Equal(bytes, BattleCheckpoint.Write(state));
        return failure;
    }

    private static object Project(int t, FighterState actor, RootTrace trace, BattleStepResult next)
    {
        var root = actor.RootReversal!;
        var launch = root.SourceCommands!.Launch;
        int X(FixedPoint pos) => (pos-actor.PositionX).ToIntTruncated() * (int)actor.Facing;
        var impact = next.Events.Where(ev => ev.Type is BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked)
            .Select(ev => (int?)(ev.Type == BattleEventType.ProjectileHit ? 1 : 2)).SingleOrDefault();
        return new {
            t, time = root.Number == 1100 ? root.Time - 1 : (int?)null,
            body = trace.Path.Where(p => p.StartsWith("1100#", StringComparison.Ordinal))
                .Select(p => int.Parse(p[5..])).ToArray(),
            sound = trace.Sound is {} s ? new[] {s.Group, s.Number, s.Channel} : null,
            projectile = launch?.Projectile is {} p ? new[] {p.Id, X(p.X), p.Y, p.Animation, launch.Age, p.RemainingHits} : null,
            effect = launch?.Effect is {} e ? new[] {e.Id, X(e.X), e.Y, e.Animation, launch.Age} : null,
            check = trace.LaunchCheck?.Overlap, impact
        };
    }

    private static void CheckWitness(string trial, int seat, List<object> rows)
    {
        var actual = JsonSerializer.SerializeToUtf8Bytes(rows);
        if (Environment.GetEnvironmentVariable("NEWKOF_D11_NATIVE") is {} folder)
        {
            var path = Path.Combine(folder, $"{trial}{seat+1}.json");
            var expected = JsonNode.Parse(File.ReadAllBytes(path))!.AsArray();
            var got = JsonNode.Parse(actual)!.AsArray();
            for (int i = 0; i < got.Count; i++)
                Assert.True(JsonNode.DeepEquals(expected[i], got[i]), $"First drift {trial} t{i+39}: {expected[i]} vs {got[i]}");
        }
        var document = JsonNode.Parse(File.ReadAllBytes(Path.Combine(Docs, "native.json")))!;
        var sample = document["results"]!.AsArray().Single(s =>
            s!["case"]!.GetValue<string>() == trial && s["seat"]!.GetValue<int>() == seat + 1)!;
        Assert.Equal(sample["coreSha256"]!.GetValue<string>(),
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(actual)).ToLowerInvariant());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void NoPartialCommitOrBorrowedLaunch(int seat)
    {
        var plan = Plan(seat);
        var sim = BattleSimulation.ForRootReversal(plan);
        var before = Through(sim, seat, 51);
        Assert.Null(before.Fighter(seat).RootReversal!.SourceCommands!.Launch);
        var old = BattleSimulation.ForRootReversal(Plan(seat, launch: false));
        Assert.Throws<ArgumentException>(() => old.Step(before, FrameInput.Empty(before.Frame)));
        RejectStep(old, Through(old, seat, 51));

        var close = BattleSimulation.ForRootReversal(Plan(seat, close: true));
        RejectStep(close, Through(close, seat, 51));
        var next = sim.Step(before, FrameInput.Empty(before.Frame)).State;
        var bytes = BattleCheckpoint.Write(next);
        foreach (var change in new Action<JsonNode>[] {
            n => n["Age"] = 2,
            n => n["CheckedPeerX"] = null,
            n => n["Projectile"]!["RemainingHits"] = 0,
            n => n["Projectile"]!["Owner"] = 1 - seat,
            n => n["Projectile"]!["Born"] = next.Frame,
            n => n["Projectile"]!["Facing"] = 0,
            n => n["Projectile"]!["Id"] = 31250,
            n => n["Projectile"]!["Animation"] = 8111,
            n => n["Effect"]!["Owner"] = 1 - seat,
            n => n["Effect"]!["OwnPal"] = false,
            n => n["Effect"] = null
        })
        {
            var wire = JsonNode.Parse(bytes)!;
            change(wire["Fighters"]![seat]!["State"]!["RootReversal"]!["SourceCommands"]!["Launch"]!);
            Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire)));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RestoreCannotMovePeerPastAnEarlierOverlap(int seat)
    {
        var sim = BattleSimulation.ForRootReversal(Plan(seat));
        var state = Through(sim, seat, 57);
        var bytes = BattleCheckpoint.Write(state);
        var wire = JsonNode.Parse(bytes)!;
        var actor = wire["Fighters"]![seat]!["State"]!;
        var peer = wire["Fighters"]![1-seat]!["State"]!;
        var cmd = actor["RootReversal"]!["SourceCommands"]!;
        // At age six the back of the projectile is 60. A peer at 39 has
        // a hurt edge at 60. Moving forward first would miss the touch.
        long x = state.Fighter(seat).PositionX.RawValue + 39 * FixedPoint.Scale * (int)state.Fighter(seat).Facing;
        peer["PositionX"] = x;
        Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire)));
        cmd["Launch"]!["CheckedPeerX"] = x;
        Assert.Throws<ArgumentException>(() =>
            sim.Step(BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire)), FrameInput.Empty(state.Frame)));

        wire = JsonNode.Parse(bytes)!;
        var contact = wire["Fighters"]![seat]!["State"]!["RootReversal"]!["Contact"]!;
        contact["Raw"] = 1;
        contact["Count"] = 1;
        Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire)));
        Assert.Throws<NotSupportedException>(() => sim.Step(state, new FrameInput(state.Frame, InputBits.Left, 0)));
        RejectStep(sim, new BattleState(state.Frame, state.Fighters, state.StateVersion,
            scriptedPause: new ScriptedPauseState(0, 7, true)));
        RejectStep(sim, new BattleState(state.Frame, state.Fighters, state.StateVersion, roundTimerRemainingFrames: 1));
    }

    [Fact]
    public void RejectsEditedOperandsOrInventedImpact()
    {
        foreach (var (key, value) in new (string, object)[] {
            ("triggerTime", 12), ("element", 8), ("projectileId", 12000), ("soundNumber", 3),
            ("counterSha256", "other"), ("ownPal", false), ("dependencyClosed", true),
            ("power", 100), ("finalLinked", true), ("damage", 107) })
        {
            var json = JsonNode.Parse(Shot())!;
            json[key] = JsonValue.Create(value);
            Assert.Throws<ArgumentException>(() => R19CommandBirthTests.Plan(0, launch: JsonSerializer.SerializeToUtf8Bytes(json)));
        }
    }
}
