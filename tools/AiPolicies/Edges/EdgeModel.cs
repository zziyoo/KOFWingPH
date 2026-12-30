using NewKOF.AiExchange;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;

namespace NewKOF.AiPolicies;

internal readonly record struct Cursor(int Age, int Choice, int Unlock, uint Rng);
internal readonly record struct Decision(Cursor Next, InputBits Bits, bool Selected);

internal sealed class EdgeModel
{
    public int[][] Votes { get; init; } = Table(MoveScripts.Keys * 8);
    public int[][] Q { get; init; } = Table(MoveScripts.Keys);
    public int[][] Visits { get; init; } = Table(MoveScripts.Keys);
    private static int[][] Table(int rows) => Enumerable.Range(0, rows).Select(_ => new int[MoveScripts.Count]).ToArray();

    // First four free frames separately, then track phase on the same rhythm.
    internal static int Advance(Observation o, int age) => !Availability.Ready(o) ? 0 :
        o.Frame == 0 ? 1 : age == 8 ? 5 : age + 1;
    internal static int VoteKey(Observation o, int age) => (age - 1) * MoveScripts.Keys + MoveScripts.Key(o);

    private static int Best(int[] values, int mask)
    {
        int best = -1;
        for (int i = 0; i < MoveScripts.Count; i++)
            if ((mask & (1 << i)) != 0 && (best < 0 || values[i] > values[best])) best = i;
        return best < 0 ? throw new InvalidOperationException("Empty candidate set.") : best;
    }

    private int Imitate(Observation o, int age, int mask, ref uint rng)
    {
        var votes = Votes[VoteKey(o, age)];
        int attacks = 0;
        for (int i = 4; i < MoveScripts.Count; i++)
            if ((mask & (1 << i)) != 0) attacks += votes[i];
        // A one-to-four support threshold and a seeded draw among complete commands.
        // No single globally dominant button can erase minority moves in a shared bin.
        if (attacks == 0 || 4 * attacks < votes.Sum()) return Best(votes, 15);
        rng = AiRandom.Next(rng);
        int draw = (int)(rng % attacks);
        for (int i = 4; i < MoveScripts.Count; i++)
            if ((mask & (1 << i)) != 0 && (draw -= votes[i]) < 0) return i;
        throw new InvalidOperationException();
    }

    private int Choose(int key, int mask, int epsilon, ref uint rng)
    {
        if (epsilon == 0) return Best(Q[key], mask);
        // Training only. The airborne/range gate makes close throw opportunities rare.
        if ((mask & (1 << 5)) != 0 && Visits[key][5] == 0) return 5;
        uint coin = AiRandom.Next(rng);
        rng = AiRandom.Next(coin);
        int min = int.MaxValue;
        for (int i = 0; i < MoveScripts.Count; i++)
            if ((mask & (1 << i)) != 0) min = Math.Min(min, Visits[key][i]);
        if (min > 0 && coin % 100 >= epsilon) return Best(Q[key], mask);
        // First cover every legal action, then spend exploratory draws on least visited ones.
        int count = 0;
        Span<int> choices = stackalloc int[MoveScripts.Count];
        for (int i = 0; i < MoveScripts.Count; i++)
            if ((mask & (1 << i)) != 0 && Visits[key][i] == min) choices[count++] = i;
        return choices[(int)(rng % count)];
    }

    // Pure transition. All memory is carried in AiInputSource's transactional state.
    public Decision Step(Observation o, Cursor old, bool imitation, int epsilon)
    {
        int age = Advance(o, old.Age);
        var next = old with { Age = age };
        if (age == 0) return new(next with { Choice = 0 }, 0, false);
        if (o.Frame < old.Unlock)
        {
            int phase = o.Frame - (old.Unlock - Actions.Span);
            return new(next, MoveScripts.At(o, old.Choice, phase), false);
        }
        uint rng = old.Rng;
        int mask = MoveScripts.Mask(o);
        int action = imitation ? Imitate(o, age, mask, ref rng) : Choose(MoveScripts.Key(o), mask, epsilon, ref rng);
        int duration = imitation && action < 4 ? 1 : Actions.Span;
        return new(new(age, action, o.Frame + duration, rng), MoveScripts.At(o, action, 0), true);
    }

    public int Bootstrap(int key, int mask) => Q[key][Best(Q[key], mask)];
}

internal sealed class CommandPolicy(MatchSession match, EdgeModel model, bool imitation, int epsilon) : IAiPolicy
{
    public AiDecision Decide(AiObservation live, AiPolicyState committed)
    {
        var o = Views.From(live.State, match.State).For(live.Player, match.State.RoundNumber, live.Frame);
        var old = new Cursor(committed.ComboDepth, committed.PlanIndex, committed.NextDecisionFrame, committed.RandomState);
        var d = model.Step(o, old, imitation, epsilon);
        return new(d.Bits, committed with
        {
            NextFrame = live.Frame + 1, ComboDepth = d.Next.Age, PlanIndex = d.Next.Choice,
            NextDecisionFrame = d.Next.Unlock, RandomState = d.Next.Rng
        });
    }
}
