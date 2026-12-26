using NewKOF;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using static NewKOF.BattleCore.Input.InputBits;

internal static class Edges
{
    // Deliberately long, synthetic tint only for observing a reset before expiry.
    // These controllers are never written into a game config or a fighter.
    private static CombatVisualClock Probe(string move) => new(CombatVisualPlan.Parse($$$"""
        {"version":1,"rules":[{"fighter":"TerryStrongRisingTackle","move":"{{{move}}}","event":"Hit",
        "time":240,"add":[60,0,0],"mul":[256,256,256],"sinadd":[0,0,0,0],"color":256,"invertall":false}],
        "direction":{"koSlow":true}}
        """));

    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    public static void Recovery(FighterDefinition attacker, FighterDefinition target, bool tech, int seat)
    {
        var roster = seat == 0 ? new FightRoster(target, attacker, usePlayerRecoveryRules: true) :
            new FightRoster(attacker, target, usePlayerRecoveryRules: true);
        var simulation = new BattleSimulation(roster, StageDefinition.CreatePlayerArena(-235, 235, 60, true));
        var state = new BattleState(0, [FighterState.Create(0, 1000, -48, Facing.Right),
            FighterState.Create(1, 1000, 48, Facing.Left)], BattleState.CurrentStateVersion);
        var clock = Probe("TerryBurnKnuckle1100");
        var control = Probe("TerryBurnKnuckle1100");
        int contact = -1, reset = -1, age = -1;
        for (int i = 0; i < 155; i++)
        {
            InputBits back = seat == 1 ? Left : Right;
            var attack = i switch { 0 => Down, 1 => Down | back, 2 => back | LightPunch, _ => None };
            var defense = tech && state.Fighter(seat).LaunchReaction is { GroundCrossed: true }
                ? LightPunch | LightKick : None;
            var step = simulation.Step(state, seat == 0 ?
                new FrameInput(i, defense, attack) : new FrameInput(i, attack, defense));
            var frame = new PresentationFrame(1, i, state, step.State, step.Events, step.EventAnchors);
            if (step.Events.Any(e => e.Type == BattleEventType.Hit)) contact = i;
            var before = clock.Sample(seat);
            foreach (var variant in new[] { clock, control })
            {
                string id = variant == clock ? target.FighterId : "UnmappedVisual";
                Require(variant.Confirm(frame), "Missing confirmed hit test frame");
                while (variant.Next(out var pose))
                    variant.Project(pose, seat == 0 ? id : attacker.FighterId,
                        seat == 1 ? id : attacker.FighterId, maxPaused: false);
                Require(variant.Sample(1 - seat) == null && variant.RecoveryController(1 - seat) == 0, "Seat leaked");
            }
            int controller = clock.RecoveryController(seat);
            if (controller != 0)
            {
                Require(controller == (tech ? 5201 : 5120) && reset < 0 && before.HasValue &&
                    step.State.Fighter(seat).LaunchReaction is { Ticks: 1 } current &&
                    current.Phase == (tech ? LaunchReactionPhase.Tech : LaunchReactionPhase.Wakeup),
                    "Unexpected recovery edge");
                reset = i;
                age = before!.Value.Age;
            }
            Require(control.RecoveryController(seat) == 0 && (reset < 0
                ? control.Sample(seat)?.Age == clock.Sample(seat)?.Age
                : clock.Sample(seat) == null && control.Sample(seat) != null), "Early, late or unscoped restoration");
            state = step.State;
        }
        Require(contact >= 0 && reset > contact, $"Missing reset for {target.FighterId}, tech={tech}, hit={contact}");
        Console.WriteLine($"P{seat+1} {target.FighterId} hit={contact} ageBefore={age} " +
            $"controller={(tech ? 5201 : 5120)} reset={reset} hp={state.Fighter(seat).Health}");
    }

#if L2_CONFIRM
    public static void CancelPredictedKo(FighterDefinition fighter)
    {
        var sim = new BattleSimulation(new FightRoster(fighter, fighter, usePlayerRecoveryRules: true),
            StageDefinition.CreatePlayerArena(-235, 235, 60, true), playRoundEndOutro: true);
        var initial = new BattleState(0, [FighterState.Create(0, 1000, -20, Facing.Right),
            FighterState.Create(1, 1000, 20, Facing.Left) with { Health = 1 }], BattleState.CurrentStateVersion);
        var session = new RollbackSession(sim, initial, 0, 0, 24);
        var clock = Probe("TerryStandLightPunch205");
        int confirmed = 0, guards = 0;
        session.Confirmed += c =>
        {
            Require(c.Frame == confirmed++, "Non-contiguous confirmation");
            var frame = new PresentationFrame(1, c.Frame, c.Before, c.Step.State, c.Step.Events, c.Step.EventAnchors);
            Require(clock.Confirm(frame) && !clock.Confirm(frame), "Replayed confirmation");
            while (clock.Next(out var pose)) clock.Project(pose, fighter.FighterId, fighter.FighterId, false);
            guards += frame.Events.Count(e => e.Type == BattleEventType.Blocked);
            Require(clock.Pending == 0 && clock.FocusTicks == 0 && clock.Sample(1) == null &&
                !frame.Events.Any(e => e.Type is BattleEventType.Hit or BattleEventType.Knockout), "Prediction leaked");
        };
        for (int i = 0; i < 10; i++) Require(session.TryAdvance(i == 0 ? LightPunch : None), "Advance failed");
        Require(session.CurrentState.RoundOutro.IsActive && session.CurrentState.Fighter(1).Health == 0 &&
            confirmed == 0 && clock.Pose == null, "Prediction missing or prematurely consumed");
        Require(session.ReceiveInput(5, Right) && !session.CurrentState.RoundOutro.IsActive &&
            session.CurrentState.Fighter(1).Health == 1 && confirmed == 0 && clock.Pose == null, "Correction failed");
        for (int i = 0; i < 10; i++)
            for (int repeat = 0; repeat < 2; repeat++)
                Require(session.ReceiveInput(i, i == 5 ? Right : None), "Confirmation failed");
        Require(confirmed == 10 && guards == 1 && session.ReplayedFrames > 0, "Wrong guard feedback");
        Console.WriteLine($"L2 predicted KO revoked: replayed={session.ReplayedFrames} confirmed={confirmed} " +
            $"guard={guards} hits=0 KO=0 samples=0");
    }
#endif
}
