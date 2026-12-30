using System.Numerics;
using NewKOF.AiExchange;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;

namespace NewKOF.AiPolicies;

internal sealed class Weights
{
    public const int Rows = Features.Count * 2;
    public InputBits[][] Masks { get; init; } = [];
    public int[][] Q { get; init; } = Matrix();
    public int[][] Visits { get; init; } = Matrix();

    private static int[][] Matrix() => Enumerable.Range(0, Rows).Select(_ => new int[Actions.Count]).ToArray();
    internal static int Key(Observation o) => 2 * Features.Key(o) + (o.Self.Projectiles > 0 ? 1 : 0);

    private int Best(int key, int mask)
    {
        int best = -1;
        for (int i = 0; i < Actions.Count; i++)
            if ((mask & (1 << i)) != 0 && (best < 0 || Q[key][i] > Q[key][best])) best = i;
        return best >= 0 ? best : throw new InvalidOperationException("No available action.");
    }

    public (int Choice, uint Rng) Choose(Observation o, uint rng, int epsilon)
    {
        int mask = Availability.Mask(o), key = Key(o);
        if (mask == 0) throw new InvalidOperationException("Decision before recovery.");
        if (epsilon == 0) return (Best(key, mask), rng);
        uint draw = AiRandom.Next(rng);
        uint sample = AiRandom.Next(draw);
        int unseen = mask;
        for (int i = 0; i < Actions.Count; i++)
            if (Visits[key][i] != 0) unseen &= ~(1 << i);
        if (unseen == 0 && draw % 100 >= epsilon) return (Best(key, mask), sample);
        if (unseen != 0) mask = unseen;
        int skip = (int)(sample % BitOperations.PopCount((uint)mask));
        for (int i = 0; i < skip; i++) mask &= mask - 1;
        return (BitOperations.TrailingZeroCount((uint)mask), sample);
    }

    // Decode committed choices without relying on an unverified candidate log.
    internal sealed class Block(Observation first, int action)
    {
        public int Key { get; } = Weights.Key(first);
        public int Mask { get; } = Availability.Mask(first);
        public int Action { get; } = action;
        public int Length, Reward, LateDamage;
        public bool Terminal;
    }

    internal static List<Block> Read(IEnumerable<Transition> steps)
    {
        var blocks = new List<Block>();
        Block? block = null;
        foreach (var step in steps)
        {
            var o = step.Observation;
            if (block == null || (block.Length >= Actions.Span && Availability.Ready(o)))
            {
                int choice = 0;
                while (choice < Actions.Count && Actions.At(choice, 0, o.Self.Facing) != step.Action) choice++;
                if (choice == Actions.Count || (Availability.Mask(o) & (1 << choice)) == 0)
                    throw new InvalidDataException("Unreachable action.");
                blocks.Add(block = new Block(o, choice));
            }
            var expected = block.Length < Actions.Span
                ? Actions.At(block.Action, block.Length, o.Self.Facing) : InputBits.None;
            if (step.Action != expected) throw new InvalidDataException("Inconsistent action sequence.");
            if (block.Length >= Actions.Span) block.LateDamage += step.Dealt;
            block.Length++;
            block.Reward += step.Dealt - step.Taken + 100 * step.RoundResult + 200 * step.MatchResult;
            if (step.RoundEnded)
            {
                block.Terminal = true;
                block = null;
            }
        }
        if (block != null || blocks.Count == 0) throw new InvalidDataException("Truncated episode.");
        return blocks;
    }

    public void Update(IReadOnlyList<Block> blocks)
    {
        for (int i = blocks.Count - 1; i >= 0; i--)
        {
            Block b = blocks[i];
            long future = 0;
            if (!b.Terminal)
            {
                var next = blocks[i + 1];
                future = Q[next.Key][Best(next.Key, next.Mask)];
                for (int t = 0; t < b.Length; t += Actions.Span) future = future * 9 / 10;
            }
            ref int value = ref Q[b.Key][b.Action];
            value += checked((int)((b.Reward * Tables.Scale + future - value) / 4));
            Visits[b.Key][b.Action]++;
        }
    }
}
