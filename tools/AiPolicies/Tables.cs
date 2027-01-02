using NewKOF.AiExchange;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.AiPolicies;

// The decision key uses only the same pre-step observation as the v1 projection.
internal static class Features
{
    public const int Count = 2 * 4 * 3 * 3 * 2;

    public static int Key(Observation view)
    {
        var (me, other) = (view.Self, view.Opponent);
        int fighter = me.Fighter switch { "Kai" => 0, "Rei" => 1, _ => throw new InvalidDataException() };
        long distance = Math.Abs(me.X - other.X);
        int range = distance <= 70L << 16 ? 0 : distance <= 110L << 16 ? 1 : distance <= 180L << 16 ? 2 : 3;
        int self = (FighterLogicState)me.LogicState switch
        {
            FighterLogicState.Standing or FighterLogicState.Crouching when me.Hitstop == 0 => 0,
            FighterLogicState.Startup or FighterLogicState.Active or FighterLogicState.Recovery => 1,
            _ => 2
        };
        int threat = (FighterLogicState)other.LogicState switch
        {
            FighterLogicState.Startup or FighterLogicState.Active or FighterLogicState.AirAttack => 1,
            FighterLogicState.Recovery or FighterLogicState.Hitstun or FighterLogicState.Blockstun => 2,
            _ => 0
        };
        return (((fighter * 4 + range) * 3 + self) * 3 + threat) * 2 + (other.Projectiles > 0 ? 1 : 0);
    }

    // An involution. Store forward as Right and back as Left.
    public static InputBits Orient(InputBits bits, int facing)
    {
        const InputBits horizontal = InputBits.Left | InputBits.Right;
        const InputBits vertical = InputBits.Up | InputBits.Down;
        if (facing is not (1 or -1) || ((int)bits & ~255) != 0 ||
            (bits & horizontal) == horizontal || (bits & vertical) == vertical)
            throw new InvalidDataException("Illegal policy action.");
        return facing == -1 && (bits & horizontal) != 0 ? bits ^ horizontal : bits;
    }
}

internal static class Actions
{
    public const int Span = 6;
    public const int Count = 7;

    // Unique first inputs let us recover each chosen action from committed v1 samples.
    public static InputBits At(int choice, int phase, int facing)
    {
        if (phase is < 0 or >= Span) throw new ArgumentOutOfRangeException(nameof(phase));
        AiCommandStep step = choice switch
        {
            0 => default,
            1 => new(CommandDirection.Forward, 0),
            2 => new(CommandDirection.Back, 0),
            3 => new(CommandDirection.DownBack, 0),
            4 => new(CommandDirection.Neutral, phase == 0 ? InputBits.LightKick : 0),
            5 => new(CommandDirection.Neutral, phase == 0 ? InputBits.HeavyKick : 0),
            6 => phase switch
            {
                0 => new(CommandDirection.Down, 0),
                1 => new(CommandDirection.DownForward, 0),
                2 => new(CommandDirection.Forward, InputBits.LightPunch),
                _ => default
            },
            _ => throw new ArgumentOutOfRangeException(nameof(choice))
        };
        return AiCommandPlanner.ToInput(step, (Facing)facing);
    }
}

internal sealed class Votes
{
    private readonly int[,] _counts = new int[Features.Count, 256];
    public int Samples { get; private set; }
    public int Attacks { get; private set; }

    public void Add(ImitationExample row)
    {
        int index = Features.Key(row.Observation);
        var normalized = Features.Orient(row.Action, row.Observation.Self.Facing);
        _counts[index, (int)normalized]++;
        if (((int)normalized & 0xf0) != 0) Attacks++;
        Samples++;
    }

    public Tables Fit()
    {
        var tables = new Tables();
        // Inverse frequency for two classes, attack button present or absent.
        // The common denominator cancels. Within each class retain exact mask counts.
        long Score(int i, int action) => (long)_counts[i, action] *
            Math.Max(1, (action & 0xf0) != 0 ? Samples - Attacks : Attacks);
        for (int i = 0; i < Features.Count; i++)
            for (int action = 1; action < 256; action++)
            {
                if (_counts[i, action] > _counts[i, (int)tables.Majority[i]])
                    tables.Majority[i] = (InputBits)action;
                if (Score(i, action) > Score(i, (int)tables.Imitation[i]))
                    tables.Imitation[i] = (InputBits)action;
            }
        return tables;
    }
}

internal sealed class Tables
{
    public InputBits[] Majority { get; init; } = new InputBits[Features.Count];
    public InputBits[] Imitation { get; init; } = new InputBits[Features.Count];
    public int[][] Q { get; init; } = Enumerable.Range(0, Features.Count).Select(_ => new int[Actions.Count]).ToArray();
    public const int Scale = 1000;

    public InputBits Predict(Observation obs, bool majority = false) =>
        Features.Orient((majority ? Majority : Imitation)[Features.Key(obs)], obs.Self.Facing);

    public int Greedy(Observation obs)
    {
        var values = Q[Features.Key(obs)];
        return Array.IndexOf(values, values.Max());
    }

    // One off-policy backward sweep on the complete duel. The behaviour policy
    // stayed fixed throughout collection. Never bootstrap across a round boundary.
    public (int Reward, int Updates) Learn(IEnumerable<Transition> replay)
    {
        var blocks = new List<(int Key, int Action, int Reward, int? Next)>();
        int choice = 0, reward = 0, key = 0;
        foreach (var step in replay)
        {
            var obs = step.Observation;
            int phase = obs.Frame % Actions.Span;
            if (phase == 0)
            {
                key = Features.Key(obs);
                reward = 0;
                choice = Enumerable.Range(0, Actions.Count).First(a =>
                    Actions.At(a, 0, obs.Self.Facing) == step.Action);
            }
            if (Actions.At(choice, phase, obs.Self.Facing) != step.Action)
                throw new InvalidDataException("Action does not match committed block.");
            reward += step.Dealt - step.Taken + 100 * step.RoundResult + 200 * step.MatchResult;
            if (phase == Actions.Span - 1 || step.RoundEnded)
                blocks.Add((key, choice, reward, step.RoundEnded ? null : Features.Key(step.Next)));
        }

        for (int i = blocks.Count - 1; i >= 0; i--)
        {
            var b = blocks[i];
            long target = b.Reward * Scale + (b.Next is int next ? 9L * Q[next].Max() / 10 : 0);
            ref int value = ref Q[b.Key][b.Action];
            value += checked((int)((target - value) / 4));
        }
        return (blocks.Sum(b => b.Reward), blocks.Count);
    }
}
