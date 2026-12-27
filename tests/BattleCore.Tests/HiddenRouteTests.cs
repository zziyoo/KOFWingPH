using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using NewKOF.BattleCore.Data;
using E3 = NewKOF.BattleCore.Tests.ReflectionHelperTests;
using static NewKOF.BattleCore.Tests.HiddenRuntime;

namespace NewKOF.BattleCore.Tests;

public sealed class HiddenRouteTests
{
    private const string Six = "CloneZero2000Special260";

    private static JsonNode Control(int seat, string label)
    {
        var controls = seat == 0 ? Read("state1000-route.json") : Read("state1000-joint.json")["controls"]!;
        string scenario = (seat == 0 ? "cz_route_" : "mirror_") + label;
        return controls.AsArray().Single(s => (string?)s!["scenario"]!["name"] == scenario)!;
    }

    private static BattleSimulation Mirror(FighterDefinition fighter) =>
        new(new FightRoster(fighter, fighter), new StageDefinition(-160, 160, 0, 30));

    private static void CheckDiagonal(FighterDefinition zero, FighterState actor)
    {
        var original = zero.FindMoveById(Source(400))!;
        Assert.NotNull(actor.MoveId);
        Assert.True(actor.MoveId == original.MoveId || actor.MoveId == original.MoveId + "From23A");
        var move = zero.FindMoveById(actor.MoveId)!;
        Assert.Equal((original.StartupFrames, original.ActiveFrames, original.RecoveryFrames),
            (move.StartupFrames, move.ActiveFrames, move.RecoveryFrames));
        Assert.NotEmpty(move.Attacks);
        Assert.Equal(original.Attacks.Select(a => (a.Damage, a.DynamicDamage?.NormalBase, a.Height)),
            move.Attacks.Select(a => (a.Damage, a.DynamicDamage?.NormalBase, a.Height)));
    }

    [Theory]
    [InlineData(0, "6x")]
    [InlineData(0, "26x")]
    [InlineData(0, "36x")]
    [InlineData(0, "23x")]
    [InlineData(0, "hit")]
    [InlineData(0, "block")]
    [InlineData(0, "six_cancel")]
    [InlineData(0, "whiff")]
    [InlineData(0, "cd")]
    [InlineData(0, "late1")]
    [InlineData(0, "late6")]
    [InlineData(0, "late7")]
    [InlineData(0, "late8")]
    [InlineData(0, "late9")]
    [InlineData(1, "6x")]
    [InlineData(1, "23x")]
    [InlineData(1, "hit")]
    [InlineData(1, "block")]
    [InlineData(1, "guard215")]
    [InlineData(1, "six_cancel")]
    public void FixedRosterMatchesEachNativeRouteThroughEntry(int seat, string label)
    {
        var zero = HiddenRuntime.Zero;
        var sim = Mirror(zero);
        var sample = Control(seat, label);
        var changes = sample["changes"]!.AsArray();
        var last = changes.Last()!;
        int end = (int)last[0]!;
        var state = HiddenRuntime.Start((int)sample["startX"]![0]!, (int)sample["startX"]![1]!, seat);
        for (int t = 0; t < end; t++)
        {
            state = HiddenRuntime.Advance(sim, state, HiddenRuntime.Input(sample, t));
            Assert.Equal(t + 1, state.Frame);
            var actor = state.Fighter(seat);
            var row = changes.Last(c => (int)c![0]! <= state.Frame)!;
            int id = (int)row[1]!;
            if (id == 400)
                CheckDiagonal(zero, actor);
            else
            {
                string? expected = id switch
                {
                    0 or 10 or 11 or 12 or 20 => null,
                    260 => Six,
                    1000 => Special,
                    _ => Source(id)
                };
                Assert.True(expected == actor.MoveId,
                    $"P{seat+1} {label} rel{state.Frame}: {expected} vs {actor.MoveId}");
            }
            Assert.Null(actor.ReflectionHelper);
            Assert.Empty(state.Projectiles);
        }
        Assert.Same(zero, sim.Roster.Fighter(seat));
        Assert.Equal(end - 1, state.Fighter(seat).MoveStartedFrame);
        Assert.Equal((int)last[2]!, state.Fighter(seat).Power);
    }

    [Theory]
    [InlineData("623x", 1200)]
    [InlineData("236y", 1100)]
    [InlineData("236a", 1400)]
    [InlineData("236b", 1400)]
    public void UnsupportedInputsKeepTheOriginalOutcome(string label, int nativeId)
    {
        var sample = Control(0, label);
        var target = sample["changes"]!.AsArray().Last()!;
        Assert.Equal(nativeId, (int)target[1]!);
        var sim = Mirror(HiddenRuntime.Zero);
        var baseline = Mirror(FighterDataLoader.Load(Read("data/fighters/r17/CloneZero2000.json").ToJsonString()));
        var state = HiddenRuntime.Start((int)sample["startX"]![0]!, (int)sample["startX"]![1]!, 0);
        var original = state;
        for (int t = 0; t < (int)target[0]!; t++)
        {
            var input = HiddenRuntime.Input(sample, t);
            original = baseline.Step(original, input).State;
            state = HiddenRuntime.Advance(sim, state, input);
            var before = original.Fighter(0);
            var after = state.Fighter(0);
            Assert.Equal((before.MoveId, before.Power), (after.MoveId, after.Power));
            Assert.NotEqual(Special, after.MoveId);
            Assert.Null(after.ReflectionHelper);
        }
    }

    [Theory, MemberData(nameof(E3.Matrix), MemberType = typeof(E3))]
    public void PhysicalMotionAgainstEveryOriginalProjectileTrial(string name)
    {
        int seat = name.EndsWith("p1") ? 0 : 1;
        var zero = HiddenRuntime.Zero;
        var roster = E3.WithOpponent(name, zero).Roster;
        var sim = E3.Sim(roster);
        var state = HiddenRuntime.Start(-110, 110, seat, 1000);
        string route = seat == 0 ? "cz1000_p1_right_whiff" : "cz1000_p2_left_whiff";
        var sample = Read("state1000.json")["cases"]!.AsArray()
            .Single(c => (string?)c!["scenario"]!["name"] == route)!;
        var returns = new HashSet<int>();
        int overrides = 0;
        foreach (var frame in E3.Cases.GetProperty(name).GetProperty("frames").EnumerateArray())
        {
            int t = frame[0].GetInt32();
            if (t == 34 && name.StartsWith("pause"))
                state = E3.Copy(state, new SuperPauseState(1 - seat, 4, 4));
            var actor = state.Fighter(seat);
            var enemy = state.Fighter(1 - seat);
            Assert.Equal(t, state.Frame);
            if (t == 13)
                Assert.Equal((Special, 12, 208), (actor.MoveId, actor.MoveStartedFrame, actor.Power));
            Assert.Equal(frame[3].GetInt32(), state.SuperPause.RemainingFrames);
            Assert.Equal(frame[4][7].GetInt32(), actor.Power);
            Assert.Equal(frame[5][7].GetInt32(), enemy.Power);
            Assert.Equal(frame[5][6].GetInt32(), enemy.Health);
            Assert.Equal(frame[9].GetArrayLength(), state.Projectiles.Count);
            E3.CompareFrame(name, seat, state, frame, Special);
            if (actor.ReflectionHelper is { Returning: true, Time: 0 }) overrides++;
            foreach (var p in state.Projectiles)
            {
                Assert.Equal(p.IsHelperReturn ? 12 : -10,
                    p.VelocityX.ToIntTruncated() * (1 - 2 * seat));
                if (!p.IsHelperReturn) continue;
                Assert.Equal(seat, p.OwnerFighterId);
                Assert.Equal(111L, p.DynamicDamagePayload);
                returns.Add(p.ProjectileId);
            }

            // Only the opponent uses the trial's synthetic button. Zero enters by physical 236A.
            var motion = HiddenRuntime.Input(sample, t);
            var shot = E3.Input(name, t);
            var input = seat == 0 ? new FrameInput(t, motion.Player1, shot.Player2)
                                  : new FrameInput(t, shot.Player1, motion.Player2);
            state = HiddenRuntime.Advance(sim, state, input);
        }
        Assert.Equal(107, state.Frame);
        Assert.Same(roster, sim.Roster);
        Assert.Same(zero, sim.Roster.Fighter(seat));
        Assert.Equal(name.StartsWith("strike") ? 0 : 1, overrides);
        Assert.Equal(overrides, returns.Count);
        Assert.Empty(state.Projectiles);
        Assert.All(state.Fighters, fighter =>
        {
            Assert.Null(fighter.ReflectionHelper);
            Assert.Null(fighter.PendingReturn);
        });
    }
}
