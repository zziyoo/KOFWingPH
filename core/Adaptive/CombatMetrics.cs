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
    public int Blocks { get; private set; }
    public int Hits { get; private set; }
    public int Attacks { get; private set; }
    public int EffectiveAttacks { get; private set; }
    public int Whiffs { get; private set; }
    public int AntiAirOpportunities { get; private set; }
    public int AntiAirs { get; private set; }
    public int Combos { get; private set; }
    public int NormalCombos { get; private set; }
    public int MaxCombo { get; private set; }
    public int CommandAttempts { get; private set; }
    public int CommandStarts { get; private set; }
    public IReadOnlyDictionary<string, int> AttemptsByCommand => _attempts;
    public IReadOnlyDictionary<string, int> StartsByCommand => _starts;

    private readonly int _seat;
    private readonly FighterDefinition _fighter;
    private readonly int? _buffer;
    private readonly Dictionary<string, CommandDefinition> _commands;
    private readonly CommandDefinition[] _motions;
    private readonly Dictionary<string, int> _attempts = new(), _starts = new();
    private readonly Dictionary<string, Gesture> _latest = new();
    private RecognitionState _raw = RecognitionState.Empty;

    private sealed class Gesture(string name, int edge)
    {
        public readonly string Name = name;
        public readonly int Edge = edge;
        public bool Started;
    }

    private sealed class Attack(MoveDefinition move, bool ground, bool normal)
    {
        public readonly MoveDefinition Move = move;
        public readonly bool Ground = ground, Normal = normal;
        public bool Active, Contact, Hit;
        public int Shots;
    }

    private Gesture? _lastGesture;
    private Attack? _current, _previousNormal;
    private readonly Dictionary<int, Attack> _shots = new();
    private bool _airOpportunity, _countedChain;

    public CombatMetrics(FightRoster roster, int seat)
    {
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
        var self = before.Fighter(_seat);
        var next = after.Fighter(_seat);
        var rival = before.Fighter(1 - _seat);
        var target = after.Fighter(1 - _seat);
        TrackInput(absolute, self.Facing, before.Frame);
        if (rival.Combo.Count == 0 || target.Combo.Count < rival.Combo.Count)
        {
            _previousNormal = null;
            _countedChain = false;
        }
        if (rival.LogicState == FighterLogicState.PreJump && FreeAir(target) && !self.IsAirborne)
        {
            _airOpportunity = true;
            AntiAirOpportunities++;
        }

        if (events == null)
        {
            if (next.MoveId != null && next.MoveStartedFrame != self.MoveStartedFrame)
                Start(next.MoveId, self);
        }
        else
        {
            foreach (var e in events)
                if (e.SourceFighterId == _seat && e.Type == BattleEventType.MoveStarted && e.MoveId is { } move)
                    Start(move, self);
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
            if (Guarded(self, next)) Blocks++;
            if (_current != null && (next.LogicState == FighterLogicState.Active ||
                next.LogicState == FighterLogicState.AirAttack && next.MoveElapsedFrames >= _current.Move.StartupFrames))
                _current.Active = true;
            bool blocked = Guarded(rival, target);
            if (blocked || (!Guard(target) && (target.Health < rival.Health || target.Combo.Count > rival.Combo.Count)))
                Contact(Projectile(before, after, null) ?? _current, blocked, rival, target);
        }
        else
        {
            foreach (var e in events)
            {
                bool guard = e.Type is BattleEventType.Blocked or BattleEventType.ProjectileBlocked;
                if (guard && e.TargetFighterId == _seat) Blocks++;
                if (e.SourceFighterId != _seat) continue;
                switch (e.Type)
                {
                    case BattleEventType.AttackActive:
                    case BattleEventType.ThrowAttempt:
                        if (_current != null) _current.Active = true;
                        break;
                    case BattleEventType.Hit:
                    case BattleEventType.ThrowHit: // ThrowDamage is the same grab's later damage tick.
                    case BattleEventType.Blocked:
                        Contact(_current, guard, rival, target);
                        break;
                    case BattleEventType.ProjectileHit:
                    case BattleEventType.ProjectileBlocked:
                        Contact(Projectile(before, after, e.MoveId), guard, rival, target);
                        break;
                }
            }
        }

        if (target.Combo.AttackerId == _seat)
        {
            MaxCombo = Math.Max(MaxCombo, target.Combo.Count);
            if (rival.Combo.Count < 2 && target.Combo.Count >= 2) Combos++;
        }
        if (!FreeAir(target)) _airOpportunity = false;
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
    }

    private static bool Guard(FighterState f) =>
        f.LogicState is FighterLogicState.Blockstun or FighterLogicState.AirBlockstun;
    private static bool Guarded(FighterState a, FighterState b) =>
        Guard(b) && (!Guard(a) || b.StunRemainingFrames > a.StunRemainingFrames);
    private static bool FreeAir(FighterState f) =>
        f.IsAirborne && (f.LogicState == FighterLogicState.Airborne || f.IsInMove);

    private void Start(string id, FighterState self)
    {
        Retire(_current);
        _current = null;
        if (_fighter.FindMoveById(id) is not { } move) return;
        if (!move.IsFollowUp) MatchMotion(move);
        if (move.Attacks.Count == 0 && move.Projectiles.Count == 0 && move.Throws.Count == 0) return;
        Attacks++;
        var tier = MoveCancelTiers.Classify(move, _commands[move.CommandId]);
        _current = new Attack(move, !self.IsAirborne, tier is MoveCancelTier.LightAttack or MoveCancelTier.HeavyAttack);
    }

    private void Retire(Attack? attack)
    {
        // Interrupted startup and unresolved shots at time-over are not measured as misses.
        if (attack is { Active: true, Contact: false, Shots: 0 }) Whiffs++;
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

    private void Contact(Attack? attack, bool guard, FighterState before, FighterState after)
    {
        if (attack != null) attack.Contact = true;
        if (guard) return;
        Hits++;
        if (attack is { Hit: false })
        {
            attack.Hit = true;
            EffectiveAttacks++;
            if (attack.Ground && _airOpportunity && FreeAir(before))
            {
                AntiAirs++;
                _airOpportunity = false;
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

    private void TrackInput(InputBits absolute, Facing facing, int frame)
    {
        // Independent copy of the same parser, without action eligibility, cost or CPU plans.
        // Use facing at frame start, not initial seat: a crossover reverses the valid motion.
        _raw = _raw.Advance(absolute, facing, frame, _seat, _motions, useCommandPriority: true,
            actionBufferFrames: _buffer);
        if (_raw.Last is not { } match || match.RecognizedFrame != frame || match.ButtonFrame < 0) return;
        if (_lastGesture == null || _lastGesture.Edge != match.ButtonFrame)
        {
            string id = Canonical(match.CommandId);
            _lastGesture = new Gesture(id, match.ButtonFrame);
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
        gesture.Started = true;
        CommandStarts++;
        _starts[id] = _starts.GetValueOrDefault(id) + 1;
    }
}
