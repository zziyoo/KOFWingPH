using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using static NewKOF.BattleCore.Input.InputBits;

int replayed = 0, confirmed = 0;
foreach (var scenario in Enum.GetValues<Scenario>())
foreach (int source in new[] { 0, 1 })
foreach (int sign in new[] { 1, -1 })
    Verify(scenario, source, sign);
Console.WriteLine($"PASS 16 cases, {confirmed} confirmed frames, {replayed} replayed frames");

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
        [new MoveDefinition("Slow", "A", 3, 2, 6)]);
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
    var expected = new BattleState(0, fighters, BattleState.CurrentStateVersion);
    var direct = new BattleSimulation(roster);
    var session = new RollbackSession(new BattleSimulation(roster), expected, local, 0, 16);
    void Check(bool condition, string reason)
    {
        if (!condition)
            throw new InvalidOperationException($"{scenario} P{source+1} sign={sign} F{expected.Frame} {reason} {session.Error}");
    }
    InputBits Local(int f) => guard ? back : !air && f == 0 ? LightPunch : None;
    InputBits Remote(int f) => scenario == Scenario.RevokeKO ? back :
        f == 0 ? LightPunch : air && f == 2 ? Down : None;

    int count = 0, hits = 0, counters = 0, blocks = 0, entries = 0, frozen = 0;
    FixedPoint peak = default, origin = default;
    session.Confirmed += c =>
    {
        Check(c.Frame == count++, "confirmation sequence");
        int f = c.Frame;
        var pair = local == 0 ? new FrameInput(f, Local(f), Remote(f)) : new FrameInput(f, Remote(f), Local(f));
        Check(pair == c.Input, "input");
        var clean = direct.Step(expected, pair);
        Check(c.Hash == BattleCheckpoint.ComputeHash(clean.State), "checkpoint");
        Check(c.Step.Events.SequenceEqual(clean.Events), "events");
        Check(c.Step.State.Fighters.SequenceEqual(clean.State.Fighters), "fighters");
        hits += c.Step.Events.Count(e => e.Type == BattleEventType.Hit);
        counters += c.Step.Events.Count(e => e.CounterHit);
        blocks += c.Step.Events.Count(e => e.Type == BattleEventType.Blocked);
        var after = c.Step.State.Fighter(target);
        if (guard && f is 1 or 2)
            Check(after.PositionX == x + sign * FixedPoint.FromFraction(3, 2) && after.StunRemainingFrames == 0, "guard");
        if (guard && f == 3) Check(after.PositionX == x + sign * 3, "guard release");
        if (air && after.IsInAirTech)
        {
            var before = c.Before.Fighter(target);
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
    };

    // Delay remote input past the original contact, then correct the frozen suffix again.
    for (int f = 0; f < (scenario == Scenario.RevokeKO ? 2 : 8); f++)
        Check(session.TryAdvance(Local(f)), "prediction");
    Check(count == 0, "speculative feedback");
    if (scenario == Scenario.RevokeKO) Check(session.CurrentState.Round.IsFinished, "missing predicted KO");
    if (guard) Check(session.CurrentState.Fighter(target).PositionX == x + sign * 12, "predicted retreat");
    Check(session.ReceiveInput(0, Remote(0)), "first correction");
    if (air) Check(session.SpeculativeStep(1).State.Fighter(target).IsInAirTech, "missing corrected entry");
    for (int f = 1; f < session.NextFrame; f++) Check(session.ReceiveInput(f, Remote(f)), "late input");
    Check(session.ReceiveInput(0, Remote(0)), "duplicate");
    Check(!session.CurrentState.Round.IsFinished, "KO survived correction");
    for (int f = session.NextFrame; f < 48; f++)
        Check(session.ReceiveInput(f, Remote(f)) && session.TryAdvance(Local(f)), "tail");
    Check(count == 48 && session.RollbackCount >= 1 && session.Error == null, "window");
    Check(hits == (air || scenario == Scenario.Counter ? 1 : 0) && counters == (scenario == Scenario.Counter ? 1 : 0)
        && blocks == (scenario == Scenario.RevokeKO ? 1 : 0), "effects");
    if (air)
        Check(entries == 1 && frozen == 3 && !expected.Fighter(target).IsInAirTech &&
            Math.Abs((peak - origin - 20).RawValue) <= 4, "air recovery");
    Console.WriteLine($"PASS {scenario} P{source+1} sign={sign} replayed={session.ReplayedFrames} rise={peak-origin}");
    confirmed += count;
    replayed += session.ReplayedFrames;
}

enum Scenario { RevokeKO, Counter, Air, Guard }
