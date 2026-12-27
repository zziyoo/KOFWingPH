using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// The one human 12p opening against the checked neutral opponent. The shared
// cursor belongs to this isolated pair, never to either command helper. V50
// and V35 are the values written in -2 (even on the opening 5900 reset tick).
// PeerState/Time are the clock after its body, BEFORE the next collision.
internal sealed record CommandImpactRandom(int Seed, int Draws, int V50, int V35,
    int PeerState, int PeerTime, int AiAge, int Parent30)
{
    private const int Origin = 191702;
    private const int Unborn = -1, Retired = -2;
    private const int PeerIntroLength = 191, JabLength = 20, JabActive = 6;
    private const int Shake = 11, HitTime = 9;
    private static readonly CommandImpactRandom Initial = new(Origin, 0, 0, 0, 5900, 0, Unborn, 0);

    // Kept only between the two calls within an uncommitted Step.
    private readonly record struct Tick(int Frame, int Phase, int Seat, int Number, int Time,
        bool HitPause, bool PeerFrozen, bool NewHit, bool X, bool Ctrl, bool HasSelector)
    {
        // An existing attacking root takes priority. Entering an attack
        // later in -1 cannot retroactively change the order this tick.
        internal bool PeerFirst => Seat == 1 && Number == 0;
    }

    private Tick? Pending { get; init; }
    private SourceRandomFrame Cursor() => new(new(Origin, Seed, Draws));

    internal static CommandImpactRandom Begin(BattleState state, FrameInput input, int seat, int phase,
        CommandImpactRandom? prior, bool projectileHitLastTick)
    {
        var actor = state.Fighter(seat);
        var root = actor.RootReversal;
        var cmd = root?.SourceCommands;
        var bank = cmd?.Objects.RootVariables?[seat];
        int selector = bank?.GetValueOrDefault("var(27)") ?? 0;
        if ((state.Frame == 0) != (prior == null) || state.Frame > Last || actor.Health <= 0 ||
            state.SuperPause.IsActive || state.ScriptedPause.IsActive ||
            bank?.ContainsKey("var(59)") == true || selector is not (0 or 21250))
            throw new NotSupportedException("Unproved random origin, AI, life or pause context.");
        var last = prior ?? Initial;
        // -3 #1 precedes -2 #21. On the transition tick ID 0 selects the
        // sole existing command child. On subsequent ticks only the local
        // AI child is eligible, until it retires. Its 59 is unset while live.
        if (phase != 0 && selector == 0 &&
            (cmd == null || cmd.Objects.Instances.Count != 1 ||
             cmd.Objects.ReadUnique(seat, 10000, "var(59)").Kind != SourceObjectReadKind.Uninitialized))
            throw new NotSupportedException("Ambiguous pre-assignment activation read.");
        var key = input.ForPlayer(seat);
        if (last.AiAge != Retired && key is not (InputBits.None or InputBits.LightPunch))
            throw new NotSupportedException("Unproved AI command before the human key edge.");
        bool jab = root?.Contact is { Kind: RootContactKind.Hit, Frame: >= 0 } contact &&
            contact.Frame == state.Frame - 1;
        // The peer's opening is a restricted intro clock. From the first
        // real jab onward the receiving root itself must own that clock.
        var receiver = state.Fighter(1 - seat).RootReversal;
        if (root?.Contact.Frame >= 0 || projectileHitLastTick)
        {
            if (receiver == null || receiver.Pending != (jab || projectileHitLastTick) ||
                (receiver.Pending
                    ? receiver.Number != 5000 || receiver.Time != 0
                    : receiver.Number != last.PeerState || receiver.Time != last.PeerTime))
                throw new NotSupportedException("Shared stream disagrees with the live reaction clock.");
        }
        return last.Prefix(new(state.Frame, phase, seat, root?.Number ?? 0, root?.Time ?? 0,
            actor.HitstopRemainingFrames > 0, cmd?.OpeningPauseRemaining > 0,
            receiver?.Pending == true, key == InputBits.LightPunch, root?.Ctrl ?? true, selector != 0));
    }

    private CommandImpactRandom Prefix(Tick tick)
    {
        if (tick.NewHit && PeerState != 0)
            throw new NotSupportedException("Unproved repeated or non-standing hit.");
        var next = tick.NewHit ? this with { PeerState = 5000, PeerTime = 0 } : this;
        var stream = Cursor();
        if (tick.PeerFirst) next = next.PeerAction(stream, tick.PeerFrozen);

        // Human-only -3. The 51 AI commands each require 19 keys. Neither
        // their commands nor a redirected v59 can activate on this input.
        // -2 #33, #52 and #200 ignore root hitstop. #52 evaluates Random
        // before the damage test. #53 short-circuits on zero incoming damage.
        int ratio = stream.NextRange(95, 105);
        stream.Next();
        int timer = Parent30;
        if (!tick.HitPause)
        {
            if (tick.Phase != 2) timer = 0;
            else if (timer == 0 && tick.Ctrl) timer = tick.Frame + 2;
        }
        int aiRoll = stream.NextRange(1, 10);
        return next with { Seed = stream.State.Seed, Draws = checked((int)stream.State.Draws),
            V50 = ratio, V35 = aiRoll, Parent30 = timer, Pending = tick };
    }

    internal CommandImpactRandom AfterBody(RootReversalState root)
    {
        if (root.SourceCommands?.Objects.RootVariables?[root.Seat] is not {} bank)
            throw new NotSupportedException("Missing post-body command bank.");
        return Finish(root.Number, bank.GetValueOrDefault("var(27)"));
    }

    private CommandImpactRandom Finish(int number, int selector)
    {
        var tick = Pending ?? throw new InvalidOperationException("No in-flight random prefix.");
        var stream = Cursor();
        if (!tick.HitPause && (tick.Number == 200 || number == 200))
        {
            // #1 checks random before Time, including the final body that
            // exits to neutral. #3 reads a random hitsound on AIR 4+1.
            stream.Next();
            if (tick.Number == 200 && tick.Time == JabActive) stream.Next();
        }
        var next = tick.PeerFirst ? this : PeerAction(stream, tick.PeerFrozen);

        // 192 #1 can fire once. Before #21 the first command helper makes
        // NumHelper(0) nonzero. The new selector has no instance until now.
        int age = AiAge;
        if (age == Unborn && selector == 21250 && !tick.HasSelector && Parent30 == 0)
            age = 0;
        if (age >= 0)
        {
            // The two command children acted first. 20000 #2 sees x at both
            // root and local keyctrl, writes ONLY its own v59=-1. #3 reads the
            // missing root cell, then destroys itself, cutting off #4.
            age = tick.X ? Retired : age + 1;
        }
        return next with { Seed = stream.State.Seed, Draws = checked((int)stream.State.Draws),
            AiAge = age, Pending = null };
    }

    private CommandImpactRandom PeerAction(SourceRandomFrame stream, bool frozen)
    {
        if (frozen) return this;
        // Peer -3 #18 and #19 check Time before Random, #20 reverses
        // the order. Only a successful hit-voice gate evaluates its value.
        if (PeerTime == 1)
        {
            stream.Next();
            stream.Next();
        }
        if (stream.Next() < 700 && PeerTime == 0 && PeerState == 5000) stream.Next();

        // The hit victim's Time advances through shake. The jab attacker
        // alone has hitpause. Both ChangeState exits run the new body now.
        int next = PeerState switch {
            5900 => 194,
            194 when PeerTime == PeerIntroLength => 0,
            5000 when PeerTime == Shake => 5001,
            5001 when PeerTime > HitTime => 0,
            _ => PeerState
        };
        return this with { PeerState = next, PeerTime = next == PeerState ? PeerTime + 1 : 1 };
    }

    // Validation only. Re-derive the restricted profile from the opening,
    // authored input edge and source durations. No draw, variable, clock or
    // consumer tape from a recording is used to advance the live transaction.
    private const int Transition = 30 - 1, Opening = Transition + 356, Start = Opening + 8;
    private const int First = Start + JabActive, Stop = SourceCommandState.Hitstop;
    private const int Select = Start + JabLength + Stop + 1;
    private const int Last = Opening + 60;

    private static CommandImpactRandom Rebuild(int seat, int frame)
    {
        if (seat is not (0 or 1) || frame is < 0 or > Last)
            throw new ArgumentException("Random receipt outside the verified opening.");
        var value = Initial;
        int number = 0, time = 0;
        for (int i = 0; i <= frame; i++)
        {
            bool frozen = i > First && i <= First + Stop;
            int phase = i < Transition ? 0 : i < Opening ? 1 : 2;
            value = value.Prefix(new(i, phase, seat, number, time, frozen,
                i > 0 && i <= SourceCommandState.IntroPause, i == First + 1 || i == Last,
                i == Start, number == 0, i > Transition));
            if (!frozen)
            {
                int body = i == Start ? 200 : i == Select ? 1100 : number == 200 && time == JabLength ? 0 : number;
                time = body == number ? time + 1 : 1;
                number = body;
            }
            value = value.Finish(number, phase == 0 ? 0 : 21250);
        }
        return value;
    }

    internal static int RatioAt(int seat, int frame) => Rebuild(seat, frame).V50;

    internal void Validate(BattleState battle, RootReversalState root)
    {
        if (this != Rebuild(root.Seat, battle.Frame - 1))
            throw new ArgumentException("Inconsistent shared random cursor, AI lifetime or peer clock.");
    }
}
