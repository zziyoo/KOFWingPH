using System.Text.Json.Nodes;
using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Training;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.Game;

// Opt in with Probe.targets. Only the in-memory test fighter gains the two extra commands.
public partial class ProjectileContactProbe : Node
{
    public override void _Ready()
    {
        try
        {
            var standard = LoadRoster(false);
            var simultaneous = LoadRoster(true);
            for (int seat = 0; seat < 2; seat++)
            {
                GameSettings.Current.Language = seat == 0 ? "en" : "zh_CN";
                CheckStrike(standard, seat, false);
                CheckStrike(simultaneous, seat, true);
                CheckOwnership(standard, seat);
                CheckStrike(LoadRoster(true, seat), seat, true, priority: true);
                CheckOwnership(LoadRoster(false, seat), seat, priority: true);
            }
            CheckBirthClash();
            GD.Print("PROJECTILE_PRIORITY_CONTACT_PASS");
            GD.Print("PROJECTILE_CONTACT_PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError("PROJECTILE_CONTACT_FAIL " + error);
            GetTree().Quit(1);
        }
    }

    private static FightRoster LoadRoster(bool simultaneous, int? strongSeat = null)
    {
        var actor = LoadFighter(simultaneous, strongSeat.HasValue ? 2 : null);
        var opponent = strongSeat.HasValue ? LoadFighter(simultaneous, 1) : actor;
        return strongSeat == 1 ? new FightRoster(opponent, actor) : new FightRoster(actor, opponent);
    }

    internal static FighterDefinition LoadFighter(bool simultaneous, int? points, string? fixtureId = null)
    {
        const string source = "res://docs/examples/SegmentedStrike.fighter.json";
        const string fixture = "res://tests/fixtures/contact-projectile/actions.json";
        var doc = JsonNode.Parse(Godot.FileAccess.GetFileAsString(source))!;
        var actions = JsonNode.Parse(Godot.FileAccess.GetFileAsString(fixture))!;
        var orb = actions["moves"]![0]!["projectiles"]![0]!;
        var span = orb["timeline"]!["hitSpans"]![0]!;
        if (points is int budget)
        {
            doc["fighterId"] = $"SegmentedStrike{budget}";
            orb["sourcePriorityPoints"] = budget;
            span["clashHitbox"] = orb["interaction"]!["clashHitbox"]!.DeepClone();
        }
        if (simultaneous)
        {
            // Align the orb with the first 26A box. The projectile reads the newly entered blockstun.
            orb["hit"]!["offsetForward"]!["numerator"] = -1;
            orb["speedX"]!["numerator"] = 3;
            span["hit"]!["retainsGroundGuardOnFollowup"] = true;
        }
        foreach (string key in new[] { "commands", "moves" })
            foreach (var item in actions[key]!.AsArray()) doc[key]!.AsArray().Add(item!.DeepClone());
        if (fixtureId != null) doc["fighterId"] = fixtureId;
        var fighter = FighterDataLoader.LoadDocument(doc.ToJsonString(), source).Definition;
        var shot = fighter.FindMoveById("Cast")!.Projectiles.Single();
        Require(shot is { SourceProjectileId: 9, SpawnWhenEmpty: ProjectileSpawnGate.SameId, MaxAlive: 2 } &&
            shot.Interaction?.ClashHitbox is not null, "Expected independent clash geometry and SameId below capacity");
        Require(shot.SourcePriorityPoints == points, "Source priority must be opt-in");
        return fighter;
    }

    private static (BattleStepResult[], TrainingMeterHistory) Play(FightRoster roster, int seat, int x,
        Func<int, (InputBits actor, InputBits opponent)> input, TrainingStatsTracker? stats = null)
    {
        var history = new TrainingMeterHistory();
        var match = new MatchSession(new MatchRules(enableTimeout: false), (_, _) => roster,
            _ => new BattleState(0, [FighterState.Create(0, 1000, -x, Facing.Right),
                FighterState.Create(1, 1000, x, Facing.Left)], BattleState.CurrentStateVersion),
            framePresented: frame =>
            {
                history.Observe(frame, roster);
                stats?.Observe(frame);
            });
        match.SelectFighters(roster.Fighter(0).FighterId, roster.Fighter(1).FighterId);
        match.StartMatch();
        var steps = new BattleStepResult[36];
        for (int f = 0; f < steps.Length; f++)
        {
            var (a, b) = input(f);
            match.RoundInputBuffer.Sample(seat == 0 ? a : b, seat == 0 ? b : a);
            Require(match.Advance(FixedStepScheduler.FixedStepSeconds) == 1 && history.Count == f + 1 &&
                history.Latest.Frame == f, $"P{seat + 1} F{f} presentation");
            steps[f] = match.CurrentRound!.LastCommittedStep!;
        }
        Require(match.IsFrameSyncIntact && match.CurrentRound!.Scheduler.DroppedStepCount == 0, "Frame sync");
        return (steps, history);
    }

    private static void CheckStrike(FightRoster roster, int seat, bool simultaneous, bool priority = false)
    {
        string name = $"P{seat + 1} {(priority ? "priority-guard" : simultaneous ? "double-guard" : "clash")}";
        bool bothCast = !simultaneous || priority;
        var forward = seat == 0 ? Right : Left;
        var stats = new TrainingStatsTracker();
        var (steps, history) = Play(roster, seat, 30, f => (
            f switch { 0 => HeavyPunch, 4 or 5 => Down, 6 => forward, 7 => forward | LightPunch, _ => None },
            f switch { 0 when bothCast => HeavyPunch, 10 => forward, _ => None }), stats);
        MeterFrame At(int f) => history.FromEnd(steps.Length - 1 - f);
        MeterCell Cell(int f) => At(f).Side(seat);
        Require(steps[1].State.Projectiles.Count == (bothCast ? 2 : 1) &&
            Cell(1).Phase == MeterPhase.Active && Cell(1).Has(MeterMark.Projectile), $"{name} F1 cast");
        if (priority)
        {
            var winner = steps[3].State.Projectiles.Single();
            Require(steps[2].State.Projectiles.Count == 2 && steps[3].Events.Single().Type == BattleEventType.ProjectileClash &&
                winner.OwnerFighterId == seat && winner.RemainingClashHits == 1 && winner.RemainingLifetime == 58 &&
                Cell(3).Has(MeterMark.Projectile) && !Cell(3).Has(MeterMark.Contact) &&
                !At(3).Side(1 - seat).Has(MeterMark.Projectile | MeterMark.Contact),
                $"{name} F3 spend a point before guarding");
            Require(steps[10].State.Projectiles.Single() is { HasContact: true, RemainingClashHits: 1 } &&
                steps[11].State.Projectiles.Count == 0, $"{name} only one contact");
        }
        // At F2 the centres are 40 units apart. Only the independent 22-unit fronts overlap.
        if (!simultaneous)
            Require(steps[2].Events.Single().Type == BattleEventType.ProjectileClash &&
                steps[2].State.Projectiles.Count == 0 && !Cell(2).Has(MeterMark.Projectile | MeterMark.Contact),
                $"{name} F2 wide clash");
        Require(steps[7].State.Fighter(seat).MoveId == "WindowStrike" && Cell(7).Has(MeterMark.Projectile) == simultaneous,
            $"{name} F7 26A");
        Require(steps[10].Events.Count(e => e.Type == BattleEventType.Blocked) == 1 &&
            steps[10].Events.Count(e => e.Type == BattleEventType.ProjectileBlocked) == (simultaneous ? 1 : 0) &&
            steps[10].State.Fighter(1 - seat).Health == (simultaneous ? 995 : 998) &&
            Cell(10).Has(MeterMark.Projectile) == simultaneous, $"{name} F10 guard");
        Check(10, MeterPhase.Active, StrikeStatus.SegmentSpent, 1, true);
        Check(13, MeterPhase.Recovery, StrikeStatus.SegmentSpent, 1, false);
        Check(19, MeterPhase.Active, StrikeStatus.HitLocked, 2, true);
        Check(28, MeterPhase.Recovery, StrikeStatus.HitLocked, 3, false);
        int hp = steps[^1].State.Fighter(1 - seat).Health;
        Require(steps[19].Events.Any(e => e.Type == BattleEventType.Hit && e.Amount == 17) &&
            steps[28].Contacts.Any(c => c.AttackIndex == 2) && hp == (simultaneous ? 978 : 981),
            $"{name} second hit and third overlap");
        Require(stats.LastOutcome[seat] == TrainingMoveOutcome.Hit && stats.TotalDamage[seat] == 17 &&
            stats.HitAdvantage[seat] is { } advantage && history.AdvantageP1 == (seat == 0 ? advantage : -advantage),
            $"{name} HUD should exclude chip and measure the last actual hit");
        GD.Print($"PROJECTILE_CONTACT {name} guard=10 spent=13 hit=19 locked=28 hp={hp}");

        void Check(int frame, MeterPhase phase, StrikeStatus status, int segment, bool contact)
        {
            var cell = Cell(frame);
            Require(cell.Phase == phase && cell.Strike == new StrikeObservation(status, 0, segment) &&
                cell.Has(MeterMark.Contact) == contact, $"{name} F{frame} {cell}");
            string label = status == StrikeStatus.SegmentSpent
                ? (seat == 0 ? "S1 spent" : "第1段已用")
                : (seat == 0 ? "G0 hit lock" : "命中锁组 0");
            Require(TrainingFrameMeter.SelectedMark(cell) == label, $"{name} F{frame} expected {label}");
        }
    }

    private static void CheckOwnership(FightRoster roster, int seat, bool priority = false)
    {
        string name = $"P{seat + 1} {(priority ? "priority-reflection" : "reflection")}";
        int other = 1 - seat;
        var (steps, history) = Play(roster, seat, 50, f => (f is 0 or 31 ? HeavyPunch : None,
            f switch { 0 when priority => HeavyPunch, 25 => HeavyKick, 31 => HeavyPunch, _ => None }));
        MeterFrame At(int f) => history.FromEnd(steps.Length - 1 - f);
        var reflected = steps[26].State.Projectiles.Single();
        Require(steps[26].Events.Any(e => e.Type == BattleEventType.ProjectileReflected) &&
            reflected.DefinitionOwner == seat && reflected.OwnerFighterId == other &&
            At(25).Side(seat).Has(MeterMark.Projectile) && !At(26).Side(seat).Has(MeterMark.Projectile) &&
            At(26).Side(other).Has(MeterMark.Projectile), $"{name} F26 ownership");
        // At F32 the reflected shot occupies its new owner's source ID despite maxAlive=2.
        var s = steps[32].State;
        Require(s.Fighter(seat).ProjectileSpawnMask == 1 && s.Fighter(other).ProjectileSpawnMask == 1 &&
            At(32).Side(seat).Phase == MeterPhase.Active && At(32).Side(other).Phase == MeterPhase.Startup,
            $"{name} F32 SameId");
        if (priority)
        {
            var original = steps[11].State.Projectiles.Single();
            Require(steps[11].Events.Single().Type == BattleEventType.ProjectileClash && original.RemainingClashHits == 1 &&
                reflected.ProjectileId == original.ProjectileId && reflected.RemainingClashHits == 1 &&
                reflected.RemainingLifetime == original.RemainingLifetime - 15, $"{name} preserve balance and lifetime");
            var fresh = s.Projectiles.Single();
            Require(steps[32].Events.Any(e => e.Type == BattleEventType.ProjectileClash) && s.NextProjectileId == 4 &&
                fresh.ProjectileId == 3 && fresh.OwnerFighterId == seat && fresh.RemainingClashHits == 1 &&
                At(32).Side(seat).Has(MeterMark.Projectile) && !At(32).Side(other).Has(MeterMark.Projectile),
                $"{name} F32 fresh shot wins on birth");
            GD.Print($"PROJECTILE_CONTACT {name} clash=11 transfer=26 sameId=32 newWinner=3 points=1");
            return;
        }
        Require(s.NextProjectileId == 3 && s.Projectiles.Count == 2 &&
            s.Projectiles.Any(p => p.ProjectileId == 2 && p.OwnerFighterId == seat) &&
            At(32).Side(other).Has(MeterMark.Projectile), $"{name} F32 deferred clash");
        Require(steps[33].Events.Any(e => e.Type == BattleEventType.ProjectileClash) &&
            steps[33].State.Projectiles.Count == 0 && steps[^1].State.NextProjectileId == 3, $"{name} F33 clash");
        GD.Print($"PROJECTILE_CONTACT {name} transfer=26 sameId=32 clash=33");
    }

    private static void CheckBirthClash()
    {
        var fighter = LoadFighter(false, 1);
        var (steps, history) = Play(new FightRoster(fighter, fighter), 0, 30,
            f => f == 0 ? (HeavyPunch, HeavyPunch) : (None, None));
        var birth = history.FromEnd(steps.Length - 2);
        Require(steps[1].Events.Single().Type == BattleEventType.ProjectileClash &&
            steps[1].State.NextProjectileId == 3 && steps[1].State.Projectiles.Count == 0,
            "F1 both spawned and cancelled at the touching edges");
        foreach (var cell in new[] { birth.P1, birth.P2 })
            Require(cell.Phase == MeterPhase.Active && !cell.Has(MeterMark.Projectile | MeterMark.Contact),
                $"F1 birth clash must count both emissions without a live shot or fighter contact: {cell}");
        GD.Print("PROJECTILE_CONTACT equal-priority birthClash=1 active=both live=0");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
