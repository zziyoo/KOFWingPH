using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class CloneZeroVar9Tests
{
    private static FighterDefinition Zero() => FighterDataLoader.Load(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17", "CloneZero2000.json")),
        "CloneZero2000");

    private static BattleState Step(BattleSimulation sim, ref BattleState state, List<BattleEvent> events,
        InputBits p1, InputBits p2 = InputBits.None)
    {
        var result = sim.Step(state, new FrameInput(state.Frame, p1, p2));
        state = result.State;
        events.AddRange(result.Events);
        return state;
    }

    private static (InputBits P1, InputBits P2) AirCancelInputs(int frame) =>
        (frame is 8 or 9 or 16 or 17 ? InputBits.LightPunch : InputBits.None,
         frame == 5 ? InputBits.Up : InputBits.None);

    private static (BattleSimulation Sim, BattleState State, List<BattleEvent> Events, List<FighterState> P1Frames,
        List<FighterState> P2Frames) RunAirCancelScenario(FighterDefinition fighter, int frames = 90)
    {
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, -70, Facing.Right),
            FighterState.Create(1, 1500, -30, Facing.Left),
        ], BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        var p1Frames = new List<FighterState>();
        var p2Frames = new List<FighterState>();
        for (int frame = 0; frame < frames; frame++)
        {
            (InputBits p1, InputBits p2) = AirCancelInputs(frame);
            Step(sim, ref state, events, p1, p2);
            p1Frames.Add(state.Fighter(0));
            p2Frames.Add(state.Fighter(1));
        }
        return (sim, state, events, p1Frames, p2Frames);
    }

    private static string CloneZeroJsonWithoutVar9()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17", "CloneZero2000.json");
        JsonNode root = JsonNode.Parse(File.ReadAllText(path))!;
        root.AsObject().Remove("var9Rule");
        foreach (JsonNode? move in root["moves"]!.AsArray())
            foreach (JsonNode? attack in move!["attacks"]?.AsArray() ?? new JsonArray())
                attack!.AsObject().Remove("requiresVar9Clear");
        return root.ToJsonString();
    }

    [Fact]
    public void RealInputAirHitCancelGateBlocksSecondHitUntilLatchClears()
    {
        FighterDefinition zero = Zero();
        var (_, finalState, events, p1Frames, p2Frames) = RunAirCancelScenario(zero);
        List<BattleEvent> hits = events.Where(e => e.Type == BattleEventType.Hit).ToList();
        Assert.Single(hits);
        Assert.Equal(56, hits[0].Amount);
        Assert.Equal(1444, finalState.Fighter(1).Health);

        int hitFrame = p1Frames.FindIndex(f => f.HitConfirmFrame >= 0);
        Assert.True(hitFrame >= 0);
        Assert.False(p1Frames[hitFrame].Var9Latch, "latch must still be 0 on the hit frame");
        Assert.True(p1Frames[hitFrame + 1].Var9Latch, "latch must turn on the tick after the air hit");
        Assert.Equal(FighterLogicState.AirHitstun, p2Frames[hitFrame].LogicState);

        int firstStart = p1Frames[hitFrame].MoveStartedFrame;
        int secondMoveFrame = p1Frames.FindIndex(hitFrame + 1,
            f => f.IsInMove && f.MoveStartedFrame > firstStart && f.Var9Latch);
        Assert.True(secondMoveFrame > hitFrame, "cancel into the follow-up 5A did not happen");
        Assert.True(p2Frames[secondMoveFrame].LogicState == FighterLogicState.AirHitstun &&
            p2Frames[secondMoveFrame].Var9Latch == false);
        // During the follow-up move's active window the target stays in the airborne hit state
        // and the latch is still set; no second hit is emitted.
        int secondStart = p1Frames[secondMoveFrame].MoveStartedFrame;
        Assert.All(p1Frames.Skip(secondMoveFrame).Take(12), f => Assert.True(f.Var9Latch));
        Assert.All(p2Frames.Skip(secondMoveFrame).Take(8), f =>
            Assert.Equal(FighterLogicState.AirHitstun, f.LogicState));
        Assert.Equal(1, events.Count(e => e.Type == BattleEventType.Hit));

        int clearFrame = p1Frames.FindIndex(f => f.Var9Latch && f.LogicState == FighterLogicState.Standing &&
            f.MoveStartedFrame < 0 && f.HitConfirmFrame < 0);
        // Latch clears once the target leaves StateType A / hitstun, before or at recovery.
        int latchClear = p1Frames.FindIndex(hitFrame + 1, f => !f.Var9Latch);
        Assert.True(latchClear > secondMoveFrame, "latch cleared before follow-up finished");
        Assert.False(finalState.Fighter(0).Var9Latch);
        Assert.All(p1Frames.Where(f => f.IsInMove && f.MoveStartedFrame == secondStart),
            f => Assert.Null(f.HitDefPayloads));
    }

    [Fact]
    public void ControlWithoutVar9GateLandsTheFollowUpHit()
    {
        FighterDefinition baseline = FighterDataLoader.Load(CloneZeroJsonWithoutVar9(), "CloneZeroNoVar9");
        Assert.Null(baseline.Var9Rule);
        var (_, finalState, events, _, _) = RunAirCancelScenario(baseline);
        List<BattleEvent> hits = events.Where(e => e.Type == BattleEventType.Hit).ToList();
        Assert.True(hits.Count >= 2, $"ungated control should land the follow-up hit (hits={hits.Count})");
        Assert.Equal(56, hits[0].Amount);
        Assert.True(finalState.Fighter(1).Health < 1444,
            $"ungated follow-up should deal damage (health={finalState.Fighter(1).Health})");
    }

    [Fact]
    public void Var9LoaderRejectsUnsupportedSourceConditionsAndIncompleteOptIn()
    {
        string validJson = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17",
            "CloneZero2000.json"));
        FighterDefinition valid = FighterDataLoader.Load(validJson, "CloneZero2000");
        Assert.NotNull(valid.Var9Rule);
        Assert.Contains(260, valid.Var9Rule!.LatchHitDefIds);
        Assert.Contains(900, valid.Var9Rule.ExcludedHitDefIds);
        Assert.True(valid.FindMoveById("CloneZero2000Special260")!.Attacks[0].RequiresVar9Clear);
        Assert.Equal(260, valid.FindMoveById("CloneZero2000Special260")!.Attacks[0].SourceHitDefId);

        JsonNode noRule = JsonNode.Parse(validJson)!;
        noRule.AsObject().Remove("var9Rule");
        FighterDataException noRuleError = Assert.Throws<FighterDataException>(
            () => FighterDataLoader.Load(noRule.ToJsonString(), "no-rule.json"));
        Assert.Contains("requiresVar9Clear", noRuleError.Reason);

        JsonNode noGatedAttack = JsonNode.Parse(validJson)!;
        foreach (JsonNode? move in noGatedAttack["moves"]!.AsArray())
            foreach (JsonNode? attack in move!["attacks"]?.AsArray() ?? new JsonArray())
                attack!.AsObject().Remove("requiresVar9Clear");
        Assert.Throws<FighterDataException>(
            () => FighterDataLoader.Load(noGatedAttack.ToJsonString(), "no-gated.json"));

        foreach (string field in new[] { "partnerReset", "counterWindowReset" })
        {
            JsonNode bad = JsonNode.Parse(validJson)!;
            bad["var9Rule"]![field] = true;
            FighterDataException error = Assert.Throws<FighterDataException>(
                () => FighterDataLoader.Load(bad.ToJsonString(), "unsupported.json"));
            Assert.EndsWith("var9Rule." + field, error.FieldPath);
            Assert.Contains("Unsupported source condition", error.Reason);
        }
        foreach (string field in new[] { "setOnTargetStateNo", "resetOnTargetStateNo" })
        {
            JsonNode bad = JsonNode.Parse(validJson)!;
            bad["var9Rule"]![field] = new JsonArray(1005);
            FighterDataException error = Assert.Throws<FighterDataException>(
                () => FighterDataLoader.Load(bad.ToJsonString(), "unsupported.json"));
            Assert.EndsWith("var9Rule." + field, error.FieldPath);
            Assert.Contains("Unsupported source condition", error.Reason);
        }
        JsonNode missingLatch = JsonNode.Parse(validJson)!;
        missingLatch["var9Rule"]!.AsObject().Remove("latchHitDefIds");
        FighterDataException missingError = Assert.Throws<FighterDataException>(
            () => FighterDataLoader.Load(missingLatch.ToJsonString(), "missing-latch.json"));
        Assert.EndsWith("var9Rule.latchHitDefIds", missingError.FieldPath);

        // Projectile moves are rejected explicitly rather than silently approximating var(9).
        string projectileJson = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json"));
        JsonNode projectile = JsonNode.Parse(projectileJson)!;
        projectile["var9Rule"] = new JsonObject
        {
            ["latchHitDefIds"] = new JsonArray(500),
            ["excludedHitDefIds"] = new JsonArray(),
        };
        JsonObject firstAttack = projectile["moves"]![0]!["attacks"]![0]!.AsObject();
        firstAttack["requiresVar9Clear"] = true;
        firstAttack["sourceHitDefId"] = 500;
        firstAttack["retainedHitDef"] = new JsonObject
        {
            ["identity"] = "kaitest", ["ticks"] = new JsonArray(0),
        };
        FighterDataException projectileError = Assert.Throws<FighterDataException>(
            () => FighterDataLoader.Load(projectile.ToJsonString(), "projectile-var9.json"));
        Assert.True(projectileError.Reason.Contains("projectile", StringComparison.OrdinalIgnoreCase), projectileError.Reason);
    }

    private static AttackDefinition ProbeAttack(int hitId, bool gated, int hitstop = 0) => new(
        offsetForward: 45, offsetUp: 50, halfWidth: 30, halfHeight: 50,
        firstActiveFrame: 0, lastActiveFrame: 1, height: AttackHeight.Mid,
        damage: 10, hitstunFrames: 20, blockstunFrames: 10, hitstopFrames: hitstop,
        groundKnockback: FixedPoint.Zero, groundKnockbackFriction: FixedPoint.Zero,
        retainedHitDef: new HitDefExecution($"probe{hitId}", [0]),
        sourceHitDefId: hitId, requiresVar9Clear: gated);

    private static FighterDefinition Var9Probe(bool gated = true, int hitstop = 0)
    {
        var rule = new SourceVar9Rule([500], [900]);
        var moves = new[]
        {
            new MoveDefinition("Jab", "5A", 1, 2, 4,
                attacks: [ProbeAttack(500, gated, hitstop)]),
            new MoveDefinition("Kick", "5B", 1, 2, 4,
                attacks: [ProbeAttack(501, gated)]),
            new MoveDefinition("Kill", "5C", 1, 2, 4,
                attacks: [ProbeAttack(502, gated)]),
        };
        return new FighterDefinition("Var9Probe",
            [
                new CommandDefinition("5A", Array.Empty<CommandDirection>(), InputBits.LightPunch),
                new CommandDefinition("5B", Array.Empty<CommandDirection>(), InputBits.LightKick),
                new CommandDefinition("5C", Array.Empty<CommandDirection>(), InputBits.HeavyKick),
            ],
            moves, MovementDefinition.CreateDefault(), var9Rule: rule);
    }

    private static BattleState SyntheticDuel(bool attackerLatch, bool targetAirHitstun, FighterDefinition fighter,
        int attackerSeat = 0, bool mirror = false, int targetHealth = 1000)
    {
        int sign = mirror ? -1 : 1;
        Facing facing = mirror ? Facing.Left : Facing.Right;
        FighterState attacker = FighterState.Create(attackerSeat, 1000, -30 * sign, facing) with
        {
            Var9Latch = attackerLatch,
        };
        FighterState target = FighterState.Create(1 - attackerSeat, targetHealth, -10 * sign,
            mirror ? Facing.Right : Facing.Left);
        if (targetAirHitstun)
            target = target with
            {
                LogicState = FighterLogicState.AirHitstun,
                PositionY = FixedPoint.FromInt(40),
                VelocityY = FixedPoint.Zero,
                JumpKind = JumpKind.None,
            };
        FighterState[] fighters = attackerSeat == 0 ? [attacker, target] : [target, attacker];
        return new BattleState(0, fighters, BattleState.CurrentStateVersion);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    public void Var9GateIsCheckedAtHitDefActivationForBothSeatsAndMirrors(int attackerSeat, bool mirror)
    {
        FighterDefinition fighter = Var9Probe();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        // Latch set: gated HitDef produces no contact even though target is airborne hitstun.
        BattleState gated = SyntheticDuel(attackerLatch: true, targetAirHitstun: true, fighter,
            attackerSeat, mirror);
        var events = new List<BattleEvent>();
        InputBits p1 = attackerSeat == 0 ? InputBits.LightKick : InputBits.None;
        InputBits p2 = attackerSeat == 1 ? InputBits.LightKick : InputBits.None;
        for (int frame = 0; frame < 8; frame++)
        {
            Step(sim, ref gated, events, p1, p2);
            Assert.True(gated.Fighter(attackerSeat).Var9Latch);
        }
        Assert.DoesNotContain(events, e => e.Type == BattleEventType.Hit);
        Assert.Equal(1000, gated.Fighter(1 - attackerSeat).Health);

        // Same target state with latch clear: identical gated HitDef activates and hits.
        BattleState open = SyntheticDuel(attackerLatch: false, targetAirHitstun: true, fighter,
            attackerSeat, mirror);
        var openEvents = new List<BattleEvent>();
        int guard = 0;
        while (!openEvents.Any(e => e.Type == BattleEventType.Hit) && guard++ < 8)
            Step(sim, ref open, openEvents, p1, p2);
        BattleEvent hit = Assert.Single(openEvents, e => e.Type == BattleEventType.Hit);
        Assert.Equal(10, hit.Amount);
        Assert.Equal(990, open.Fighter(1 - attackerSeat).Health);
        // On the first hit frame latch was still clear; next tick it latches from the air hit.
        Assert.False(open.Fighter(attackerSeat).Var9Latch || guard == 0);
        Step(sim, ref open, openEvents, InputBits.None);
        Assert.True(open.Fighter(attackerSeat).Var9Latch);
    }

    [Fact]
    public void Var9LatchUpdatesDuringHitstopAndResetsWhenTargetCanActOrLies()
    {
        FighterDefinition fighter = Var9Probe(hitstop: 8);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = SyntheticDuel(attackerLatch: false, targetAirHitstun: true, fighter);
        var events = new List<BattleEvent>();
        int hitFrame = -1;
        for (int frame = 0; frame < 8; frame++)
        {
            Step(sim, ref state, events, frame == 0 ? InputBits.LightPunch : InputBits.None);
            if (events.Any(e => e.Type == BattleEventType.Hit))
            {
                hitFrame = frame;
                break;
            }
        }
        Assert.True(hitFrame >= 0);
        Assert.False(state.Fighter(0).Var9Latch);
        Assert.True(state.Fighter(0).HitstopRemainingFrames > 0);
        Step(sim, ref state, events, InputBits.None);
        Assert.True(state.Fighter(0).HitstopRemainingFrames > 0, "second frame should still be in hitstop");
        Assert.True(state.Fighter(0).Var9Latch, "ignorehitpause=1 must latch during hitpause");

        // Target returns to a non-hit action state: reset P2MoveType != H clears the latch.
        BattleState reset = new(state.Frame, [
            state.Fighter(0),
            FighterState.Create(1, 1000, -30, Facing.Left),
        ], BattleState.CurrentStateVersion);
        Step(sim, ref reset, events, InputBits.None);
        Assert.False(reset.Fighter(0).Var9Latch);
    }

    [Fact]
    public void Var9GroundedHitDoesNotLatchAndGrounded265ReentryStillHits()
    {
        FighterDefinition zero = Zero();
        var sim = new BattleSimulation(new FightRoster(zero, zero));
        var state = new BattleState(0, [
            FighterState.Create(0, 1000, -20, Facing.Right),
            FighterState.Create(1, 1000, 20, Facing.Left),
        ], BattleState.CurrentStateVersion);
        var events = new List<BattleEvent>();
        Step(sim, ref state, events, InputBits.Down | InputBits.LightPunch);
        Assert.Equal("CloneZero2000Normal400", state.Fighter(0).MoveId);
        int guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 20)
        {
            Step(sim, ref state, events, InputBits.None);
            Assert.False(state.Fighter(0).Var9Latch);
        }
        Step(sim, ref state, events, InputBits.Right | InputBits.LightPunch);
        guard = 0;
        while (state.Fighter(0).MoveId != "CloneZero2000Special265" && guard++ < 70)
        {
            Step(sim, ref state, events, InputBits.None);
            Assert.False(state.Fighter(0).Var9Latch);
        }
        Assert.Equal("CloneZero2000Special265", state.Fighter(0).MoveId);
        int firstStart = state.Fighter(0).MoveStartedFrame;
        guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 60)
        {
            Step(sim, ref state, events, InputBits.None);
            Assert.False(state.Fighter(0).Var9Latch);
        }
        Assert.True(state.Fighter(0).HitConfirmFrame >= 0);
        Step(sim, ref state, events, InputBits.Right | InputBits.LightPunch);
        guard = 0;
        while (state.Fighter(0).MoveStartedFrame == firstStart && guard++ < 70)
        {
            Step(sim, ref state, events, InputBits.None);
            Assert.False(state.Fighter(0).Var9Latch);
        }
        Assert.Equal("CloneZero2000Special265", state.Fighter(0).MoveId);
        guard = 0;
        while (events.Count(e => e.Type == BattleEventType.Hit) < 3 && guard++ < 60)
        {
            Step(sim, ref state, events, InputBits.None);
            Assert.False(state.Fighter(0).Var9Latch);
        }
        Assert.Equal(3, events.Count(e => e.Type == BattleEventType.Hit));
        Assert.Equal([56, 90, 90], events.Where(e => e.Type == BattleEventType.Hit).Select(e => e.Amount).ToArray());
    }

    [Fact]
    public void Var9SnapshotPreservesLatchAndReplayAndRejectsOldVersion()
    {
        FighterDefinition zero = Zero();
        var (sim, state, events, _, _) = RunAirCancelScenario(zero, frames: 24);
        FighterState latched = state.Fighter(0);
        Assert.True(latched.Var9Latch, "scenario should reach latch before snapshot");
        Assert.Equal(0, latched.LastReceivedHitDefId);
        Assert.Equal(205, state.Fighter(1).LastReceivedHitDefId);
        var snapshot = new BattleState(state.Frame, state.Fighters, state.StateVersion);
        Assert.True(snapshot.Fighter(0).Var9Latch);
        Assert.Equal(latched, snapshot.Fighter(0));

        Assert.Throws<ArgumentException>(() => new BattleState(state.Frame, state.Fighters, 29));

        int frame = state.Frame;
        for (int step = 0; step < 20; step++)
        {
            (InputBits p1, InputBits p2) = AirCancelInputs(frame);
            BattleStepResult a = sim.Step(state, new FrameInput(state.Frame, p1, p2));
            BattleStepResult b = sim.Step(snapshot, new FrameInput(snapshot.Frame, p1, p2));
            state = a.State;
            snapshot = b.State;
            frame++;
            Assert.Equal(state.Fighter(0), snapshot.Fighter(0));
            Assert.Equal(state.Fighter(1), snapshot.Fighter(1));
            Assert.Equal(a.Events.Count, b.Events.Count);
        }

        // Deterministic replay from frame 0 yields identical authoritative states.
        var (_, replayA, _, _, _) = RunAirCancelScenario(zero, frames: 45);
        var (_, replayB, _, _, _) = RunAirCancelScenario(zero, frames: 45);
        Assert.Equal(replayA.Fighter(0), replayB.Fighter(0));
        Assert.Equal(replayA.Fighter(1), replayB.Fighter(1));
    }

    [Fact]
    public void Var9RoundFinishClearsLatch()
    {
        var events = new List<BattleEvent>();
        // Ungated kill move uses requiresVar9Clear=false so it still activates while the latch is set;
        // verify KO clears both latches on the finishing frame.
        var moves = new[]
        {
            new MoveDefinition("Jab", "5A", 1, 2, 4, attacks: [ProbeAttack(500, true)]),
            new MoveDefinition("Kill", "5C", 1, 2, 4, attacks: [ProbeAttack(502, false)]),
        };
        FighterDefinition killer = new("Var9Killer",
            [
                new CommandDefinition("5A", Array.Empty<CommandDirection>(), InputBits.LightPunch),
                new CommandDefinition("5C", Array.Empty<CommandDirection>(), InputBits.HeavyKick),
            ], moves, MovementDefinition.CreateDefault(), var9Rule: new SourceVar9Rule([500], [900]));
        var killSim = new BattleSimulation(new FightRoster(killer, killer));
        BattleState killState = SyntheticDuel(attackerLatch: true, targetAirHitstun: false, killer,
            targetHealth: 5);
        int guard = 0;
        while (!killState.Round.IsFinished && guard++ < 20)
        {
            Step(killSim, ref killState, events, guard == 1 ? InputBits.HeavyKick : InputBits.None);
            foreach (FighterState f in killState.Fighters)
                f.Validate();
        }
        Assert.True(killState.Round.IsFinished,
            $"round not finished; p1={killState.Fighter(0).MoveId}/{killState.Fighter(0).LogicState} " +
            $"p2hp={killState.Fighter(1).Health} events={string.Join(";", events.Select(e => e.Type + ":" + e.MoveId + ":" + e.Amount))}");
        Assert.Equal(RoundOutcome.P1Win, killState.Round.Outcome);
        Assert.False(killState.Fighter(0).Var9Latch);
        Assert.False(killState.Fighter(1).Var9Latch);
    }
}
