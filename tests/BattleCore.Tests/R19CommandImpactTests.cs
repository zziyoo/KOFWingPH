using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19CommandImpactTests
{
    private const int Opening = 385;
    private static byte[] Slice(string folder, string file) => File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "../../../../../docs", "r19-root-command-" + folder, file + ".json"));

    internal static RootReversalPlan Plan(int seat, bool enabled = true, byte[]? custom = null,
        decimal outgoing = 1m, decimal incoming = 1m)
    {
        var birth = new SourceObjectPlan.CommandBirth(Slice("helper-source-birth", "slice"), 30, 356,
            Slice("projectile", "shot"), enabled ? custom ?? Slice("impact", "impact") : null);
        var jab = new MoveDefinition("Jab", "jab", 6, 1, 13, MoveAllowedStates.Standing,
            [new AttackDefinition(60, 40, 32, 30, damage: 78, hitstopFrames: 10, hitstunFrames: 12,
                groundKnockback: FixedPoint.FromFraction(15, 2), groundKnockbackFriction: 1)]);
        var peer = new MoveDefinition("Peer", "peer", 6, 1, 14, MoveAllowedStates.Standing,
            [new AttackDefinition(60, 40, 32, 30, damage: 10)]);
        var a = new FighterDefinition("North", [
            new CommandDefinition("jab", [], InputBits.LightPunch), birth.Command()], [jab], outgoingDamageMultiplier: outgoing);
        var b = new FighterDefinition("South", [new CommandDefinition("peer", [], InputBits.HeavyKick)], [peer], incomingDamageMultiplier: incoming);
        var bank = new RootBank(12, [new("Jab", 200, 200)], [new(1100, false, 1100)],
            minus1: [new RootBufferedRoute(19, 1100)], sourceBirth: birth);
        var other = new RootBank(1, [new("Peer", 100, 100)], []);
        return seat == 0 ? new(new(a, b), bank, other) : new(new(b, a), other, bank);
    }

    internal static BattleState Start(int seat) => new(0,
        [FighterState.Create(0, seat == 0 ? 1000 : 1200, -60, Facing.Right),
         FighterState.Create(1, seat == 1 ? 1000 : 1200, 20, Facing.Left)], BattleState.CurrentStateVersion);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FirstSettlement(int seat)
    {
        var sim = BattleSimulation.ForRootReversal(Plan(seat));
        var state = Start(seat);
        for (int i = 0; i <= Opening + 60; ++i)
        {
            int t = i - Opening;
            var next = sim.Step(state, R19CommandBirthTests.Input(i, t, seat, true));
            state = next.State;
            var trace = next.RootTraces![seat];
            if (t == 14)
            {
                Assert.Equal(1200,state.Fighter(1-seat).Health);
                Assert.Equal(0,Assert.Single(next.Events,e => e.Type == BattleEventType.Hit).Amount);
            }
            if (t == 15)
            {
                Assert.Equal(1125,state.Fighter(1-seat).Health);
                Assert.DoesNotContain(next.Events,e => e.Type == BattleEventType.Hit);
            }
            if (t == 39) Assert.Contains(new RootGate(-1, 19, "command-expired", 30), trace.Gates);
            if (t == 52) Assert.Equal(new[] {"1100#2", "1100#3", "1100#4", "helper:10000",
                "helper:31250", "projectile:check"}, trace.Path.TakeLast(6));
            var owner = state.Fighter(seat);
            var peer = state.Fighter(1-seat);
            if (t == 59)
            {
                Assert.True(trace.LaunchCheck!.Value.Overlap);
                Assert.Equal((1125, 15, 109), (peer.Health, peer.Power, owner.Power));
                Assert.True(peer.RootReversal!.Pending);
                Assert.Empty(next.Events);
            }
            if (t == 60)
            {
                Assert.Equal((1018, 30, 211), (peer.Health, peer.Power, owner.Power));
                Assert.Equal(5000, peer.RootReversal!.Number);
                Assert.Equal(1, peer.RootReversal.Time);
                Assert.Equal(5012, peer.RootReversal.Animation);
                var hit = Assert.Single(next.Events);
                Assert.Equal((BattleEventType.ProjectileHit, seat, 1-seat, 107, 1100),
                    (hit.Type, hit.SourceFighterId, hit.TargetFighterId, hit.Amount, hit.ProjectileId));
            }
        }
    }

    private static object Actor(FighterState f, int shake)
    {
        var s = f.RootReversal!;
        // These AIR durations are checked by the archive audit. The probe
        // maps physical P1/P2 to the root instance IDs allocated at opening.
        int[] ticks = s.Animation switch {
            1100 => [1,2,3,2,2,2,2,3,5,4,5,5,3],
            0 => [10,10,11,13,13,11,10,16,10,10,10,10,10,10,10],
            5012 => [2,10],
            _ => throw new InvalidOperationException()
        };
        int index = 0, clock = s.AnimationTime;
        while (clock >= ticks[index]) clock -= ticks[index++];
        return new {
            id = 56 + f.Id, state = s.Number, time = s.Time, ctrl = s.Ctrl, pending = s.Pending,
            anim = s.Animation, elem = index + 1, animTime = s.AnimationTime - ticks.Sum(),
            hp = f.Health, meter = f.Power, hitPause = f.HitstopRemainingFrames, shake,
            moveContact = s.Contact.MoveContact, moveHit = s.Contact.MoveHit, moveGuarded = s.Contact.MoveGuarded
        };
    }

    private static object Project(BattleState state, int t, int seat)
    {
        var owner = state.Fighter(seat);
        var cmd = owner.RootReversal!.SourceCommands!;
        var live = cmd.Impact!;
        var hit = live.Receipt;
        var queue = live.Reaction is { Pending: true } r ? r : null;
        var shot = cmd.Launch is {} flight && live.Payload is {} payload && flight.Projectile is {} p ? new {
            owner = 56 + p.Owner, id = p.Id, age = flight.Age,
            x = (p.X - owner.PositionX).ToIntTruncated() * (int)p.Facing, y = p.Y,
            status = hit == null ? 0 : 1, hits = p.RemainingHits, vx = hit?.Velocity ?? 4,
            anim = p.Animation, action = hit?.Action ?? p.Animation, hitPause = 0,
            active = p.RemainingHits > 0, ratio = payload.Ratio, hit = payload.Hit, guard = payload.Guard
        } : null;
        return new {
            t, root = Actor(owner, 0), peer = Actor(state.Fighter(1-seat), live.Reaction?.Shake ?? 0),
            shot, damage = queue?.Damage ?? 0, get = queue?.Get ?? 0, give = queue?.Give ?? 0,
            spark = hit is { Time: 0 } ? hit.Spark : 0, ratio = live.Random.V50, passive = live.Passive,
            pcid = hit?.Id ?? 0, pctime = hit?.Time ?? -1, pctype = hit?.Type ?? 0
        };
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LiveCheckpointAndFirstContactMatchTheEngine(int seat)
    {
        var plan = Plan(seat);
        var sim = BattleSimulation.ForRootReversal(plan);
        var state = Start(seat);
        var rows = new List<object>();
        for (int i = 0; i <= Opening + 60; ++i)
        {
            int t = i - Opening;
            var input = R19CommandBirthTests.Input(i, t, seat, true);
            var wire = BattleCheckpoint.Write(state);
            var replay = BattleSimulation.ForRootReversal(plan).Step(BattleCheckpoint.Read(wire), input);
            var next = sim.Step(state, input);
            state = next.State;
            Assert.Equal(BattleCheckpoint.Write(state), BattleCheckpoint.Write(replay.State));
            Assert.Equal(next.Events, replay.Events);
            Assert.Equal(JsonSerializer.Serialize(next.RootTraces), JsonSerializer.Serialize(replay.RootTraces));
            var owner = state.Fighter(seat);
            var peer = state.Fighter(1-seat);
            var cmd = owner.RootReversal!.SourceCommands!;
            var trace = next.RootTraces![seat];
            Assert.Empty(state.Projectiles);
            Assert.Equal(0, peer.HitstopRemainingFrames);
            if (t == 14)
            {
                Assert.Equal((1200, 0, 16, 10), (peer.Health, peer.Power, owner.Power, owner.HitstopRemainingFrames));
                Assert.True(peer.RootReversal!.Pending);
                Assert.Equal(11, cmd.Impact!.Reaction!.Shake);
            }
            if (t == 15) Assert.Equal((1125,15,75,5010), (peer.Health,peer.Power,owner.Power,peer.RootReversal!.Animation));
            if (t >= 35)
                Assert.InRange(Math.Abs(peer.PositionX.ToDouble() - (seat == 0 ? 50.95014 : -90.95015)), 0, .0004);
            if (t == 39)
            {
                Assert.Equal(0, cmd.Parent(seat));
                Assert.Equal(new RootParentWrite(10000, 0), Assert.Single(trace.ParentWrites!));
                Assert.Equal(10, cmd.Objects.ReadUnique(seat, 31250, "var(2)").Value);
            }
            Assert.Equal(t is 39 or 52, trace.Sound != null);
            if (t < 39) continue;
            Assert.Equal(t is >= 52 and <= 59, trace.LaunchCheck.HasValue);
            Assert.Equal(t == 59, trace.LaunchCheck?.Overlap == true);
            if (t == 59) Assert.Equal(new[] { "projectile:check", "projectile:queue", "spark:8003" },
                trace.Path.TakeLast(3));
            if (t == 60)
            {
                Assert.Equal(new[] { "power:passive", "1100", "power:owner", "helper:10000", "helper:31250", "projectile:retire" },
                    trace.Path.TakeLast(6));
                Assert.Equal(new[] { "I5000", "5000", "damage:peer", "shake:peer", "power:peer" },
                    next.RootTraces[1-seat].Path.TakeLast(5));
            }
            rows.Add(Project(state, t, seat));
        }
        Assert.Throws<NotSupportedException>(() => sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)), FrameInput.Empty(state.Frame)));
        // The archived projection is never an input to the duel.
        var actual = JsonSerializer.SerializeToUtf8Bytes(rows);
        if (Environment.GetEnvironmentVariable("NEWKOF_D12_NATIVE") is {} folder)
        {
            var native = JsonNode.Parse(File.ReadAllBytes(Path.Combine(folder, $"parent{seat+1}.json")))!.AsArray();
            var got = JsonNode.Parse(actual)!.AsArray();
            Assert.Equal(native.Count, got.Count);
            for (int i = 0; i < got.Count; i++)
                Assert.True(JsonNode.DeepEquals(native[i], got[i]), $"t{i+39}: {native[i]} vs {got[i]}");
        }
        var entry = JsonNode.Parse(Slice("impact", "native"))!["results"]!.AsArray().Single(row =>
            row!["case"]!.GetValue<string>() == "parent" && row["seat"]!.GetValue<int>() == seat+1)!;
        Assert.Equal(entry["projection"]!.GetValue<string>(),
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(actual)).ToLowerInvariant());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Q3ImpactDoesNotInferUnmeasuredDamageCurves(int seat)
    {
        Assert.Throws<NotSupportedException>(() => Plan(seat, outgoing: 0.5m));
        Assert.Throws<NotSupportedException>(() => Plan(seat, incoming: 1.5m));
        Assert.Throws<NotSupportedException>(() => Plan(seat, outgoing: 0.5m, incoming: 2m));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Q3ImpactChangesSchemaOnLaunchAndPreservesReceipt(int seat)
    {
        var plan = Plan(seat);
        BattleStepResult Step(BattleState state) =>
            BattleSimulation.ForRootReversal(plan).Step(state, FrameInput.Empty(state.Frame));
        var before = Through(seat, 51);
        QCheckpointTests.Check(before, "Q3/D/Impact", Step, historicalFormat: 28185722880001L);
        var pending = Through(seat, 59);
        QCheckpointTests.Check(pending, "Q3/D/Impact+Launch", Step, historicalFormat: 38923141120001L);
        var bad = JsonNode.Parse(BattleCheckpoint.Write(pending))!;
        bad["RootSchema"] = "Q1/D/RootReversal+SourceCommands";
        Assert.Throws<JsonException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(bad)));
    }

    [Theory]
    [InlineData(0,14)]
    [InlineData(1,14)]
    [InlineData(0,15)]
    [InlineData(1,15)]
    [InlineData(0,37)]
    [InlineData(1,37)]
    [InlineData(0,38)]
    [InlineData(1,38)]
    public void Q3RejectsAChangedJabOrInventedContactAge(int seat, int t)
    {
        var state = Through(seat,t);
        var save = BattleCheckpoint.Write(state);
        var expected = state.Fighter(seat).RootReversal!.Contact;
        Assert.Equal(RootContactKind.Hit,expected.Kind);
        Assert.Equal(t switch { 14 or 15 => 1, 37 => 14, _ => 0 },expected.Count);
        foreach (var bytes in new[] { save, BattleCheckpoint.WriteHistorical(state) })
        {
            var wire = JsonNode.Parse(bytes)!;
            var contact = wire["Fighters"]![seat]!["State"]!["RootReversal"]!["Contact"]!;
            if (t==14)
            {
                var stale = wire.DeepClone();
                stale["Fighters"]![seat]!["State"]!["HitConfirmFrame"] = expected.Frame-1;
                Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(stale)));
                contact["Kind"] = (int)RootContactKind.Guarded;
            }
            else
            {
                int forged = t == 37 ? 13 : t == 15 ? 2 : 1;
                contact["Raw"] = forged;
                contact["Count"] = forged;
            }
            Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire)));
        }
    }

    private static BattleState Through(int seat, int t, bool enabled = true)
    {
        var sim = BattleSimulation.ForRootReversal(Plan(seat, enabled));
        var state = Start(seat);
        for (int i = 0; i <= Opening + t; ++i)
            state = sim.Step(state, R19CommandBirthTests.Input(i, i-Opening, seat, true)).State;
        return state;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LegacyGateAndUnprovedVariantsRemainAtomic(int seat)
    {
        var sim = BattleSimulation.ForRootReversal(Plan(seat));
        var old = BattleSimulation.ForRootReversal(Plan(seat, false));
        var before = Through(seat, 58, false);
        Assert.Contains("Contact requires", Assert.Throws<NotSupportedException>(() =>
            old.Step(before, FrameInput.Empty(before.Frame))).Message);
        Assert.Throws<ArgumentException>(() => sim.Step(before, FrameInput.Empty(before.Frame)));
        var after = Through(seat, 59);
        Assert.Throws<ArgumentException>(() => old.Step(after, FrameInput.Empty(after.Frame)));
        var initial = Start(seat);
        Assert.Throws<NotSupportedException>(() => sim.Step(new(0, [initial.Fighter(0),
            initial.Fighter(1) with { PositionX = -10 }], initial.StateVersion), FrameInput.Empty(0)));
        foreach (int t in new[] {15, 38, 40, 59, 60})
        {
            var prior = Through(seat, t-1);
            var bytes = BattleCheckpoint.Write(prior);
            var key = t == 40 ? InputBits.Up : seat == 0 ? InputBits.Right : InputBits.Left;
            var input = t == 15 ? R19CommandBirthTests.Input(prior.Frame, t, seat, false) :
                new FrameInput(prior.Frame, seat == 0 ? 0 : key, seat == 0 ? key : 0);
            Assert.Throws<NotSupportedException>(() => sim.Step(prior, input));
            Assert.Equal(bytes, BattleCheckpoint.Write(prior));
        }
        var boundary = Through(seat, 51);
        foreach (var freeze in new[] {
            new BattleState(boundary.Frame, boundary.Fighters, boundary.StateVersion, superPause: new(1-seat,7,0)),
            new BattleState(boundary.Frame, boundary.Fighters, boundary.StateVersion,
                scriptedPause: new(seat == 0 ? 0 : 7, seat == 0 ? 7 : 0, true))
        }) Assert.Throws<NotSupportedException>(() => sim.Step(freeze, FrameInput.Empty(freeze.Frame)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RejectTamperedQueueMeterSpentSlotAndAnimation(int seat)
    {
        var before = Through(seat, 58);
        var sim = BattleSimulation.ForRootReversal(Plan(seat));
        var pending = sim.Step(before, FrameInput.Empty(before.Frame)).State;
        var paid = sim.Step(pending, FrameInput.Empty(pending.Frame)).State;
        static JsonNode Fighter(JsonNode n, int id) => n["Fighters"]![id]!["State"]!;
        JsonNode Root(JsonNode n) => Fighter(n,seat)["RootReversal"]!;
        JsonNode Cmd(JsonNode n) => Root(n)["SourceCommands"]!;
        JsonNode Impact(JsonNode n) => Cmd(n)["Impact"]!;
        foreach (var state in new[] {before,pending,paid})
        {
            var bytes = BattleCheckpoint.Write(state);
            void Reject(Action<JsonNode> change)
            {
                var wire = JsonNode.Parse(bytes)!;
                change(wire);
                var err = Record.Exception(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire)));
                Assert.True(err is ArgumentException or JsonException or InvalidOperationException, err?.ToString() ?? "Accepted altered history");
            }
            Reject(n => n["Format"] = 17448304640001L);
            Reject(n => Fighter(n,seat)["Power"] = 100);
            Reject(n => Fighter(n,seat)["MaxModeRemainingFrames"] = 2);
            Reject(n => Fighter(n,1-seat)["Health"] = 1000);
            Reject(n => Fighter(n,1-seat)["RootReversal"]!["AnimationTime"] = 45);
            Reject(n => Cmd(n)["Objects"]!["Instances"]![1]!["Execution"]!["Variables"]!["var(2)"] = 9);
            Reject(n => Cmd(n)["Launch"]!["Projectile"] = null);
            Reject(n => Impact(n)["Payload"]!["Hit"] = 106);
            Reject(n => Impact(n)["Payload"]!["Ratio"] = 95);
            Reject(n => Impact(n)["Payload"]!["Guard"] = 11);
            if (state == before) continue;
            Reject(n => Impact(n)["Reaction"]!["Shake"] = 1);
            Reject(n => Impact(n)["Reaction"]!["Get"] = 200);
            Reject(n => Impact(n)["Reaction"]!["Pending"] = state == paid);
            Reject(n => Impact(n)["Receipt"]!["Target"] = seat);
            Reject(n => Impact(n)["Receipt"]!["Action"] = 0);
            Reject(n => Impact(n)["Receipt"]!["Time"] = 2);
            Reject(n => Cmd(n)["Launch"]!["Projectile"]!["RemainingHits"] = 1);
        }
    }

    [Fact]
    public void RejectAdjustedOrUnbackedPrograms()
    {
        foreach (var (key,value) in new (string,object)[] {
            ("hitPause", 0), ("meterGain", 200), ("guardDivisor", 100), ("removeOnContact", false),
            ("jabMeterGain", 0), ("commonSha256", "edited"), ("shotSha256", "other"),
            ("damage", 107), ("ratio", 96), ("dependencyClosed", true), ("finalLinked", true) })
        {
            var tree = JsonNode.Parse(Slice("impact", "impact"))!;
            tree[key] = JsonValue.Create(value);
            Assert.Throws<ArgumentException>(() => Plan(0, custom: JsonSerializer.SerializeToUtf8Bytes(tree)));
        }
        Assert.Throws<ArgumentException>(() => new SourceObjectPlan.CommandBirth(
            Slice("helper-source-birth","slice"), 30, 356, impact: Slice("impact", "impact")));
    }
}
