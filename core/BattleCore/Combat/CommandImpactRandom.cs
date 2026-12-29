using System.Collections.Concurrent;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// Human 12p openings against either of the two reviewed peers. The shared
// cursor belongs to this isolated pair, never to either command helper. V50
// and V35 are the values written in -2 (even on the opening 5900 reset tick).
// PeerState/Time are the clock after its body, BEFORE the next collision.
internal sealed record CommandImpactRandom(int Seed, int Draws, int V50, int V35,
    int PeerState, int PeerTime, int AiAge, int Parent30)
{
    private const int Origin = 191702;
    private const int Unborn = -1, Retired = -2;
    private const int PeerIntroLength = 191, JabLength = 20, JabActive = 6, CloseActive = 3;
    private const int Shake = 11, HitTime = 9;
    private static readonly CommandImpactRandom Initial = new(Origin, 0, 0, 0, 5900, 0, Unborn, 0);

    // Kept only between the two calls within an uncommitted Step.
    private readonly record struct Tick(int Frame, int Phase, int Seat, int Number, int Time,
        bool HitPause, bool PeerFrozen, bool NewHit, bool X, bool Ctrl, bool HasSelector,
        CommandBranch? Branch = null, bool Back = false, bool Up = false, bool Guarded = false)
    {
        // An existing attacking root takes priority. Entering an attack
        // later in -1 cannot retroactively change the order this tick.
        internal bool PeerFirst => Seat == 1 && Number == 0;
    }

    private Tick? Pending { get; init; }
    private SourceRandomFrame Cursor() => new(new(Origin, Seed, Draws));

    internal static CommandImpactRandom BeginBranch(BattleState state, FrameInput input, int seat, int phase,
        CommandImpactRandom? prior, CommandBranch branch) =>
        Begin(state, input, seat, phase, prior,
            state.Fighter(seat).RootReversal?.SourceCommands?.Impact?.Reaction is { Pending: true, Shot: true }, branch);

    internal static CommandImpactRandom Begin(BattleState state, FrameInput input, int seat, int phase,
        CommandImpactRandom? prior, bool projectileHitLastTick, CommandBranch? branch = null)
    {
        var actor = state.Fighter(seat);
        var root = actor.RootReversal;
        var cmd = root?.SourceCommands;
        var bank = cmd?.Objects.RootVariables?[seat];
        int selector = bank?.GetValueOrDefault("var(27)") ?? 0;
        int limit = branch == null ? Last : LastBranch(branch.Value, cmd?.LaunchHold != null);
        if ((state.Frame == 0) != (prior == null) || state.Frame > limit || actor.Health <= 0 ||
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
        bool guarded = branch == CommandBranch.Near && projectileHitLastTick && receiver?.Number == 150;
        if (root?.Contact.Frame >= 0 || projectileHitLastTick)
        {
            if (receiver == null || receiver.Pending != (jab || projectileHitLastTick) ||
                (receiver.Pending
                    ? receiver.Number != (guarded ? 150 : 5000) || receiver.Time != 0
                    : receiver.Number != last.PeerState || receiver.Time != last.PeerTime))
                throw new NotSupportedException("Shared stream disagrees with the live reaction clock.");
        }
        var peerKey = input.ForPlayer(1 - seat);
        return last.Prefix(new(state.Frame, phase, seat, root?.Number ?? 0, root?.Time ?? 0,
            actor.HitstopRemainingFrames > 0, cmd?.OpeningPauseRemaining > 0,
            receiver?.Pending == true, key == InputBits.LightPunch, root?.Ctrl ?? true, selector != 0, branch,
            branch == CommandBranch.Near && peerKey == (seat == 0 ? InputBits.Right : InputBits.Left),
            branch == CommandBranch.Jump && peerKey == InputBits.Up, guarded));
    }

    private CommandImpactRandom Prefix(Tick tick)
    {
        if (tick.NewHit && PeerState != (tick.Guarded ? 130 : 0))
            throw new NotSupportedException("Unproved repeated hit or receiving posture.");
        var next = tick.NewHit ? this with { PeerState = tick.Guarded ? 150 : 5000, PeerTime = 0 } : this;
        var stream = Cursor();
        if (tick.PeerFirst) next = next.PeerAction(stream, tick);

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
        bool close = tick.Branch == CommandBranch.Near;
        int jab = close ? 205 : 200;
        // #1 checks random before Time. A body exit to neutral still ran
        // that test. The -1 cancel into 1100 skips the entire 205 body.
        if (!tick.HitPause && (number == jab || tick.Number == jab && number == 0))
        {
            stream.Next();
            // #3 evaluates its hitsound at AIR 2+1 (205) or 4+1 (200).
            if (tick.Number == jab && tick.Time == (close ? CloseActive : JabActive)) stream.Next();
        }
        var next = tick.PeerFirst ? this : PeerAction(stream, tick);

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

    private CommandImpactRandom PeerAction(SourceRandomFrame stream, Tick tick)
    {
        if (tick.PeerFrozen) return this;
        // The authored stop issuer has neither a randomized voice nor
        // common 5001. Its own 5000 stays in place until HitOver.
        if (tick.Branch == CommandBranch.Training)
            return AdvancePeer(PeerState == 5900 || PeerState == 5000 && PeerTime > Shake + HitTime
                ? 0 : PeerState);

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
            5001 when PeerTime > HitTime => tick.Back ? 120 : 0,
            120 when PeerTime == 2 => 130,
            0 when tick.Up => 40,
            40 when PeerTime == 3 => 50,
            _ => PeerState
        };
        return AdvancePeer(next);
    }

    private CommandImpactRandom AdvancePeer(int next) =>
        this with { PeerState = next, PeerTime = next == PeerState ? PeerTime + 1 : 1 };

    // Validation only. Re-derive the restricted profile from the opening,
    // authored input edge and source durations. No draw, variable, clock or
    // consumer tape from a recording is used to advance the live transaction.
    private const int Transition = 30 - 1, Opening = Transition + 356, Start = Opening + 8;
    private const int First = Start + JabActive, Stop = SourceCommandState.Hitstop;
    private const int Select = Start + JabLength + Stop + 1;
    private const int Last = Opening + 60;

    private const int LaunchTime = 13, Hold = 7;
    private static int LastBranch(CommandBranch branch, bool stopped) => branch switch
    {
        CommandBranch.Near => Start + CloseActive + Stop + 1 + LaunchTime + 1,
        CommandBranch.Training => Select + LaunchTime + (stopped ? Hold : 0) + 2,
        CommandBranch.Jump => Last,
        _ => throw new ArgumentException("Unproved branch for shared random.")
    };

    // At most ten immutable validation histories. These are computed from
    // the opening seed only, never written by Step or used for live draws.
    private static readonly ConcurrentDictionary<(CommandBranch Branch, int Seat, bool Guard, bool Stopped),
        IReadOnlyList<CommandImpactRandom>> Histories = new();

    internal static CommandImpactRandom RebuildBranch(CommandBranch branch, int seat, int frame, bool guard, bool stopped)
    {
        if (seat is not (0 or 1) || frame < 0 || frame > LastBranch(branch, stopped) ||
            guard && branch != CommandBranch.Near || stopped && branch != CommandBranch.Training)
            throw new ArgumentException("Random receipt outside the verified branch.");
        return Histories.GetOrAdd((branch, seat, guard, stopped),
            static k => RebuildOpening(k.Branch, k.Seat, k.Guard, k.Stopped))[frame];
    }

    private static IReadOnlyList<CommandImpactRandom> RebuildOpening(CommandBranch branch, int seat, bool guard, bool stopped)
    {
        var rows = new CommandImpactRandom[LastBranch(branch, stopped) + 1];
        bool close = branch == CommandBranch.Near;
        int jab = close ? 205 : 200;
        int first = close ? Start + CloseActive : First;
        int enter = close ? first + Stop + 1 : Select;
        int launch = enter + LaunchTime;
        int returning = first + Shake + HitTime + 2;
        var value = Initial;
        int number = 0, time = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            // Both roots skip actionRun for the entire stop. Only command
            // children use their pause/super grants and none consume RNG.
            if (stopped && i >= launch && i < launch + Hold)
            {
                rows[i] = value;
                continue;
            }
            bool hitPause = i > first && i <= first + Stop;
            bool payment = branch != CommandBranch.Jump && i == rows.Length - 1;
            int phase = i < Transition ? 0 : i < Opening ? 1 : 2;
            value = value.Prefix(new(i, phase, seat, number, time, hitPause,
                i > 0 && i <= SourceCommandState.IntroPause, i == first + 1 || payment,
                i == Start, number == 0, i > Transition, branch, guard && i >= returning,
                branch == CommandBranch.Jump && i >= Opening + 40 && i <= Opening + 47, guard && payment));
            if (!hitPause)
            {
                int body = i == Start ? jab : i == enter ? 1100 : number == jab && time == JabLength ? 0 : number;
                time = body == number ? time + 1 : 1;
                number = body;
            }
            rows[i] = value = value.Finish(number, phase == 0 ? 0 : 21250);
        }
        return Array.AsReadOnly(rows);
    }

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
