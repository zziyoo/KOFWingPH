using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.Game;

internal enum MeterPhase { Ready, Startup, Active, Recovery, Hit, Block, Down, Movement }

[Flags]
internal enum MeterMark
{
    None = 0, Cancel = 1, HitPause = 2, WorldPause = 4, Invulnerable = 8, Projectile = 16, Contact = 32
}

internal readonly record struct MeterCell(MeterPhase Phase, MeterMark Marks, int Run)
{
    public bool Has(MeterMark mark) => (Marks & mark) != 0;
    public bool Frozen => Has(MeterMark.HitPause | MeterMark.WorldPause);
}

internal readonly record struct MeterFrame(int Frame, MeterCell P1, MeterCell P2)
{
    public MeterCell Side(int seat) => seat == 0 ? P1 : P2;
}

/// <summary>Both rows advance together, once per committed simulation step.
/// The history contains only observed facts, never future or interpolated cells.</summary>
internal sealed class TrainingMeterHistory
{
    private readonly MeterFrame[] _frames = new MeterFrame[160];
    private readonly int[] _lastAttack = { -1, -1 };
    private readonly Dictionary<ReservedCancelDefinition, CancelDefinition> _reserved = new();
    private int _scope, _next;
    private int? _readyP1, _readyP2;
    public int Count { get; private set; }
    public int? AdvantageP1 { get; private set; }
    public bool Measuring { get; private set; }
    public MeterFrame Latest => Count == 0 ? default : FromEnd(0);

    public MeterFrame FromEnd(int age) => age >= 0 && age < Count
        ? _frames[(_next + _frames.Length - 1 - age) % _frames.Length]
        : throw new ArgumentOutOfRangeException(nameof(age));

    public void Reset()
    {
        Count = _next = _scope = 0;
        _reserved.Clear();
        _lastAttack[0] = _lastAttack[1] = -1;
        Measuring = false;
        AdvantageP1 = _readyP1 = _readyP2 = null;
    }

    public void Observe(PresentationFrame frame, FightRoster roster)
    {
        if (frame.Scope == _scope && Count > 0 && frame.LogicFrame == Latest.Frame) return;
        if (frame.Scope != _scope || Count > 0 && frame.LogicFrame != Latest.Frame + 1) Reset();
        _scope = frame.Scope;
        var current = new MeterFrame(frame.LogicFrame, Sample(frame, roster, 0), Sample(frame, roster, 1));
        Measure(frame, current, roster);
        _frames[_next] = current;
        _next = (_next + 1) % _frames.Length;
        Count = Math.Min(_frames.Length, Count + 1);
    }

    private MeterCell Sample(PresentationFrame frame, FightRoster roster, int seat)
    {
        var before = frame.StateBefore;
        var after = frame.StateAfter;
        var old = before.Fighter(seat);
        var actor = after.Fighter(seat);
        var definition = roster.Fighter(seat);
        var move = actor.MoveId is { } id ? definition.FindMoveById(id) : null;
        var previous = Latest.Side(seat);
        var marks = MeterMark.None;
        // Hitstop and SuperPause requests take effect on the following step. MAX
        // instead freezes the other player on the cut-in's own commit.
        bool world = before.ScriptedPause.IsActive || before.SuperPause.Frozen(seat) ||
            (BattleSimulation.IsMaxActivationScreenFrozen(roster, after) &&
             !BattleSimulation.IsMaxActivationFreezeTick(definition, actor.MoveId, actor.MoveElapsedFrames));
        bool frozen = world || old.HitstopRemainingFrames > 0;
        if (world) marks |= MeterMark.WorldPause;
        else if (frozen) marks |= MeterMark.HitPause;
        if (actor.RecoveryProtectionRemainingFrames > 0 ||
            BattleSimulation.IsMoveInvulnerable(definition, actor, HitImmunity.All))
            marks |= MeterMark.Invulnerable;
        if (!frozen && CancelWindow(old, definition, frame.LogicFrame))
            marks |= MeterMark.Cancel;

        bool sameMove = actor.IsInMove && actor.MoveStartedFrame == old.MoveStartedFrame;
        // ProjectileSpawnMask also marks rejected attempts at the per-type cap.
        // A new entity id provides evidence that a shot was actually emitted.
        bool emitted = after.NextProjectileId > before.NextProjectileId &&
            after.Projectiles.Any(p => p.ProjectileId >= before.NextProjectileId && p.DefinitionOwner == seat);
        bool active = !frozen && (emitted || LiveAttack(actor, after.Fighter(1 - seat), definition, move));
        if (LiveShot(after, roster, seat)) marks |= MeterMark.Projectile;
        foreach (var e in frame.Events)
        {
            if (e.SourceFighterId != seat) continue;
            // Single-use hitboxes may have disappeared by the time we read StateAfter.
            if (e.Type is BattleEventType.Hit or BattleEventType.Blocked or BattleEventType.ThrowHit)
            {
                active = true;
                marks |= MeterMark.Contact;
            }
            if (e.Type is BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked)
                marks |= MeterMark.Projectile | MeterMark.Contact;
        }
        if (active && actor.IsInMove) _lastAttack[seat] = actor.MoveStartedFrame;
        var phase = actor.LogicState switch
        {
            _ when actor.IsInAirTech || actor.LaunchReaction?.Phase is LaunchReactionPhase.Tech
                or LaunchReactionPhase.Lying or LaunchReactionPhase.LyingImpact or LaunchReactionPhase.Wakeup => MeterPhase.Down,
            FighterLogicState.Knockdown or FighterLogicState.Wakeup => MeterPhase.Down,
            FighterLogicState.Thrown or FighterLogicState.Hitstun or FighterLogicState.AirHitstun => MeterPhase.Hit,
            FighterLogicState.Blockstun or FighterLogicState.AirBlockstun => MeterPhase.Block,
            FighterLogicState.Standing or FighterLogicState.Crouching => MeterPhase.Ready,
            _ when frozen && sameMove && Count > 0 => previous.Phase,
            _ when active => MeterPhase.Active,
            FighterLogicState.Startup => MeterPhase.Startup,
            // The internal Active phase can include gaps, a delayed shot or a
            // spent HitDef. Color only real strike, grab and emission steps red.
            FighterLogicState.Active or FighterLogicState.AirAttack =>
                _lastAttack[seat] == actor.MoveStartedFrame ? MeterPhase.Recovery : MeterPhase.Startup,
            FighterLogicState.Recovery or FighterLogicState.Landing or FighterLogicState.BackDashLanding => MeterPhase.Recovery,
            _ => MeterPhase.Movement
        };
        const MeterMark pauses = MeterMark.HitPause | MeterMark.WorldPause;
        bool continuing = previous.Phase == phase && (previous.Marks & pauses) == (marks & pauses);
        return new MeterCell(phase, marks, continuing ? previous.Run + 1 : 1);
    }

    private static bool LiveAttack(FighterState actor, FighterState target, FighterDefinition definition, MoveDefinition? move)
    {
        if (move is null) return false;
        if (actor.LogicState == FighterLogicState.Active && target.LastThrowStartFrame != actor.MoveStartedFrame)
        {
            int tick = move.ActiveFrames - actor.PhaseRemainingFrames;
            foreach (var grab in move.Throws)
                if (tick >= grab.FirstActiveFrame && tick <= grab.LastActiveFrame) return true;
        }
        // The core query already excludes missing, reversed and disabled retained
        // HitDefs. Also exclude contact groups already consumed by this target.
        foreach (var box in FighterBoxes.GetActiveHitboxesWithIndex(actor, definition))
        {
            var attack = move.Attacks[box.AttackIndex];
            if (attack.RespectsAirFollowupRestriction && target.LaunchReaction?.RestrictsAirFollowupFrom(actor.Id) == true)
                continue;
            int group = attack.ContactGroup;
            if (target.LastHitAttackStartFrame != actor.MoveStartedFrame ||
                (group > 0 && (target.LastHitContactGroups & (1u << (group - 1))) == 0))
                return true;
        }
        return false;
    }

    private static bool LiveShot(BattleState state, FightRoster roster, int seat)
    {
        foreach (var entity in state.Projectiles)
        {
            if (entity.OwnerFighterId != seat || entity.HasContact) continue;
            var move = roster.Fighter(entity.DefinitionOwner).FindMoveById(entity.SourceMoveId);
            if (move is null) continue;
            foreach (var shot in move.Projectiles)
                if (shot.ProjectileTypeId == entity.TypeId &&
                    BattleSimulation.ProjectileHitboxForDisplay(entity, shot) is not null) return true;
        }
        return false;
    }

    // The marker describes the window on the step where the state machine
    // checks it, before advancing phases. It does not promise a legal target,
    // sufficient meter or a recognized input.
    private bool CancelWindow(FighterState before, FighterDefinition definition, int frame)
    {
        if (before.MoveId is not { } id || definition.FindMoveById(id) is not { } move ||
            move.AirMotion?.InFlight(before.MoveElapsedFrames) == true) return false;
        int tick = before.MoveElapsedFrames + 1;
        bool Open(CancelDefinition rule) =>
            rule.AllowsPhase(before.LogicState) && tick >= rule.WindowFirstFrame && tick <= rule.WindowLastFrame &&
            rule.ConfirmSatisfied(frame, before.HitConfirmFrame, before.BlockConfirmFrame,
                before.MoveStartedFrame, tick, before.LastContactMoveTick, before.ReversedStrike);
        foreach (var rule in move.Cancels)
            if (Open(rule) && definition.FindMoveById(rule.TargetMoveId) is { GuardCancel: null }) return true;
        if (!definition.UseCommandPriority) return false;
        foreach (var rule in move.ReservedCancels)
        {
            if (tick < rule.WindowFirstFrame || tick > rule.WindowLastFrame) continue;
            // The reserved-command API keeps its confirmation check internal.
            // Use the public adapter to the same phase and contact-age predicates.
            if (!_reserved.TryGetValue(rule, out var check))
            {
                var target = definition.FindMoves(rule.CommandId).FirstOrDefault(m => m.GuardCancel is null);
                if (target is null) continue;
                bool whiff = !rule.RequiresHitConfirm && !rule.RequiresBlockConfirm && !rule.RequiresReversalConfirm;
                check = new CancelDefinition(target.MoveId, rule.WindowFirstFrame, rule.WindowLastFrame,
                    rule.Phases, rule.RequiresHitConfirm, rule.RequiresBlockConfirm, allowWhiff: whiff,
                    maximumContactAge: rule.MaximumContactAge, requiresReversalConfirm: rule.RequiresReversalConfirm);
                _reserved.Add(rule, check);
            }
            if (Open(check)) return true;
        }
        return false;
    }

    private void Measure(PresentationFrame frame, MeterFrame current, FightRoster roster)
    {
        if (current.P1.Has(MeterMark.Contact) || current.P2.Has(MeterMark.Contact))
        {
            Measuring = true;
            AdvantageP1 = _readyP1 = _readyP2 = null;
        }
        if (!Measuring) return;
        // A new attack before free recovery is a cancel or an automatic
        // transition. Do not report the new action's duration as old advantage.
        for (int seat = 0; seat < 2; seat++)
        {
            var cell = current.Side(seat);
            if (cell.Frozen) continue;
            var old = frame.StateBefore.Fighter(seat);
            var now = frame.StateAfter.Fighter(seat);
            ref int? ready = ref (seat == 0 ? ref _readyP1 : ref _readyP2);
            if (ready.HasValue) continue;
            // A buffered jump, run or backdash can spend the first free tick
            // without ever presenting an idle pose. Only count its entry.
            bool startedMovement = now.LogicState != old.LogicState &&
                now.LogicState is FighterLogicState.PreJump or FighterLogicState.Running or FighterLogicState.BackDash;
            if (cell.Phase == MeterPhase.Ready || startedMovement) ready = current.Frame;
            else if (now.IsInMove && now.MoveStartedFrame == current.Frame)
            {
                // A guard cancel starts a move directly from blockstun. It has
                // no source MoveId and does not represent natural recovery.
                bool guardCancel = now.MoveId is { } id && roster.Fighter(seat).FindMoveById(id)?.GuardCancel is not null;
                if (guardCancel || old.IsInMove && (old.LogicState != FighterLogicState.Recovery ||
                    old.PhaseRemainingFrames > 1 || cell.Has(MeterMark.Cancel)))
                {
                    Measuring = false;
                    return;
                }
                // A buffered move can consume the first free tick immediately.
                ready = current.Frame;
            }
        }
        if (_readyP1.HasValue && _readyP2.HasValue)
        {
            AdvantageP1 = _readyP2.Value - _readyP1.Value;
            Measuring = false;
        }
    }
}
