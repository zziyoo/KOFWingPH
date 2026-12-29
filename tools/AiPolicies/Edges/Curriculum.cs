using NewKOF.AiExchange;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;

namespace NewKOF.AiPolicies;

internal sealed class Curriculum
{
    internal sealed class Block(Observation obs, int choice)
    {
        public int Key { get; } = MoveScripts.Key(obs);
        public int Mask { get; } = MoveScripts.Mask(obs);
        public int Choice { get; } = choice;
        public int Length, Reward;
        public bool Terminal;
    }

    public int[] Offered { get; } = new int[MoveScripts.Count];
    public int[] Chosen { get; } = new int[MoveScripts.Count];
    public int TotalReward { get; private set; }
    public int PastSixFrames { get; private set; }
    public int ProjectileDamage { get; private set; }
    public int AcrossBlocks { get; private set; }
    public int UnlinkedDamage { get; private set; }
    public int Transferred { get; private set; }
    public int Launches { get; private set; }
    public int LinkedHits { get; private set; }
    public int HitDelaySum { get; private set; }
    public int MaxDelay { get; private set; }

    // Live choices get no event data. Reproduce the rollout after v1 import, while
    // the behaviour table still has its original values, before any paired update.
    internal List<Block> Read(EdgeModel model, Fixture f, int epsilon, VerifiedMatch game, List<MatchEvent> history)
    {
        var byFrame = history.Where(e => e.RoundEvent.SourceFighterId == f.Seat)
            .ToLookup(e => (e.RoundNumber, e.RoundEvent.Frame), e => e.RoundEvent);
        var trace = new List<Block>();
        foreach (var round in game.Reinforcement(f.Seat).GroupBy(t => t.Observation.Round))
        {
            var state = new Cursor(0, 0, 0, AiRandom.DeriveSeed(f.Seed, 0, round.Key, 0));
            Block? current = null, startup = null, inFlight = null;
            int launched = -1;
            foreach (var t in round)
            {
                var o = t.Observation;
                var decision = model.Step(o, state, false, epsilon);
                if (decision.Bits != t.Action) throw new InvalidDataException("Submitted policy decision mismatch.");
                state = decision.Next;
                if (decision.Selected)
                {
                    trace.Add(current = new Block(o, state.Choice));
                    if ((current.Mask & (1 << state.Choice)) == 0) throw new InvalidDataException();
                    for (int i = 0; i < Offered.Length; i++)
                        if ((current.Mask & (1 << i)) != 0) Offered[i]++;
                    Chosen[state.Choice]++;
                }
                if (current == null) throw new InvalidDataException("Missing first decision.");
                if (current.Length >= Actions.Span) PastSixFrames += t.Dealt;
                int reward = t.Dealt - t.Taken + 100 * t.RoundResult + 200 * t.MatchResult;
                TotalReward += reward;
                current.Reward += reward;
                current.Length++;
                current.Terminal = t.RoundEnded;

                // Both public kits have only one projectile type and at most one
                // in flight per seat. Only link confirmed launches and observed
                // count changes. Never assign ambiguous or cross-round credit.
                foreach (var e in byFrame[(round.Key, o.Frame)])
                {
                    if (e.Type == BattleEventType.MoveStarted)
                        startup = e.MoveId == "Fireball" && current.Choice == 4 ? current : null;
                    if (e.Type != BattleEventType.ProjectileHit) continue;
                    ProjectileDamage += e.Amount;
                    if (inFlight == null || o.Self.Projectiles != 1 || t.Next.Self.Projectiles != 0 ||
                        e.Amount <= 0 || e.Amount > t.Dealt)
                    {
                        UnlinkedDamage += e.Amount;
                        continue;
                    }
                    int delay = o.Frame - launched;
                    LinkedHits++;
                    HitDelaySum += delay;
                    MaxDelay = Math.Max(MaxDelay, delay);
                    if (inFlight != current)
                    {
                        AcrossBlocks += e.Amount;
                        int half = e.Amount / 2;
                        current.Reward -= half;
                        inFlight.Reward += half;
                        Transferred += half;
                    }
                }
                if (t.Next.Self.Projectiles == 0) inFlight = null;
                if (o.Self.Projectiles == 0 && t.Next.Self.Projectiles == 1)
                {
                    Launches++;
                    inFlight = startup == current ? startup : null;
                    startup = null;
                    launched = o.Frame;
                }
            }
            if (current?.Terminal != true) throw new InvalidDataException("Nonterminal round.");
        }
        return trace;
    }

    public static void Update(EdgeModel model, IReadOnlyList<Block> trace)
    {
        for (int i = trace.Count - 1; i >= 0; i--)
        {
            var b = trace[i];
            long future = 0;
            if (!b.Terminal)
            {
                var next = trace[i + 1];
                future = model.Bootstrap(next.Key, next.Mask);
                for (int k = 0; k < b.Length; k += Actions.Span) future = future * 9 / 10;
            }
            ref int value = ref model.Q[b.Key][b.Choice];
            value += checked((int)((b.Reward * Tables.Scale + future - value) / 4));
            model.Visits[b.Key][b.Choice]++;
        }
    }
}
