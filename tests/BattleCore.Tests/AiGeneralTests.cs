using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class AiGeneralTests
{
    private const string MinimalJson = """
    {
      "schemaVersion": 2, "fighterId": "EditorKite", "displayName": "Kite",
      "movement": {
        "walkForwardSpeed": {"numerator": 2, "denominator": 1},
        "walkBackwardSpeed": {"numerator": 3, "denominator": 2},
        "preJumpFrames": {"numerator": 3, "denominator": 1},
        "shortHopInitialVelocity": {"numerator": 4, "denominator": 1},
        "highJumpInitialVelocity": {"numerator": 13, "denominator": 2},
        "jumpGravity": {"numerator": 1, "denominator": 2},
        "horizontalJumpSpeed": {"numerator": 3, "denominator": 1}
      },
      "commands": [{
        "commandId": "KiteInput", "directions": ["Down", "DownForward", "Forward"],
        "buttons": ["LightPunch"], "maxSequenceFrames": 20, "buttonToleranceFrames": 3,
        "priority": 10, "bufferLifetimeFrames": 8, "chargeHoldFrames": 0,
        "chargeReleaseToleranceFrames": 3
      }],
      "moves": [{
        "moveId": "SignalKite", "commandId": "KiteInput", "allowedFrom": "Standing,Crouching",
        "startupFrames": 8, "activeFrames": 3, "recoveryFrames": 16,
        "powerCost": 0, "attacks": [], "cancels": [], "throws": [], "projectiles": []
      }],
      "ai": {
        "preferredDistance": {"numerator": 120, "denominator": 1},
        "moves": {
          "SignalKite": {
            "weight": {"numerator": 3, "denominator": 2},
            "risk": 20, "allowActive": false,
            "minDistance": {"numerator": 20, "denominator": 1},
            "maxDistance": {"numerator": 200, "denominator": 1},
            "comboPriority": 70, "contexts": "Combo,Punish"
          }
        }
      }
    }
    """;

    [Fact]
    public void OptionalAiHints_AreValidatedExposedAndRoundTripInAuthoringView()
    {
        FighterDefinition def = FighterDataLoader.Load(MinimalJson, "hints.json");
        Assert.NotNull(def.AiHints);
        Assert.Equal(120, def.AiHints!.PreferredDistance!.Value.ToDouble(), 6);
        MoveAiHints hint = def.AiHints.Moves["SignalKite"];
        Assert.Equal(1.5, hint.Weight, 6);
        Assert.Equal(20, hint.Risk);
        Assert.False(hint.AllowActive);
        Assert.Equal(20, hint.MinDistance!.Value, 6);
        Assert.Equal(200, hint.MaxDistance!.Value, 6);
        Assert.Equal(70, hint.ComboPriority);
        Assert.Equal(AiMoveContext.Combo | AiMoveContext.Punish, hint.Contexts);
        var authored = FighterAuthoring.Load(MinimalJson, "hints.json");
        Assert.True(authored.Ok);
        Assert.NotNull(authored.View!.AiHints);
        string json = authored.View!.ToJson();
        Assert.Contains("aiHints", json);
        Assert.Contains("SignalKite", json);
    }

    [Theory]
    [InlineData("\"contexts\": \"Bogus\"", "contexts")]
    [InlineData("\"risk\": 101", "risk")]
    [InlineData("\"comboPriority\": 101", "comboPriority")]
    [InlineData("\"weight\": {\"numerator\": 5, \"denominator\": 1}", "weight")]
    [InlineData("\"minDistance\": {\"numerator\": 300, \"denominator\": 1}", "minDistance")]
    public void InvalidAiHints_AreRejectedWithFieldPath(string replacement, string field)
    {
        string json = field switch
        {
            "contexts" => MinimalJson.Replace("\"contexts\": \"Combo,Punish\"", replacement),
            "risk" => MinimalJson.Replace("\"risk\": 20", replacement),
            "comboPriority" => MinimalJson.Replace("\"comboPriority\": 70", replacement),
            "weight" => MinimalJson.Replace("\"weight\": {\"numerator\": 3, \"denominator\": 2}", replacement),
            "minDistance" => MinimalJson.Replace("\"minDistance\": {\"numerator\": 20, \"denominator\": 1}", replacement),
            _ => MinimalJson
        };
        bool ok = FighterDataLoader.TryLoadDocument(json, "bad-hints.json", out _, out var error);
        Assert.False(ok);
        Assert.NotNull(error);
        Assert.Contains(field, error!.FieldPath);
    }

    [Fact]
    public void UnknownHintMoveAndLegacySchema_AreRejected()
    {
        string unknownMove = MinimalJson.Replace("\"SignalKite\": {", "\"MissingMove\": {");
        Assert.False(FighterDataLoader.TryLoadDocument(unknownMove, "bad.json", out _, out var error));
        Assert.Contains("ai.moves.MissingMove", error!.FieldPath);
        string legacy = MinimalJson.Replace("\"schemaVersion\": 2", "\"schemaVersion\": 1");
        Assert.False(FighterDataLoader.TryLoadDocument(legacy, "legacy.json", out _, out error));
        Assert.Equal("ai", error!.FieldPath);
    }

    private static (FighterDefinition Def, MoveDefinition Move, CommandDefinition Command) OneMoveFighter(
        string id, string moveId, string commandId, InputBits button, bool requiresMax = false, int cost = 0,
        MoveAllowedStates allowed = MoveAllowedStates.Standing, int startup = 5, int active = 2, int recovery = 20,
        CommandDirection[]? directions = null)
    {
        var command = new CommandDefinition(commandId, directions ?? Array.Empty<CommandDirection>(), button,
            maxSequenceFrames: 20, buttonToleranceFrames: 3, priority: 10, bufferLifetimeFrames: 4);
        var hit = new AttackDefinition(45, 80, 30, 25, firstActiveFrame: 0, lastActiveFrame: Math.Max(0, active - 1),
            height: AttackHeight.Mid, damage: 100, hitstunFrames: 20, blockstunFrames: 12, hitstopFrames: 8);
        var move = new MoveDefinition(moveId, commandId, startup, active, recovery, allowed,
            attacks: new[] { hit }, powerCost: cost, powerCostFrame: cost > 0 ? 0 : 0, requiresMaxMode: requiresMax);
        return (new FighterDefinition(id, new[] { command }, new[] { move }), move, command);
    }

    private static BattleState Duel(FighterState p1, FighterState p2, int frame = 0) =>
        new(frame, new[] { p1, p2 }, BattleState.CreateDefault().StateVersion);

    private static AiDifficultyProfile Eager(int resourceDiscipline = 0, int comboSkill = 1000) =>
        new(1, 0, 1, 0, 1000, 0, 1000, 0, 2, FixedPoint.FromInt(85), 1000, 1,
            resourceDiscipline, comboSkill);

    [Fact]
    public void InsufficientPowerSuper_IsNeverBufferedOrStarted()
    {
        var (fighter, _, _) = OneMoveFighter("PowerTest", "TestSuper", "SuperCmd", InputBits.LightPunch, cost: 1000, startup: 2, active: 2, recovery: 8);
        var dummy = new FighterDefinition("Dummy", Array.Empty<CommandDefinition>(), Array.Empty<MoveDefinition>());
        var roster = new FightRoster(fighter, dummy);
        var initial = Duel(FighterState.Create(0, 1000, -40, Facing.Right) with { Power = 0 },
            FighterState.Create(1, 1000, 0, Facing.Left));
        var events = new List<BattleEvent>();
        var session = new BattleSession(initial, simulation: new BattleSimulation(roster),
            eventsCommitted: (_, _, emitted) => events.AddRange(emitted));
        var source = new AiInputSource(() => session.CurrentState, roster, new InputBuffer(),
            new AiController(Eager()));
        session.StepExact(90, inputSource: source);
        Assert.DoesNotContain(events, e => e.Type == BattleEventType.MoveStarted);
        Assert.Null(source.PolicyState(0)!.TargetMove);
        Assert.Equal(0, source.PolicyState(0)!.ComboDepth);
    }

    [Fact]
    public void AffordableSuper_IsStartedAndSpendsMeter()
    {
        var (fighter, _, _) = OneMoveFighter("PowerTest2", "TestSuper", "SuperCmd", InputBits.LightPunch, cost: 1000, startup: 2, active: 2, recovery: 8);
        var dummy = new FighterDefinition("Dummy2", Array.Empty<CommandDefinition>(), Array.Empty<MoveDefinition>());
        var roster = new FightRoster(fighter, dummy);
        var initial = Duel(FighterState.Create(0, 1000, -40, Facing.Right) with { Power = 1000 },
            FighterState.Create(1, 1000, 0, Facing.Left));
        var events = new List<BattleEvent>();
        var session = new BattleSession(initial, simulation: new BattleSimulation(roster),
            eventsCommitted: (_, _, emitted) => events.AddRange(emitted));
        var source = new AiInputSource(() => session.CurrentState, roster, new InputBuffer(),
            new AiController(Eager()));
        session.StepExact(90, inputSource: source);
        Assert.Contains(events, e => e.Type == BattleEventType.MoveStarted && e.MoveId == "TestSuper");
        Assert.True(session.CurrentState.Fighter(1).Health < 1000);
    }

    [Fact]
    public void MaxModeRequirement_BlocksWhenInactiveAndAllowsWhenActive()
    {
        var (fighter, _, _) = OneMoveFighter("MaxTest", "MaxOnly", "MaxCmd", InputBits.LightPunch, requiresMax: true, cost: 0, startup: 2, active: 2, recovery: 8);
        var dummy = new FighterDefinition("Dummy3", Array.Empty<CommandDefinition>(), Array.Empty<MoveDefinition>());
        var roster = new FightRoster(fighter, dummy);
        var inactive = Duel(FighterState.Create(0, 1000, -40, Facing.Right) with { Power = 3000 },
            FighterState.Create(1, 1000, 0, Facing.Left));
        var events = new List<BattleEvent>();
        var session = new BattleSession(inactive, simulation: new BattleSimulation(roster),
            eventsCommitted: (_, _, emitted) => events.AddRange(emitted));
        var source = new AiInputSource(() => session.CurrentState, roster, new InputBuffer(), new AiController(Eager()));
        session.StepExact(40, inputSource: source);
        Assert.DoesNotContain(events, e => e.Type == BattleEventType.MoveStarted);

        var active = Duel(FighterState.Create(0, 1000, -40, Facing.Right) with { Power = 3000, MaxModeRemainingFrames = 100 },
            FighterState.Create(1, 1000, 0, Facing.Left));
        events.Clear();
        session = new BattleSession(active, simulation: new BattleSimulation(roster),
            eventsCommitted: (_, _, emitted) => events.AddRange(emitted));
        source = new AiInputSource(() => session.CurrentState, roster, new InputBuffer(), new AiController(Eager()));
        session.StepExact(40, inputSource: source);
        Assert.Contains(events, e => e.Type == BattleEventType.MoveStarted && e.MoveId == "MaxOnly");
    }

    [Theory]
    [InlineData(Facing.Right)]
    [InlineData(Facing.Left)]
    public void ClearedMotion_ProducesRelativeDirectionsForBothFacings(Facing facing)
    {
        var (fighter, _, _) = OneMoveFighter("FacingTest", "MotionMove", "MotionCmd", InputBits.LightPunch,
            startup: 5, active: 2, recovery: 10, directions: new[] { CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward });
        var dummy = new FighterDefinition("Dummy4", Array.Empty<CommandDefinition>(), Array.Empty<MoveDefinition>());
        var roster = new FightRoster(fighter, dummy);
        // P1 stands on the right facing left, opponent is in front on the left.
        var p1 = FighterState.Create(0, 1000, 40, facing);
        var p2 = FighterState.Create(1, 1000, facing == Facing.Right ? 0 : 80, facing == Facing.Right ? Facing.Left : Facing.Left);
        if (facing == Facing.Right) { p1 = FighterState.Create(0, 1000, -40, Facing.Right); p2 = FighterState.Create(1, 1000, 0, Facing.Left); }
        else { p1 = FighterState.Create(0, 1000, 40, Facing.Left); p2 = FighterState.Create(1, 1000, 0, Facing.Right); }
        var initial = Duel(p1, p2);
        var events = new List<BattleEvent>();
        var session = new BattleSession(initial, simulation: new BattleSimulation(roster),
            eventsCommitted: (_, _, emitted) => events.AddRange(emitted));
        var source = new AiInputSource(() => session.CurrentState, roster, new InputBuffer(), new AiController(Eager()));
        session.StepExact(80, inputSource: source);
        Assert.Contains(events, e => e.Type == BattleEventType.MoveStarted && e.MoveId == "MotionMove");
        int pressFrame = events.First(e => e.Type == BattleEventType.MoveStarted && e.MoveId == "MotionMove").Frame;
        FrameInput pressInput = source.History.First(f => f.Frame == pressFrame);
        InputBits button = pressInput.Player1 & DirectionResolver.AttackButtons;
        Assert.Equal(InputBits.LightPunch, button);
        // Forward relative to left-facing is the Left key; the buffered motion ended on DownForward.
        if (facing == Facing.Left)
        {
            Assert.True((pressInput.Player1 & InputBits.Left) != 0 || source.History.Any(f => (f.Player1 & InputBits.Left) != 0));
            Assert.DoesNotContain(source.History, f => (f.Player1 & InputBits.Right) != 0);
        }
    }

    [Fact]
    public void WhiffedMove_DoesNotUseHitConfirmedCancel_ButConfirmedHitDoes()
    {
        var jabCmd = new CommandDefinition("JabCmd", Array.Empty<CommandDirection>(), InputBits.LightPunch,
            maxSequenceFrames: 10, buttonToleranceFrames: 2, priority: 10);
        var strongCmd = new CommandDefinition("StrongCmd", Array.Empty<CommandDirection>(), InputBits.HeavyPunch,
            maxSequenceFrames: 10, buttonToleranceFrames: 2, priority: 10);
        var hit = new AttackDefinition(45, 80, 30, 25, firstActiveFrame: 0, lastActiveFrame: 1,
            damage: 30, hitstunFrames: 14, blockstunFrames: 10, hitstopFrames: 6);
        var strongHit = new AttackDefinition(55, 80, 34, 28, firstActiveFrame: 0, lastActiveFrame: 1,
            damage: 60, hitstunFrames: 18, blockstunFrames: 12, hitstopFrames: 8);
        var jab = new MoveDefinition("CancelJab", "JabCmd", 3, 2, 8, MoveAllowedStates.Standing,
            attacks: new[] { hit },
            cancels: new[] { new CancelDefinition("CancelStrong", 0, 20, requiresHitConfirm: true) });
        var strong = new MoveDefinition("CancelStrong", "StrongCmd", 4, 2, 12, MoveAllowedStates.Standing,
            attacks: new[] { strongHit });
        var fighter = new FighterDefinition("CancelTest", new[] { jabCmd, strongCmd }, new[] { jab, strong });
        var dummy = new FighterDefinition("Dummy5", Array.Empty<CommandDefinition>(), Array.Empty<MoveDefinition>());
        var roster = new FightRoster(fighter, dummy);
        var policy = new AiController(Eager());
        AiObservation Obs(int frame, int hitConfirm) => new(Duel(
            FighterState.Create(0, 1000, -40, Facing.Right) with
            {
                LogicState = FighterLogicState.Active, MoveId = "CancelJab", PhaseRemainingFrames = 6,
                MoveStartedFrame = 5, MoveElapsedFrames = 4, HitConfirmFrame = hitConfirm
            },
            FighterState.Create(1, 1000, 0, Facing.Left), frame), roster, 0);

        // Whiff: no hit confirm, so the hit-confirm cancel must not be planned.
        var frame = 10;
        var prev = Obs(frame - 1, -1);
        var committed = new AiPolicyState(frame, 123, fighter.FighterId, observations: new[] { prev });
        var whiffDecision = policy.Decide(Obs(frame, -1), committed);
        Assert.NotEqual("Combo", whiffDecision.State.Action);
        Assert.Null(whiffDecision.State.TargetMove);
        Assert.Empty(whiffDecision.State.Plan);

        // Confirmed hit from an earlier frame: cancel planning is allowed through normal input.
        var committedHit = new AiPolicyState(frame, 123, fighter.FighterId, observations: new[] { prev });
        var hitDecision = policy.Decide(Obs(frame, 7), committedHit);
        Assert.Equal("Combo", hitDecision.State.Action);
        Assert.Equal("CancelStrong", hitDecision.State.TargetMove);
        Assert.NotEmpty(hitDecision.State.Plan);
    }

    [Fact]
    public void SameMoveWhiffCancel_OnlyRequiresWhiffChangesLegacyAiBehavior()
    {
        var jabCmd = new CommandDefinition("JabCmd", Array.Empty<CommandDirection>(), InputBits.LightPunch,
            maxSequenceFrames: 10, buttonToleranceFrames: 2, priority: 10);
        var hit = new AttackDefinition(45, 80, 30, 25, firstActiveFrame: 0, lastActiveFrame: 1,
            damage: 30, hitstunFrames: 14, blockstunFrames: 10, hitstopFrames: 6);
        AiDecision Decide(CancelDefinition rule, int hitConfirm)
        {
            var move = new MoveDefinition("CancelJab", "JabCmd", 3, 2, 8, MoveAllowedStates.Standing,
                attacks: new[] { hit }, cancels: new[] { rule });
            var fighter = new FighterDefinition("SameMoveCancelTest", new[] { jabCmd }, new[] { move });
            var dummy = new FighterDefinition("SameMoveDummy", Array.Empty<CommandDefinition>(), Array.Empty<MoveDefinition>());
            var roster = new FightRoster(fighter, dummy);
            var policy = new AiController(Eager());
            AiObservation Obs(int frame, int confirm) => new(Duel(
                FighterState.Create(0, 1000, -40, Facing.Right) with
                {
                    LogicState = FighterLogicState.Active, MoveId = "CancelJab", PhaseRemainingFrames = 6,
                    MoveStartedFrame = 5, MoveElapsedFrames = 4, HitConfirmFrame = confirm
                },
                FighterState.Create(1, 1000, 0, Facing.Left), frame), roster, 0);
            const int frame = 10;
            var prev = Obs(frame - 1, -1);
            var committed = new AiPolicyState(frame, 123, fighter.FighterId, observations: new[] { prev });
            return policy.Decide(Obs(frame, hitConfirm), committed);
        }

        // Legacy hit-confirm same-move rule keeps rejecting whiffs.
        var legacyRule = new CancelDefinition("CancelJab", 0, 20, requiresHitConfirm: true, allowSameMove: true);
        Assert.NotEqual("Combo", Decide(legacyRule, hitConfirm: -1).State.Action);
        Assert.Equal("Combo", Decide(legacyRule, hitConfirm: 7).State.Action);

        // Only the explicit requiresWhiff rule enables same-move whiff reentry.
        var whiffRule = new CancelDefinition("CancelJab", 0, 20, requiresWhiff: true, allowSameMove: true);
        Assert.Equal("Combo", Decide(whiffRule, hitConfirm: -1).State.Action);
        Assert.NotEqual("Combo", Decide(whiffRule, hitConfirm: 7).State.Action);
    }

    [Fact]
    public void PausedSeat_ClearsPendingActionAndEmitsNoInput()
    {
        var (fighter, _, _) = OneMoveFighter("PauseTest", "PauseMove", "PauseCmd", InputBits.LightPunch, startup: 2, active: 2, recovery: 6);
        var dummy = new FighterDefinition("Dummy6", Array.Empty<CommandDefinition>(), Array.Empty<MoveDefinition>());
        var roster = new FightRoster(fighter, dummy);
        var state = new BattleState(5, new[]
        {
            FighterState.Create(0, 1000, -40, Facing.Right),
            FighterState.Create(1, 1000, 0, Facing.Left)
        }, BattleState.CreateDefault().StateVersion, superPause: new SuperPauseState(1, 15, 5));
        var old = new AiPolicyState(5, 9, fighter.FighterId, new[] { new AiCommandStep(CommandDirection.Forward, InputBits.LightPunch) });
        var result = new AiController(Eager()).Decide(new AiObservation(state, roster, 0), old);
        Assert.Equal(InputBits.None, result.Bits);
        Assert.Equal("Paused", result.State.Action);
        Assert.Empty(result.State.Plan);
    }

    [Fact]
    public void MoveHints_CanDisableActiveUseAndChangePreference()
    {
        var cmdA = new CommandDefinition("CmdA", Array.Empty<CommandDirection>(), InputBits.LightPunch, maxSequenceFrames: 5, buttonToleranceFrames: 0, priority: 10);
        var cmdB = new CommandDefinition("CmdB", Array.Empty<CommandDirection>(), InputBits.HeavyPunch, maxSequenceFrames: 5, buttonToleranceFrames: 0, priority: 10);
        var atk = new AttackDefinition(45, 80, 30, 25, firstActiveFrame: 0, lastActiveFrame: 1, damage: 40, hitstunFrames: 14, blockstunFrames: 10, hitstopFrames: 6);
        var moveA = new MoveDefinition("MoveA", "CmdA", 3, 2, 8, MoveAllowedStates.Standing, attacks: new[] { atk });
        var moveB = new MoveDefinition("MoveB", "CmdB", 3, 2, 8, MoveAllowedStates.Standing, attacks: new[] { atk });
        var hints = new FighterAiHints(null, new Dictionary<string, MoveAiHints>
        {
            ["MoveA"] = new(1.0, 0, true, null, null, 0, AiMoveContext.None),
            ["MoveB"] = new(1.0, 0, false, null, null, 0, AiMoveContext.None),
        });
        var fighter = new FighterDefinition("HintFighter", new[] { cmdA, cmdB }, new[] { moveA, moveB }, aiHints: hints);
        var dummy = new FighterDefinition("Dummy7", Array.Empty<CommandDefinition>(), Array.Empty<MoveDefinition>());
        var roster = new FightRoster(fighter, dummy);
        var state = Duel(FighterState.Create(0, 1000, -40, Facing.Right), FighterState.Create(1, 1000, 0, Facing.Left), 1);
        var prev = new AiObservation(Duel(state.Fighter(0), state.Fighter(1), 0), roster, 0);
        var policy = new AiController(Eager());
        var committed = new AiPolicyState(1, 77, fighter.FighterId, observations: new[] { prev });
        var decision = policy.Decide(new AiObservation(state, roster, 0), committed);
        Assert.Equal("MoveA", decision.State.TargetMove);

        // Now reverse preference via weight and verify MoveB is selected over MoveA.
        var hints2 = new FighterAiHints(null, new Dictionary<string, MoveAiHints>
        {
            ["MoveA"] = new(0.25, 0, true, null, null, 0, AiMoveContext.None),
            ["MoveB"] = new(1.0, 0, true, null, null, 0, AiMoveContext.None),
        });
        var fighter2 = new FighterDefinition("HintFighter2", new[] { cmdA, cmdB }, new[] { moveA, moveB }, aiHints: hints2);
        var roster2 = new FightRoster(fighter2, dummy);
        var policy2 = new AiController(Eager());
        var committed2 = new AiPolicyState(1, 77, fighter2.FighterId, observations: new[]
        {
            new AiObservation(Duel(state.Fighter(0), state.Fighter(1), 0), roster2, 0)
        });
        var decision2 = policy2.Decide(new AiObservation(state, roster2, 0), committed2);
        Assert.Equal("MoveB", decision2.State.TargetMove);
    }
}
