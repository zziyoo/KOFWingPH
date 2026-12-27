using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.ReflectionHelperTests;

namespace NewKOF.BattleCore.Tests;

public sealed class ReflectionSourceTests
{
    private static string Source => File.ReadAllText(Environment.GetEnvironmentVariable("NEWKOF_REFLECTION_SOURCE")
        ?? Path.Combine(AppContext.BaseDirectory, "Fixtures", "ReflectionSource.json"));

    // Test-only, same-build wire format. Include private command clocks and Q16.16 raw
    // fields, not derived getters. Only read bytes just produced by this test.
    private static JsonSerializerOptions SnapshotOptions()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            if (info.Kind != JsonTypeInfoKind.Object || info.Type.Assembly != typeof(BattleState).Assembly)
                return;
            info.Properties.Clear();
            info.CreateObject = () => RuntimeHelpers.GetUninitializedObject(info.Type);
            foreach (var field in info.Type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
            {
                var property = info.CreateJsonPropertyInfo(field.FieldType, field.Name);
                property.Get = field.GetValue;
                property.Set = field.SetValue;
                info.Properties.Add(property);
            }
        });
        return new() { TypeInfoResolver = resolver };
    }

    private static readonly JsonSerializerOptions Options = SnapshotOptions();
    internal static byte[] Save(BattleState state) => JsonSerializer.SerializeToUtf8Bytes(state, Options);

    internal static BattleState Decode(byte[] wire) =>
        Copy(JsonSerializer.Deserialize<BattleState>(wire, Options)!);

    internal static BattleState Restore(BattleState state)
    {
        var wire = Save(state);
        // Re-enter the BattleState constructor for validation and freeze its collections.
        var restored = Decode(wire);
        Assert.Equal(wire, Save(restored));
        Assert.NotSame(state.Fighter(0).Recognition, restored.Fighter(0).Recognition);
        return restored;
    }

    [Theory]
    [InlineData(36, 65, true)]
    [InlineData(36, 125, false)]
    [InlineData(37, 65, false)]
    [InlineData(37, 125, true)]
    public void SensorFollowsAirAcrossElementBoundary(int tick, int height, bool contact)
    {
        const string name = "hit_p1";
        var zero = FighterDataLoader.Load(Source, "ReflectionSource.json");
        var (roster, state) = WithOpponent(name, zero);
        var sim = Sim(roster);
        // Delay the fixture projectile to either side of the vertical sensor change.
        while (state.Frame < tick)
        {
            var input = ReflectionHelperTests.Input(name, state.Frame);
            state = sim.Step(state, state.Frame == 19 ? new(19, 0, 0) : input).State;
        }
        Assert.Empty(state.Projectiles);
        Assert.Equal(tick - 25, state.Fighter(0).ReflectionHelper!.Time);
        var incoming = new ProjectileState(1, 1, "8100", "cast", -50, height, -10, 0, 40, Facing.Left);
        state = new BattleState(tick, state.Fighters, state.StateVersion, projectiles: [incoming], nextProjectileId: 2);
        var step = sim.Step(state, ReflectionHelperTests.Input(name, tick));
        Assert.Equal(contact, step.State.Fighter(0).ReflectionHelper!.Returning);
        Assert.Equal(contact, step.Events.Any(e => e.Type == BattleEventType.ProjectileReflected));
    }

    [Fact]
    public void RejectIncompleteOrAmbiguousSensorTimeline()
    {
        var box = new FixedRect(0, 10, 0, 10);
        var other = new FixedRect(0, 10, 10, 20);
        Assert.Throws<ArgumentException>(() => new ReflectionHelperProfile(box, 2, 1, []));
        Assert.Throws<ArgumentException>(() => new ReflectionHelperProfile(box, 2, 1, [new(1, [box])]));
        Assert.Throws<ArgumentException>(() => new ReflectionHelperProfile(box, 2, 1, [new(2, [other])]));
        Assert.Throws<ArgumentException>(() => new ReflectionHelperProfile(box, 2, 1, [new(2, [box, other])]));
    }

    [Theory, MemberData(nameof(Matrix), MemberType = typeof(ReflectionHelperTests))]
    public void SourceAgainstNativeAndSerializedContinuation(string name)
    {
        var zero = FighterDataLoader.Load(Source, "ReflectionSource.json");
        var move = Assert.Single(zero.Moves);
        Assert.Empty(move.Attacks);
        var (roster, state) = WithOpponent(name, zero);
        int seat = name.EndsWith("p1") ? 0 : 1;
        var sim = Sim(roster);
        BattleState? resumed = null;
        BattleSimulation? fresh = null;
        int reflected = 0;
        var ids = new HashSet<int>();
        foreach (var f in Cases.GetProperty(name).GetProperty("frames").EnumerateArray())
        {
            int t = f[0].GetInt32();
            if (t == 34 && name.StartsWith("pause"))
            {
                var pause = new SuperPauseState(1 - seat, 4, 4);
                state = Copy(state, pause);
                resumed = Copy(resumed!, pause);
            }
            Assert.Equal(t, state.Frame);
            Assert.Equal(f[3].GetInt32(), state.SuperPause.RemainingFrames);
            Assert.Equal(f[4][7].GetInt32(), state.Fighter(seat).Power);
            Assert.Equal(f[5][7].GetInt32(), state.Fighter(1 - seat).Power);
            Assert.Equal(f[5][6].GetInt32(), state.Fighter(1 - seat).Health);
            Assert.Equal(f[9].GetArrayLength(), state.Projectiles.Count);
            CompareFrame(name, seat, state, f, move.MoveId);
            foreach (var shot in state.Projectiles.Where(p => p.IsHelperReturn))
            {
                Assert.Equal(111L, shot.DynamicDamagePayload);
                ids.Add(shot.ProjectileId);
            }

            // Listening, override before spawn, flying, paused, pending debit and despawn.
            if (t is 27 or 32 or 33 or 36 or 44 or 48 or 56)
            {
                resumed = Restore(resumed ?? state);
                fresh = Sim(WithOpponent(name, FighterDataLoader.Load(Source, "restored.json")).Roster);
            }
            var step = sim.Step(state, ReflectionHelperTests.Input(name, t));
            if (resumed is not null)
            {
                var replay = fresh!.Step(resumed, ReflectionHelperTests.Input(name, t));
                Assert.Equal(step.Events, replay.Events);
                Assert.Equal(Save(step.State), Save(replay.State));
                resumed = replay.State;
            }
            reflected += step.Events.Count(e => e.Type == BattleEventType.ProjectileReflected);
            state = step.State;
        }
        Assert.Equal(name.StartsWith("strike") ? 0 : 1, reflected);
        Assert.Equal(reflected, ids.Count);
        Assert.Empty(state.Projectiles);
        Assert.All(state.Fighters, fighter =>
        {
            Assert.Null(fighter.ReflectionHelper);
            Assert.Null(fighter.PendingReturn);
        });
    }
}
