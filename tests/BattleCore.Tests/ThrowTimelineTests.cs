using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class ThrowTimelineTests
{
    private static string RepoPath(params string[] parts)
    {
        string root = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        return Path.Combine(new[] { root }.Concat(parts).ToArray());
    }

    private static FighterDefinition TimelineFighter(int captureTicks, int techWindow, int damageTick,
        int damageBase, bool addDamageRules = true)
    {
        JsonNode json = JsonNode.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json")))!;
        if (addDamageRules)
            json["damageRules"] = JsonNode.Parse("""
                {"baseScale":{"numerator":1923,"denominator":200},
                 "attackMultiplier":{"numerator":4,"denominator":5},
                 "defenseMultiplier":{"numerator":1,"denominator":1},
                 "hitstunDefenseMultiplier":{"numerator":97,"denominator":100},
                 "varianceMaximum":2,"counterGraceTicks":2}
                """);
        json["commands"]!.AsArray().Add(JsonNode.Parse("""
            {"commandId":"TestThrowCmd","directions":["Forward"],"buttons":["HeavyPunch"],
             "maxSequenceFrames":1,"buttonToleranceFrames":0,"priority":100,"bufferLifetimeFrames":2,
             "chargeHoldFrames":0,"chargeReleaseToleranceFrames":0}
            """));
        var binds = new JsonArray();
        for (int tick = 0; tick < captureTicks; tick++)
        {
            binds.Add(new JsonObject
            {
                ["firstTick"] = tick,
                ["lastTick"] = tick,
                ["offsetX"] = new JsonObject { ["numerator"] = tick < 2 ? 35 : 36, ["denominator"] = 1 },
                ["offsetY"] = new JsonObject { ["numerator"] = 0, ["denominator"] = 1 },
            });
        }
        json["moves"]!.AsArray().Add(new JsonObject
        {
            ["moveId"] = "TestThrowMove",
            ["commandId"] = "TestThrowCmd",
            ["startupFrames"] = 1,
            ["activeFrames"] = 1,
            ["recoveryFrames"] = captureTicks + 10,
            ["allowedFrom"] = "Standing",
            ["attacks"] = new JsonArray(),
            ["cancels"] = new JsonArray(),
            ["projectiles"] = new JsonArray(),
            ["throws"] = new JsonArray(new JsonObject
            {
                ["throwId"] = "TestThrowGrab",
                ["range"] = new JsonObject { ["numerator"] = 60, ["denominator"] = 1 },
                ["firstActiveFrame"] = 0,
                ["lastActiveFrame"] = 0,
                ["damage"] = 0,
                ["knockdownFrames"] = 12,
                ["wakeupFrames"] = 8,
                ["pushDistance"] = new JsonObject { ["numerator"] = 0, ["denominator"] = 1 },
                ["hitstopFrames"] = 0,
                ["targetStates"] = "Standing,Attacking",
                ["techable"] = false,
                ["timeline"] = new JsonObject
                {
                    ["captureTicks"] = captureTicks,
                    ["techWindowTicks"] = techWindow,
                    ["targetCaptureClip"] = "state815",
                    ["targetReleaseClip"] = "launch_Bounce",
                    ["attackerHoldClip"] = "state810",
                    ["techAttackerRecoveryFrames"] = 5,
                    ["binds"] = binds,
                    ["damageEvents"] = new JsonArray(new JsonObject
                    {
                        ["tick"] = damageTick,
                        ["damage"] = new JsonObject
                        {
                            ["normalBase"] = damageBase,
                            ["counterBase"] = damageBase,
                            ["useContactDivisor"] = false,
                            ["useVariance"] = true,
                        },
                    }),
                    ["attackerSteps"] = new JsonArray(),
                    ["release"] = new JsonObject
                    {
                        ["velocityX"] = new JsonObject { ["numerator"] = 4, ["denominator"] = 1 },
                        ["velocityY"] = new JsonObject { ["numerator"] = 6, ["denominator"] = 1 },
                        ["gravity"] = new JsonObject { ["numerator"] = 1, ["denominator"] = 2 },
                        ["knockdownFrames"] = 3,
                        ["wakeupFrames"] = 2,
                    },
                },
            }),
        });
        return FighterDataLoader.Load(json.ToJsonString());
    }

    private static (BattleSimulation Sim, BattleState State, FighterDefinition P2) Duel(
        FighterDefinition fighter, int p2Health = 1000)
    {
        FighterDefinition p2 = FighterDataLoader.Load(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json")));
        var roster = new FightRoster(fighter, p2);
        var state = new BattleState(0,
            new[]
            {
                FighterState.Create(0, 1000, -20, Facing.Right),
                FighterState.Create(1, p2Health, 20, Facing.Left),
            },
            BattleState.CurrentStateVersion);
        return (new BattleSimulation(roster), state, p2);
    }

    [Fact]
    public void TimelineThrow_CapturesBindsDamagesAndReleases()
    {
        FighterDefinition fighter = TimelineFighter(captureTicks: 5, techWindow: 2, damageTick: 2, damageBase: 12);
        (BattleSimulation sim, BattleState state, _) = Duel(fighter);
        var events = new List<BattleEvent>();
        ThrowLock? grabLock = null;
        int damageFrame = -1;
        int releaseFrame = -1;

        for (int frame = 0; frame < 16; frame++)
        {
            FrameInput input = frame == 5
                ? new FrameInput(frame, InputBits.Right | InputBits.HeavyPunch, InputBits.None)
                : FrameInput.Empty(frame);
            BattleStepResult result = sim.Step(state, input);
            state = result.State;
            events.AddRange(result.Events);
            if (grabLock is null && state.ThrowLock is not null)
                grabLock = state.ThrowLock;
            if (damageFrame < 0 && result.Events.Any(e => e.Type == BattleEventType.ThrowDamage))
                damageFrame = frame;
            if (releaseFrame < 0 && grabLock is not null && state.ThrowLock is null &&
                state.Fighter(1).LogicState == FighterLogicState.AirHitstun)
                releaseFrame = frame;
        }

        Assert.NotNull(grabLock);
        Assert.Equal(0, grabLock!.Tick);
        Assert.Contains(events, e => e.Type == BattleEventType.ThrowHit && e.Amount == 0);
        ThrowDamageEvent throwDamage = grabLock.Timeline.DamageAt(2)!;
        Assert.NotNull(throwDamage);
        BattleEvent damage = Assert.Single(events, e => e.Type == BattleEventType.ThrowDamage);
        Assert.True(damage.Amount > 0);
        Assert.Equal(1000 - damage.Amount, state.Fighter(1).Health);
        Assert.Equal(damageFrame, grabLock.StartedFrame + 2);
        Assert.Equal(grabLock.StartedFrame + 5, releaseFrame);
        Assert.Equal(FighterLogicState.AirHitstun, state.Fighter(1).LogicState);
        Assert.True(state.Fighter(1).VelocityY > FixedPoint.Zero);
        Assert.Equal(3, state.Fighter(1).LandingKnockdownFrames);
        Assert.Equal(2, state.Fighter(1).LandingWakeupFrames);
        Assert.Single(events, e => e.Type == BattleEventType.ThrowDamage);
    }

    [Fact]
    public void TimelineThrow_TechInsideOriginalWindowCancelsDamage()
    {
        FighterDefinition fighter = TimelineFighter(captureTicks: 5, techWindow: 2, damageTick: 2, damageBase: 12);
        (BattleSimulation sim, BattleState state, _) = Duel(fighter);
        var events = new List<BattleEvent>();
        bool sawLock = false;

        for (int frame = 0; frame < 12; frame++)
        {
            InputBits p2 = frame == 7 ? InputBits.Right | InputBits.HeavyPunch : InputBits.None;
            FrameInput input = frame == 5
                ? new FrameInput(frame, InputBits.Right | InputBits.HeavyPunch, p2)
                : new FrameInput(frame, InputBits.None, p2);
            BattleStepResult result = sim.Step(state, input);
            state = result.State;
            events.AddRange(result.Events);
            sawLock |= state.ThrowLock is not null;
        }

        Assert.True(sawLock);
        Assert.DoesNotContain(events, e => e.Type == BattleEventType.ThrowDamage);
        Assert.Contains(events, e => e.Type == BattleEventType.ThrowTech);
        Assert.Null(state.ThrowLock);
        Assert.Equal(1000, state.Fighter(1).Health);
        Assert.Equal(FighterLogicState.Landing, state.Fighter(1).LogicState);
        Assert.Equal(FighterLogicState.Recovery, state.Fighter(0).LogicState);
    }

    [Fact]
    public void TimelineThrow_OutsideTechWindowStillDealsDamage()
    {
        FighterDefinition fighter = TimelineFighter(captureTicks: 5, techWindow: 2, damageTick: 4, damageBase: 12);
        (BattleSimulation sim, BattleState state, _) = Duel(fighter);
        var events = new List<BattleEvent>();

        for (int frame = 0; frame < 12; frame++)
        {
            InputBits p2 = frame == 9 ? InputBits.Right | InputBits.HeavyPunch : InputBits.None;
            FrameInput input = frame == 5
                ? new FrameInput(frame, InputBits.Right | InputBits.HeavyPunch, p2)
                : new FrameInput(frame, InputBits.None, p2);
            BattleStepResult result = sim.Step(state, input);
            state = result.State;
            events.AddRange(result.Events);
        }

        Assert.DoesNotContain(events, e => e.Type == BattleEventType.ThrowTech);
        Assert.Single(events, e => e.Type == BattleEventType.ThrowDamage);
    }

    [Fact]
    public void TimelineThrow_KilledVictimEndsRoundWithoutRetainingLock()
    {
        FighterDefinition fighter = TimelineFighter(captureTicks: 5, techWindow: 2, damageTick: 2, damageBase: 100000);
        (BattleSimulation sim, BattleState state, _) = Duel(fighter, p2Health: 10);

        for (int frame = 0; frame < 10; frame++)
        {
            FrameInput input = frame == 5
                ? new FrameInput(frame, InputBits.Right | InputBits.HeavyPunch, InputBits.None)
                : FrameInput.Empty(frame);
            state = sim.Step(state, input).State;
        }

        Assert.True(state.Round.IsFinished);
        Assert.Null(state.ThrowLock);
        Assert.Equal(0, state.Fighter(1).Health);
        Assert.Equal(FighterLogicState.Knockdown, state.Fighter(1).LogicState);
    }

    private static FighterDefinition LoadD5Candidate()
    {
        string path = RepoPath("data", "imported-characters", "terry98-mvp-d-throws-r1", "default.fighter.json");
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    private static (BattleState State, List<BattleEvent> Events, int Grab, int Damage, int Release, int Variance)
        RunTerryThrow(InputBits button, int frames = 80)
    {
        FighterDefinition p1 = LoadD5Candidate();
        FighterDefinition p2 = LoadD5Candidate();
        var roster = new FightRoster(p1, p2);
        var state = new BattleState(0,
            new[]
            {
                FighterState.Create(0, 1000, -17, Facing.Right),
                FighterState.Create(1, 1000, 17, Facing.Left),
            },
            BattleState.CurrentStateVersion);
        var sim = new BattleSimulation(roster);
        var events = new List<BattleEvent>();
        int grab = -1, damage = -1, release = -1, variance = -1;
        for (int frame = 0; frame < frames; frame++)
        {
            FrameInput input = frame == 5
                ? new FrameInput(frame, InputBits.Right | button, InputBits.None)
                : FrameInput.Empty(frame);
            BattleStepResult result = sim.Step(state, input);
            state = result.State;
            events.AddRange(result.Events);
            if (grab < 0 && events.Any(e => e.Type == BattleEventType.ThrowHit))
                grab = frame;
            if (damage < 0 && result.Events.Any(e => e.Type == BattleEventType.ThrowDamage))
            {
                damage = frame;
                variance = state.Fighter(0).DamageScript.Variance;
            }
            if (release < 0 && grab >= 0 && state.ThrowLock is null &&
                state.Fighter(1).LogicState == FighterLogicState.AirHitstun && damage >= 0)
                release = frame;
        }
        return (state, events, grab, damage, release, variance);
    }

    [Fact]
    public void D5TerryPunchThrow_MatchesObservedDynamicDamageAndTiming()
    {
        (BattleState state, List<BattleEvent> events, int grab, int damageFrame, int release, int variance) =
            RunTerryThrow(InputBits.HeavyPunch, frames: 36);

        Assert.Equal(6, grab);
        BattleEvent damage = Assert.Single(events, e => e.Type == BattleEventType.ThrowDamage);
        FighterDefinition rulesOwner = LoadD5Candidate();
        DynamicDamageRules rules = rulesOwner.DamageRules!;
        long raw = rules.EvaluateThrowPayload(
            new DynamicAttackDamage(20, 20, useContactDivisor: false, useVariance: true),
            new DamageScriptState(1, variance));
        Assert.Equal(rules.ApplyThrowPayload(raw, rulesOwner.DamageRules), damage.Amount);
        Assert.Equal(1000 - damage.Amount, state.Fighter(1).Health);
        Assert.Equal(grab + 22, damageFrame);
        Assert.Equal(grab + 28, release);
        Assert.Equal(FighterLogicState.AirHitstun, state.Fighter(1).LogicState);
        Assert.Equal(28, state.Fighter(1).LandingKnockdownFrames);
        Assert.Equal(26, state.Fighter(1).LandingWakeupFrames);
    }

    [Fact]
    public void D5TerryKickThrow_MatchesObservedDynamicDamageAndTiming()
    {
        (BattleState state, List<BattleEvent> events, int grab, int damageFrame, int release, int variance) =
            RunTerryThrow(InputBits.HeavyKick, frames: 56);

        Assert.Equal(6, grab);
        BattleEvent damage = Assert.Single(events, e => e.Type == BattleEventType.ThrowDamage);
        FighterDefinition rulesOwner = LoadD5Candidate();
        DynamicDamageRules rules = rulesOwner.DamageRules!;
        long raw = rules.EvaluateThrowPayload(
            new DynamicAttackDamage(18, 18, useContactDivisor: false, useVariance: true),
            new DamageScriptState(1, variance));
        Assert.Equal(rules.ApplyThrowPayload(raw, rulesOwner.DamageRules), damage.Amount);
        Assert.Equal(1000 - damage.Amount, state.Fighter(1).Health);
        Assert.Equal(grab + 33, damageFrame);
        Assert.Equal(grab + 48, release);
        Assert.Equal(FighterLogicState.AirHitstun, state.Fighter(1).LogicState);
        Assert.Equal(26, state.Fighter(1).LandingKnockdownFrames);
        Assert.Equal(27, state.Fighter(1).LandingWakeupFrames);
    }

    [Fact]
    public void D5TerryThrow_TechUsesOriginalNineTickWindow()
    {
        FighterDefinition p1 = LoadD5Candidate();
        FighterDefinition p2 = LoadD5Candidate();
        var roster = new FightRoster(p1, p2);
        var state = new BattleState(0,
            new[]
            {
                FighterState.Create(0, 1000, -17, Facing.Right),
                FighterState.Create(1, 1000, 17, Facing.Left),
            },
            BattleState.CurrentStateVersion);
        var sim = new BattleSimulation(roster);
        var events = new List<BattleEvent>();
        for (int frame = 0; frame < 20; frame++)
        {
            InputBits p1Bits = frame == 5 ? InputBits.Right | InputBits.HeavyPunch : InputBits.None;
            InputBits p2Bits = frame == 8 ? InputBits.Right | InputBits.HeavyPunch : InputBits.None;
            BattleStepResult result = sim.Step(state, new FrameInput(frame, p1Bits, p2Bits));
            state = result.State;
            events.AddRange(result.Events);
        }

        Assert.Contains(events, e => e.Type == BattleEventType.ThrowTech);
        Assert.DoesNotContain(events, e => e.Type == BattleEventType.ThrowDamage);
        Assert.Equal(1000, state.Fighter(1).Health);
        Assert.Null(state.ThrowLock);
    }

    private static (BattleSimulation Sim, BattleState State) D5Duel(int p1X = -17, int p2X = 17,
        int p2Health = 1000)
    {
        FighterDefinition p1 = LoadD5Candidate();
        FighterDefinition p2 = LoadD5Candidate();
        var state = new BattleState(0,
            new[]
            {
                FighterState.Create(0, 1000, p1X, Facing.Right),
                FighterState.Create(1, p2Health, p2X, Facing.Left),
            },
            BattleState.CurrentStateVersion);
        return (new BattleSimulation(new FightRoster(p1, p2)), state);
    }

    [Fact]
    public void D5TerryFarInput_FallsBackToStandHeavyPunch()
    {
        (BattleSimulation sim, BattleState state) = D5Duel(-30, 30);
        var events = new List<BattleEvent>();
        for (int frame = 0; frame < 10; frame++)
        {
            FrameInput input = frame == 5
                ? new FrameInput(frame, InputBits.Right | InputBits.HeavyPunch, InputBits.None)
                : FrameInput.Empty(frame);
            BattleStepResult result = sim.Step(state, input);
            state = result.State;
            events.AddRange(result.Events);
        }

        Assert.Contains(events, e => e.Type == BattleEventType.MoveStarted &&
            e.MoveId == "TerryStandHeavyPunch215");
        Assert.DoesNotContain(events, e => e.Type == BattleEventType.ThrowHit);
        Assert.Null(state.ThrowLock);
    }

    [Fact]
    public void D5TerryAirborneTarget_IsRejectedAndFallsBack()
    {
        (BattleSimulation sim, BattleState state) = D5Duel();
        var events = new List<BattleEvent>();
        for (int frame = 0; frame < 16; frame++)
        {
            InputBits p1 = frame == 12 ? InputBits.Right | InputBits.HeavyPunch : InputBits.None;
            InputBits p2 = frame == 0 ? InputBits.Up : InputBits.None;
            BattleStepResult result = sim.Step(state, new FrameInput(frame, p1, p2));
            state = result.State;
            events.AddRange(result.Events);
        }

        Assert.True(state.Fighter(1).IsAirborne);
        Assert.DoesNotContain(events, e => e.Type == BattleEventType.ThrowHit);
        Assert.Contains(events, e => e.Type == BattleEventType.MoveStarted &&
            e.MoveId == "TerryStandHeavyPunch215");
    }

    [Fact]
    public void D5TerryBothThrows_ClashWithoutDamage()
    {
        (BattleSimulation sim, BattleState state) = D5Duel();
        var events = new List<BattleEvent>();
        for (int frame = 0; frame < 12; frame++)
        {
            FrameInput input = frame == 5
                ? new FrameInput(frame, InputBits.Right | InputBits.HeavyPunch,
                    InputBits.Left | InputBits.HeavyPunch)
                : FrameInput.Empty(frame);
            BattleStepResult result = sim.Step(state, input);
            state = result.State;
            events.AddRange(result.Events);
        }

        Assert.Contains(events, e => e.Type == BattleEventType.ThrowClash);
        Assert.DoesNotContain(events, e => e.Type == BattleEventType.ThrowHit);
        Assert.DoesNotContain(events, e => e.Type == BattleEventType.ThrowDamage);
        Assert.Null(state.ThrowLock);
        Assert.Equal(1000, state.Fighter(1).Health);
    }

    [Fact]
    public void D5TerryGuardingTarget_IsStillThrown()
    {
        (BattleSimulation sim, BattleState state) = D5Duel();
        var events = new List<BattleEvent>();
        for (int frame = 0; frame < 12; frame++)
        {
            InputBits p1 = frame == 5 ? InputBits.Right | InputBits.HeavyPunch : InputBits.None;
            InputBits p2 = frame >= 5 && frame <= 30 ? InputBits.Left : InputBits.None;
            BattleStepResult result = sim.Step(state, new FrameInput(frame, p1, p2));
            state = result.State;
            events.AddRange(result.Events);
        }

        Assert.Contains(events, e => e.Type == BattleEventType.ThrowHit);
        Assert.True(state.Fighter(1).LogicState == FighterLogicState.Thrown || state.ThrowLock is not null);
    }

    [Fact]
    public void D5TerryThrow_DoesNotGrantMeter()
    {
        (BattleSimulation sim, BattleState state) = D5Duel();
        var events = new List<BattleEvent>();
        for (int frame = 0; frame < 40; frame++)
        {
            FrameInput input = frame == 5
                ? new FrameInput(frame, InputBits.Right | InputBits.HeavyPunch, InputBits.None)
                : FrameInput.Empty(frame);
            BattleStepResult result = sim.Step(state, input);
            state = result.State;
            events.AddRange(result.Events);
        }

        Assert.Contains(events, e => e.Type == BattleEventType.ThrowDamage);
        Assert.Equal(0, state.Fighter(0).Power);
        Assert.Equal(0, state.Fighter(1).Power);
    }

    [Fact]
    public void D5TerryThrowSnapshot_ContinuesWithoutRepeatingDamage()
    {
        (BattleSimulation sim, BattleState state) = D5Duel();
        for (int frame = 0; frame < 29; frame++)
        {
            FrameInput input = frame == 5
                ? new FrameInput(frame, InputBits.Right | InputBits.HeavyPunch, InputBits.None)
                : FrameInput.Empty(frame);
            state = sim.Step(state, input).State;
        }
        Assert.NotNull(state.ThrowLock);
        Assert.True(state.ThrowLock!.HasAppliedDamage(0));
        int healthAfterDamage = state.Fighter(1).Health;
        Assert.True(healthAfterDamage < 1000);

        var restored = new BattleState(state.Frame, state.Fighters, state.StateVersion, state.Round,
            state.Projectiles, state.NextProjectileId, state.RoundTimerRemainingFrames,
            state.PendingThrow, state.ScriptedPause, state.ThrowLock);
        var cloneSim = new BattleSimulation(new FightRoster(LoadD5Candidate(), LoadD5Candidate()));
        BattleState clone = restored;
        int startFrame = state.Frame;
        for (int frame = startFrame; frame < startFrame + 8; frame++)
        {
            FrameInput input = FrameInput.Empty(frame);
            state = sim.Step(state, input).State;
            clone = cloneSim.Step(clone, input).State;
            Assert.Equal(state.Fighter(0).Health, clone.Fighter(0).Health);
            Assert.Equal(state.Fighter(1).Health, clone.Fighter(1).Health);
            Assert.Equal(state.Fighter(1).LogicState, clone.Fighter(1).LogicState);
            Assert.Equal(state.ThrowLock?.Tick, clone.ThrowLock?.Tick);
            Assert.Equal(state.ThrowLock?.DamageMask, clone.ThrowLock?.DamageMask);
        }
        Assert.Equal(healthAfterDamage, state.Fighter(1).Health);
    }

    [Fact]
    public void D5TerryThrowKO_ClearsLockAndEndsRound()
    {
        (BattleSimulation sim, BattleState state) = D5Duel(p2Health: 1);
        for (int frame = 0; frame < 35; frame++)
        {
            FrameInput input = frame == 5
                ? new FrameInput(frame, InputBits.Right | InputBits.HeavyPunch, InputBits.None)
                : FrameInput.Empty(frame);
            state = sim.Step(state, input).State;
        }

        Assert.True(state.Round.IsFinished);
        Assert.Null(state.ThrowLock);
        Assert.Equal(0, state.Fighter(1).Health);
        Assert.Equal(FighterLogicState.Knockdown, state.Fighter(1).LogicState);
    }

    [Fact]
    public void D5TerryThrowAtBodyDistanceTen_StartsThrow()
    {
        Assert.True(RunD5PunchAt(-20, 20));
    }

    [Fact]
    public void D5TerryThrowAtBodyDistanceElevenPointFive_FallsBack()
    {
        Assert.False(RunD5PunchAt(FixedPoint.FromFraction(-83, 4), FixedPoint.FromFraction(83, 4)));
    }

    private static bool RunD5PunchAt(int p1X, int p2X) =>
        RunD5PunchAt(FixedPoint.FromInt(p1X), FixedPoint.FromInt(p2X));

    private static bool RunD5PunchAt(FixedPoint p1X, FixedPoint p2X)
    {
        FighterDefinition p1 = LoadD5Candidate();
        FighterDefinition p2 = LoadD5Candidate();
        var state = new BattleState(0,
            new[]
            {
                FighterState.Create(0, 1000, 0, Facing.Right) with { PositionX = p1X },
                FighterState.Create(1, 1000, 0, Facing.Left) with { PositionX = p2X },
            },
            BattleState.CurrentStateVersion);
        var sim = new BattleSimulation(new FightRoster(p1, p2));
        var events = new List<BattleEvent>();
        for (int frame = 0; frame < 10; frame++)
        {
            FrameInput input = frame == 5
                ? new FrameInput(frame, InputBits.Right | InputBits.HeavyPunch, InputBits.None)
                : FrameInput.Empty(frame);
            BattleStepResult result = sim.Step(state, input);
            state = result.State;
            events.AddRange(result.Events);
        }
        bool throws = events.Any(e => e.Type == BattleEventType.ThrowHit);
        if (!throws)
            Assert.Contains(events, e => e.Type == BattleEventType.MoveStarted &&
                e.MoveId == "TerryStandHeavyPunch215");
        return throws;
    }

    [Fact]
    public void D5TerryThrowAtStageEdge_ClampsBoundVictim()
    {
        FighterDefinition p1 = LoadD5Candidate();
        FighterDefinition p2 = LoadD5Candidate();
        var stage = new StageDefinition(FixedPoint.FromInt(-640), FixedPoint.FromInt(640),
            FixedPoint.Zero, FixedPoint.FromInt(30));
        var state = new BattleState(0,
            new[]
            {
                FighterState.Create(0, 1000, 600, Facing.Right),
                FighterState.Create(1, 1000, 630, Facing.Left),
            },
            BattleState.CurrentStateVersion);
        var sim = new BattleSimulation(new FightRoster(p1, p2), stage);
        var events = new List<BattleEvent>();
        for (int frame = 0; frame < 10; frame++)
        {
            FrameInput input = frame == 5
                ? new FrameInput(frame, InputBits.Right | InputBits.HeavyPunch, InputBits.None)
                : FrameInput.Empty(frame);
            BattleStepResult result = sim.Step(state, input);
            state = result.State;
            events.AddRange(result.Events);
        }

        Assert.Contains(events, e => e.Type == BattleEventType.ThrowHit);
        Assert.True(state.Fighter(1).PositionX <= FixedPoint.FromInt(640));
    }

    [Fact]
    public void D5ThrowDamageExpression_PreservesOriginalOrderAndObservedValues()
    {
        DynamicDamageRules rules = LoadD5Candidate().DamageRules!;
        var punch = new DynamicAttackDamage(20, 20, useContactDivisor: false, useVariance: true);
        var kick = new DynamicAttackDamage(18, 18, useContactDivisor: false, useVariance: true);

        // Original TargetLifeAdd evaluates one floor before applying finalDefense.
        Assert.Equal(146, rules.EvaluateThrowPayload(punch, new DamageScriptState(1, 1)));
        Assert.Equal(142, rules.ApplyThrowPayload(146, rules));
        Assert.Equal(123, rules.EvaluateThrowPayload(kick, new DamageScriptState(1, 2)));
        Assert.Equal(119, rules.ApplyThrowPayload(123, rules));
        // The same formulas with var21 = 0 reproduce the values seen in this engine's RNG phase.
        Assert.Equal(148, rules.ApplyThrowPayload(
            rules.EvaluateThrowPayload(punch, new DamageScriptState(1, 0)), rules));
        Assert.Equal(126, rules.ApplyThrowPayload(
            rules.EvaluateThrowPayload(kick, new DamageScriptState(1, 1)), rules));
    }

    [Fact]
    public void D5CandidateProfile_LoadsBothTimelineThrows()
    {
        string path = RepoPath("data", "imported-characters", "terry98-mvp-d-throws-r1", "default.fighter.json");
        FighterDefinition fighter = FighterDataLoader.Load(File.ReadAllText(path), path);

        MoveDefinition punch = fighter.FindMoveById("TerryHeavyPunchThrow800")!;
        MoveDefinition kick = fighter.FindMoveById("TerryHeavyKickThrow805")!;
        Assert.Equal("HeavyPunchThrow800", punch.CommandId);
        Assert.Equal("HeavyKickThrow805", kick.CommandId);
        Assert.DoesNotContain(fighter.Commands, c => c.CommandId == "ReservedHeavyKickThrow");

        ThrowDefinition punchThrow = Assert.Single(punch.Throws);
        ThrowTimeline punchTimeline = punchThrow.Timeline!;
        Assert.Equal(28, punchTimeline.CaptureTicks);
        Assert.Equal(9, punchTimeline.TechWindowTicks);
        Assert.Equal(20, Assert.Single(punchTimeline.DamageEvents).Damage.NormalBase);
        Assert.Equal(22, punchTimeline.DamageEvents[0].Tick);
        Assert.Equal(FixedPoint.FromInt(35), punchTimeline.Binds[0].OffsetX);
        Assert.Equal(FixedPoint.FromInt(36), punchTimeline.Binds[^1].OffsetX);
        Assert.Equal(FixedPoint.FromFraction(9, 2), punchTimeline.Release.VelocityX);

        ThrowDefinition kickThrow = Assert.Single(kick.Throws);
        ThrowTimeline kickTimeline = kickThrow.Timeline!;
        Assert.Equal(48, kickTimeline.CaptureTicks);
        Assert.Equal(18, kickTimeline.DamageEvents[0].Damage.NormalBase);
        Assert.Equal(33, kickTimeline.DamageEvents[0].Tick);
        Assert.Equal(6, kickTimeline.Binds.Count);
        Assert.Equal(FixedPoint.FromInt(-112), kickTimeline.Binds[^1].OffsetX);
        Assert.Equal(4, kickTimeline.AttackerSteps.Count);
        Assert.Equal(FixedPoint.FromInt(-16), kickTimeline.AttackerSteps[0].DeltaX);
    }
}
