using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class ProjectileWindowTests
{
    private static FighterDefinition StressFighter(int round, int seat)
    {
        var doc = Example();
        doc["fighterId"] = $"Probe{seat}";
        Move(doc, "Fireball")["activeFrames"] = 6;
        var shot = Shot(doc);
        shot["maxAlive"] = 1 + (seat * 3 + round) % 8;
        shot["additionalSpawnFrames"] = new JsonArray(1, 3, 5);
        shot["speedX"]!["numerator"] = 6 + (round + seat * 3) % 5 * 2;
        shot["hit"]!["damage"] = 3 + round % 10;

        var policy = Policy(doc);
        policy["clashHits"] = 1 + (round + seat * 2) % 5;
        policy["priority"] = round % 4 == 0 ? seat : 0;
        policy["maxReflections"] = 1 + (round + seat) % 4;
        static JsonNode Rect(int a, int b) => Box(a, b, -10, 10);
        if (round % 3 == 0)
            policy["clashHitbox"] = Rect(-2, 2);
        else
            policy["clashSpans"] = new JsonArray(Span((round + seat) % 2, 5, Rect(-4, 6), Rect(12, 22)),
                Span(8, 50, Rect(-9, 9)));
        policy["reflectionSpans"] = new JsonArray(Span(0, 12, Rect(-9, 6), Rect(9, 30)), Span(14, 72, Rect(-6, 12)));

        var window = Window(doc);
        window["boxes"] = new JsonArray(Box(-14, 100, 0, 100));
        window["sourceHitstop"] = round % 2;
        window["targetHitstop"] = (round + seat) % 3;
        window["reflectionDirection"] = round % 3 == 0 ? "ResponderFacing" : "ReverseHorizontal";
        switch ((round + seat) % 4)
        {
            case 0: window["reflectionFixedDamage"] = 0; break;
            case 1: window["reflectionFixedDamage"] = 9; break;
            case 2: window["reflectionDamageMultiplier"] = 1.333333m; break;
        }
        if (seat == round % 2)
            Move(doc, "Reflect")["attacks"] = Move(doc, "StandLightPunch")["attacks"]!.DeepClone();
        return Load(doc);
    }

    [Fact]
    public void SeededVolleysKeepEventOrderAndSnapshotEquivalenceWithBothWriters()
    {
        // The short matrix always runs. Opt in to longer tapes without adding a second simulator or runner.
        bool extended = Environment.GetEnvironmentVariable("NEWKOF_PROJECTILE_STRESS") == "1";
        int rounds = extended ? 40 : 8;
        int ticks = extended ? 480 : 120;
        int births = 0, peak = 0, repeatedTicks = 0;
        var counts = new Dictionary<BattleEventType, int>();
        for (int round = 0; round < rounds; round++)
        {
            var sim = new BattleSimulation(new(StressFighter(round, 0), StressFighter(round, 1),
                usePlayerRecoveryRules: round % 2 == 0));
            var random = new Random(492311 + round);
            int distance = 60 + round % 8 * 15;
            var state = new BattleState(0, [Actor(0, -distance), Actor(1, distance)], BattleState.CurrentStateVersion);
            int lastId = -1;
            for (int t = 0; t < ticks; t++)
            {
                InputBits Pad(int seat)
                {
                    if (t == 0) return seat == round % 2 || round % 3 == 0 ? InputBits.LightKick : InputBits.None;
                    if (t == 7 && seat != round % 2) return InputBits.HeavyPunch;
                    if (t % 2 == 1) return InputBits.None;
                    return random.Next(14) switch
                    {
                        < 5 => InputBits.LightKick,
                        < 8 => InputBits.HeavyPunch,
                        8 => InputBits.LightPunch,
                        9 => InputBits.Down | InputBits.LightPunch,
                        10 => InputBits.Right,
                        11 => InputBits.Left,
                        _ => InputBits.None
                    };
                }

                var step = Replay(sim, state, Pad(0), Pad(1), historicalWriter: t % 2 == 1);
                var reflected = new HashSet<int>();
                foreach (var e in step.Events)
                {
                    Assert.Equal(t, e.Frame);
                    Assert.True(e.EventId > lastId, $"Non-monotone event at round {round}, tick {t}");
                    lastId = e.EventId;
                    counts[e.Type] = counts.GetValueOrDefault(e.Type) + 1;
                    if (e.Type == BattleEventType.ProjectileReflected)
                        Assert.True(reflected.Add(e.ProjectileId!.Value), $"Repeated transfer at round {round}, tick {t}");
                }
                foreach (var p in step.State.Projectiles)
                {
                    Assert.Equal(p.ReflectionCount % 2 == 0, p.OwnerFighterId == p.DefinitionOwner);
                    if (p.ReflectionCount >= 2) repeatedTicks++;
                }
                births += step.State.NextProjectileId - state.NextProjectileId;
                peak = Math.Max(peak, step.State.Projectiles.Count);
                state = step.State;
            }
        }
        // Pin coverage too. An input mapping regression could otherwise make both
        // simulations silently agree on an empty fight.
        Assert.Equal(extended ? (2485, 10, 272) : (117, 8, 12), (births, peak, repeatedTicks));
        Assert.Equal(extended ? 1237 : 85, counts[BattleEventType.ProjectileClash]);
        Assert.Equal(extended ? 359 : 19, counts[BattleEventType.ProjectileReflected]);
        Assert.Equal(extended ? 41 : 3, counts[BattleEventType.ProjectileDestroyed]);
        Assert.Equal(extended ? 1667 : 60, counts[BattleEventType.ProjectileHit]);
        Assert.Equal(extended ? 2 : 0, counts.GetValueOrDefault(BattleEventType.ProjectileBlocked));
    }
}
