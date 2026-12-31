using System.Text.Json.Nodes;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class ProjectileWindowTests
{
    [Fact]
    public void SweptBoxesAgreeWithAnIndependentIntegerTimeGrid()
    {
        var doc = Example();
        Shot(doc)["maxAlive"] = 8;
        Policy(doc)["clashHits"] = 1;
        Policy(doc)["clashHitbox"] = Box(-2, 2, -1, 1);
        var sim = Mirror(doc);
        var actors = new[] { Actor(0, -160), Actor(1, 160) };
        var random = new Random(20261231);
        // Every boundary has integral coordinates, and each relative speed divides
        // 64. All crossing times therefore lie on a 1/64 grid. Sampling every 1/128
        // includes a strict interior point of every possible open overlap interval.
        int[] speeds = [-64, -32, -16, -8, 0, 8, 16, 32, 64];
        int endpoints = 0, crossings = 0, misses = 0;
        for (int i = 0; i < 8192; i++)
        {
            int vx = speeds[random.Next(speeds.Length)];
            int vy = speeds[random.Next(speeds.Length)];
            int t = random.Next(0, 129);
            int x = -vx * t / 128 + random.Next(-6, 7);
            int y = -vy * t / 128 + random.Next(-5, 6);
            bool firstFlight = i % 2 == 1;
            int life = firstFlight ? 90 : 87;
            var a = ShotAt(1, 0, 0, life) with { PositionY = 175, VelocityX = -vx / 2, VelocityY = -vy / 2 };
            var b = ShotAt(2, 1, x, life) with { PositionY = 175 + y, VelocityX = vx / 2, VelocityY = vy / 2 };
            var state = new BattleState(5, actors, BattleState.CurrentStateVersion,
                projectiles: i % 3 == 0 ? [b, a] : [a, b], nextProjectileId: 3);
            bool Inside(int tick) => Math.Abs(x * 128 + vx * tick) < 4 * 128 && Math.Abs(y * 128 + vy * tick) < 2 * 128;
            bool endpoint = Inside(128), swept = false;
            if (firstFlight || !Inside(0))
                for (int k = 1; k < 128 && !swept; k++)
                    swept = Inside(k);

            var step = sim.Step(state, FrameInput.Empty(5));
            Assert.True(step.EventAnchors.Count == (endpoint || swept ? 1 : 0),
                $"Case {i} start=({x},{y}) delta=({vx},{vy}) life={life} endpoint={endpoint} swept={swept}");
            if (endpoint) endpoints++;
            else if (swept) crossings++;
            else misses++;
        }
        Assert.True(endpoints > 200 && crossings > 3000 && misses > 3000);
    }

    [Fact]
    public void DenseRosterReservesStableEventIdsAndRejectsFrameOverflow()
    {
        var doc = Example();
        Shot(doc)["maxAlive"] = 8;
        var sim = Mirror(doc);
        Assert.Equal(BattleEvent.ProjectileEventsPerFrame, sim.EventIdStride);
        int last = int.MaxValue / sim.EventIdStride;
        var duel = Duel([ShotAt(1, 0, -6), ShotAt(2, 1, 6)]);
        BattleState At(int frame) => new(frame, duel.Fighters, duel.StateVersion,
            projectiles: duel.Projectiles, nextProjectileId: 3);
        var step = sim.Step(At(last), FrameInput.Empty(last));
        Assert.Equal(last * sim.EventIdStride, Assert.Single(step.Events).EventId);
        var error = Assert.Throws<InvalidOperationException>(() => sim.Step(At(last + 1), FrameInput.Empty(last + 1)));
        Assert.Contains("EventId", error.Message);
    }

    [Theory]
    [InlineData(-1)] // Two unmodified single-contact policies, each firing 17 different types.
    [InlineData(0)]
    [InlineData(1)]
    public void LegacyVolleyCanMeetAnotherVolleyOrASingleDurableShot(int seat)
    {
        var durable = Example();
        Policy(durable)["clashHits"] = 18;
        Policy(durable)["priority"] = 0;
        var legacy = Example();
        var shot = Shot(legacy);
        shot.AsObject().Remove("interaction");
        var volley = Move(legacy, "Fireball")["projectiles"]!.AsArray();
        for (int i = 1; i < 17; i++)
        {
            var copy = shot.DeepClone();
            copy["projectileTypeId"] = $"Ordinary{i}";
            volley.Add(copy);
        }

        var sim = new BattleSimulation(new(Load(seat == 0 ? durable : legacy), Load(seat == 1 ? durable : legacy)));
        var state = new BattleState(0, [Actor(0, -51), Actor(1, 51)], BattleState.CurrentStateVersion);
        for (int frame = 0; frame <= 5; frame++)
        {
            var key = frame == 0 ? InputBits.LightKick : InputBits.None;
            state = Replay(sim, state, key, key).State;
        }
        Assert.Equal(seat == -1 ? 34 : 18, state.Projectiles.Count);
        var step = Replay(sim, state);
        Assert.Equal(17, step.EventAnchors.Count);
        Assert.Equal(Enumerable.Range(state.Frame * sim.EventIdStride, 17), step.Events.Select(e => e.EventId));
        if (seat == -1)
            Assert.Empty(step.State.Projectiles);
        else
        {
            var last = Assert.Single(step.State.Projectiles);
            Assert.Equal((seat, 1), (last.OwnerFighterId, last.RemainingClashHits));
        }
    }
}
