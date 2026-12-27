using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>
/// Read-only accounting for one seat in one round. Call after each committed tick, never from policy
/// inference. Pass the authoritative event list to disambiguate chip, guard refreshes and simultaneous hits.
/// </summary>
public sealed class CombatMetrics
{
    public int OwnJumps { get; private set; }
    public int ShortHops { get; private set; }
    public sealed class TakeoffCounts
    {
        public int Jumps { get; internal set; }
        public int JumpIns { get; internal set; }
        public int RepeatJumpIns { get; internal set; }
        public int Attacks { get; internal set; }
        public int Whiffs { get; internal set; }
    }

    public IReadOnlyDictionary<string, TakeoffCounts> Takeoffs { get; } = new Dictionary<string, TakeoffCounts>
    {
        ["near"] = new(), ["mid"] = new(), ["far"] = new()
    };
    public int JumpIns { get; private set; }
    public int RepeatJumpIns { get; private set; }
    public int QuickRepeatJumpIns { get; private set; }
    public int AirWhiffs { get; private set; }
    public int Landings { get; private set; }
    public int LandingRecoveries { get; private set; }
    public int LandingRecoveryFrames { get; private set; }
    public int LandingPunishes { get; private set; }
    public int WalkFrames { get; private set; }
    public int ShortWalks { get; private set; }
    public int LowGuardFrames { get; private set; }
    public int LowGuardRuns { get; private set; }
    public int LongLowGuards { get; private set; }
    public int MaxLowGuardFrames { get; private set; }
    public int LowBlocks { get; private set; }
    public int ThrowAttempts { get; private set; }
    public int ThrowHits { get; private set; }
    public int ThrowDamage { get; private set; }
    public int Connected { get; private set; }
    public int BlockedAttacks { get; private set; }
    public int DamagingAttacks { get; private set; }
    public int HitDamage { get; private set; }
    public int ChipDamage { get; private set; }
    public int Cancels { get; private set; }
    public int GuardCancels { get; private set; }
    public int Pokes { get; private set; }
    public int Stops { get; private set; }
    public int Presses { get; private set; }
    public int Releases => ShortHolds + LongHolds;
    public int ShortHolds { get; private set; }
    public int LongHolds { get; private set; }
    public int ReleasedHoldFrames { get; private set; }
    public int Blocks { get; private set; }
    public int Hits { get; private set; }
    public int Attacks { get; private set; }
    public int GroundAttacks { get; private set; }
    public int GroundWhiffs { get; private set; }
    public int EffectiveAttacks { get; private set; }
    public int Whiffs { get; private set; }
    private readonly Dictionary<string, int> _whiffsByCommand = new();
    public IReadOnlyDictionary<string, int> WhiffsByCommand => _whiffsByCommand;
    public int AntiAirOpportunities { get; private set; }
    public int AntiAirs { get; private set; }

    // Evaluation only. A follow-up is the next non-automatic attack within 45 ticks
    // of a resolved grounded normal, before we enter a hit reaction. This includes
    // preplanned cancels and links. It does not imply a reaction to the contact.
    public const int FollowWindow = 45;
    public enum ProbeResult { Hit, Block, Whiff }
    public sealed class FollowCounts
    {
        public int Opportunities { get; internal set; }
        public int Starts { get; internal set; }
        public int Hits { get; internal set; }
        public int CommandStarts { get; internal set; }
        public int CommandHits { get; internal set; }
    }
    public FollowCounts AfterHit { get; } = new();
    public FollowCounts AfterBlock { get; } = new();
    public FollowCounts AfterWhiff { get; } = new();
    private readonly List<(int Frame, ProbeResult Result)>? _probes;
    public IReadOnlyList<(int Frame, ProbeResult Result)> Probes => _probes is null ? [] : _probes;

    public sealed class AirCounts
    {
        public int Opportunities { get; internal set; }
        public int Hits { get; internal set; }
    }
    public AirCounts AirEarly { get; } = new();
    public AirCounts AirOnTime { get; } = new();
    public AirCounts AirLate { get; } = new();
    public AirCounts AirNoPress { get; } = new();
    public int Combos { get; private set; }
    public int NormalCombos { get; private set; }
    public int MaxCombo { get; private set; }
    public int CommandAttempts { get; private set; }
    public int CommandStarts { get; private set; }
    public IReadOnlyDictionary<string, int> AttemptsByCommand => _attempts;
    public IReadOnlyDictionary<string, int> StartsByCommand => _starts;

    public int CommandFailures => CommandAttempts - CommandStarts;
    public IReadOnlyDictionary<string, int> FailureContexts => _failureContexts;
    public IReadOnlyDictionary<string, int> FailedCommands => _attempts
        .Where(p => p.Value > _starts.GetValueOrDefault(p.Key))
        .ToDictionary(p => p.Key, p => p.Value - _starts.GetValueOrDefault(p.Key));
    public int PressEdges { get; private set; }
    public int UnusedPressEdges { get; private set; }
    public int PendingPressEdges => _pendingPressEdges.Count;

    private readonly Dictionary<string, int> _failureContexts = new();
    private readonly Queue<int> _pendingPressEdges = new(8);
    private TakeoffCounts? _jump;
    private bool _jumpIn, _landingRecovery;
    private int? _lastJumpInLanding;
    private int _lowGuardTicks, _walkTicks, _walkDirection;
    private readonly int[] _heldTicks = new int[4];
    private int _quietTicks = -1;
    private readonly int _seat;
    private readonly FighterDefinition _fighter;
    private readonly int? _buffer;
    private readonly Dictionary<string, CommandDefinition> _commands;
    private readonly CommandDefinition[] _motions;
    private readonly Dictionary<string, int> _attempts = new(), _starts = new();
    private readonly Dictionary<string, Gesture> _latest = new();
    private RecognitionState _raw = RecognitionState.Empty;

    private sealed class Gesture(string name, int edge, string context)
    {
        public readonly string Name = name;
        public readonly int Edge = edge;
        public readonly string Context = context;
        public bool Started;
    }

    private sealed class Attack(MoveDefinition move, bool ground, bool normal, TakeoffCounts? takeoff)
    {
        public readonly MoveDefinition Move = move;
        public readonly bool Ground = ground, Normal = normal;
        public readonly TakeoffCounts? Takeoff = takeoff;
        public FollowCounts? Follow;
        public bool RecognizedMotion;
        public bool Active, Contact, Hit, Blocked, Damaged;
        public int Shots;
    }

    private Gesture? _lastGesture;
    private Attack? _current, _previousNormal, _grab;
    private readonly Dictionary<int, Attack> _shots = new();
    private bool _countedChain;
    private AirCounts? _airOpportunity;
    private FollowCounts? _pendingFollow;
    private int _frame, _takeoffFrame, _probeFrame;

    public CombatMetrics(FightRoster roster, int seat) : this(roster, seat, false) { }

    public CombatMetrics(FightRoster roster, int seat, bool traceProbes)
    {
        if (traceProbes) _probes = new();
        _seat = seat;
        _fighter = roster.Fighter(seat);
        _buffer = roster.ActionBufferFramesFor(seat);
        _commands = _fighter.Commands.ToDictionary(c => c.CommandId, StringComparer.Ordinal);
        // Mirror RecognitionState.TryMatch. A reserved hold can enumerate alternatives (throws);
        // reserved held motions are still sequential inputs, including 623 on the current roster.
        _motions = _fighter.Commands.Where(c => (!c.ReserveGroundInput || c.MatchHeldMotion)
            && c.DirectionSequence.Count >= 2
            && (c.RequiredButtons & DirectionResolver.AttackButtons) != 0).ToArray();
    }

    public void Add(BattleState before, InputBits absolute, BattleState after, IReadOnlyList<BattleEvent>? events = null)
    {
        if (before.Round.IsFinished || after.Frame != before.Frame + 1)
            throw new ArgumentException("Metrics require a single committed battle tick.");
        _frame = before.Frame;
        var self = before.Fighter(_seat);
        var next = after.Fighter(_seat);
        var rival = before.Fighter(1 - _seat);
        var target = after.Fighter(1 - _seat);
        TrackInput(absolute, self, before.Frame);
        int priorPresses = Presses;
        TrackButtons(absolute);
        if (Presses != priorPresses)
        {
            PressEdges++;
            _pendingPressEdges.Enqueue(before.Frame);
        }
        TrackMovement(before, self, next, absolute);
        if (rival.Combo.Count == 0 || target.Combo.Count < rival.Combo.Count)
        {
            _previousNormal = null;
            _countedChain = false;
        }
        if (rival.LogicState == FighterLogicState.PreJump && FreeAir(target) && !self.IsAirborne)
        {
            _airOpportunity = AirNoPress;
            _takeoffFrame = _frame;
            AirNoPress.Opportunities++;
            AntiAirOpportunities++;
        }
        // Use the first attack edge while grounded, even if it fails to launch.
        // Pre-emptive hits (e.g. an existing projectile) may have no such edge.
        if (_airOpportunity == AirNoPress && Presses != priorPresses && !self.IsAirborne)
        {
            AirNoPress.Opportunities--;
            _airOpportunity = (_frame - _takeoffFrame) switch
            {
                < 15 => AirEarly, < 25 => AirOnTime, _ => AirLate
            };
            _airOpportunity.Opportunities++;
        }

        int loss = Math.Max(0, rival.Health - target.Health);
        int hitDamage = 0, meleeChip = 0;
        if (events == null)
        {
            if (next.MoveId != null && next.MoveStartedFrame != self.MoveStartedFrame)
                Start(next.MoveId, self, rival);
        }
        else
        {
            foreach (var e in events)
            {
                if (e.SourceFighterId != _seat) continue;
                if (e.Type == BattleEventType.MoveStarted && e.MoveId is { } move)
                    Start(move, self, rival);
                // ProjectileBlocked.Amount is blockstun, not chip. Non-guard hit amounts
                // are applied damage. Reconcile all contacts to the health delta once.
                if (e.Type is BattleEventType.Hit or BattleEventType.ProjectileHit
                    or BattleEventType.ThrowHit or BattleEventType.ThrowDamage) hitDamage += e.Amount;
                if (e.Type == BattleEventType.Blocked) meleeChip += e.Amount;
            }
        }
        // Proxy only: any non-follow-up launch on [press, press + 7] covers the press frame.
        // A chord is one edge frame. Never fail an unfinished window at time-over.
        if (_pendingPressEdges.TryPeek(out int edge) && before.Frame - edge >= 7)
        {
            _pendingPressEdges.Dequeue();
            UnusedPressEdges++;
        }

        foreach (var shot in after.Projectiles)
        {
            if (_current == null || shot.OwnerFighterId != _seat || shot.ProjectileId < before.NextProjectileId
                || shot.SourceMoveId != _current.Move.MoveId) continue;
            _shots.Add(shot.ProjectileId, _current);
            _current.Active = true;
            _current.Shots++;
        }

        if (events == null)
        {
            // A state-only caller can observe a new guard pose and health/combo transitions, but
            // cannot disambiguate every simultaneous projectile or refreshed guard. Count conservatively.
            if (Guarded(self, next)) CountBlock(next);
            if (_current != null && (next.LogicState == FighterLogicState.Active ||
                next.LogicState == FighterLogicState.AirAttack && next.MoveElapsedFrames >= _current.Move.StartupFrames))
                _current.Active = true;
            bool blocked = Guarded(rival, target);
            if (Guard(target)) ChipDamage += loss;
            else HitDamage += loss;
            if (blocked || (!Guard(target) && (target.Health < rival.Health || target.Combo.Count > rival.Combo.Count)))
                Contact(Projectile(before, after, null) ?? _current, blocked, rival, target, loss);
        }
        else
        {
            hitDamage = Math.Min(loss, hitDamage);
            HitDamage += hitDamage;
            ChipDamage += loss - hitDamage;
            int projectileChip = Math.Max(0, loss - hitDamage - meleeChip);
            foreach (var e in events)
            {
                bool guard = e.Type is BattleEventType.Blocked or BattleEventType.ProjectileBlocked;
                if (guard && e.TargetFighterId == _seat) CountBlock(next);
                if (e.SourceFighterId != _seat) continue;
                switch (e.Type)
                {
                    case BattleEventType.AttackActive:
                    case BattleEventType.ThrowAttempt:
                        if (e.Type == BattleEventType.ThrowAttempt) ThrowAttempts++;
                        if (_current != null) _current.Active = true;
                        break;
                    case BattleEventType.ThrowHit:
                        ThrowHits++;
                        ThrowDamage += e.Amount;
                        _grab = _current;
                        Contact(_grab, false, rival, target, e.Amount);
                        break;
                    case BattleEventType.ThrowDamage:
                        // A scheduled tick may occur much later. It never starts a second hit.
                        ThrowDamage += e.Amount;
                        CountDamage(_grab, e.Amount);
                        break;
                    case BattleEventType.Hit:
                    case BattleEventType.Blocked:
                        Contact(_current, guard, rival, target, e.Amount);
                        break;
                    case BattleEventType.ProjectileHit:
                    case BattleEventType.ProjectileBlocked:
                        Contact(Projectile(before, after, e.MoveId), guard, rival, target,
                            guard ? projectileChip : e.Amount);
                        if (guard) projectileChip = 0;
                        break;
                }
            }
        }

        if (target.Combo.AttackerId == _seat)
        {
            MaxCombo = Math.Max(MaxCombo, target.Combo.Count);
            if (rival.Combo.Count < 2 && target.Combo.Count >= 2) Combos++;
        }
        if (!FreeAir(target)) _airOpportunity = null;
        foreach (var old in before.Projectiles)
        {
            if (!_shots.ContainsKey(old.ProjectileId) ||
                after.Projectiles.Any(p => p.ProjectileId == old.ProjectileId && p.OwnerFighterId == _seat)) continue;
            _shots.Remove(old.ProjectileId, out var source);
            source!.Shots--;
            if (source != _current) Retire(source);
        }
        if (!next.IsInMove)
        {
            Retire(_current);
            _current = null;
        }
        if (next.LogicState.IsHitReaction()) _pendingFollow = null;
    }

    private void CountBlock(FighterState next)
    {
        Blocks++;
        if (next.LogicState == FighterLogicState.Blockstun && next.GroundGuardCrouching == true) LowBlocks++;
    }

    private static bool Guard(FighterState f) =>
        f.LogicState is FighterLogicState.Blockstun or FighterLogicState.AirBlockstun;
    private static bool Guarded(FighterState a, FighterState b) =>
        Guard(b) && (!Guard(a) || b.StunRemainingFrames > a.StunRemainingFrames);
    private static bool FreeAir(FighterState f) =>
        f.IsAirborne && (f.LogicState == FighterLogicState.Airborne || f.IsInMove);

    // A chord can release one button while another stays down through a direction change.
    // The round boundary never synthesizes a release for a right-censored hold.
    private void TrackButtons(InputBits absolute)
    {
        for (int button = 0; button < _heldTicks.Length; button++)
        {
            ref int held = ref _heldTicks[button];
            if (((int)absolute & ((int)InputBits.LightPunch << button)) != 0)
            {
                if (++held == 1) Presses++;
            }
            else if (held != 0)
            {
                if (held <= 3) ShortHolds++;
                else LongHolds++;
                ReleasedHoldFrames += held;
                held = 0;
            }
        }
    }

    private static bool GroundNeutral(FighterState fighter) =>
        fighter.LogicState is FighterLogicState.Standing or FighterLogicState.Crouching;

    private void TrackMovement(BattleState before, FighterState self, FighterState next, InputBits keys)
    {
        var direction = DirectionResolver.Resolve(keys, self.Facing);
        // Input duration includes attempts during lockout. Count actual crouch blocks separately.
        if (direction.Back && direction.Down)
        {
            LowGuardFrames++;
            if (++_lowGuardTicks == 1) LowGuardRuns++;
            if (_lowGuardTicks == 12) LongLowGuards++;
            MaxLowGuardFrames = Math.Max(MaxLowGuardFrames, _lowGuardTicks);
        }
        else _lowGuardTicks = 0;

        // Require both the key and matching standing displacement. A dash, wall hold, push
        // without input, jump or guard recoil cannot manufacture a walking segment.
        int sign = direction.Forward ? (int)self.Facing : direction.Back ? -(int)self.Facing : 0;
        if (!GroundNeutral(self) || next.LogicState != FighterLogicState.Standing ||
            sign != next.PositionX.CompareTo(self.PositionX)) sign = 0;
        if (_walkDirection != sign)
        {
            if (_walkTicks is >= 1 and <= 8) ShortWalks++;
            _walkTicks = 0;
            _walkDirection = sign;
        }
        if (sign != 0)
        {
            _walkTicks++;
            WalkFrames++;
        }

        TrackJump(before, self, next);

        // One pause per grounded return to control after an attack. Walking and ducking are allowed;
        // stun, forced downtime and waiting at the start of the round never earn a pause.
        if (self.IsInMove && _current != null && GroundNeutral(next)) _quietTicks = 0;
        if (!GroundNeutral(next) || (keys & DirectionResolver.AttackButtons) != 0)
            _quietTicks = -1;
        if (_quietTicks < 0 || self.HitstopRemainingFrames != 0 || before.ScriptedPause.IsActive ||
            before.SuperPause.Frozen(_seat) || before.RoundOutro.IsActive) return;
        if (++_quietTicks == 6)
        {
            Stops++;
            _quietTicks = -1;
        }
    }

    private void TrackJump(BattleState before, FighterState self, FighterState next)
    {
        // Only a committed voluntary takeoff opens a flight. A scripted rising special,
        // airborne hit reaction, backdash or throw-tech Landing state has no such owner.
        if (self.LogicState == FighterLogicState.PreJump && next.JumpKind != JumpKind.None && FreeAir(next))
        {
            OwnJumps++;
            if (next.JumpKind is JumpKind.ShortHop or JumpKind.HyperHop) ShortHops++;
            var dx = before.Fighter(1 - _seat).PositionX - self.PositionX;
            var distance = dx < 0 ? -dx : dx;
            _jump = Takeoffs[distance < 75 ? "near" : distance < 150 ? "mid" : "far"];
            _jump.Jumps++;
            _jumpIn = dx > 0 ? next.VelocityX > 0 : dx < 0 && next.VelocityX < 0;
            if (_jumpIn)
            {
                JumpIns++;
                _jump.JumpIns++;
                if (_lastJumpInLanding is int landing && before.Frame - landing <= 90)
                {
                    RepeatJumpIns++;
                    _jump.RepeatJumpIns++;
                    if (before.Frame - landing <= 12) QuickRepeatJumpIns++;
                }
            }
            // Any intervening jump or midair interruption breaks the pair.
            _lastJumpInLanding = null;
        }
        if (_jump != null && (next.LogicState.IsHitReaction() || !next.IsAirborne))
        {
            if (GroundNeutral(next) || next.LogicState is FighterLogicState.Landing or FighterLogicState.Blockstun)
            {
                Landings++;
                if (_jumpIn) _lastJumpInLanding = before.Frame;
                _landingRecovery = next.LogicState == FighterLogicState.Landing;
                if (_landingRecovery) LandingRecoveries++;
            }
            _jump = null;
        }
        if (!_landingRecovery) return;
        // The last recovery tick returns control before hit resolution. Exclude such
        // links and punishments of a subsequent decision, as well as midair hits.
        if (self.LogicState == FighterLogicState.Landing && self.StunRemainingFrames > 1 &&
            next.LogicState.IsHitReaction()) LandingPunishes++;
        _landingRecovery = next.LogicState == FighterLogicState.Landing;
        if (_landingRecovery && self.HitstopRemainingFrames == 0 && !before.ScriptedPause.IsActive &&
            !before.SuperPause.Frozen(_seat) && !before.RoundOutro.IsActive) LandingRecoveryFrames++;
    }

    private bool IsAttackCancel(FighterState old, MoveDefinition target)
    {
        // A real launch inside an authored route, strictly before the prior move returns control.
        // The player engine allows a buffered neutral start on the last recovery tick. That is
        // a link, not an interruption. Follow-up animations can also emit MoveStarted.
        if (!old.IsInMove || old.MoveId is null || target.IsFollowUp ||
            old.LogicState == FighterLogicState.Recovery && old.PhaseRemainingFrames <= 1 ||
            _fighter.FindMoveById(old.MoveId) is not { } source) return false;
        int elapsed = old.MoveElapsedFrames + 1;
        if (source.ControlReturnsAt is int unlock && elapsed >= unlock) return false;
        return source.Cancels.Any(rule => rule.TargetMoveId == target.MoveId && rule.AllowsPhase(old.LogicState)
                   && elapsed >= rule.WindowFirstFrame && elapsed <= rule.WindowLastFrame)
            || source.ReservedCancels.Any(rule => rule.CommandId == target.CommandId
                   && elapsed >= rule.WindowFirstFrame && elapsed <= rule.WindowLastFrame);
    }

    private void Start(string id, FighterState self, FighterState rival)
    {
        Retire(_current);
        _current = null;
        if (_fighter.FindMoveById(id) is not { } move) return;
        int priorMotions = CommandStarts;
        if (!move.IsFollowUp)
        {
            _pendingPressEdges.Clear();
            MatchMotion(move);
        }
        if (move.GuardCancel != null && self.LogicState == FighterLogicState.Blockstun) GuardCancels++;
        else if (IsAttackCancel(self, move)) Cancels++;
        if (move.Attacks.Count == 0 && move.Projectiles.Count == 0 && move.Throws.Count == 0) return;
        Attacks++;
        if (!self.IsAirborne) GroundAttacks++;
        var tier = MoveCancelTiers.Classify(move, _commands[move.CommandId]);
        // A measurable proxy for a neutral poke. Do not infer intent from a button press.
        if (tier == MoveCancelTier.LightAttack && GroundNeutral(self) && GroundNeutral(rival)) Pokes++;
        var takeoff = self.IsAirborne ? _jump : null;
        if (takeoff != null) takeoff.Attacks++;
        _current = new Attack(move, !self.IsAirborne, tier is MoveCancelTier.LightAttack or MoveCancelTier.HeavyAttack, takeoff);
        if (!move.IsFollowUp && _pendingFollow != null)
        {
            if (_frame - _probeFrame <= FollowWindow)
            {
                _pendingFollow.Starts++;
                if (CommandStarts != priorMotions)
                {
                    _current.RecognizedMotion = true;
                    _pendingFollow.CommandStarts++;
                }
                _current.Follow = _pendingFollow;
            }
            _pendingFollow = null;
        }
    }

    private void ResolveProbe(Attack attack, ProbeResult result)
    {
        // Only grounded melee normals. One opportunity per attack instance at
        // first contact, or on retirement for an active strike with no contact.
        if (!attack.Ground || !attack.Normal || attack.Move.Projectiles.Count != 0) return;
        _probes?.Add((_frame, result));
        _probeFrame = _frame;
        _pendingFollow = result switch
        {
            ProbeResult.Hit => AfterHit, ProbeResult.Block => AfterBlock, _ => AfterWhiff
        };
        _pendingFollow.Opportunities++;
    }

    private void Retire(Attack? attack)
    {
        // Interrupted startup and unresolved shots at time-over are not measured as misses.
        if (attack is not { Active: true, Contact: false, Shots: 0 }) return;
        ResolveProbe(attack, ProbeResult.Whiff);
        Whiffs++;
        if (attack.Ground) GroundWhiffs++;
        string command = attack.Move.CommandId;
        _whiffsByCommand[command] = _whiffsByCommand.GetValueOrDefault(command) + 1;
        if (attack.Takeoff != null)
        {
            AirWhiffs++;
            attack.Takeoff.Whiffs++;
        }
    }

    private Attack? Projectile(BattleState before, BattleState after, string? type)
    {
        // ProjectileHit.MoveId denotes the entity type. The entity either disappeared or its
        // HasContact latch rose. Keep source identity across recovery and subsequent attacks.
        foreach (var shot in after.Projectiles)
            if (shot.HasContact && (type == null || shot.TypeId == type) &&
                _shots.TryGetValue(shot.ProjectileId, out var owner) &&
                !before.Projectiles.Any(p => p.ProjectileId == shot.ProjectileId && p.HasContact))
                return owner;
        foreach (var shot in before.Projectiles)
            if (!shot.HasContact && (type == null || shot.TypeId == type) &&
                _shots.TryGetValue(shot.ProjectileId, out var owner) &&
                !after.Projectiles.Any(p => p.ProjectileId == shot.ProjectileId))
                return owner;
        return null;
    }

    private void CountDamage(Attack? attack, int amount)
    {
        if (amount <= 0 || attack is not { Damaged: false }) return;
        attack.Damaged = true;
        DamagingAttacks++;
    }

    private void Contact(Attack? attack, bool guard, FighterState before, FighterState after, int damage)
    {
        if (attack is { Contact: false })
        {
            ResolveProbe(attack, guard ? ProbeResult.Block : ProbeResult.Hit);
            attack.Contact = true;
            Connected++;
        }
        if (guard && attack is { Blocked: false })
        {
            attack.Blocked = true;
            BlockedAttacks++;
        }
        CountDamage(attack, damage);
        if (guard) return;
        Hits++;
        if (attack is { Hit: false })
        {
            attack.Hit = true;
            EffectiveAttacks++;
            if (attack.Follow != null)
            {
                attack.Follow.Hits++;
                if (attack.RecognizedMotion) attack.Follow.CommandHits++;
            }
            if (attack.Ground && _airOpportunity != null && FreeAir(before))
            {
                AntiAirs++;
                _airOpportunity.Hits++;
                _airOpportunity = null;
            }
        }
        // Count two ordinary attack instances in a true combo once. A multi-hit heavy
        // punch on its own is not evidence of linking or cancelling into another move.
        if (attack is { Normal: true } && _previousNormal != null && _previousNormal != attack
            && after.Combo.AttackerId == _seat && after.Combo.Count >= 2 && !_countedChain)
        {
            NormalCombos++;
            _countedChain = true;
        }
        _previousNormal = attack is { Normal: true } ? attack : null;
    }

    /// <summary>Shannon entropy of pooled move starts. Effective kinds is the equivalent uniform count.</summary>
    public static (double EntropyBits, double EffectiveKinds) MoveDiversity(IReadOnlyCollection<int> counts)
    {
        long total = counts.Sum(x => (long)x);
        if (total == 0) return (0, 0);
        double entropy = 0;
        foreach (int count in counts)
        {
            if (count == 0) continue;
            double p = (double)count / total;
            entropy -= p * Math.Log2(p);
        }
        return (entropy, Math.Pow(2, entropy));
    }

    private void TrackInput(InputBits absolute, FighterState self, int frame)
    {
        // Independent copy of the same parser, without action eligibility, cost or CPU plans.
        // Use facing at frame start, not initial seat: a crossover reverses the valid motion.
        _raw = _raw.Advance(absolute, self.Facing, frame, _seat, _motions, useCommandPriority: true,
            actionBufferFrames: _buffer);
        if (_raw.Last is not { } match || match.RecognizedFrame != frame || match.ButtonFrame < 0) return;
        if (_lastGesture == null || _lastGesture.Edge != match.ButtonFrame)
        {
            string id = Canonical(match.CommandId);
            // Classification is the observed state at recognition, not an inferred reason
            // for rejection. Remove the bucket entry on any subsequent matching launch.
            string context = self.LogicState.ToString();
            _lastGesture = new Gesture(id, match.ButtonFrame, context);
            _failureContexts[context] = _failureContexts.GetValueOrDefault(context) + 1;
            _attempts[id] = _attempts.GetValueOrDefault(id) + 1;
            CommandAttempts++;
        }
        foreach (var candidate in _raw.Buffer)
            if (candidate.Match.ButtonFrame == match.ButtonFrame)
                _latest[Canonical(candidate.Match.CommandId)] = _lastGesture;
    }

    private string Canonical(string id) => _commands[id].AliasOf ?? id;

    private void MatchMotion(MoveDefinition move)
    {
        string id = Canonical(move.CommandId);
        if (!_latest.TryGetValue(id, out var gesture) || gesture.Started)
        {
            foreach (var alternate in move.MaxModeCommandIds)
            {
                id = Canonical(alternate);
                if (_latest.TryGetValue(id, out gesture) && !gesture.Started) break;
            }
        }
        if (gesture == null || gesture.Started) return;
        // One edge can match an ordinary and a meter-gated variant. Count only once, against
        // the command actually selected by the engine, even if the parser ranked another first.
        if (gesture.Name != id)
        {
            if (--_attempts[gesture.Name] == 0) _attempts.Remove(gesture.Name);
            _attempts[id] = _attempts.GetValueOrDefault(id) + 1;
        }
        if (--_failureContexts[gesture.Context] == 0) _failureContexts.Remove(gesture.Context);
        gesture.Started = true;
        CommandStarts++;
        _starts[id] = _starts.GetValueOrDefault(id) + 1;
    }
}
