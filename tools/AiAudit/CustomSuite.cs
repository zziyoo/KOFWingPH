using System.Diagnostics;
using System.Text.Json;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace AiAudit;

internal static partial class Program
{
    private static CommandDefinition Cmd(string id, CommandDirection[] dirs, InputBits buttons, int priority = 5) =>
        new(id, dirs, buttons, maxSequenceFrames: 20, buttonToleranceFrames: 3, priority: priority,
            bufferLifetimeFrames: 4);

    private static FighterDefinition SynthRush()
    {
        var commands = new[]
        {
            Cmd("Light", Array.Empty<CommandDirection>(), InputBits.LightPunch, 5),
            Cmd("Heavy", Array.Empty<CommandDirection>(), InputBits.HeavyPunch, 5),
            Cmd("Kick", new[] { CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward }, InputBits.LightKick, 10),
            Cmd("WaveCmd", new[] { CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward }, InputBits.HeavyKick, 9),
            Cmd("SuperCmd", new[] { CommandDirection.Down, CommandDirection.DownBack, CommandDirection.Back }, InputBits.HeavyPunch, 10),
            Cmd("ThrowCmd", Array.Empty<CommandDirection>(), InputBits.LightPunch | InputBits.HeavyPunch, 6),
        };
        var jabHit = new AttackDefinition(45, 80, 25, 20, firstActiveFrame: 0, lastActiveFrame: 1,
            height: AttackHeight.Mid, damage: 35, hitstunFrames: 14, blockstunFrames: 10, hitstopFrames: 6,
            getPowerHit: 40, getPowerGuard: 20, givePowerHit: 15, givePowerGuard: 10);
        var heavyHit = new AttackDefinition(55, 85, 32, 28, firstActiveFrame: 0, lastActiveFrame: 1,
            height: AttackHeight.Mid, damage: 70, hitstunFrames: 18, blockstunFrames: 14, hitstopFrames: 9,
            getPowerHit: 60, getPowerGuard: 30, givePowerHit: 20, givePowerGuard: 12);
        var kickHit = new AttackDefinition(60, 70, 30, 30, firstActiveFrame: 0, lastActiveFrame: 2,
            height: AttackHeight.Mid, damage: 55, hitstunFrames: 20, blockstunFrames: 12, hitstopFrames: 8,
            getPowerHit: 50, getPowerGuard: 25, givePowerHit: 18, givePowerGuard: 12);
        var waveHit = new AttackDefinition(0, 40, 25, 25, firstActiveFrame: 0, lastActiveFrame: 0,
            height: AttackHeight.Mid, damage: 40, hitstunFrames: 14, blockstunFrames: 10);
        var superHit = new AttackDefinition(70, 80, 45, 40, firstActiveFrame: 0, lastActiveFrame: 3,
            height: AttackHeight.Mid, damage: 140, hitstunFrames: 25, blockstunFrames: 18, hitstopFrames: 12,
            getPowerHit: 0, getPowerGuard: 0, givePowerHit: 15, givePowerGuard: 10);
        var jab = new MoveDefinition("RushJab", "Light", 3, 2, 6, MoveAllowedStates.Standing,
            attacks: new[] { jabHit },
            cancels: new[]
            {
                new CancelDefinition("RushKick", 2, 12, requiresHitConfirm: true),
                new CancelDefinition("RushSuper", 1, 12, requiresHitConfirm: true),
                new CancelDefinition("RushWave", 0, 12, requiresHitConfirm: true),
            });
        var heavy = new MoveDefinition("RushHeavy", "Heavy", 8, 2, 14, MoveAllowedStates.Standing,
            attacks: new[] { heavyHit },
            cancels: new[] { new CancelDefinition("RushSuper", 0, 25, requiresHitConfirm: true) });
        var kick = new MoveDefinition("RushKick", "Kick", 10, 3, 16, MoveAllowedStates.GroundIdle,
            attacks: new[] { kickHit },
            cancels: new[] { new CancelDefinition("RushSuper", 5, 30, requiresHitConfirm: true) });
        var wave = new MoveDefinition("RushWave", "WaveCmd", 12, 2, 20, MoveAllowedStates.GroundIdle,
            projectiles: new[] { new ProjectileDefinition("RushWaveShot", waveHit, 6, 0, 70, 1, 0) });
        var super = new MoveDefinition("RushSuper", "SuperCmd", 12, 4, 25, MoveAllowedStates.GroundIdle,
            attacks: new[] { superHit }, powerCost: 1000, powerCostFrame: 0);
        var grab = new MoveDefinition("RushGrab", "ThrowCmd", 2, 2, 8, MoveAllowedStates.Standing,
            throws: new[] { new ThrowDefinition("RushGrabThrow", 70, 0, 1, 80, 12, 8, 20, 6, techable: true) });
        return new FighterDefinition("SynthRush", commands, new[] { jab, heavy, kick, wave, super, grab }, useCommandPriority: true);
    }

    private static FighterDefinition SynthZoner()
    {
        var commands = new[]
        {
            Cmd("Light", Array.Empty<CommandDirection>(), InputBits.LightPunch, 5),
            Cmd("Crouch", Array.Empty<CommandDirection>(), InputBits.HeavyKick, 5),
            Cmd("Proj", new[] { CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward }, InputBits.LightKick, 10),
            Cmd("AntiAir", new[] { CommandDirection.Forward, CommandDirection.Down, CommandDirection.DownForward }, InputBits.HeavyPunch, 9),
            Cmd("Super", new[] { CommandDirection.Down, CommandDirection.DownBack, CommandDirection.Back }, InputBits.HeavyPunch, 12),
            Cmd("ThrowCmd", Array.Empty<CommandDirection>(), InputBits.LightPunch | InputBits.HeavyPunch, 6),
        };
        var jabHit = new AttackDefinition(45, 80, 25, 20, firstActiveFrame: 0, lastActiveFrame: 1,
            height: AttackHeight.Mid, damage: 25, hitstunFrames: 12, blockstunFrames: 8, hitstopFrames: 5,
            givePowerHit: 10, givePowerGuard: 8);
        var sweepHit = new AttackDefinition(50, 35, 30, 18, firstActiveFrame: 0, lastActiveFrame: 2,
            height: AttackHeight.Low, damage: 30, hitstunFrames: 14, blockstunFrames: 10, hitstopFrames: 6,
            givePowerHit: 12, givePowerGuard: 8);
        var projHit = new AttackDefinition(0, 40, 25, 25, firstActiveFrame: 0, lastActiveFrame: 0,
            height: AttackHeight.Mid, damage: 35, hitstunFrames: 14, blockstunFrames: 10);
        var riseHit = new AttackDefinition(25, 110, 30, 45, firstActiveFrame: 0, lastActiveFrame: 4,
            height: AttackHeight.Mid, damage: 55, hitstunFrames: 18, blockstunFrames: 12, hitstopFrames: 8,
            givePowerHit: 15, givePowerGuard: 10);
        var superHit = new AttackDefinition(70, 80, 45, 40, firstActiveFrame: 0, lastActiveFrame: 2,
            height: AttackHeight.Mid, damage: 150, hitstunFrames: 22, blockstunFrames: 16, hitstopFrames: 12);
        var jab = new MoveDefinition("ZoneJab", "Light", 4, 2, 8, MoveAllowedStates.Standing,
            attacks: new[] { jabHit });
        var sweep = new MoveDefinition("ZoneSweep", "Crouch", 6, 3, 12, MoveAllowedStates.Crouching,
            attacks: new[] { sweepHit });
        var proj = new MoveDefinition("ZoneWave", "Proj", 11, 2, 22, MoveAllowedStates.GroundIdle,
            projectiles: new[] { new ProjectileDefinition("ZoneWaveShot", projHit, 5, 0, 80, 1, 0) });
        var rise = new MoveDefinition("ZoneRise", "AntiAir", 4, 5, 20, MoveAllowedStates.GroundIdle,
            attacks: new[] { riseHit });
        var super = new MoveDefinition("ZoneSuper", "Super", 14, 3, 26, MoveAllowedStates.GroundIdle,
            attacks: new[] { superHit }, powerCost: 1000, powerCostFrame: 0);
        var grab = new MoveDefinition("ZoneGrab", "ThrowCmd", 2, 2, 8, MoveAllowedStates.Standing,
            throws: new[] { new ThrowDefinition("ZoneGrabThrow", 70, 0, 1, 80, 12, 8, 20, 6, techable: true) });
        return new FighterDefinition("SynthZoner", commands, new[] { jab, sweep, proj, rise, super, grab }, useCommandPriority: true);
    }

    private static List<CustomScenario> RunCustomSuite(Dictionary<string, FighterDef> fighters, string suite)
    {
        var rush = new FighterDef("SynthRush", SynthRush());
        var zoner = new FighterDef("SynthZoner", SynthZoner());
        var configs = new List<Config>();
        foreach (AiDifficulty d in Enum.GetValues<AiDifficulty>())
        foreach (AiTactic t in Enum.GetValues<AiTactic>())
            configs.Add(new Config(d, t));
        var list = new List<CustomScenario>();

        var powerCfg1 = new Config(AiDifficulty.Expert, AiTactic.Balanced);
        var powerCfg2 = new Config(AiDifficulty.Expert, AiTactic.Offensive);
        list.Add(RunCustomBattle("terry-power-mirror-expert", fighters["Terry"], fighters["Terry"], powerCfg1, powerCfg1, 7, 1800, 3000, 120));
        if (suite == "quick")
        {
            list.Add(RunCustomBattle("synth-rush-mirror", rush, rush, powerCfg2, powerCfg2, 7, 1500, 3000, 110));
            return list;
        }
        list.Add(RunCustomBattle("terry-power-mirror-hard", fighters["Terry"], fighters["Terry"],
            new Config(AiDifficulty.Hard, AiTactic.Offensive), new Config(AiDifficulty.Hard, AiTactic.Balanced), 11, 1800, 1000, 120));
        list.Add(RunCustomBattle("terry-vs-mode2-power", fighters["Terry"], fighters["TerryMode2"],
            new Config(AiDifficulty.Expert, AiTactic.Balanced), new Config(AiDifficulty.Expert, AiTactic.Balanced), 13, 1800, 3000, 130));
        foreach (Config cfg in configs)
        {
            list.Add(RunCustomBattle($"synth-rush-mirror-{cfg.Difficulty}-{cfg.Tactic}", rush, rush, cfg, cfg, 7, 1200, 3000, 110));
            list.Add(RunCustomBattle($"synth-zoner-mirror-{cfg.Difficulty}-{cfg.Tactic}", zoner, zoner, cfg, cfg, 7, 1200, 1500, 170));
        }
        list.Add(RunCustomBattle("synth-zoner-vs-rush", zoner, rush,
            new Config(AiDifficulty.Hard, AiTactic.Balanced), new Config(AiDifficulty.Expert, AiTactic.Offensive), 42, 1500, 3000, 180));
        list.Add(RunCustomBattle("synth-rush-vs-zoner", rush, zoner,
            new Config(AiDifficulty.Normal, AiTactic.Defensive), new Config(AiDifficulty.Normal, AiTactic.Balanced), 43, 1500, 1500, 180));
        return list;
    }

    private static CustomScenario RunCustomBattle(string name, FighterDef first, FighterDef second,
        Config cfg1, Config cfg2, uint seed, int maxFrames, int initialPower, int distance)
    {
        var stats = new[] { new SeatStats(), new SeatStats() };
        var events = new List<BattleEvent>();
        var pendingActions = new List<PendingAction>();
        var pendingCommands = new List<PendingCommand>();
        var comboPending = new List<(int Seat, int Frame, string MoveId, bool Landed)>();
        var prevPolicy = new AiPolicyState?[2];
        var prevAction = new[] { "", "" };
        int frames = 0;
        bool knockedOut = false;
        var roster = new FightRoster(first.Definition, second.Definition);
        var initial = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -distance / 2, Facing.Right) with { Power = initialPower },
            FighterState.Create(1, 1000, distance - distance / 2, Facing.Left) with { Power = initialPower },
        }, BattleState.CreateDefault().StateVersion);
        var sw = Stopwatch.StartNew();
        long allocBefore = GC.GetAllocatedBytesForCurrentThread();

        BattleSession session = null!;
        void OnEvents(FrameInput input, BattleState stateAfter, IReadOnlyList<BattleEvent> emitted)
        {
            foreach (BattleEvent evt in emitted)
            {
                events.Add(evt);
                int seat = evt.SourceFighterId is 0 or 1 ? evt.SourceFighterId : -1;
                if (seat < 0)
                {
                    if (evt.Type is BattleEventType.Knockout or BattleEventType.DoubleKnockout) knockedOut = true;
                    continue;
                }
                var st = stats[seat];
                switch (evt.Type)
                {
                    case BattleEventType.MoveStarted:
                    {
                        if (evt.MoveId is not { } mid) break;
                        st.MoveStarts[mid] = st.MoveStarts.GetValueOrDefault(mid) + 1;
                        var def = seat == 0 ? first.Definition : second.Definition;
                        var move = def.FindMoveById(mid);
                        bool isMax = move?.MaxMode is not null;
                        bool isSuper = move is not null && (move.PowerCost > 0 || move.RequiresMaxMode || move.SuperPause is not null);
                        bool isProj = move?.Projectiles.Count > 0;
                        bool isThrow = move?.Throws.Count > 0;
                        if (move is not null && (move.Attacks.Count > 0 || isProj || isThrow || isMax))
                            st.AttackActionsStarted++;
                        if (isMax) st.MaxActivations++;
                        if (isProj) st.ProjectileActions++;
                        if (isSuper) st.SuperActions++;
                        int cost = move is null ? 0 : (move.PowerCost > 0 ? move.PowerCost : move.MaxMode?.PowerCost ?? 0);
                        pendingActions.Add(new PendingAction
                        {
                            Seat = seat, MoveId = mid, Frame = input.Frame, IsProjectile = isProj,
                            IsThrow = isThrow, IsSuper = isSuper, IsMaxActivation = isMax, Cost = cost
                        });
                        for (int i = pendingCommands.Count - 1; i >= 0; i--)
                        {
                            var pc = pendingCommands[i];
                            if (pc.Seat == seat && pc.MoveId == mid && input.Frame - pc.Frame <= 40)
                            { pc.Accepted = true; break; }
                        }
                        break;
                    }
                    case BattleEventType.Hit:
                    case BattleEventType.ProjectileHit:
                    case BattleEventType.ThrowHit:
                    {
                        st.Hits++;
                        st.DamageDealt += evt.Amount;
                        bool projectile = evt.Type == BattleEventType.ProjectileHit;
                        PendingAction? found = null;
                        for (int i = pendingActions.Count - 1; i >= 0; i--)
                        {
                            var pa = pendingActions[i];
                            if (pa.Seat != seat || pa.Contacted) continue;
                            if (projectile && !pa.IsProjectile) continue;
                            if (!projectile && evt.Type == BattleEventType.ThrowHit && !pa.IsThrow) continue;
                            if (!projectile && evt.Type != BattleEventType.ThrowHit && pa.IsThrow) continue;
                            if (!projectile && evt.MoveId is { } m && pa.MoveId != m && evt.Type is BattleEventType.Hit) continue;
                            if (input.Frame - pa.Frame > 260) continue;
                            found = pa; break;
                        }
                        if (found is not null)
                        {
                            found.Contacted = true;
                            if (!found.Hit && !found.Blocked) st.AttackActionsContacted++;
                            found.Hit = true;
                            if (found.IsSuper) st.SuperHits++;
                        }
                        for (int i = 0; i < comboPending.Count; i++)
                        {
                            var cp = comboPending[i];
                            if (!cp.Landed && cp.Seat == seat && input.Frame - cp.Frame <= 90)
                                comboPending[i] = cp with { Landed = true };
                        }
                        int defender = 1 - seat;
                        int count = stateAfter.Fighter(defender).Combo.Count;
                        if (count >= 2)
                        {
                            st.ComboHits++;
                            if (count > st.MaxCombo) st.MaxCombo = count;
                            if (count == 2) st.MultiHitSequences++;
                        }
                        else if (count == 1) st.HitSequences++;
                        break;
                    }
                    case BattleEventType.Blocked:
                    case BattleEventType.ProjectileBlocked:
                    {
                        st.BlocksCaused++;
                        bool projectile = evt.Type == BattleEventType.ProjectileBlocked;
                        for (int i = pendingActions.Count - 1; i >= 0; i--)
                        {
                            var pa = pendingActions[i];
                            if (pa.Seat != seat || pa.Contacted) continue;
                            if (projectile && !pa.IsProjectile) continue;
                            if (input.Frame - pa.Frame > 260) continue;
                            pa.Contacted = true; pa.Blocked = true;
                            st.AttackActionsContacted++;
                            if (pa.IsSuper) st.SuperBlocked++;
                            break;
                        }
                        break;
                    }
                    case BattleEventType.Knockout:
                    case BattleEventType.DoubleKnockout:
                        knockedOut = true; break;
                }
            }
        }

        session = new BattleSession(initial, simulation: new BattleSimulation(roster), eventsCommitted: OnEvents);
        var source = new AiInputSource(() => session.CurrentState, roster, new InputBuffer(),
            new AiController(AiDifficultyProfile.For(cfg1.Difficulty), cfg1.Tactic),
            new AiController(AiDifficultyProfile.For(cfg2.Difficulty), cfg2.Tactic),
            AiRandom.DeriveSeed(seed, 0, 1, 0));
        while (frames < maxFrames && session.CurrentState.Fighter(0).Health > 0 && session.CurrentState.Fighter(1).Health > 0)
        {
            var pre = session.CurrentState;
            session.StepExact(1, inputSource: source);
            frames++;
            for (int seat = 0; seat < 2; seat++)
            {
                var pol = source.PolicyState(seat);
                if (pol is null) continue;
                var prev = prevPolicy[seat];
                if (pol.TargetMove is { } target && (prev is null || prev.TargetMove != target))
                {
                    var st = stats[seat];
                    st.Decisions++;
                    st.Actions[pol.Action] = st.Actions.GetValueOrDefault(pol.Action) + 1;
                    var def = seat == 0 ? first.Definition : second.Definition;
                    var mv = def.FindMoveById(target);
                    bool isSuper = mv is not null && (mv.PowerCost > 0 || mv.RequiresMaxMode || mv.SuperPause is not null);
                    var selfState = pre.Fighter(seat);
                    bool maxActive = selfState.MaxModeRemainingFrames > 0;
                    int cost = mv is null ? 0 : (mv.MaxMode is { } mx ? mx.PowerCost :
                        (maxActive && mv.PowerCostInMaxMode is { } c ? c : mv.PowerCost));
                    bool insufficient = mv is not null && (
                        (mv.MaxMode is not null && (maxActive || selfState.Power < mv.MaxMode.PowerCost)) ||
                        (mv.RequiresMaxMode && !maxActive) ||
                        (mv.RequiresNoMaxMode && maxActive) ||
                        (mv.MaxMode is null && cost > selfState.Power));
                    if (insufficient) st.InsufficientSuperAttempts++;
                    pendingCommands.Add(new PendingCommand
                    {
                        Seat = seat, MoveId = target, Frame = pre.Frame, PlanFrames = PlanFrames(def, target),
                        IsSuper = isSuper, Insufficient = insufficient, IsCombo = pol.Action == "Combo"
                    });
                    if (pol.Action == "Combo")
                    {
                        st.ComboAttempts++;
                        comboPending.Add((seat, pre.Frame, target, false));
                    }
                }
                prevPolicy[seat] = pol;
                if (pol.Action != prevAction[seat])
                {
                    prevAction[seat] = pol.Action;
                    switch (pol.Action)
                    {
                        case "Guard": stats[seat].GuardDecisions++; break;
                        case "Approach": stats[seat].ApproachDecisions++; break;
                        case "Reposition":
                        case "Retreat": stats[seat].RetreatDecisions++; break;
                        case "Run": stats[seat].RunDecisions++; break;
                    }
                }
            }
        }
        sw.Stop();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - allocBefore;
        foreach (var pc in pendingCommands)
            if (!pc.Accepted)
            {
                int deadline = pc.Frame + pc.PlanFrames + 4;
                bool interrupted = events.Any(e => e.TargetFighterId == pc.Seat &&
                    e.Type is BattleEventType.Hit or BattleEventType.ProjectileHit or BattleEventType.ThrowHit or BattleEventType.ThrowTech &&
                    e.Frame >= pc.Frame && e.Frame <= deadline);
                if (interrupted || frames < deadline) { pc.Interrupted = true; continue; }
                stats[pc.Seat].InvalidCommands++;
                if (stats[pc.Seat].InvalidSamples.Count < 12)
                    stats[pc.Seat].InvalidSamples.Add($"{pc.MoveId}@{pc.Frame}:{(pc.IsCombo ? "combo" : "decision")}:insufficient={pc.Insufficient}");
            }
        foreach (var cp in comboPending) if (cp.Landed) stats[cp.Seat].ComboLanded++;
        return new CustomScenario
        {
            Name = name, Frames = frames, KnockedOut = knockedOut, ElapsedMs = sw.Elapsed.TotalMilliseconds,
            AllocatedBytes = allocated, Seats = stats,
            TotalHits = stats.Sum(s => s.Hits), TotalBlocks = stats.Sum(s => s.BlocksCaused),
            TotalDamage = stats.Sum(s => s.DamageDealt)
        };
    }
}
