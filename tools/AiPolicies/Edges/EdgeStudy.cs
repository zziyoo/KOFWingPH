using NewKOF.AiExchange;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;

namespace NewKOF.AiPolicies;

internal sealed class AgreementAudit
{
    private readonly ActionMetrics _levels = new(), _edges = new();
    private readonly ButtonAudit _buttons = new();
    private InputBits _priorLabel, _priorOutput;

    public void Add(ImitationExample row, InputBits prediction)
    {
        if (row.Observation.Frame == 0) _priorLabel = _priorOutput = 0;
        _levels.Add(row.Action, prediction);
        _edges.Add(ButtonAudit.Rising(_priorLabel, row.Action), ButtonAudit.Rising(_priorOutput, prediction));
        _buttons.Add(row.Observation.Frame, prediction);
        _priorLabel = row.Action;
        _priorOutput = prediction;
    }

    public object Report() => new { levels = _levels.Report(), edges = _edges.Report(), presses = _buttons.Report() };
}

// Compare the learned support actually encountered at decision time. Table sizes,
// masks, trajectories and legal actions differ across generations.
internal sealed class DecisionSupport(int[][] visits)
{
    private readonly HashSet<(int Key, int Action)> _offered = [];
    private int _decisions, _newState, _newChoice;

    public void Add(int key, int mask, int choice)
    {
        _decisions++;
        if (visits[key].All(n => n == 0)) _newState++;
        if (visits[key][choice] == 0) _newChoice++;
        for (int action = 0; action < visits[key].Length; action++)
            if ((mask & (1 << action)) != 0) _offered.Add((key, action));
    }

    public object Report() => new
    {
        trainedCells = visits.Sum(r => r.Count(n => n > 0)),
        availableCells = _offered.Count, coveredCells = _offered.Count(c => visits[c.Key][c.Action] > 0),
        decisions = _decisions, unseenStateDecisions = _newState, unseenChoiceDecisions = _newChoice
    };
}

internal static class EdgeStudy
{
    private static object TeacherEvaluation(Weights control, EdgeModel model, bool dev)
    {
        var baseline = new AgreementAudit();
        var candidate = new AgreementAudit();
        var buttons = new ButtonAudit();
        var moves = new Diagnostics();
        var games = new Scores();
        foreach (var (seed, m) in EdgeArena.Teachers(dev ? EdgePlan.Development : EdgePlan.Final, dev ? 5 : 15))
        {
            games.Add(m.Game, 0);
            for (int seat = 0; seat < 2; seat++)
            {
                foreach (var e in m.Events) moves.Observe(e, seat);
                int age = 0, unlock = 0;
                Cursor memory = default;
                foreach (var row in m.Game.Imitation(seat))
                {
                    var o = row.Observation;
                    if (o.Frame == 0)
                    {
                        uint rng = AiRandom.DeriveSeed(seed, 0, o.Round, 0);
                        memory = new(0, 0, 0, seat == 0 ? rng : rng ^ 0xA511E9B3u);
                    }
                    var v2 = Temporal.Predict(control.Masks, o, age, unlock);
                    var v3 = model.Step(o, memory, true, 0);
                    age = v2.Age;
                    unlock = v2.Unlock;
                    memory = v3.Next;
                    buttons.Add(o.Frame, row.Action);
                    baseline.Add(row, v2.Bits);
                    candidate.Add(row, v3.Bits);
                }
            }
        }
        return new { games, teacher = buttons.Report(), moves.Starts,
            temporal = baseline.Report(), commands = candidate.Report() };
    }

    public static object Study(string v2, string v3, bool dev)
    {
        var control = EdgeFile.Control(v2);
        var model = EdgeFile.Load(v3);
        var original = PolicyFile.Encode(control);
        var before = EdgeFile.Encode(model);
        object agreement = TeacherEvaluation(control, model, dev);
        var fixtures = EdgePlan.Fixtures(dev).ToArray();
        var reports = new List<object>();
        foreach (string mode in EdgePlan.Modes)
        {
            var diagnostics = new Diagnostics();
            var buttons = new ButtonAudit();
            var coverage = mode == "curriculum" ? new Curriculum() : null;
            var support = mode switch
            {
                "adaptive" => new DecisionSupport(control.Visits),
                "curriculum" => new DecisionSupport(model.Visits),
                _ => null
            };
            var scores = new Scores();
            var results = new List<object>();
            foreach (var f in fixtures)
            {
                var m = EdgeArena.Play(f, mode, model, control);
                foreach (var e in m.Events) diagnostics.Observe(e, f.Seat);
                foreach (var row in m.Game.Imitation(f.Seat)) buttons.Add(row.Observation.Frame, row.Action);
                if (mode == "adaptive")
                {
                    var blocks = Weights.Read(m.Game.Reinforcement(f.Seat));
                    diagnostics.Count(blocks);
                    foreach (var b in blocks) support!.Add(b.Key, b.Mask, b.Action);
                }
                if (coverage != null)
                    foreach (var b in coverage.Read(model, f, 0, m.Game, m.Events))
                        support!.Add(b.Key, b.Mask, b.Choice);
                var local = new Scores();
                local.Add(m.Game, f.Seat);
                scores.Add(m.Game, f.Seat);
                results.Add(new { outcome = local.Wins - local.Losses, local.Dealt, local.Taken,
                    local.Rounds, local.Frames, sha256 = Wire.Hash(m.Game.Encode()) });
            }
            reports.Add(new { mode, scores, diagnostics, presses = buttons.Report(), coverage, support = support?.Report(), results });
        }
        if (!before.AsSpan().SequenceEqual(EdgeFile.Encode(model)) ||
            !original.AsSpan().SequenceEqual(PolicyFile.Encode(control))) throw new InvalidOperationException();
        return new { development = dev, baseline = Wire.Hash(original), sha256 = Wire.Hash(before), agreement,
            fixtures = fixtures.Select(f => new { f.Seed, f.Player, f.Rival, seat = f.Seat + 1,
                difficulty = f.Difficulty.ToString(), tactic = f.Tactic.ToString(), f.Seconds }).ToArray(), reports };
    }

    public static object Duel(string v2, string v3, bool dev, int index, string mode, string output)
    {
        if (!EdgePlan.Modes.Contains(mode)) throw new ArgumentException();
        var f = EdgePlan.Fixtures(dev).ElementAt(index);
        var match = EdgeArena.Play(f, mode, EdgeFile.Load(v3), EdgeFile.Control(v2));
        byte[] bytes = match.Game.Encode();
        AiExchange.Program.Save(output, file => file.Write(bytes));
        return new { index, mode, match.Game.Result, sha256 = Wire.Hash(bytes) };
    }
}
