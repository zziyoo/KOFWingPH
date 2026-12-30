using NewKOF.AiExchange;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Commands;

namespace NewKOF.AiPolicies;

// Only created next to a controlled rollout. A v1 stream has no decision identifiers.
internal sealed class BlockTrace
{
    private sealed record Block(int Start, string? Command, int Button);
    private readonly List<Block> _frames = [];
    private readonly Dictionary<int, int> _rewards = [];
    private readonly HashSet<int> _settled = [];
    public int Seat { get; }
    public int Round { get; }
    public int OriginalReward { get; private set; }
    public int TotalReward => _rewards.Values.Sum();
    public int CrossBlockDamage { get; private set; }
    public int Transferred { get; private set; }
    internal IReadOnlyDictionary<int, int> Rewards => _rewards;

    private BlockTrace(int seat, int round) => (Seat, Round) = (seat, round);

    internal static BlockTrace Replay(Fixture fixture, EdgeModel model, int epsilon, int round,
        IEnumerable<Transition> steps)
    {
        var trace = new BlockTrace(fixture.Seat, round);
        var state = new Cursor(0, 0, 0, AiRandom.DeriveSeed(fixture.Seed, 0, round, 0));
        Block? current = null;
        bool ended = false;
        foreach (var t in steps)
        {
            var o = t.Observation;
            if (ended || o.Round != round || o.Frame != trace._frames.Count ||
                o.Self.Fighter != fixture.Player || o.Opponent.Fighter != fixture.Rival)
                throw new InvalidDataException("Unexpected policy input.");
            var d = model.Step(o, state, false, epsilon);
            if (d.Bits != t.Action) throw new InvalidDataException("Policy did not reproduce committed input.");
            state = d.Next;
            if (d.Selected)
            {
                var script = MoveScripts.Get(o, state.Choice);
                current = script == null ? new(o.Frame, null, -1) :
                    new(o.Frame, MoveScripts.Names[state.Choice], o.Frame + script.Steps.Length - 2);
                trace._rewards.Add(o.Frame, 0);
            }
            if (current == null) throw new InvalidDataException("Missing decision.");
            trace._frames.Add(current);
            int reward = t.Dealt - t.Taken + 100 * t.RoundResult + 200 * t.MatchResult;
            trace._rewards[current.Start] += reward;
            trace.OriginalReward += reward;
            ended = t.RoundEnded;
        }
        if (!ended) throw new InvalidDataException("Incomplete policy round.");
        return trace;
    }

    internal int? Resolve(CommandMatch consumed)
    {
        if (consumed.PlayerIndex != Seat || (uint)consumed.ButtonFrame >= _frames.Count) return null;
        var block = _frames[consumed.ButtonFrame];
        if (block.Button != consumed.ButtonFrame || block.Command != consumed.CommandId ||
            consumed.DirectionFrames.Any(f => f < block.Start || f > block.Button)) return null;
        return block.Start;
    }

    // Keep v3's half split to isolate evidence quality. No cross-round transfers or training.
    internal void Settle(int eventId, int frame, int start, int damage)
    {
        if (start > frame || !_rewards.ContainsKey(start) || !_settled.Add(eventId))
            throw new InvalidDataException("Duplicate or invalid settlement.");
        int current = _frames[frame].Start;
        if (current == start) return;
        int half = damage / 2;
        _rewards[current] -= half;
        _rewards[start] += half;
        CrossBlockDamage += damage;
        Transferred += half;
    }
}
