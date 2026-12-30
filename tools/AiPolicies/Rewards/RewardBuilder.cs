using NewKOF.AiExchange;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using static NewKOF.AiPolicies.RewardTerm;

namespace NewKOF.AiPolicies;

// Only fed by validated replay paths. Discard this entire builder on a failed replay.
internal sealed class RewardBuilder
{
    private readonly List<RewardFact> _facts = [];
    private readonly int[] _unknown = new int[2], _unconfirmed = new int[2];
    private int _frames, _next, _rounds;
    private bool _finished;
    private RewardSource? _source;

    internal void BeginExchange(Header h, byte[] data) =>
        _source = new("exchange", h.Source, Wire.Hash(data), Wire.Hash(Wire.Json(h)), h.Seed,
            h.Rules.DamageSeed, h.Version, h.StateVersion);

    internal void BeginRecording(RewardSource source) => _source = source;

    internal void PrimeRound(CreditRound credit, int round, IReadOnlyList<FrameInput> opening)
    {
        if (_finished || _next != 0 || round != _rounds + 1 || _source?.Kind != "NKMR")
            throw new InvalidDataException("Unexpected pre-round inputs.");
        credit.Prime(opening);
        _next = opening.Count;
    }

    internal RewardLedger Finish(SortedDictionary<string, int> flags, RewardSource? synthetic = null)
    {
        if (_frames == 0 || synthetic == null && (!_finished || _source == null))
            throw new InvalidDataException("Incomplete ledger.");
        return new(synthetic ?? _source!, _frames, _rounds, _finished, _facts, flags, _unknown, _unconfirmed);
    }

    internal void Commit(CreditRound credit, int round, BattleState before, BattleStepResult step,
        MatchOutcome outcome = MatchOutcome.None)
    {
        if (_finished || before.Round.IsFinished || round != _rounds + 1 || _next != before.Frame ||
            ((int)(step.Input.Player1 | step.Input.Player2) & ~0x1ff) != 0)
            throw new InvalidDataException("Uncommitted, duplicate or illegal input.");
        var end = step.State.Round;
        int Count(BattleEventType type) => step.Events.Count(e => e.Type == type);
        if (Count(BattleEventType.RoundEnded) != (end.IsFinished ? 1 : 0) ||
            Count(BattleEventType.Knockout) != (end.Reason == RoundEndReason.Knockout ? 1 : 0) ||
            Count(BattleEventType.DoubleKnockout) != (end.IsDoubleKO ? 1 : 0) ||
            outcome != MatchOutcome.None && !end.IsFinished)
            throw new InvalidDataException("Terminal events and state disagree.");

        int priorReturns = credit.Returns.Count;
        var a = credit.Seats[0];
        var b = credit.Seats[1];
        var left = (a.MoveDamage, a.OwnershipChanges);
        var right = (b.MoveDamage, b.OwnershipChanges);
        credit.Push(before, step);

        for (int seat = 0; seat < 2; seat++)
        {
            void Add(RewardTerm term, int units)
            {
                if (units != 0) _facts.Add(new(round, before.Frame, seat, term, units));
            }
            int Loss(int target) => before.Fighter(target).Health - step.State.Fighter(target).Health;
            var prior = seat == 0 ? left : right;
            int proven = credit.Seats[seat].MoveDamage - prior.MoveDamage;
            int turns = credit.Seats[seat].OwnershipChanges - prior.OwnershipChanges;
            int responses = 0, contacts = 0, guards = 0, returned = 0;
            for (int i = priorReturns; i < credit.Returns.Count; i++)
                if (credit.Returns[i].Response.Seat == seat) returned += credit.Returns[i].Amount;
            foreach (var e in step.Events)
            {
                if (e.SourceFighterId == seat && e.Type == BattleEventType.ProjectileReflected) responses++;
                if (e.SourceFighterId == seat && e.Type is BattleEventType.Hit or BattleEventType.ThrowHit
                    or BattleEventType.ProjectileHit) contacts++;
                if (e.TargetFighterId == seat && e.Type is BattleEventType.Blocked or BattleEventType.ProjectileBlocked)
                    guards++;
            }
            if (proven > Loss(1 - seat) || returned > proven || turns > responses)
                throw new InvalidDataException("Nonconserving attribution.");
            _unknown[seat] += Loss(1 - seat) - proven;
            _unconfirmed[seat] += responses - turns;
            Add(OrdinaryDamage, proven - returned);
            Add(ReturnDamage, returned);
            Add(Taken, Loss(seat));
            Add(HitContacts, contacts);
            Add(Guards, guards);
            Add(OwnershipChanges, turns);
            if (end.Reason == RoundEndReason.Knockout)
                Add(end.WinnerFighterId == seat ? Knockouts : KnockedOut, 1);
            if (end.IsDoubleKO) Add(DoubleKO, 1);
            if (end.WinnerFighterId is int winner) Add(RoundResult, winner == seat ? 1 : -1);
            if (outcome is MatchOutcome.P1Win or MatchOutcome.P2Win)
                Add(RewardTerm.MatchResult, (outcome == MatchOutcome.P1Win) == (seat == 0) ? 1 : -1);

            // SOCD is a reported raw-level conflict. It is legal, and proves no player intent.
            var keys = step.Input.ForPlayer(seat);
            if (keys.HasFlag(InputBits.Left | InputBits.Right) || keys.HasFlag(InputBits.Up | InputBits.Down))
                Add(DirectionConflicts, 1);
            bool frozen = before.ScriptedPause.IsActive || before.SuperPause.Frozen(seat) ||
                before.Fighter(seat).HitstopRemainingFrames > 0;
            Add(frozen ? FrozenFrames : UnfrozenFrames, 1);
        }
        _frames++;
        _next = step.FrameAfter;
        if (end.IsFinished) { _rounds++; _next = 0; }
        _finished = outcome != MatchOutcome.None;
    }
}
