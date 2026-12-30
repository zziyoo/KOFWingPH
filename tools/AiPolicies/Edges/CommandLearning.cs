using NewKOF.AiExchange;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;

namespace NewKOF.AiPolicies;

internal sealed class CommandLearning
{
    public int Edges { get; private set; }
    public int Unconfirmed { get; private set; }
    public int Unavailable { get; private set; }
    public int[] Starts { get; } = new int[MoveScripts.Count];
    public int[] Labels { get; } = new int[MoveScripts.Count];

    // Label only when the canonical prefix through the button edge AND the move
    // started on that edge agree. Ambiguous buffered/cancel inputs are not guessed.
    public static (int Start, int Code)? Align(IReadOnlyList<ImitationExample> round, int f, string move)
    {
        var edge = round[f];
        if (ButtonAudit.Rising(f == 0 ? 0 : round[f - 1].Action, edge.Action) == 0) return null;
        for (int code = 4; code < MoveScripts.Count; code++)
        {
            if (MoveScripts.Get(edge.Observation, code) is not { } script || script.MoveId != move) continue;
            int start = f - (script.Steps.Length - 2);
            if (start < 0) return null;
            for (int i = start; i <= f; i++)
                if (round[i].Action != MoveScripts.At(round[i].Observation, code, i - start)) return null;
            return (start, code);
        }
        return null;
    }

    public void Observe(EdgeModel model, VerifiedMatch teacher, IReadOnlyList<NewKOF.BattleCore.Match.MatchEvent> events,
        int seat)
    {
        foreach (var group in teacher.Imitation(seat).GroupBy(x => x.Observation.Round))
        {
            var rows = group.ToArray();
            var moves = events.Where(e => e.RoundNumber == group.Key && e.Type == BattleEventType.MoveStarted &&
                e.RoundEvent.SourceFighterId == seat).ToDictionary(e => e.RoundEvent.Frame, e => e.RoundEvent.MoveId);
            var labels = new int[rows.Length];
            for (int f = 0; f < rows.Length; f++)
            {
                if (ButtonAudit.Rising(f == 0 ? 0 : rows[f-1].Action, rows[f].Action) == 0) continue;
                Edges++;
                if (moves.GetValueOrDefault(f) is not { } move || Align(rows, f, move) is not { } label)
                {
                    Unconfirmed++;
                    continue;
                }
                Starts[label.Code]++;
                for (int j = label.Start; j <= f; j++) labels[j] = -1;
                if ((MoveScripts.Mask(rows[label.Start].Observation) & (1 << label.Code)) == 0)
                {
                    Unavailable++;
                    continue;
                }
                labels[label.Start] = label.Code;
                Labels[label.Code]++;
            }
            int age = 0;
            for (int f = 0; f < rows.Length; f++)
            {
                var obs = rows[f].Observation;
                age = EdgeModel.Advance(obs, age);
                if (age == 0 || labels[f] < 0) continue;
                int code = labels[f];
                if (code == 0)
                {
                    var bits = Features.Orient(rows[f].Action, obs.Self.Facing);
                    if ((bits & DirectionResolver.AttackButtons) != 0) continue;
                    code = bits switch
                    {
                        InputBits.Right => 1, InputBits.Left => 2, InputBits.Left | InputBits.Down => 3, _ => 0
                    };
                }
                model.Votes[EdgeModel.VoteKey(obs, age)][code]++;
            }
        }
    }
}
