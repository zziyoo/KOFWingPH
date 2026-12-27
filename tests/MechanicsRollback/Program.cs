using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using static NewKOF.BattleCore.Input.InputBits;

int cases = 0, replayed = 0, confirmed = 0;
foreach (var scenario in Enum.GetValues<Scenario>())
foreach (int source in new[] { 0, 1 })
foreach (int sign in new[] { 1, -1 })
    Verify(scenario, source, sign);
if ((cases, confirmed, replayed) != (16, 768, 232))
    throw new InvalidOperationException($"Unexpected coverage {cases}/{confirmed}/{replayed}.");
Console.WriteLine($"PASS {cases} cases, {confirmed} confirmed frames, {replayed} replayed frames");
Console.WriteLine("Both checkpoint writers restored and stepped. Ordinary duels share one wire encoding.");

void Verify(Scenario scenario, int source, int sign)
{
    bool guard = scenario == Scenario.Guard;
    bool air = scenario == Scenario.Air;
    int target = 1 - source;
    int local = guard || air ? target : source;
    InputBits back = sign == 1 ? Right : Left;
    var jab = guard
        ? new MoveDefinition("Jab", "A", 2, 1, 4, guardThreatFrames: 2, guardThreatBox: new FixedRect(40, 100, 30, 90))
        : new MoveDefinition("Jab", "A", 1, 2, 6, attacks: [
            new AttackDefinition(48, 45, 35, 70, damage: 10, hitstunFrames: 5, blockstunFrames: 3,
                hitstopFrames: 3, counterHitBonus: new CounterHitBonus(5, 4, 2))]);
    var one = new FighterDefinition("One", [new CommandDefinition("A", [], LightPunch)], [jab]);
    var two = new FighterDefinition("Two", [new CommandDefinition("A", [], LightPunch)],
        [new MoveDefinition("Slow", "A", 3, 2, 6)],
        movement: MovementDefinition.CreateDefault(automaticAirTechRise: 20));
    var roster = new FightRoster(source == 0 ? one : two, source == 0 ? two : one, usePlayerRecoveryRules: true);
    int x = sign * (guard ? 80 : 640);
    FighterState[] fighters = new FighterState[2];
    fighters[source] = FighterState.Create(source, 1000, x - (guard ? 80 : 60) * sign, sign > 0 ? Facing.Right : Facing.Left);
    fighters[target] = FighterState.Create(target, scenario == Scenario.RevokeKO ? 5 : 1000, x,
        sign > 0 ? Facing.Left : Facing.Right);
    if (air)
        fighters[target] = fighters[target] with
        {
            LogicState = FighterLogicState.Airborne, PositionY = 40, VelocityY = -1, JumpKind = JumpKind.HighJump
        };
    var initial = new BattleState(0, fighters, BattleState.CurrentStateVersion);
    var expected = initial;
    var direct = new BattleSimulation(roster);
    var steps = new List<BattleStepResult>();
    int corrections = 0, replayCount = 0;
    void Check(bool condition, string reason)
    {
        if (!condition)
            throw new InvalidOperationException($"{scenario} P{source+1} sign={sign} F{expected.Frame} {reason}");
    }
    InputBits Local(int f) => guard ? back : !air && f == 0 ? LightPunch : None;
    InputBits Remote(int f) => scenario == Scenario.RevokeKO ? back :
        f == 0 ? LightPunch : air && f == 2 ? Down : None;

    FrameInput Pair(int f, InputBits other) => local == 0
        ? new FrameInput(f, Local(f), other) : new FrameInput(f, other, Local(f));
    BattleState Before(int f) => f == 0 ? initial : steps[f - 1].State;

    void Match(BattleStepResult actual, BattleStepResult clean)
    {
        Check(actual.Input == clean.Input && actual.FrameBefore == clean.FrameBefore &&
            actual.FrameAfter == clean.FrameAfter, "input or frame");
        Check(actual.Events.SequenceEqual(clean.Events) && actual.Contacts.SequenceEqual(clean.Contacts) &&
            actual.ContactBoxes.SequenceEqual(clean.ContactBoxes) && actual.EventAnchors.SequenceEqual(clean.EventAnchors),
            "contact or ordered feedback");
        Check(actual.State.Fighters.SequenceEqual(clean.State.Fighters), "fighters");
        Check(BattleCheckpoint.Write(actual.State).AsSpan().SequenceEqual(BattleCheckpoint.Write(clean.State)),
            "checkpoint bytes");
    }

    // Replay from real bytes, once per writer. Neither run inherits a simulator
    // instance or a fighter record from the speculative suffix.
    void ReplaceFrom(int first, int end, InputBits other)
    {
        var before = Before(first);
        var current = BattleCheckpoint.Write(before);
        var historical = BattleCheckpoint.WriteHistorical(before);
        Check(current.AsSpan().SequenceEqual(historical), "unexpected root extension in ordinary duel");
        var a = BattleCheckpoint.Read(current);
        var b = BattleCheckpoint.Read(historical);
        var left = new BattleSimulation(roster);
        var right = new BattleSimulation(roster);
        steps.RemoveRange(first, steps.Count - first);
        for (int f = first; f < end; f++)
        {
            var input = Pair(f, other);
            var step = left.Step(a, input);
            var old = right.Step(b, input);
            Match(step, old);
            steps.Add(step);
            a = step.State;
            b = old.State;
        }
    }

    int count = 0, hits = 0, counters = 0, blocks = 0, entries = 0, frozen = 0;
    FixedPoint peak = default, origin = default;
    void Receive(int f, InputBits other)
    {
        if (f < count)
        {
            Check(steps[f].Input == Pair(f, other), "conflicting duplicate");
            return;
        }
        Check(f == count, "confirmation sequence");
        if (f == steps.Count) ReplaceFrom(f, f + 1, other);
        else if (steps[f].Input != Pair(f, other))
        {
            if (air && f == 2)
                Check(Before(f).Fighter(target) is { IsInAirTech: true, HitstopRemainingFrames: 3 },
                    "correction did not start in hitstop");
            corrections++;
            replayCount += steps.Count - f;
            ReplaceFrom(f, steps.Count, other);
        }

        var step = steps[f];
        var clean = direct.Step(expected, Pair(f, Remote(f)));
        Match(step, clean);
        Check(!step.State.Round.IsFinished && !step.Events.Any(e =>
            e.Type is BattleEventType.Knockout or BattleEventType.DoubleKnockout or BattleEventType.RoundEnded),
            "speculative KO survived correction");
        hits += step.Events.Count(e => e.Type == BattleEventType.Hit);
        counters += step.Events.Count(e => e.CounterHit);
        blocks += step.Events.Count(e => e.Type == BattleEventType.Blocked);
        if (scenario == Scenario.Counter && f == 1)
            Check(step.Events.Single(e => e.Type == BattleEventType.Hit) is
                { CounterPhase: CounterHitPhase.Startup, Amount: 15 }, "late startup counter");
        var after = step.State.Fighter(target);
        if (guard && f is 1 or 2)
            Check(after.PositionX == x + sign * FixedPoint.FromFraction(3, 2) && after.StunRemainingFrames == 0, "guard");
        if (guard && f == 3) Check(after.PositionX == x + sign * 3, "guard release");
        if (air && after.IsInAirTech)
        {
            var before = Before(f).Fighter(target);
            if (!before.IsInAirTech)
            {
                entries++;
                origin = after.PositionY;
            }
            else if (before.HitstopRemainingFrames > 0)
            {
                frozen++;
                Check(before.PositionY == after.PositionY && before.VelocityY == after.VelocityY, "freeze");
            }
            else
                Check(after.VelocityY == before.VelocityY - FixedPoint.FromFraction(1, 2), "repeat lift");
            if (after.PositionY > peak) peak = after.PositionY;
        }
        expected = clean.State;
        count++;
    }

    // The missing seat initially predicts neutral. Each late input becomes
    // the held prediction for all remaining unconfirmed frames in the window.
    int window = scenario == Scenario.RevokeKO ? 2 : 8;
    ReplaceFrom(0, window, None);
    Check(count == 0, "speculative feedback");
    if (scenario == Scenario.RevokeKO)
        Check(steps[^1].State.Round.WinnerFighterId == source && steps[^1].State.Fighter(target).Health == 0 &&
            steps[^1].Events.Count(e => e.Type == BattleEventType.Knockout) == 1 &&
            steps[^1].Events.Count(e => e.Type == BattleEventType.RoundEnded) == 1, "missing predicted KO");
    if (guard) Check(steps[^1].State.Fighter(target).PositionX == x + sign * 12, "predicted retreat");
    if (scenario == Scenario.Counter)
        Check(steps[1].Events.Single(e => e.Type == BattleEventType.Hit) is
            { CounterHit: false, Amount: 10 }, "missing predicted normal hit");
    Receive(0, Remote(0));
    if (air) Check(steps[1].State.Fighter(target).IsInAirTech, "missing corrected entry");
    for (int f = 1; f < window; f++) Receive(f, Remote(f));
    Receive(0, Remote(0));
    Check(count == window, "duplicate confirmation");
    for (int f = window; f < 48; f++) Receive(f, Remote(f));
    Check(count == 48 && corrections == (air ? 4 : scenario == Scenario.RevokeKO ? 1 : 2), "window");
    Check(hits == (air || scenario == Scenario.Counter ? 1 : 0) && counters == (scenario == Scenario.Counter ? 1 : 0)
        && blocks == (scenario == Scenario.RevokeKO ? 1 : 0), "effects");
    if (air)
        Check(entries == 1 && frozen == 3 && !expected.Fighter(target).IsInAirTech &&
            Math.Abs((peak - origin - 20).RawValue) <= 4, "air recovery");
    Console.WriteLine($"PASS {scenario} P{source+1} sign={sign} replayed={replayCount} rise={peak-origin}");
    cases++;
    confirmed += count;
    replayed += replayCount;
}

enum Scenario { RevokeKO, Counter, Air, Guard }
