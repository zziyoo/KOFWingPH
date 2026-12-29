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
            }
            GD.Print("PROJECTILE_CONTACT_PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError("PROJECTILE_CONTACT_FAIL " + error);
            GetTree().Quit(1);
        }
    }

    private static FightRoster LoadRoster(bool simultaneous)
    {
        const string source = "res://docs/examples/SegmentedStrike.fighter.json";
        const string fixture = "res://tests/fixtures/contact-projectile/actions.json";
        var doc = JsonNode.Parse(Godot.FileAccess.GetFileAsString(source))!;
        var actions = JsonNode.Parse(Godot.FileAccess.GetFileAsString(fixture))!;
        if (simultaneous)
        {
            // Align the orb with the first 26A box. The projectile reads the newly entered blockstun.
            var orb = actions["moves"]![0]!["projectiles"]![0]!;
            orb["hit"]!["offsetForward"]!["numerator"] = -1;
            orb["speedX"]!["numerator"] = 3;
            orb["timeline"]!["hitSpans"]![0]!["hit"]!["retainsGroundGuardOnFollowup"] = true;
        }
        foreach (string key in new[] { "commands", "moves" })
            foreach (var item in actions[key]!.AsArray()) doc[key]!.AsArray().Add(item!.DeepClone());
        var fighter = FighterDataLoader.LoadDocument(doc.ToJsonString(), source).Definition;
        var shot = fighter.FindMoveById("Cast")!.Projectiles.Single();
        Require(shot is { SourceProjectileId: 9, SpawnWhenEmpty: ProjectileSpawnGate.SameId, MaxAlive: 2 } &&
            shot.Interaction?.ClashHitbox is not null, "Expected independent clash geometry and SameId below capacity");
        return new FightRoster(fighter, fighter);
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

    private static void CheckStrike(FightRoster roster, int seat, bool simultaneous)
    {
        string name = $"P{seat + 1} {(simultaneous ? "double-guard" : "clash")}";
        var forward = seat == 0 ? Right : Left;
        var stats = new TrainingStatsTracker();
        var (steps, history) = Play(roster, seat, 30, f => (
            f switch { 0 => HeavyPunch, 4 or 5 => Down, 6 => forward, 7 => forward | LightPunch, _ => None },
            f switch { 0 when !simultaneous => HeavyPunch, 10 => forward, _ => None }), stats);
        MeterCell Cell(int f) => history.FromEnd(steps.Length - 1 - f).Side(seat);
        Require(steps[1].State.Projectiles.Count == (simultaneous ? 1 : 2) &&
            Cell(1).Phase == MeterPhase.Active && Cell(1).Has(MeterMark.Projectile), $"{name} F1 cast");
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

    private static void CheckOwnership(FightRoster roster, int seat)
    {
        string name = $"P{seat + 1} reflection";
        int other = 1 - seat;
        var (steps, history) = Play(roster, seat, 50, f => (f is 0 or 31 ? HeavyPunch : None,
            f switch { 25 => HeavyKick, 31 => HeavyPunch, _ => None }));
        MeterFrame At(int f) => history.FromEnd(steps.Length - 1 - f);
        var reflected = steps[26].State.Projectiles.Single();
        Require(steps[26].Events.Any(e => e.Type == BattleEventType.ProjectileReflected) &&
            reflected.DefinitionOwner == seat && reflected.OwnerFighterId == other &&
            At(25).Side(seat).Has(MeterMark.Projectile) && !At(26).Side(seat).Has(MeterMark.Projectile) &&
            At(26).Side(other).Has(MeterMark.Projectile), $"{name} F26 ownership");
        // Both controllers fire at F32. The reflected #1 occupies the new owner's source ID despite maxAlive=2.
        var s = steps[32].State;
        Require(s.Fighter(seat).ProjectileSpawnMask == 1 && s.Fighter(other).ProjectileSpawnMask == 1 &&
            s.NextProjectileId == 3 && s.Projectiles.Count == 2 &&
            s.Projectiles.Any(p => p.ProjectileId == 2 && p.OwnerFighterId == seat) &&
            At(32).Side(seat).Phase == MeterPhase.Active && At(32).Side(other).Phase == MeterPhase.Startup &&
            At(32).Side(other).Has(MeterMark.Projectile), $"{name} F32 SameId");
        Require(steps[33].Events.Any(e => e.Type == BattleEventType.ProjectileClash) &&
            steps[33].State.Projectiles.Count == 0 && steps[^1].State.NextProjectileId == 3, $"{name} F33 clash");
        GD.Print($"PROJECTILE_CONTACT {name} transfer=26 sameId=32 clash=33");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
