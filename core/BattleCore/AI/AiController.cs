using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.AI;

/// <summary>
/// Pure, input-only policy. Restore snapshots with the same immutable profile and tactic.
/// Opponent threat perception comes from committed history, even with zero configured delay.
/// A source-authored follow-up may inspect the current committed hit result, not uncommitted inputs.
/// Move selection is derived from the fighter's own data (AiMoveCatalog). No combat rule
/// is duplicated here: every output is ordinary input consumed by the formal recognizer.
/// </summary>
public sealed class AiController : IAiPolicy
{
    private readonly AiDifficultyProfile _profile;
    private readonly AiTactic _tactic;
    private FighterDefinition? _catalogDefinition;
    private AiMoveCatalog? _catalog;

    public AiController(AiDifficultyProfile profile, AiTactic tactic = AiTactic.Balanced)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!Enum.IsDefined(tactic)) throw new ArgumentOutOfRangeException(nameof(tactic));
        _profile = profile;
        _tactic = tactic;
    }

    private AiMoveCatalog Catalog(FighterDefinition definition)
    {
        if (!ReferenceEquals(_catalogDefinition, definition))
        {
            _catalog = AiMoveCatalog.For(definition);
            _catalogDefinition = definition;
        }
        return _catalog!;
    }

    private readonly record struct ThreatInfo(AttackHeight Height, int TimeFrames, bool Projectile);

    private sealed class DecisionView
    {
        public required AiObservation Current { get; init; }
        public required AiObservation Seen { get; init; }
        public required AiMoveCatalog Catalog { get; init; }
        public required FighterState Self { get; init; }
        public required FighterState SelfSnap { get; init; }
        public required FighterState Opp { get; init; }
        public required FighterDefinition SelfDef { get; init; }
        public required FighterDefinition OppDef { get; init; }
        public required IReadOnlyList<FixedRect> OppHurtboxes { get; init; }
        public required FixedPoint Distance { get; init; }
        public required FixedPoint BodyDistance { get; init; }
        public required int Power { get; init; }
        public required bool MaxActive { get; init; }
        public required IReadOnlyList<ProjectileState> OwnProjectiles { get; init; }
        public required FixedPoint PreferredDistance { get; init; }
        public required int AttackChance { get; init; }
        public required int ThrowChance { get; init; }
        public required int GuardChance { get; init; }
        public required string? LastMove { get; init; }
        public required string? RecentMove { get; init; }
    }

    public AiDecision Decide(AiObservation current, AiPolicyState committed)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(committed);
        if (committed.NextFrame != current.Frame || committed.FighterId != current.Definition.FighterId)
            throw new ArgumentException("AI snapshot does not match observation.");
        if (committed.PlanIndex < 0 || committed.PlanIndex > committed.Plan.Count ||
            committed.Plan.Count > AiCommandPlanner.MaxPlanFrames + 1 || committed.Observations.Count > 121 ||
            committed.ComboDepth is < 0 or > 64 || committed.RetreatStreak is < 0 or > 10000 ||
            committed.Observations.Any(o => o.Frame >= current.Frame || o.Player != current.Player ||
                o.Definition.FighterId != current.Definition.FighterId) ||
            committed.Observations.Zip(committed.Observations.Skip(1), (a, b) => a.Frame >= b.Frame).Any(x => x))
            throw new ArgumentException("Invalid AI snapshot history or command cursor.");

        var next = committed.Observe(current) with { NextFrame = current.Frame + 1 };
        AiDecision Result(InputBits bits) => new(bits, next);
        InputBits Direction(CommandDirection direction) => AiCommandPlanner.ToInput(new(direction, InputBits.None), current.Self.Facing);
        void Clear(string action)
        {
            string? recent = next.TargetMove ?? next.RecentMoveId;
            next = next.WithPlan(Array.Empty<AiCommandStep>()) with
            {
                Action = action, TargetMove = null, RecentMoveId = recent, GuardLow = false, NextCancelFrame = 0
            };
        }
        bool Roll(int chance)
        {
            next = next with { RandomState = AiRandom.Next(next.RandomState) };
            return next.RandomState % 1000 < chance;
        }

        if (current.State.Round.Phase != RoundPhase.InProgress ||
            current.Self.Health == 0 || current.Opponent.Health == 0 || current.State.RoundOutro.IsActive)
        {
            Clear("Terminal");
            return Result(InputBits.None);
        }

        // The public grab window is deliberately separate from ordinary threat perception.
        if (current.Grab is { } grab && grab.Target == current.Player)
        {
            bool attempted = committed.ThreatSinceFrame == grab.StartedFrame &&
                committed.Action is "Tech" or "TechMiss";
            Clear(attempted ? committed.Action : "Grabbed");
            next = next with { ThreatSinceFrame = grab.StartedFrame };
            const InputBits chord = InputBits.LightPunch | InputBits.LightKick;
            if (!attempted && current.Frame - grab.StartedFrame >= _profile.TechReactionFrames &&
                (current.Self.RecognitionState.HeldAttacks & chord) != chord)
            {
                bool tech = Roll(_profile.TechChance);
                next = next with { Action = tech ? "Tech" : "TechMiss" };
                return Result(tech ? chord : InputBits.None);
            }
            return Result(InputBits.None); // Release an old chord before creating a fresh edge.
        }

        if (current.State.ScriptedPause.IsActive || current.State.SuperPause.Frozen(current.Player))
        {
            Clear("Paused");
            return Result(InputBits.None);
        }

        var seen = committed.Observations.LastOrDefault(o =>
            o.Frame <= current.Frame - Math.Max(1, _profile.ObservationDelayFrames));
        var tuning = Tune(seen, current.Definition);
        ThreatInfo? threatInfo = seen is null ? null : DetectThreat(seen, current.Player);
        AttackHeight? height = threatInfo?.Height;
        bool threat = height.HasValue;
        int since = threat ? (committed.ThreatSinceFrame < 0 || committed.Action is "Grabbed" or "Tech" or "TechMiss"
            ? current.Frame : committed.ThreatSinceFrame) : -1;
        next = next with { ThreatSinceFrame = since };

        // Continue an accepted command script (including cancel inputs during an attack).
        if (next.PlanIndex < next.Plan.Count)
        {
            if (!CanContinuePlan(current.Self))
            {
                Clear("Interrupted");
                return Result(InputBits.None);
            }
            var step = next.Plan[next.PlanIndex];
            next = next with { PlanIndex = next.PlanIndex + 1 };
            if (next.PlanIndex == next.Plan.Count)
            {
                bool movementAction = next.Action is "Approach" or "Run" or "Reposition" or "Retreat" or "Evade" or "JumpIn" or "JumpOut";
                int interval = movementAction ? Math.Max(1, _profile.DecisionIntervalFrames) : _profile.ActionCooldownFrames + 1;
                if (next.Action == "Run") interval = Math.Max(interval, 10);
                next = next with { NextDecisionFrame = current.Frame + interval };
            }
            return Result(AiCommandPlanner.ToInput(step, current.Self.Facing));
        }

        var self = current.Self;
        var logic = self.LogicState;

        // While a move is running, only legal cancel/chain inputs may be emitted; the source
        // action keeps running until the formal cancel rule or natural recovery ends it.
        if (self.IsInMove)
        {
            if (TryAuthoredFollowUp(current, out InputBits followBits))
                return Result(followBits);
            if (seen is not null && logic is FighterLogicState.Active or FighterLogicState.Recovery &&
                self.HitstopRemainingFrames == 0 && current.Frame >= committed.NextCancelFrame &&
                TryPlanCancel(current, seen, ref next, out InputBits cancelBits))
                return Result(cancelBits);
            return Result(InputBits.None);
        }

        if (logic is FighterLogicState.Running or FighterLogicState.RunStop)
        {
            // Run only in bounded bursts, then release forward so the character can stop and attack.
            if (logic == FighterLogicState.Running && current.Frame < committed.NextDecisionFrame &&
                next.Action is "Run" or "Approach")
                return Result(Direction(CommandDirection.Forward));
            return Result(InputBits.None);
        }

        if (!self.IsInMove && !current.CanAct)
        {
            if (logic == FighterLogicState.Blockstun)
            {
                bool low = threatInfo is { Height: AttackHeight.Low } || (height is null && committed.GuardLow);
                next = next with { Action = "Block", GuardLow = low };
                return Result(Direction(low ? CommandDirection.DownBack : CommandDirection.Back));
            }
            if (logic is FighterLogicState.Airborne or FighterLogicState.AirBlockstun)
            {
                if (logic == FighterLogicState.Airborne && next.Action == "JumpIn" && threatInfo is null && seen is not null &&
                    next.PlanIndex >= next.Plan.Count)
                {
                    var airView = BuildView(current, seen, tuning, committed.TargetMove, committed.RecentMoveId);
                    if (TryChooseAirAttack(airView, ref next, out InputBits airBits))
                        return Result(airBits);
                    return Result(InputBits.None);
                }
                bool interrupted = next.PlanIndex < next.Plan.Count;
                Clear(interrupted ? "Interrupted" : "Recover");
                if (logic is FighterLogicState.Airborne or FighterLogicState.AirBlockstun &&
                    threat && height != AttackHeight.Low && since >= 0 &&
                    current.Frame - since >= _profile.ReactionDelayFrames)
                {
                    bool guard = next.Action == "AirGuard";
                    if (current.Frame >= next.NextDecisionFrame)
                    {
                        guard = Roll(tuning.GuardChance);
                        next = next with { NextDecisionFrame = current.Frame + _profile.DecisionIntervalFrames };
                    }
                    next = next with { Action = guard ? "AirGuard" : "AirObserve" };
                    return Result(guard ? Direction(CommandDirection.Back) : InputBits.None);
                }
                return Result(InputBits.None);
            }
            if (logic == FighterLogicState.PreJump) return Result(InputBits.None);
            if (self.HitstopRemainingFrames > 0) return Result(InputBits.None);
            // Hitstun / knockdown / wakeup / landing / AirHitstun: no input can start an action.
            Clear("Recover");
            return Result(InputBits.None);
        }

        if (self.HitstopRemainingFrames > 0) return Result(InputBits.None);

        if (seen is null)
        {
            Clear("Observe");
            return Result(InputBits.None);
        }

        if (current.Frame < committed.NextDecisionFrame)
        {
            if (next.Action == "Guard" && threat)
            {
                bool low = height == AttackHeight.Low;
                next = next with { GuardLow = low };
                return Result(Direction(low ? CommandDirection.DownBack : CommandDirection.Back));
            }
            if (next.Action is "Approach" or "Run") return Result(Direction(CommandDirection.Forward));
            if (next.Action is "Reposition" or "Retreat" or "Evade") return Result(Direction(CommandDirection.Back));
            return Result(InputBits.None);
        }

        Clear("Observe");
        next = next with { NextDecisionFrame = current.Frame + _profile.DecisionIntervalFrames };
        if (Roll(_profile.MistakeChance)) return Result(InputBits.None);

        if (threat && height.HasValue && current.Frame - since >= _profile.ReactionDelayFrames &&
            Roll(tuning.GuardChance))
        {
            if (threatInfo is { } threatNow && threatNow.TimeFrames >= 6 && Roll(180 + (_tactic == AiTactic.Defensive ? 180 : 0)) &&
                TryChooseEvasive(current, seen, tuning, ref next, out InputBits evadeBits))
                return Result(evadeBits);
            bool low = height == AttackHeight.Low;
            next = next with { Action = "Guard", GuardLow = low };
            return Result(Direction(low ? CommandDirection.DownBack : CommandDirection.Back));
        }

        var view = BuildView(current, seen, tuning, committed.TargetMove, committed.RecentMoveId);
        bool attackRoll = Roll(tuning.AttackChance);
        bool throwRoll = Roll(tuning.ThrowChance);
        bool forceApproach = seen.Distance > tuning.PreferredDistance + FixedPoint.FromInt(40) &&
            Roll(_tactic == AiTactic.Offensive ? 750 : 450);
        if (forceApproach)
        {
            attackRoll = false;
            throwRoll = false;
        }

        if ((attackRoll || throwRoll) && TryChooseAttack(view, ref next, attackRoll, throwRoll, out var chosen))
        {
            var plan = chosen.Plan;
            var move = chosen.Info.Move;
            next = next.WithPlan(plan) with
            {
                Action = chosen.Action,
                TargetMove = move.MoveId,
                PlanIndex = 1,
                ComboDepth = 0,
                RetreatStreak = 0,
                GuardLow = false,
                RecentMoveId = committed.TargetMove ?? committed.RecentMoveId,
                NextCancelFrame = current.Frame,
                NextDecisionFrame = current.Frame + (plan.Length > 1 ? 0 : _profile.ActionCooldownFrames + 1),
            };
            if (plan.Length == 1)
                next = next with { NextDecisionFrame = current.Frame + _profile.ActionCooldownFrames + 1 };
            return Result(AiCommandPlanner.ToInput(plan[0], self.Facing));
        }

        // Movement / spacing. Retreat is bounded by streak and stage corner symmetry.
        bool retreat = _tactic == AiTactic.Defensive && next.RetreatStreak < 2 &&
            seen.Distance < tuning.PreferredDistance - FixedPoint.FromInt(20) &&
            SelfNotAtBackCorner(self, seen.Opponent, 590);
        if (retreat)
        {
            if (self.LogicState == FighterLogicState.Standing &&
                selfDef(current).Movement.AdvancedMovement is not null &&
                next.RetreatStreak == 0 && SelfNotAtBackCorner(self, seen.Opponent, 560))
            {
                var backDash = new[]
                {
                    new AiCommandStep(CommandDirection.Back, InputBits.None),
                    new AiCommandStep(CommandDirection.Neutral, InputBits.None),
                    new AiCommandStep(CommandDirection.Back, InputBits.None),
                };
                next = next.WithPlan(backDash) with
                {
                    Action = "Evade", TargetMove = null, PlanIndex = 1, RetreatStreak = next.RetreatStreak + 1,
                    NextDecisionFrame = current.Frame + _profile.DecisionIntervalFrames
                };
                return Result(AiCommandPlanner.ToInput(backDash[0], self.Facing));
            }
            next = next with { Action = "Reposition", RetreatStreak = next.RetreatStreak + 1, TargetMove = null };
            return Result(Direction(CommandDirection.Back));
        }

        // Jump-in pressure: only when the character actually owns an airborne attack and the
        // opponent is in the mid-range band. Movement stays entirely on the normal input path.
        if (self.LogicState == FighterLogicState.Standing && !threat && view.Catalog.AirMoves.Count > 0 &&
            seen.Distance > FixedPoint.FromInt(105) && seen.Distance < FixedPoint.FromInt(320) &&
            _tactic != AiTactic.Defensive &&
            seen.Opponent.LogicState is FighterLogicState.Standing or FighterLogicState.Crouching or FighterLogicState.Recovery or FighterLogicState.Blockstun &&
            Roll(_tactic == AiTactic.Offensive ? 170 : 120))
        {
            int pre = Math.Clamp(selfDef(current).Movement.PreJumpFrames, 1, 10);
            var jump = new AiCommandStep[1 + pre];
            jump[0] = new AiCommandStep(CommandDirection.UpForward, InputBits.None);
            for (int i = 1; i < jump.Length; i++)
                jump[i] = new AiCommandStep(CommandDirection.Forward, InputBits.None);
            next = next.WithPlan(jump) with
            {
                Action = "JumpIn", TargetMove = null, PlanIndex = 1, RetreatStreak = 0,
                NextDecisionFrame = current.Frame + _profile.DecisionIntervalFrames
            };
            return Result(AiCommandPlanner.ToInput(jump[0], self.Facing));
        }

        if (seen.Distance > tuning.PreferredDistance + FixedPoint.FromInt(12))
        {
            // Run toward the opponent when the character supports it and there is room.
            if (self.LogicState == FighterLogicState.Standing &&
                selfDef(current).Movement.AdvancedMovement is not null &&
                seen.Distance > tuning.PreferredDistance + FixedPoint.FromInt(55) &&
                !threat && SelfNotAtFrontCorner(self, seen.Opponent, 590))
            {
                // Double-tap forward starts Running; the third frame keeps holding forward.
                var runPlan = new[]
                {
                    new AiCommandStep(CommandDirection.Forward, InputBits.None),
                    new AiCommandStep(CommandDirection.Neutral, InputBits.None),
                    new AiCommandStep(CommandDirection.Forward, InputBits.None),
                };
                next = next.WithPlan(runPlan) with
                {
                    Action = "Run", TargetMove = null, PlanIndex = 1, RetreatStreak = 0,
                    NextDecisionFrame = current.Frame + Math.Max(10, _profile.DecisionIntervalFrames)
                };
                return Result(AiCommandPlanner.ToInput(runPlan[0], self.Facing));
            }
            next = next with { Action = "Approach", RetreatStreak = 0, TargetMove = null };
            return Result(Direction(CommandDirection.Forward));
        }

        next = next with { Action = "Approach", RetreatStreak = 0, TargetMove = null };
        return Result(Direction(CommandDirection.Forward));
    }

    private static bool TryAuthoredFollowUp(AiObservation current, out InputBits input)
    {
        input = InputBits.None;
        var self = current.Self;
        if (current.Grab is not null ||
            current.Definition.FindMoveByIdOrNull(self.MoveId)?.InputFollowUp is not { } route ||
            route.Ai == AiFollowUpCondition.None)
            return false;

        bool frozen = self.HitstopRemainingFrames > 0;
        int nextTick = self.MoveElapsedFrames + (frozen ? 0 : 1);
        if (nextTick > route.Last) return false;
        if (self.InputFollowUpLatched) return true;

        bool hit = self.HitConfirmFrame >= self.MoveStartedFrame;
        bool guard = self.BlockConfirmFrame >= self.MoveStartedFrame;
        var target = current.Opponent;
        bool targetInAirHit = target.IsAirborne && target.LogicState == FighterLogicState.AirHitstun;
        bool trigger = route.Ai switch
        {
            AiFollowUpCondition.Always => true,
            AiFollowUpCondition.GroundedHit => hit && !target.IsAirborne && target.LogicState == FighterLogicState.Hitstun,
            AiFollowUpCondition.AirborneHit => hit && targetInAirHit,
            AiFollowUpCondition.AirborneContact => (hit || guard) && (targetInAirHit ||
                target.IsAirborne && target.LogicState == FighterLogicState.AirBlockstun),
            _ => false,
        };

        if (route.MotionTicks == 1)
        {
            if (nextTick < route.CaptureFirst) return false;
            if (trigger && (self.RecognitionState.HeldAttacks & route.Button) == 0) input = route.Button;
            return true;
        }

        if (nextTick < route.ExecuteFirst - 2) return false;
        // Prime F, release for one tick, and complete the normal 66+button only
        // when the authoritative condition is satisfied. No CPU-only battle transition.
        // Personal hitstop stalls the move clock, but motion history ages on input
        // ticks. Refresh the first tap just before thaw, then release on the last
        // frozen tick. The pending follow-up is still gated by the live hit result.
        bool refresh = self.HitstopRemainingFrames == 2 &&
            nextTick + 1 >= route.ExecuteFirst && nextTick < route.Last;
        bool press = !frozen && nextTick >= route.ExecuteFirst && trigger &&
            (self.RecognitionState.HeldAttacks & route.Button) == 0;
        if (refresh || !frozen && nextTick == route.ExecuteFirst - 2 || press)
            input = AiCommandPlanner.ToInput(new(CommandDirection.Forward, press ? route.Button : InputBits.None), self.Facing);
        return true;
    }

    private static FighterDefinition selfDef(AiObservation current) => current.Definition;

    private DecisionView BuildView(AiObservation current, AiObservation seen, Tuning tuning, string? lastMove, string? recentMove)
    {
        var selfDef = current.Definition;
        var oppDef = current.OpponentDefinition;
        var selfSnap = seen.Self;
        var opp = seen.Opponent;
        var oppHurtboxes = FighterBoxes.GetHurtboxes(opp, oppDef);
        var own = new List<ProjectileState>();
        foreach (var p in current.State.Projectiles)
            if (p.OwnerFighterId == current.Player) own.Add(p);
        return new DecisionView
        {
            Current = current,
            Seen = seen,
            Catalog = Catalog(selfDef),
            Self = current.Self,
            SelfSnap = selfSnap,
            Opp = opp,
            SelfDef = selfDef,
            OppDef = oppDef,
            OppHurtboxes = oppHurtboxes,
            Distance = seen.Distance,
            BodyDistance = BodyDistance(selfSnap, opp, selfDef, oppDef),
            Power = current.Self.Power,
            MaxActive = current.Self.MaxModeRemainingFrames > 0,
            OwnProjectiles = own,
            PreferredDistance = tuning.PreferredDistance,
            AttackChance = tuning.AttackChance,
            ThrowChance = tuning.ThrowChance,
            GuardChance = tuning.GuardChance,
            LastMove = lastMove,
            RecentMove = recentMove,
        };
    }

    private bool TryChooseAttack(DecisionView view, ref AiPolicyState next, bool attackRoll, bool throwRoll,
        out (AiMoveCatalog.MoveInfo Info, AiCommandStep[] Plan, string Action) chosen)
    {
        chosen = default;
        var self = view.Self;
        var opp = view.Opp;
        var catalog = view.Catalog;
        bool oppVulnerable = opp.LogicState is FighterLogicState.Recovery or FighterLogicState.Hitstun or FighterLogicState.Blockstun;
        bool oppRecovery = opp.LogicState == FighterLogicState.Recovery;
        bool oppStunned = opp.LogicState is FighterLogicState.Hitstun or FighterLogicState.Blockstun;
        bool oppAirborne = opp.LogicState is FighterLogicState.PreJump or FighterLogicState.Airborne or FighterLogicState.AirHitstun ||
            opp.PositionY > FixedPoint.Zero;
        int observedLag = Math.Max(1, _profile.ObservationDelayFrames);
        int oppRecoveryFrames = oppRecovery ? Math.Max(0, opp.PhaseRemainingFrames - observedLag) : 0;
        int oppStunFrames = oppStunned ? Math.Max(0, opp.StunRemainingFrames - observedLag) : 0;
        AiMoveContext directContext = opp.LogicState is FighterLogicState.Knockdown or FighterLogicState.Wakeup ? AiMoveContext.Okizeme
            : oppRecovery || oppStunned ? AiMoveContext.Punish
            : oppAirborne ? AiMoveContext.AntiAir
            : view.Distance > view.PreferredDistance + FixedPoint.FromInt(40) ? AiMoveContext.Zoning
            : AiMoveContext.Neutral;

        AiMoveCatalog.MoveInfo? best = null;
        AiCommandStep[]? bestPlan = null;
        int bestScore = int.MinValue;
        bool bestIsThrow = false;
        bool bestIsPunish = false;

        foreach (AiMoveCatalog.MoveInfo info in catalog.All)
        {
            MoveDefinition move = info.Move;
            if (move.IsFollowUp || move.CancelOnly || info.IsGuardCancel) continue;
            if (!info.AllowActive || info.Weight <= 0) continue;
            if (info.Contexts != AiMoveContext.None && (info.Contexts & directContext) == 0) continue;
            if (info.MinDistance is { } minD && view.Distance.ToDouble() < minD) continue;
            if (info.MaxDistance is { } maxD && view.Distance.ToDouble() > maxD) continue;
            AiCommandStep[]? plan = PickPlan(info);
            if (plan is null) continue;
            int cost = EffectiveCost(move, view.Power, view.MaxActive);
            if (cost < 0) continue;
            if (!CanStartNow(view, move, cost)) continue;

            bool isActivation = info.IsMaxActivation;
            bool pureThrow = info.HasThrow && !info.HasStrike && !info.HasProjectile && !isActivation;
            bool pureStrike = !isActivation && (info.HasStrike || info.HasProjectile) && !info.HasThrow;
            if (isActivation)
            {
                if (!ActivationUseful(view, info)) continue;
            }
            else
            {
                bool allowStrike = attackRoll && (info.HasStrike || info.HasProjectile);
                bool allowThrow = throwRoll && info.HasThrow && ThrowCanHit(view, info);
                if (pureThrow && !allowThrow) continue;
                if (pureStrike && !allowStrike) continue;
                if (!pureThrow && !pureStrike && !allowStrike && !allowThrow) continue;
            }
            if (move.Throws.Count > 0 && !info.HasStrike && !info.HasProjectile && !ThrowCanHit(view, info))
                continue;
            if (move.Throws.Count > 0 && info.HasStrike && !ThrowCanHit(view, info) && !attackRoll)
                continue;

            int strikeHitTime = int.MaxValue;
            int projectileHitTime = int.MaxValue;
            bool canHitStrike = info.HasStrike && StrikeCanHit(view, info, out strikeHitTime);
            bool canHitProjectile = info.HasProjectile && ProjectileCanHit(view, info, out projectileHitTime);
            int hitTime = int.MaxValue;
            if (canHitStrike) hitTime = Math.Min(hitTime, strikeHitTime);
            if (canHitProjectile) hitTime = Math.Min(hitTime, projectileHitTime);
            bool canHitThrow = info.HasThrow && ThrowCanHit(view, info);
            if (!isActivation && info.HasStrike && !canHitStrike && !canHitProjectile && !canHitThrow) continue;
            if (!isActivation && !info.HasStrike && info.HasProjectile && !canHitProjectile) continue;
            if (!isActivation && !info.HasStrike && !info.HasProjectile && !canHitThrow && info.HasThrow) continue;

            bool isThrowCandidate = info.HasThrow && (pureThrow || allowThrowForCandidate(throwRoll, canHitThrow, canHitStrike, canHitProjectile));
            int score = EvaluateScore(view, info, cost, canHitStrike, canHitProjectile, canHitThrow,
                hitTime, isThrowCandidate, oppVulnerable, oppRecovery, oppStunned, oppAirborne,
                oppRecoveryFrames, oppStunFrames);
            if (score < 0) continue;
            if (info.IsMaxActivation && score <= 0) continue;

            next = next with { RandomState = AiRandom.Next(next.RandomState) };
            score += (int)(next.RandomState % 17);
            if (score > bestScore)
            {
                bestScore = score;
                best = info;
                bestPlan = plan;
                bestIsThrow = isThrowCandidate && !canHitStrike && !canHitProjectile;
                bestIsPunish = !info.IsMaxActivation && oppRecovery &&
                    hitTime != int.MaxValue && hitTime <= oppRecoveryFrames + 2;
            }
        }

        if (best is null || bestPlan is null) return false;
        string action = best.IsMaxActivation ? "Max"
            : bestIsThrow ? "Throw"
            : bestIsPunish ? "Punish"
            : "Attack";
        chosen = (best, bestPlan, action);
        return true;
    }

    private static bool allowThrowForCandidate(bool throwRoll, bool canThrowHit, bool canStrikeHit, bool canProjHit)
    {
        if (!throwRoll || !canThrowHit) return false;
        return true;
    }

    private static AiCommandStep[]? PickPlan(AiMoveCatalog.MoveInfo info)
    {
        if (info.PlanStanding.Length > 0) return info.PlanStanding;
        if (info.PlanCrouching.Length > 0) return info.PlanCrouching;
        return null;
    }

    private static int EffectiveCost(MoveDefinition move, int power, bool maxActive)
    {
        if (move.MaxMode is { } maxMode)
            return maxActive || power < maxMode.PowerCost ? -1 : maxMode.PowerCost;
        if (move.RequiresMaxMode && !maxActive) return -1;
        if (move.RequiresNoMaxMode && maxActive) return -1;
        int cost = maxActive && move.PowerCostInMaxMode is { } inMax ? inMax : move.PowerCost;
        return cost > power ? -1 : cost;
    }

    private static bool CanStartNow(DecisionView view, MoveDefinition move, int cost)
    {
        if (move.RequiresNoActiveProjectiles && view.OwnProjectiles.Count > 0) return false;
        if (move.Projectiles.Count > 0)
        {
            foreach (ProjectileDefinition p in move.Projectiles)
            {
                int alive = 0;
                foreach (ProjectileState entity in view.OwnProjectiles)
                    if (entity.OwnerFighterId == view.Current.Player &&
                        string.Equals(entity.TypeId, p.ProjectileTypeId, StringComparison.Ordinal))
                        alive++;
                if (p.MaxAlive > 0 && alive >= p.MaxAlive) return false;
            }
        }
        if (!move.CanStartAtDistance(view.Distance, view.BodyDistance)) return false;
        if (move.AllowedFrom == MoveAllowedStates.Airborne) return false;
        return cost >= 0;
    }

    private bool ActivationUseful(DecisionView view, AiMoveCatalog.MoveInfo info)
    {
        MoveDefinition move = info.Move;
        if (move.MaxMode is not { } maxMode) return false;
        if (view.MaxActive || view.Power < maxMode.PowerCost) return false;
        int extra = Math.Max(0, view.Catalog.CheapestMaxModeSuperCost);
        if (extra > 0 && view.Power < maxMode.PowerCost + extra) return false;
        if (!view.Catalog.HasMaxModeMoves) return false;
        // Prefer activation during neutral/pressure rather than while being hit (caller ensures CanAct).
        bool goodMoment = view.Opp.LogicState is FighterLogicState.Standing or FighterLogicState.Crouching or
            FighterLogicState.Hitstun or FighterLogicState.Recovery or FighterLogicState.Blockstun or
            FighterLogicState.Startup or FighterLogicState.Active;
        if (!goodMoment) return false;
        if (move.AllowedFrom == MoveAllowedStates.Crouching) return false;
        return true;
    }

    private int EvaluateScore(DecisionView view, AiMoveCatalog.MoveInfo info, int cost,
        bool canHitStrike, bool canHitProjectile, bool canHitThrow, int hitTime,
        bool isThrowCandidate, bool oppVulnerable, bool oppRecovery, bool oppStunned, bool oppAirborne,
        int oppRecoveryFrames, int oppStunFrames)
    {
        MoveDefinition move = info.Move;
        int discipline = _profile.ResourceDiscipline;
        int accuracy = 1000 - _profile.MistakeChance;
        int score;

        if (info.IsMaxActivation)
        {
            if (move.MaxMode is not { } maxMode) return -1;
            // Activation is a setup move: only worth it when the stored super is actually usable afterward.
            score = 220 + Math.Min(120, maxMode.DurationFrames / 10);
            if (_tactic == AiTactic.Offensive) score += 80;
            if (_tactic == AiTactic.Defensive) score -= 30;
            if (view.Power >= 3000) score += 150;
            if (view.Distance < FixedPoint.FromInt(170)) score += 40;
            return score;
        }

        int damage = info.EstimatedDamage;
        int time = Math.Min(240, hitTime == int.MaxValue ? info.FirstHitTick : hitTime);
        int riskFrames = Math.Max(0, info.TotalFrames - time);

        if (isThrowCandidate)
        {
            score = 260 + damage * 2 - Math.Min(120, time) * 2;
            if (oppRecovery) score += 180;
            if (oppStunned) score += 160;
            if (oppAirborne) return -1;
            if (move.Throws.Any(t => t.Techable)) score -= 70 + discipline / 10;
            if (_tactic == AiTactic.Offensive) score += 60;
            if (_tactic == AiTactic.Defensive) score -= 40;
            if (damage >= view.Seen.Opponent.Health) score += 450;
            return score;
        }

        score = 80 + (damage * 3) / 2 + Math.Min(80, info.MaxHitstun + info.MaxKnockdown / 2);
        score -= Math.Min(200, time) * 2;
        int riskWeight = 1 + (discipline * 2) / 1000;
        score -= (riskFrames * riskWeight) / 3;
        if (info.Launches) score += 35;
        if (info.MaxKnockdown > 0) score += 25;
        if (canHitStrike && !canHitProjectile) score += 30;
        if (canHitProjectile && !canHitStrike) score += 20;
        if (info.HasInvulnerability) score += 25;

        bool isSuper = info.IsSuper || cost > 0;
        bool kill = damage > 0 && damage >= view.Seen.Opponent.Health;
        int hitQuality;
        if (oppRecovery && hitTime <= oppRecoveryFrames + 2 + (_tactic == AiTactic.Offensive ? 2 : 0))
            hitQuality = 900;
        else if (oppStunned && hitTime <= oppStunFrames + 2)
            hitQuality = view.Opp.LogicState == FighterLogicState.Hitstun ? 880 : 420;
        else if (oppVulnerable)
            hitQuality = 300;
        else
            hitQuality = 260 + (_tactic == AiTactic.Offensive ? 60 : 0);

        if (isSuper)
        {
            // Supers only start when the expected hit is worth the meter. Lower difficulties are
            // looser; higher difficulties require punishes/hit-confirmed opportunities or a kill.
            int required = 120 + (discipline * 560) / 1000; // Easy 204 .. Expert 596
            if (!kill && hitQuality < required) return -1;
            score += hitQuality / 4;
            score -= (cost / 1000) * (35 + discipline / 8);
            if (kill) score += 500;
            if (hitQuality >= 850) score += 90;
        }
        else if (cost > 0)
        {
            score -= (cost / 1000) * (30 + discipline / 10);
        }

        if (oppAirborne && (canHitStrike || canHitProjectile))
            score += 180;
        if (oppAirborne && info.HasProjectile && !canHitStrike)
            score -= 60;

        if (canHitProjectile && !canHitStrike)
        {
            FixedPoint pref = view.PreferredDistance;
            if (view.Distance > pref + FixedPoint.FromInt(40)) score += 140;
            else if (view.Distance < pref - FixedPoint.FromInt(25)) score -= 70;
            if (_tactic == AiTactic.Defensive) score += 45;
            if (_tactic == AiTactic.Offensive) score -= 15;
        }
        else if (canHitStrike)
        {
            // Slightly prefer attacks whose reach matches the current spacing.
            FixedPoint reach = info.MaxStrikeReach;
            if (view.Distance > reach - FixedPoint.FromInt(25)) score += 20;
            if (_tactic == AiTactic.Offensive) score += 25;
            if (_tactic == AiTactic.Defensive && riskFrames > 30) score -= 25;
        }

        if (view.Opp.LogicState == FighterLogicState.Recovery && move.Cancels.Count == 0)
            score -= 0;
        if (info.Move.Cancels.Count > 0)
        {
            int chainTargets = 0;
            foreach (CancelDefinition cancel in info.Move.Cancels)
            {
                if (view.Catalog.Find(cancel.TargetMoveId) is not { } follow) continue;
                if (follow.HasStrike || follow.HasProjectile || follow.HasThrow) chainTargets++;
            }
            score += 60 + Math.Min(60, chainTargets * 4);
        }
        int repetition = (view.LastMove == move.MoveId ? 1 : 0) + (view.RecentMove == move.MoveId ? 1 : 0);
        if (repetition > 0) score -= repetition * (170 + discipline / 8);

        // Accuracy/tactic: avoid throwing out low-percentage expensive options repeatedly.
        if (accuracy < 600 && isSuper) score -= (600 - accuracy) / 4;
        if (info.HintRisk > 0) score -= info.HintRisk * riskWeight / 40;
        if (info.ComboPriority > 0 && (oppVulnerable || oppRecovery)) score += info.ComboPriority;
        if (info.Weight != 1.0) score = (int)Math.Round(score * info.Weight);
        return score;
    }

    private static bool ThrowCanHit(DecisionView view, AiMoveCatalog.MoveInfo info)
    {
        if (!info.HasThrow) return false;
        foreach (ThrowDefinition thr in info.Move.Throws)
        {
            if (!thr.AllowsTarget(view.Opp.LogicState)) continue;
            if (view.Distance <= thr.Range) return true;
        }
        return false;
    }

    private static FixedPoint TravelBeforeHit(MoveDefinition move, int tick)
    {
        FixedPoint travel = FixedPoint.Zero;
        foreach (MovePositionStep step in move.PositionSteps)
            if (step.Frame <= tick && step.X > FixedPoint.Zero)
                travel += step.X;
        if (move.AirMotion is { } air && tick >= air.TakeoffFrame)
        {
            int frames = Math.Min(Math.Max(0, air.LandingFrame - air.TakeoffFrame), tick - air.TakeoffFrame + 1);
            if (frames > 0 && air.ForwardVelocity > FixedPoint.Zero)
                travel += air.ForwardVelocity * frames;
        }
        return travel;
    }

    private static bool StrikeCanHit(DecisionView view, AiMoveCatalog.MoveInfo info, out int bestTime)
    {
        bestTime = int.MaxValue;
        MoveDefinition move = info.Move;
        if (move.Attacks.Count == 0) return false;
        int facing = view.SelfSnap.Facing == Facing.Right ? 1 : -1;
        FixedPoint selfX = view.SelfSnap.PositionX;
        FixedPoint selfY = view.SelfSnap.PositionY;
        foreach (AttackDefinition attack in move.Attacks)
        {
            int tick = move.StartupFrames + attack.FirstActiveFrame;
            FixedPoint travel = TravelBeforeHit(move, tick);
            FixedPoint centerX = selfX + (attack.OffsetForward + travel) * facing;
            FixedPoint centerY = selfY + attack.OffsetUp;
            FixedRect box;
            try
            {
                box = new FixedRect(centerX - attack.HalfWidth, centerX + attack.HalfWidth,
                    centerY - attack.HalfHeight, centerY + attack.HalfHeight);
            }
            catch (ArgumentException)
            {
                continue;
            }
            bool hits = false;
            foreach (FixedRect hurt in view.OppHurtboxes)
            {
                if (box.Overlaps(hurt)) { hits = true; break; }
            }
            if (hits && tick < bestTime) bestTime = tick;
        }
        return bestTime != int.MaxValue;
    }

    private static bool ProjectileCanHit(DecisionView view, AiMoveCatalog.MoveInfo info, out int bestTime)
    {
        bestTime = int.MaxValue;
        MoveDefinition move = info.Move;
        if (move.Projectiles.Count == 0) return false;
        foreach (ProjectileDefinition p in move.Projectiles)
        {
            int spawn = move.StartupFrames + p.SpawnAtActiveFrame;
            double time = double.MaxValue;
            if (p.Timeline is { } timeline && timeline.HitSpans.Count > 0)
            {
                double maxLocalRight = 0;
                int firstSpan = int.MaxValue;
                foreach (ProjectileHitSpan span in timeline.HitSpans)
                {
                    if (span.LocalHitbox.MaxX.ToDouble() > maxLocalRight)
                        maxLocalRight = span.LocalHitbox.MaxX.ToDouble();
                    if (span.FirstFrame < firstSpan) firstSpan = span.FirstFrame;
                }
                double reachLimit = maxLocalRight + 30 + 12;
                if (view.Distance.ToDouble() <= reachLimit)
                    time = spawn + (firstSpan == int.MaxValue ? 0 : firstSpan);
            }
            else if (p.SpeedX > FixedPoint.Zero)
            {
                double maxTravel = p.SpeedX.ToDouble() * Math.Max(1, p.LifetimeFrames) + 30 + 45;
                if (view.Distance.ToDouble() <= maxTravel)
                {
                    double remaining = Math.Max(0, view.Distance.ToDouble() - 35);
                    time = spawn + Math.Ceiling(remaining / Math.Max(0.01, p.SpeedX.ToDouble()));
                }
            }
            else
            {
                // Stationary projectile without a timeline is only useful directly on top of the target.
                if (view.Distance.ToDouble() <= 90) time = spawn + 1;
            }
            if (time < bestTime) bestTime = (int)Math.Min(int.MaxValue, Math.Ceiling(time));
        }
        return bestTime != int.MaxValue;
    }

    private bool TryChooseAirAttack(DecisionView view, ref AiPolicyState next, out InputBits bits)
    {
        bits = InputBits.None;
        var self = view.Self;
        if (self.PositionY > FixedPoint.FromInt(170)) return false;
        AiMoveCatalog.MoveInfo? best = null;
        int bestTime = int.MaxValue;
        foreach (var info in view.Catalog.AirMoves)
        {
            AiCommandStep[] plan = info.PlanAir;
            if (plan.Length == 0) continue;
            if (!info.HasStrike) continue;
            double reach = info.MaxStrikeReach.ToDouble() + 55;
            if (view.Distance.ToDouble() > reach) continue;
            if (info.FirstHitTick < bestTime)
            {
                bestTime = info.FirstHitTick; best = info;
            }
        }
        if (best is null) return false;
        var airPlan = best.PlanAir;
        next = next.WithPlan(airPlan) with
        {
            Action = "AirAttack", TargetMove = best.Move.MoveId, PlanIndex = 1, GuardLow = false,
            RecentMoveId = next.TargetMove ?? next.RecentMoveId,
            NextDecisionFrame = view.Current.Frame + _profile.ActionCooldownFrames + 1
        };
        if (airPlan.Length == 1)
            next = next with { NextDecisionFrame = view.Current.Frame + _profile.ActionCooldownFrames + 1 };
        bits = AiCommandPlanner.ToInput(airPlan[0], self.Facing);
        return true;
    }

    private bool TryChooseEvasive(AiObservation current, AiObservation seen, Tuning tuning,
        ref AiPolicyState next, out InputBits bits)
    {
        bits = InputBits.None;
        var catalog = Catalog(current.Definition);
        if (catalog.EvasiveMoves.Count == 0) return false;
        var view = BuildView(current, seen, tuning, next.TargetMove, next.RecentMoveId);
        AiMoveCatalog.MoveInfo? chosen = null;
        AiCommandStep[]? chosenPlan = null;
        foreach (var info in catalog.EvasiveMoves)
        {
            if (info.IsGuardCancel || info.Move.IsFollowUp || info.Move.CancelOnly) continue;
            var plan = PickPlan(info);
            if (plan is null) continue;
            if (!CanStartNow(view, info.Move, 0)) continue;
            if (view.Self.LogicState == FighterLogicState.Crouching && info.PlanStanding.Length == 0) continue;
            // Prefer retreating evasions unless the back corner would trap us.
            bool isBack = info.Command.DirectionSequence.Any(d =>
                d is CommandDirection.Back or CommandDirection.DownBack);
            bool backCorner = !SelfNotAtBackCorner(view.Self, seen.Opponent, 540);
            if (chosen is not null)
            {
                bool chosenBack = chosen.Command.DirectionSequence.Any(d =>
                    d is CommandDirection.Back or CommandDirection.DownBack);
                if (chosenBack == !backCorner) continue;
                if (isBack == !backCorner) { chosen = info; chosenPlan = plan; continue; }
                continue;
            }
            if (isBack && backCorner) continue;
            chosen = info; chosenPlan = plan;
        }
        if (chosen is null || chosenPlan is null) return false;
        next = next.WithPlan(chosenPlan) with
        {
            Action = "Evade", TargetMove = chosen.Move.MoveId, PlanIndex = 1, GuardLow = false,
            RecentMoveId = next.TargetMove ?? next.RecentMoveId,
            NextDecisionFrame = current.Frame + _profile.ActionCooldownFrames + 1
        };
        bits = AiCommandPlanner.ToInput(chosenPlan[0], current.Self.Facing);
        return true;
    }

    private bool TryPlanCancel(AiObservation current, AiObservation seen, ref AiPolicyState next, out InputBits bits)
    {
        bits = InputBits.None;
        var self = current.Self;
        var catalog = Catalog(current.Definition);
        if (self.MoveId is null) return false;
        var sourceInfo = catalog.Find(self.MoveId);
        if (sourceInfo is null || sourceInfo.Move.Cancels.Count == 0)
        {
            next = next with { NextCancelFrame = current.Frame + Math.Max(1, _profile.DecisionIntervalFrames) };
            return false;
        }
        var sourceMove = sourceInfo.Move;
        var selfDef = current.Definition;
        var oppDef = current.OpponentDefinition;
        var opp = seen.Opponent;
        if (next.ComboDepth >= 6)
        {
            next = next with { NextCancelFrame = current.Frame + Math.Max(1, _profile.DecisionIntervalFrames) };
            return false;
        }

        bool hitConfirmed = self.HitConfirmFrame >= self.MoveStartedFrame && self.HitConfirmFrame >= 0;
        bool blockConfirmed = self.BlockConfirmFrame >= self.MoveStartedFrame && self.BlockConfirmFrame >= 0;

        AiMoveCatalog.MoveInfo? bestTarget = null;
        AiCommandStep[]? bestPlan = null;
        int bestScore = int.MinValue;
        int bestExecFrame = 0;

        foreach (CancelDefinition cancel in sourceMove.Cancels)
        {
            if (cancel.TargetMoveId == sourceMove.MoveId && !hitConfirmed && !blockConfirmed &&
                !cancel.AllowWhiff && !cancel.RequiresWhiff) continue;
            if (catalog.Find(cancel.TargetMoveId) is not { } target) continue;
            if (target.IsMaxActivation || target.IsGuardCancel || target.Move.IsFollowUp) continue;
            AiCommandStep[]? plan = PickPlan(target);
            if (plan is null) continue;
            int k = plan.Length - 1;
            var (predState, predElapsed) = PredictPhase(self, sourceMove, k);
            if (!cancel.AllowsPhase(predState)) continue;
            if (predElapsed < cancel.WindowFirstFrame || predElapsed > cancel.WindowLastFrame) continue;
            int execFrame = current.Frame + k;
            if (!cancel.ConfirmSatisfied(execFrame, self.HitConfirmFrame, self.BlockConfirmFrame,
                self.MoveStartedFrame, predElapsed, self.LastContactMoveTick, self.ReversedStrike))
                continue;
            if (!hitConfirmed && !blockConfirmed && !cancel.AllowWhiff && !cancel.RequiresWhiff) continue;
            bool maxActiveAtExec = self.MaxModeRemainingFrames > k;
            int cost = EffectiveCost(target.Move, self.Power, maxActiveAtExec);
            if (cost < 0) continue;
            var targetPlan = plan;
            var bodyDist = BodyDistance(seen.Self, opp, selfDef, oppDef);
            if (!target.Move.CanStartAtDistance(seen.Distance, bodyDist)) continue;
            if (target.Move.RequiresNoActiveProjectiles && OwnProjectileCount(current) > 0) continue;
            if (target.HasProjectile)
            {
                bool blocked = false;
                foreach (ProjectileDefinition p in target.Move.Projectiles)
                {
                    int alive = 0;
                    foreach (ProjectileState ent in current.State.Projectiles)
                        if (ent.OwnerFighterId == current.Player &&
                            string.Equals(ent.TypeId, p.ProjectileTypeId, StringComparison.Ordinal)) alive++;
                    if (p.MaxAlive > 0 && alive >= p.MaxAlive) { blocked = true; break; }
                }
                if (blocked) continue;
            }
            if (target.HasThrow && !target.HasStrike && !target.HasProjectile)
            {
                bool canThrow = false;
                foreach (ThrowDefinition thr in target.Move.Throws)
                    if (thr.AllowsTarget(opp.LogicState) && seen.Distance <= thr.Range) canThrow = true;
                if (!canThrow) continue;
            }
            if (target.IsSuper && !hitConfirmed) continue;
            if (blockConfirmed && !hitConfirmed && target.IsSuper) continue;
            if (target.Weight <= 0) continue;
            if (target.Contexts != AiMoveContext.None && (target.Contexts & AiMoveContext.Combo) == 0 &&
                (target.Contexts & AiMoveContext.Punish) == 0) continue;

            int damage = target.EstimatedDamage;
            int score = 100 + damage * 2 + Math.Min(80, target.MaxHitstun / 2);
            if (hitConfirmed) score += 140;
            else if (blockConfirmed) score -= 35;
            else score -= 10; // whiff target-combo branch: legal only when AllowWhiff
            if (score <= 0) continue;
            if (target.IsSuper)
            {
                int discipline = _profile.ResourceDiscipline;
                score -= (cost / 1000) * (35 + discipline / 8);
                bool kill = damage > 0 && damage >= opp.Health;
                if (kill) score += 450;
                if (!kill && self.Power < cost + 1000 && discipline > 600) score -= 120;
            }
            // Prefer shorter links when everything else is similar, keeps chains stable.
            score -= Math.Min(20, k * 2);
            if (target.HintRisk > 0) score -= target.HintRisk * (1 + _profile.ResourceDiscipline / 500) / 5;
            if (target.ComboPriority > 0) score += target.ComboPriority * 2;
            if (target.Weight != 1.0) score = (int)Math.Round(score * target.Weight);
            if (score > bestScore)
            {
                bestScore = score; bestTarget = target; bestPlan = targetPlan; bestExecFrame = execFrame;
            }
        }

        if (bestTarget is null || bestPlan is null)
        {
            next = next with { NextCancelFrame = current.Frame + Math.Max(1, _profile.DecisionIntervalFrames) };
            return false;
        }
        next = next with { RandomState = AiRandom.Next(next.RandomState) };
        if (next.RandomState % 1000 >= (uint)_profile.ComboSkill)
        {
            next = next with { NextCancelFrame = current.Frame + Math.Max(1, _profile.DecisionIntervalFrames) };
            return false;
        }
        next = next.WithPlan(bestPlan) with
        {
            Action = "Combo",
            TargetMove = bestTarget.Move.MoveId,
            PlanIndex = 1,
            ComboDepth = next.ComboDepth + 1,
            GuardLow = false,
            RecentMoveId = next.TargetMove ?? next.RecentMoveId,
            NextCancelFrame = bestExecFrame + 1,
        };
        if (bestPlan.Length == 1)
            next = next with { NextDecisionFrame = current.Frame + _profile.ActionCooldownFrames + 1 };
        bits = AiCommandPlanner.ToInput(bestPlan[0], self.Facing);
        return true;
    }

    private static int OwnProjectileCount(AiObservation current)
    {
        int count = 0;
        foreach (var p in current.State.Projectiles)
            if (p.OwnerFighterId == current.Player) count++;
        return count;
    }

    private static (FighterLogicState State, int Elapsed) PredictPhase(FighterState self, MoveDefinition move, int k)
    {
        FighterLogicState state = self.LogicState;
        int rem = self.PhaseRemainingFrames;
        for (int i = 0; i < k; i++)
        {
            if (state is not (FighterLogicState.Startup or FighterLogicState.Active or FighterLogicState.Recovery))
                break;
            rem -= 1;
            if (rem > 0) continue;
            if (state == FighterLogicState.Startup)
            {
                state = FighterLogicState.Active; rem = move.ActiveFrames;
            }
            else if (state == FighterLogicState.Active)
            {
                state = FighterLogicState.Recovery; rem = move.RecoveryFrames;
            }
            else
            {
                state = FighterLogicState.Standing; rem = 0;
            }
        }
        return (state, self.MoveElapsedFrames + 1 + k);
    }

    private static bool CanContinuePlan(FighterState self) =>
        self.LogicState is FighterLogicState.Standing or FighterLogicState.Crouching or
            FighterLogicState.Startup or FighterLogicState.Active or FighterLogicState.Recovery or
            FighterLogicState.Running or FighterLogicState.RunStop or FighterLogicState.PreJump or
            FighterLogicState.Airborne or FighterLogicState.AirAttack;

    private static FixedPoint BodyDistance(FighterState fighter, FighterState opponent,
        FighterDefinition definition, FighterDefinition opponentDefinition)
    {
        if (definition.GroundBodyWidths is not { } own) return FixedPoint.Zero;
        int facing = fighter.Facing == Facing.Right ? 1 : -1;
        int oppFacing = opponent.Facing == Facing.Right ? 1 : -1;
        Int128 distance = ((Int128)opponent.PositionX.RawValue - fighter.PositionX.RawValue) * facing;
        GroundBodyWidths? other = opponent.IsAirborne
            ? opponentDefinition.AirBodyWidths ?? opponentDefinition.GroundBodyWidths
            : opponentDefinition.GroundBodyWidths;
        bool opponentFront = (distance >= 0) == (facing != oppFacing);
        FixedPoint width = (opponentFront ? other?.Front : other?.Back) ?? FighterBoxes.PushboxHalfWidth;
        Int128 opponentEdge = (Int128)width.RawValue * facing * oppFacing * (opponentFront ? 1 : -1);
        Int128 bodyDistance = distance - own.Front.RawValue + opponentEdge;
        return FixedPoint.FromRaw((long)Int128.Clamp(bodyDistance, long.MinValue, long.MaxValue));
    }

    private static bool SelfNotAtBackCorner(FighterState self, FighterState opp, int limit)
    {
        // Back wall direction is opposite to facing on the default symmetric stage. Keep the
        // check conservative so unknown wider stages do not block all retreats.
        int backSign = self.Facing == Facing.Right ? -1 : 1;
        double x = self.PositionX.ToDouble() * backSign;
        return x < limit;
    }

    private static bool SelfNotAtFrontCorner(FighterState self, FighterState opp, int limit)
    {
        int frontSign = self.Facing == Facing.Right ? 1 : -1;
        double x = self.PositionX.ToDouble() * frontSign;
        return x < limit;
    }

    private ThreatInfo? DetectThreat(AiObservation seen, int player)
    {
        var opp = seen.Opponent;
        var oppDef = seen.OpponentDefinition;
        var self = seen.Self;
        var selfDef = seen.Definition;
        int selfHurtHalf = 30;
        int facingOpp = opp.Facing == Facing.Right ? 1 : -1;

        if (opp.LogicState is FighterLogicState.Startup or FighterLogicState.Active &&
            opp.MoveId is { } moveId && oppDef.FindMoveById(moveId) is { } move)
        {
            ThreatInfo? best = null;
            IReadOnlyList<FixedRect>? selfHurt = null;
            foreach (AttackDefinition attack in move.Attacks)
            {
                int tick = Math.Max(0, move.StartupFrames + attack.FirstActiveFrame);
                FixedPoint travel = TravelBeforeHit(move, tick);
                FixedPoint cx = opp.PositionX + (attack.OffsetForward + travel) * facingOpp;
                FixedPoint cy = opp.PositionY + attack.OffsetUp;
                FixedRect box;
                try
                {
                    box = new FixedRect(cx - attack.HalfWidth, cx + attack.HalfWidth,
                        cy - attack.HalfHeight, cy + attack.HalfHeight);
                }
                catch (ArgumentException) { continue; }
                selfHurt ??= FighterBoxes.GetHurtboxes(self, selfDef);
                if (selfHurt.Any(h => box.Overlaps(h)))
                {
                    int t = Math.Max(0, (attack.FirstActiveFrame - Math.Max(0, opp.MoveElapsedFrames - move.StartupFrames)));
                    var candidate = new ThreatInfo(attack.Height, t, false);
                    if (best is null || candidate.TimeFrames < best.Value.TimeFrames) best = candidate;
                }
            }
            if (move.Projectiles.Count > 0 && best is null)
            {
                foreach (ProjectileDefinition p in move.Projectiles)
                {
                    int t = Math.Max(0, move.StartupFrames + p.SpawnAtActiveFrame - opp.MoveElapsedFrames);
                    var candidate = new ThreatInfo(p.Hit.Height, t, true);
                    if (best is null || candidate.TimeFrames < best.Value.TimeFrames) best = candidate;
                }
            }
            if (best is not null) return best;
        }

        foreach (ProjectileState projectile in seen.Projectiles)
        {
            if (projectile.OwnerFighterId == player) continue;
            if (projectile.OwnerFighterId != seen.Opponent.Id) continue;
            ProjectileDefinition? definition = null;
            if (seen.Roster.Fighter(projectile.DefinitionOwner).FindMoveById(projectile.SourceMoveId) is { } source)
            {
                foreach (ProjectileDefinition p in source.Projectiles)
                    if (string.Equals(p.ProjectileTypeId, projectile.TypeId, StringComparison.Ordinal))
                    { definition = p; break; }
            }
            if (definition is null) continue;

            double selfX = self.PositionX.ToDouble();
            double px = projectile.PositionX.ToDouble();
            double vx = projectile.VelocityX.ToDouble();
            double delta = selfX - px;
            bool approaching;
            double eta;
            if (Math.Abs(vx) > 0.0001)
            {
                approaching = delta * vx > 0;
                eta = Math.Abs(delta) / Math.Abs(vx);
            }
            else if (definition.Timeline is { } tl && tl.HitSpans.Count > 0)
            {
                double maxRight = 0;
                foreach (ProjectileHitSpan span in tl.HitSpans)
                    if (span.LocalHitbox.MaxX.ToDouble() > maxRight) maxRight = span.LocalHitbox.MaxX.ToDouble();
                int facing = projectile.SpawnFacing is { } sf ? (sf == Facing.Right ? 1 : -1)
                    : (projectile.OwnerFighterId == seen.Opponent.Id ? facingOpp : 1);
                double worldRight = facing > 0 ? px + maxRight : px - maxRight;
                double worldLeft = facing > 0 ? px : px - maxRight;
                double minX = Math.Min(px, facing > 0 ? px : px - maxRight);
                double maxX = Math.Max(px, facing > 0 ? px + maxRight : px);
                approaching = selfX >= minX - selfHurtHalf && selfX <= maxX + selfHurtHalf;
                eta = 2;
            }
            else
            {
                continue;
            }
            if (!approaching) continue;
            if (eta > 70) continue; // ignore projectiles that cannot arrive within the look-ahead horizon
            AttackHeight h = definition.Hit.Height;
            if (definition.Timeline is { } timeline && timeline.HitSpans.Count > 0)
                h = timeline.HitSpans[0].Hit.Height;
            return new ThreatInfo(h, (int)Math.Ceiling(eta), true);
        }
        return null;
    }

    private readonly record struct Tuning(int AttackChance, int GuardChance, int ThrowChance, FixedPoint PreferredDistance);

    // All tactic modifiers live here. They change decision preferences, never fighter attributes.
    private Tuning Tune(AiObservation? seen, FighterDefinition definition)
    {
        bool pressure = _tactic == AiTactic.Balanced && seen is not null &&
            ((long)seen.Self.Health * seen.Opponent.MaxHealth < (long)seen.Opponent.Health * seen.Self.MaxHealth ||
             seen.Timer is <= 600);
        var adjustments = _tactic switch
        {
            AiTactic.Offensive => (attack: 140, guard: -70, grab: 80, distance: -15),
            AiTactic.Defensive => (attack: -100, guard: 100, grab: -50, distance: 20),
            _ => (attack: pressure ? 80 : 0, guard: 0, grab: 0, distance: pressure ? -20 : 0)
        };
        FixedPoint basePreferred = definition.AiHints?.PreferredDistance ?? _profile.PreferredDistance;
        var preferred = basePreferred + FixedPoint.FromInt(adjustments.distance);
        return new(Math.Clamp(_profile.AttackChance + adjustments.attack, 0, 1000),
            Math.Clamp(_profile.GuardChance + adjustments.guard, 0, 1000),
            Math.Clamp(_profile.ThrowChance + adjustments.grab, 0, 1000),
            preferred < FixedPoint.Zero ? FixedPoint.Zero : preferred);
    }
}
