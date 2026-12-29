using System.Text.Json;
using NewKOF.AiExchange;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using static NewKOF.AiPolicies.ReflectionStudy;

namespace NewKOF.AiPolicies;

internal static class RewardStudy
{
    internal static RewardWeights Weights(string? path) =>
        path == null ? RewardWeights.Zero : RewardWeights.Parse(CreditAudit.ReadLocal(path, 4096));

    internal static RewardLedger Measure(string name, Trial trial, BattleSimulation? simulation = null)
    {
        if (trial.Frames.Count == 0) throw new InvalidDataException("Missing trial.");
        var builder = new RewardBuilder();
        var credit = new CreditRound(trial.Roster, reflections: true);
        simulation ??= new BattleSimulation(trial.Roster);
        var initial = trial.Frames[0].Before;
        var checkpoint = BattleCheckpoint.Write(initial);
        string setup = Wire.Hash(JsonSerializer.SerializeToUtf8Bytes(new
        {
            version = 1, name, initial = Wire.Hash(checkpoint), trial.Roster
        }));
        string transcript = setup;
        foreach (var (before, step) in trial.Frames)
        {
            if (!checkpoint.AsSpan().SequenceEqual(BattleCheckpoint.Write(before)))
                throw new InvalidDataException("Discontinuous state.");
            var shadow = simulation.Step(BattleCheckpoint.Read(checkpoint), step.Input);
            CreditAudit.CheckShadow(step, shadow);
            builder.Commit(credit, 1, before, step);
            checkpoint = BattleCheckpoint.Write(step.State);
            transcript = Wire.Hash(Wire.Json(new { previous = transcript, step.Input, state = Wire.Hash(checkpoint),
                step.Events, step.ContactBoxes, step.EventAnchors }));
        }
        // Scripted synthetic inputs use no seeded policy. Initial RNG state is covered by setup.
        return builder.Finish(credit.Flags, new("synthetic", name, transcript, setup,
            null, null, null, initial.StateVersion));
    }

    internal static Trial Conflicts()
    {
        var basis = TradeStudy.Play(false);
        var sim = new BattleSimulation(basis.Roster);
        var start = basis.Frames[0].Before;
        var step = sim.Step(start, new(0, InputBits.Left | InputBits.Right, InputBits.Up | InputBits.Down));
        return new(basis.Roster, [new(start, step)]);
    }

    internal static object Run(RewardWeights weights)
    {
        var reports = new List<RewardReport>();
        var delays = new List<object>();
        void Check(string id, Trial truth, int? first = null, int remote = 1)
        {
            var ledger = Measure(id, truth);
            var report = ledger.Evaluate(weights);
            reports.Add(report);
            if (first == null) return;
            var (corrected, replayed, duplicates) = LateInputs.Exercise(truth, first.Value, remote);
            var repeat = Measure(id, corrected);
            if (replayed == 0 || duplicates == 0 || !ledger.Facts.SequenceEqual(repeat.Facts) ||
                report.EvaluationSha256 != repeat.Evaluate(weights).EvaluationSha256)
                throw new InvalidDataException("Correction changed the committed ledger.");
            delays.Add(new { id, replayed, duplicates, report.EvaluationSha256 });
        }

        foreach (var scenario in Enum.GetValues<Scenario>())
            Check(scenario.ToString(), Play(scenario),
                scenario is Scenario.Boost or Scenario.Mirror ? 15 : null, scenario == Scenario.Mirror ? 0 : 1);
        Check("Trade", TradeStudy.Play(false), 0);
        Check("DoubleKO", TradeStudy.Play(true), 0);
        Check("GuardJab", TradeStudy.Play(false, true), 0);
        Check("OppositeDirections", Conflicts());
        return new { version = RewardLedger.Version, reports, delays };
    }
}
