using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class R19CommandBranchTests
{
    // Translate elapsed physical animation ticks to the observer's AIR
    // element and AnimTime. A final -1 is an indefinite hold.
    private static object Actor(FighterState f, int shake, bool authored)
    {
        var s = f.RootReversal!;
        int[] ticks = s.Animation switch {
            1100 => [1,2,3,2,2,2,2,3,5,4,5,5,3],
            0 when authored => [-1],
            0 => [10,10,11,13,13,11,10,16,10,10,10,10,10,10,10],
            40 => [3], 41 => [5,7,10,7,-1],
            120 => [1,1], 130 or 150 => [-1],
            5000 => [2,6], 5005 => [3,-1], 5012 => [2,10],
            _ => throw new InvalidOperationException()
        };
        int index = 0, clock = s.AnimationTime;
        while (ticks[index] > 0 && clock >= ticks[index])
        {
            clock -= ticks[index++];
            if (index == ticks.Length) index = 0;
        }
        return new {
            id = 56 + f.Id, state = s.Number, time = s.Time, ctrl = s.Ctrl, pending = s.Pending,
            anim = s.Animation, elem = index + 1, animTime = s.AnimationTime - (ticks[^1] < 0 ? -1 : ticks.Sum()),
            hp = f.Health, meter = f.Power, hitPause = f.HitstopRemainingFrames, shake,
            moveContact = s.Contact.MoveContact, moveHit = s.Contact.MoveHit, moveGuarded = s.Contact.MoveGuarded
        };
    }

    private static object Observe(BattleState state, int t, int seat, bool authored)
    {
        var owner = state.Fighter(seat);
        var cmd = owner.RootReversal!.SourceCommands!;
        var live = cmd.Impact!;
        var hit = live.Receipt;
        var queue = live.Reaction is { Pending: true } r ? r : null;
        var shot = cmd.Launch is {} flight && live.Payload is {} payload && flight.Projectile is {} p &&
            live.Branch!.Tail is {} tail ? new {
            owner = 56 + p.Owner, id = p.Id, age = flight.Age,
            x = (p.X - owner.PositionX).ToIntTruncated() * (int)p.Facing, y = p.Y,
            status = tail.Status, hits = p.RemainingHits, vx = hit?.Velocity ?? 4, anim = p.Animation,
            action = tail.Action, hitPause = 0, active = tail.CanCollide,
            ratio = payload.Ratio, hit = payload.Hit, guard = payload.Guard
        } : null;
        return new {
            t, root = Actor(owner, 0, false), peer = Actor(state.Fighter(1-seat), live.Reaction?.Shake ?? 0, authored),
            shot, damage = queue?.Damage ?? 0, get = queue?.Get ?? 0, give = queue?.Give ?? 0,
            spark = hit is { Time: 0 } ? hit.Spark : 0, ratio = live.Random.V50, passive = live.Passive,
            pcid = hit?.Id ?? 0, pctime = hit?.Time ?? -1, pctype = hit?.Type ?? 0
        };
    }

    private static void Verify(int seat, string name, List<object> rows, bool rng)
    {
        byte[] actual = JsonSerializer.SerializeToUtf8Bytes(rows);
        if (Environment.GetEnvironmentVariable(rng ? "NEWKOF_D13_CHECK" : "NEWKOF_D12_NATIVE") is {} folder)
        {
            var observed = JsonNode.Parse(File.ReadAllBytes(Path.Combine(folder, $"{name}{seat+1}.json")))!.AsArray();
            var got = JsonNode.Parse(actual)!.AsArray();
            Assert.Equal(observed.Count, got.Count);
            for (int i = 0; i < got.Count; i++)
                Assert.True(JsonNode.DeepEquals(observed[i], got[i]), $"{name} #{i}: {observed[i]} vs {got[i]}");
        }
        var table = rng ? JsonNode.Parse(Slice("first-hit", "random"))! :
            JsonNode.Parse(Slice("impact", "native"))!["results"]!;
        var entry = table.AsArray().Single(row =>
            row!["case"]!.GetValue<string>() == name && row["seat"]!.GetValue<int>() == seat+1)!;
        Assert.Equal(entry[rng ? "coreSha256" : "projection"]!.GetValue<string>(),
            Convert.ToHexString(SHA256.HashData(actual)).ToLowerInvariant());
    }

    [Theory]
    [InlineData(0, "near")]
    [InlineData(1, "near")]
    [InlineData(0, "nearGuard")]
    [InlineData(1, "nearGuard")]
    [InlineData(0, "control")]
    [InlineData(1, "control")]
    [InlineData(0, "pause")]
    [InlineData(1, "pause")]
    [InlineData(0, "super")]
    [InlineData(1, "super")]
    [InlineData(0, "miss")]
    [InlineData(1, "miss")]
    [InlineData(0, "nearWall")]
    [InlineData(1, "nearWall")]
    [InlineData(0, "nearGuardWall")]
    [InlineData(1, "nearGuardWall")]
    public void EveryTickRestoresAndMatchesNative(int seat, string name)
    {
        var plan = Plan(seat, name);
        var sim = BattleSimulation.ForRootReversal(plan);
        var state = Start(seat, name);
        bool wall = name.EndsWith("Wall", StringComparison.Ordinal);
        var observed = new List<object>();
        var rolls = new List<object>();
        int entry = Near(name) ? 22 : 39;
        int launch = entry + 13 + (name is "pause" or "super" ? 7 : 0);
        int paid = 0;
        for (int i = 0; i <= Opening + End(name); ++i)
        {
            int t = i - Opening;
            var input = Input(seat, name, i);
            var wire = BattleCheckpoint.Write(state);
            var next = sim.Step(state, input);
            var replay = BattleSimulation.ForRootReversal(plan).Step(BattleCheckpoint.Read(wire), input);
            state = next.State;
            Assert.Equal(BattleCheckpoint.Write(state), BattleCheckpoint.Write(replay.State));
            Assert.Equal(next.Events, replay.Events);
            Assert.Equal(JsonSerializer.Serialize(next.RootTraces), JsonSerializer.Serialize(replay.RootTraces));
            var shooter = state.Fighter(seat);
            var target = state.Fighter(1-seat);
            var cmd = shooter.RootReversal!.SourceCommands!;
            var trace = next.RootTraces?[seat];
            var live = cmd.Impact!;
            var cursor = live.Random;
            int Timer(int index) => index < cmd.Objects.Instances.Count
                ? cmd.Objects.Instances[index].Execution.Variables.GetValueOrDefault("var(2)") : 0;
            rolls.Add(new[] { i,cursor.Seed,cursor.Draws,cursor.V50,cursor.V35,cursor.PeerState,
                cursor.PeerTime,cursor.AiAge,cursor.Parent30,cmd.Parent(seat),Timer(0),Timer(1) });
            Assert.Empty(state.Projectiles);
            Assert.Equal(0, target.HitstopRemainingFrames);
            if (wall)
            {
                int sign = (int)shooter.Facing;
                Assert.Equal(145*sign,target.PositionX.ToIntTruncated());
                double x = 95;
                for (double v = 5.5/.7, k = 22; k <= t && v >= 1; k++, v *= .7) x -= v;
                Assert.InRange(Math.Abs(shooter.PositionX.ToDouble()*sign - x),0,.0002);
                Assert.Equal(t is >= 22 and <= 27,trace!.Path.Contains("corner:205"));
            }
            if (t == entry)
            {
                Assert.Contains(new RootGate(-1,19, Near(name) ? "command-live" : "command-expired",30), trace!.Gates);
                Assert.Equal(Near(name) ? (205,11,30) : (0,0,0),
                    (shooter.RootReversal.Previous,cmd.CommandRemaining,cmd.Parent(seat)));
            }
            if (t == 28) Assert.Equal(new[] {0,30,0}, trace!.ParentWrites!.Select(w => w.Value));
            Assert.Equal(t == entry || t == launch, trace?.Sound != null);
            if (t == launch)
            {
                Assert.Equal(new[] {"1100#2","1100#3","1100#4","helper:10000","helper:31250"},
                    trace!.Path.SkipWhile(x => x != "1100#2").Take(5));
                Assert.Equal(1, cmd.Launch!.Age);
                Assert.Equal(live.Random.V50, live.Payload!.Ratio);
            }
            if (t == (Near(name) ? 11 : 14)) Assert.Equal((10,11), (shooter.HitstopRemainingFrames,live.Reaction!.Shake));
            if (name is "pause" or "super" && t is >= 52 and < 59)
            {
                Assert.Equal(13, shooter.RootReversal.Time);
                Assert.Equal(new CommandLaunchHold(name == "super", t-51),cmd.LaunchHold);
                Assert.Null(cmd.Launch);
                Assert.Null(live.Payload);
            }
            if (name == "miss" && t >= 43)
            {
                int n = t-42;
                Assert.InRange(Math.Abs(target.PositionY.ToDouble() - (8.3*n-.23*n*(n-1))), 0,.002);
                Assert.Null(trace!.LaunchCheck);
                if (t >= launch) Assert.Contains("projectile:air-ineligible",trace.Path);
            }
            if (live.Receipt is { Time: 0 } receipt)
            {
                Assert.True(trace!.LaunchCheck!.Value.Overlap);
                Assert.True(target.RootReversal!.Pending);
                Assert.Equal(End(name)-1,t);
                Assert.Equal(Center(name) == "nearGuard" ? (1,8052,150,130,10) : (0,8003,5000,0,12),
                    (receipt.Type,receipt.Spark,target.RootReversal.Number,target.RootReversal.Animation,live.Reaction!.Shake));
                Assert.Empty(next.Events);
            }
            foreach (var e in next.Events.Where(e => e.Type is BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked))
            {
                ++paid;
                Assert.Equal(End(name), t);
                Assert.Null(trace!.LaunchCheck);
                Assert.Equal(Center(name) == "nearGuard" ? BattleEventType.ProjectileBlocked : BattleEventType.ProjectileHit, e.Type);
                Assert.Equal((seat,1-seat,Center(name) == "nearGuard" ? 10 : Near(name) ? 106 : 117,1100),
                    (e.SourceFighterId,e.TargetFighterId,e.Amount,e.ProjectileId));
            }
            if (t >= entry) observed.Add(Observe(state,t,seat,Training(name)));
        }
        Assert.Equal(name == "miss" ? 0 : 1, paid);
        var end = BattleCheckpoint.Write(state);
        Assert.Throws<NotSupportedException>(() => sim.Step(BattleCheckpoint.Read(end), FrameInput.Empty(state.Frame)));
        Assert.Equal(end, BattleCheckpoint.Write(state));
        Verify(seat,Center(name),rolls,true);
        Verify(seat,Center(name),observed,false);
    }
}
