using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.AiPolicies;

// Synthetic fixtures only. No user characters or changes to the v1 roster.
internal static class ReflectionStudy
{
    internal enum Scenario { ShortBox, Original, Boost, Mirror, Clash, Destroy, Capped, Reset, Rally,
        ReturnClash, Guard, Knockout, TurnClash }

    internal sealed record Frame(BattleState Before, BattleStepResult Step);
    internal sealed record Trial(FightRoster Roster, List<Frame> Frames);

    internal static string FighterJson(Scenario scenario, int seat)
    {
        using var file = typeof(ReflectionStudy).Assembly.GetManifestResourceStream("audit.R17.json")!;
        var json = JsonNode.Parse(file)!;
        json["fighterId"] = $"Audit{seat}";
        JsonNode Move(string name) => json["moves"]!.AsArray().Single(m => (string?)m!["moveId"] == name)!;
        var rules = Move("Fireball")["projectiles"]![0]!["interaction"]!;
        rules["clashHits"] = 1;
        rules["maxReflections"] = scenario == Scenario.Capped ? 1 : 2;
        if (scenario != Scenario.ShortBox)
            rules["clashHitbox"] = JsonNode.Parse("""
                {"minX":{"numerator":-8,"denominator":1},"maxX":{"numerator":36,"denominator":1},
                 "minY":{"numerator":-8,"denominator":1},"maxY":{"numerator":8,"denominator":1}}
                """);
        if (scenario == Scenario.TurnClash)
        {
            // Two casts from the same seat. Only the first reaches the sensor,
            // then its flipped box overlaps the second before ownership commits.
            Move("Fireball")["projectiles"]![0]!["maxAlive"] = 2;
            rules["clashHitbox"]!["maxX"]!["numerator"] = 60;
        }
        var response = Move("Reflect")["reversals"]![0]!;
        if (scenario == Scenario.Destroy) response["projectileResponse"] = "Destroy";
        else if (scenario != Scenario.Original)
        {
            decimal scale = (scenario, seat) switch
            {
                (Scenario.Reset, 0) => 1m,
                (Scenario.Rally, 0) => 1.25m,
                _ => 1.5m
            };
            if (scale != 1m) response["reflectionDamageMultiplier"] = scale;
        }
        return json.ToJsonString();
    }

    private static FighterDefinition Fighter(Scenario scenario, int seat) =>
        FighterDataLoader.Load(FighterJson(scenario, seat));

    private static FrameInput Keys(Scenario scenario, int frame)
    {
        bool repeat = scenario is Scenario.Reset or Scenario.Capped or Scenario.Rally;
        var left = frame == 0 || scenario == Scenario.ReturnClash && frame == 23 ? LightKick :
            repeat && frame == 25 ? HeavyPunch : scenario == Scenario.Guard && frame >= 25 ? Down | Left : None;
        var right = scenario == Scenario.Clash ? (frame == 0 ? LightKick : None) :
            frame == 15 || repeat && frame == 39 ? HeavyPunch : None;
        if (scenario == Scenario.TurnClash)
            return new(frame, frame is 0 or 18 ? LightKick : None, frame == 24 ? HeavyPunch : None);
        return scenario == Scenario.Mirror ? new(frame, right, left) : new(frame, left, right);
    }

    internal static Trial Play(Scenario scenario)
    {
        var roster = new FightRoster(Fighter(scenario, 0), Fighter(scenario, 1), usePlayerRecoveryRules: true);
        var match = new MatchSession(new MatchRules(), (_, _) => roster, initialStateFactory: rules =>
        {
            var fighters = BattleState.CreateDefault().Fighters.ToArray();
            if (scenario == Scenario.Knockout) fighters[0] = fighters[0] with { Health = 35 };
            return new BattleState(0, fighters, BattleState.CurrentStateVersion,
                roundTimerRemainingFrames: rules.RoundTimerFrames);
        });
        match.StartMatch();
        var frames = new List<Frame>();
        var session = match.CurrentRound!;
        while (match.State.IsRoundLive && frames.Count < 72)
        {
            var before = session.CurrentState;
            var keys = Keys(scenario, before.Frame);
            match.RoundInputBuffer.Sample(keys.Player1, keys.Player2);
            if (match.Advance(FixedStepScheduler.FixedStepSeconds, match.RoundInputBuffer) != 1 ||
                !match.IsFrameSyncIntact || session.LastCommittedStep!.Input != keys)
                throw new InvalidDataException("Fixture input did not commit.");
            frames.Add(new(before, session.LastCommittedStep));
        }
        return new(roster, frames);
    }

    private static object Analyze(Scenario scenario)
    {
        var trial = Play(scenario);
        var ledger = new CreditRound(trial.Roster, reflections: true);
        var baseline = new CreditRound(trial.Roster);
        var simulation = new BattleSimulation(trial.Roster);
        BattleState? restored = null;
        int restores = 0;
        foreach (var (before, step) in trial.Frames)
        {
            if (restored == null || before.Frame == 15 || before.Projectiles.Any(p => p.ReflectionCount > 0))
            {
                restored = BattleCheckpoint.Read(BattleCheckpoint.Write(before));
                restores++;
            }
            var replay = simulation.Step(restored, step.Input);
            CreditAudit.CheckShadow(step, replay);
            restored = replay.State;
            baseline.Push(before, step);
            ledger.Push(before, step);
        }
        var events = trial.Frames.SelectMany(frame => frame.Step.Events).ToArray();
        var end = trial.Frames[^1].Step.State;
        return new
        {
            scenario = scenario.ToString(), frames = trial.Frames.Count, restores,
            reflect = events.Count(e => e.Type == BattleEventType.ProjectileReflected),
            clashEvents = events.Count(e => e.Type == BattleEventType.ProjectileClash),
            destroy = events.Count(e => e.Type == BattleEventType.ProjectileDestroyed),
            ko = events.Count(e => e.Type == BattleEventType.Knockout),
            previousUnresolved = baseline.Seats.Sum(s => s.UnresolvedDamage),
            ledger.ConfirmedTurns, returnedDamage = ledger.Returns.Sum(d => d.Amount),
            ledger.Clashes, health = end.Fighters.Select(f => f.Health).ToArray(), ledger.Flags,
            seats = ledger.Seats.Select(s => new { s.Starts, s.Commands, s.Births, s.BoundBirths,
                s.ProjectileHits, s.ProjectileGuards, s.Dealt, s.MoveDamage, s.CommandDamage,
                s.UnresolvedDamage, s.BlockDamage }).ToArray()
        };
    }

    public static object Run() => new { version = 1, reports = Enum.GetValues<Scenario>().Select(Analyze).ToArray() };
}
