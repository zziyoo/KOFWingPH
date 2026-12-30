using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.AiPolicies;

// Counts only. No input, per-frame identifier, seed or model is exported.
internal sealed class SeatCredit
{
    internal int OwnershipChanges { get; set; }
    public int Starts { get; internal set; }
    public int Commands { get; internal set; }
    public int BlockStarts { get; internal set; }
    public int Births { get; internal set; }
    public int BoundBirths { get; internal set; }
    public int ProjectileHits { get; internal set; }
    public int ProjectileGuards { get; internal set; }
    public int Expired { get; internal set; }
    public int OutOfBounds { get; internal set; }
    public int LiveAtEnd { get; internal set; }
    public int Dealt { get; internal set; }
    public int MoveDamage { get; internal set; }
    public int CommandDamage { get; internal set; }
    public int BlockDamage { get; internal set; }
    public int ProjectileDamage { get; internal set; }
    public int UnresolvedDamage => Dealt - MoveDamage;
    public int UnassignedBlockDamage => Dealt - BlockDamage;
}

internal readonly record struct MoveKey(int Seat, int Frame, string Id);
internal sealed record Origin(MoveKey Move, int? Button, int? Block);
internal sealed record Shot(Origin Origin, string Type, int Born,
    ProjectileState? Verified = null, Origin? LastReflect = null, int? Consumed = null);

// One instance per round. No identity, input or command clock survives the reset.
internal sealed partial class CreditRound
{
    private readonly FightRoster _roster;
    private readonly BlockTrace? _trace;
    private readonly bool _reflections;
    private readonly Dictionary<MoveKey, Origin> _moves = [];
    private readonly Dictionary<int, Shot> _shots = [];
    private readonly List<FrameInput> _inputs = [];
    public SeatCredit[] Seats { get; }
    public SortedDictionary<string, int> Flags { get; } = new(StringComparer.Ordinal);
    public int Clashes { get; private set; }
    public int Replacements { get; private set; }
    public int Frames => _inputs.Count;

    public CreditRound(FightRoster roster, BlockTrace? trace = null, SeatCredit[]? totals = null, bool reflections = false)
    {
        if (reflections && trace != null) throw new ArgumentException("No reflection reward policy.");
        _reflections = reflections;
        _roster = roster;
        _trace = trace;
        Seats = totals ?? [new(), new()];
    }

    private void Flag(string reason) => Flags[reason] = Flags.GetValueOrDefault(reason) + 1;

    // Opening samples seed edge checks but have no simulation step or reward.
    internal void Prime(IReadOnlyList<FrameInput> opening)
    {
        if (Frames != 0 || opening.Count > 11 || opening.Where((input, i) => input.Frame != i ||
            ((ushort)(input.Player1 | input.Player2) & ~0x1ff) != 0).Any())
            throw new InvalidDataException("Invalid pre-round inputs.");
        _inputs.AddRange(opening);
    }

    public void Push(BattleState before, BattleStepResult step)
    {
        if (before.Frame != Frames || step.FrameBefore != Frames || step.Input.Frame != Frames ||
            step.FrameAfter != Frames + 1 || step.State.Frame != Frames + 1 ||
            step.Events.Count > BattleEvent.MaxEventsPerFrame || step.Events.Where((e, i) =>
                e.Frame != before.Frame || e.EventId != before.Frame * BattleEvent.MaxEventsPerFrame + i).Any())
            throw new InvalidDataException("Duplicate or discontinuous credit frame.");
        _inputs.Add(step.Input);
        foreach (var e in step.Events.Where(e => e.Type == BattleEventType.MoveStarted))
            Start(before, step.State, e);
        if (_priority) AuditPriority(before, step);
        else RetireAndBind(before, step);
        for (int target = 0; target < 2; target++)
            Reconcile(before, step, target);
        foreach (var p in before.Projectiles)
            if (!step.State.Projectiles.Any(next => next.ProjectileId == p.ProjectileId) &&
                _shots.Remove(p.ProjectileId)) Flag("unexplainedRemoval");
    }

    private void Start(BattleState before, BattleState after, BattleEvent e)
    {
        int seat = e.SourceFighterId;
        var counts = Seats[seat];
        counts.Starts++;
        var def = _roster.Fighter(seat);
        if (e.MoveId is not { } move || def.FindMoveById(move) is not { } found)
        {
            Flag("missingMove");
            return;
        }
        var key = new MoveKey(seat, e.Frame, move);
        var prior = before.Fighter(seat).RecognitionState.Buffer;
        var now = after.Fighter(seat).RecognitionState.Buffer;
        // Buffer.Last can name another command. Require a newly consumed result
        // for this activation and the actual rising edge at its recorded button frame.
        var buttons = def.Commands.Single(c => c.CommandId == found.CommandId).RequiredButtons;
        var consumed = now.Where(b => b.Consumed && !prior.Any(p => p.Consumed &&
            p.Match.RecognizedFrame == b.Match.RecognizedFrame && p.Match.CommandId == b.Match.CommandId))
            .Select(b => b.Match).Where(m => m.CommandId == found.CommandId && m.PlayerIndex == seat &&
                m.RecognizedFrame <= e.Frame && !m.IsExpiredAt(e.Frame) && ValidEdge(m, buttons)).ToArray();
        CommandMatch? trigger = consumed.Length == 1 ? consumed[0] : null;
        if (trigger != null) counts.Commands++;
        else Flag("unprovenCommand");
        int? block = trigger != null ? _trace?.Resolve(trigger) : null;
        if (block != null) counts.BlockStarts++;
        if (!_moves.TryAdd(key, new(key, trigger?.ButtonFrame, block)))
            throw new InvalidDataException("Duplicate move instance.");
    }

    private bool ValidEdge(CommandMatch m, InputBits buttons)
    {
        if (m.ButtonFrame < 0 || m.ButtonFrame > m.RecognizedFrame) return false;
        var previous = m.ButtonFrame == 0 ? InputBits.None : _inputs[m.ButtonFrame - 1].ForPlayer(m.PlayerIndex);
        return ButtonAudit.Rising(previous, _inputs[m.ButtonFrame].ForPlayer(m.PlayerIndex)) == buttons;
    }

    private Origin? Direct(BattleStepResult step, BattleEvent e)
    {
        if (e.Type == BattleEventType.ThrowDamage || e.MoveId == null || e.ProjectileId != null)
            return null;
        var victim = step.State.Fighter(e.TargetFighterId);
        int frame = e.Type == BattleEventType.ThrowHit ? victim.LastThrowStartFrame : victim.LastHitAttackStartFrame;
        return _moves.GetValueOrDefault(new(e.SourceFighterId, frame, e.MoveId));
    }

    private void Reconcile(BattleState before, BattleStepResult step, int target)
    {
        var seat = Seats[1 - target];
        int lost = before.Fighter(target).Health - step.State.Fighter(target).Health;
        if (lost < 0) throw new InvalidDataException("Unsupported recovery.");
        seat.Dealt += lost;
        var hits = step.Events.Where(e => e.TargetFighterId == target && e.Type is BattleEventType.Hit
            or BattleEventType.Blocked or BattleEventType.ThrowHit or BattleEventType.ThrowDamage
            or BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked).ToArray();
        if (_reflections && (before.Fighter(target).PendingReturn != null || step.State.Fighter(target).PendingReturn != null))
        {
            if (!ObserveDeferredHit(before, step, target, hits, lost)) Flag("helperReturnUnassigned");
            return;
        }
        // ProjectileBlocked.Amount measures guard stun. A chip discrepancy or
        // delayed settlement invalidates all damage links on this target/tick.
        if (hits.Any(e => e.SourceFighterId != 1 - target || e.Amount < 0 || e.SourceObjectId.HasValue) ||
            lost != hits.Where(e => e.Type != BattleEventType.ProjectileBlocked).Sum(e => (long)e.Amount) ||
            hits.Count(e => e.Type is BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked) > 1)
        {
            Flag("unreconciledHealthOrContacts");
            return;
        }
        foreach (var hit in hits)
        {
            bool shot = hit.Type is BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked;
            var origin = shot ? Projectile(step, hit) : Direct(step, hit);
            if (hit.Type == BattleEventType.ProjectileBlocked) { seat.ProjectileGuards++; continue; }
            if (shot) seat.ProjectileHits++;
            if (hit.Amount == 0) continue;
            if (origin == null) { Flag("unboundDamage"); continue; }
            seat.MoveDamage += hit.Amount;
            if (shot) seat.ProjectileDamage += hit.Amount;
            if (origin.Button.HasValue) seat.CommandDamage += hit.Amount;
            if (origin.Block is not int block) continue;
            seat.BlockDamage += hit.Amount;
            if (shot) _trace!.Settle(hit.EventId, hit.Frame, block, hit.Amount);
        }
    }
}
