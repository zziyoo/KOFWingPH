using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Tests;
using static CloneZero.Audit.RouteFixture;

namespace CloneZero.Audit;

// Only the measured two-root, ground, neutral-mode action. The recipient's
// script bank is independent of the parent's projectile definition bank.
internal sealed record Segment(int Id, int Element, int Offset, bool Increment);
internal sealed record Scale(int Base, int Minimum, int[] Numerators, int Denominator);
internal sealed record Common(int[] Get, int[] Give);
internal sealed record Redirect(int TargetId, int Hit, Dictionary<string,int> Guard, int HitLaunchTime,
    decimal[] HitVelocity, decimal Gravity, int[] GuardDurations, decimal GuardVelocity);
internal sealed record Animation(int[] Durations);
internal sealed record Observations(int[][] LandingReaction);
internal sealed record Rules(Animation Action, Segment[] Segments, Common Common, Scale Damage, Redirect Redirect, Observations Observed);
internal sealed record Loan(int Owner, int Receiver, int State, int Age = 0,
    decimal Height = 0, decimal Vx = 0, decimal Vy = 0, decimal Travel = 0);
internal sealed record Pending(int Id, int Target, int Damage, bool Guard, bool Low);
internal sealed record Sequence(int Count = 0, int Contact = 0, int HitDef = 0, int Damage = 0, int Chip = 0,
    int Received = -1, bool Guard = false, Pending? Debit = null, Loan? Bank = null, int Landing = -1,
    bool Latched = false);
internal sealed record Checkpoint(BattleState World, Sequence Seq);
internal sealed record Image(int Seat, string? Fixture, byte[] World, Sequence Sequence);

internal sealed class Duel
{
    internal static readonly Rules Data = Read("settlement.json").Deserialize<Rules>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    private static readonly int ClearTargetAt =
        Data.Observed.LandingReaction.Single(point => point[1] == 5120)[0];
    private static int Start(int element) => Data.Action.Durations.Take(element-1).Sum();
    private static readonly Dictionary<int, Segment> Segments = Data.Segments.ToDictionary(s => Start(s.Element) + s.Offset);
    private readonly int seat, other;
    private readonly BattleSimulation entry, action;
    private readonly BattleSimulation? borrowed, afterRetreat;
    private readonly string? fixtureName;
    private readonly bool projectileFixture;
    private readonly bool closeShot;

    internal Duel(int seat, string? fixture = null)
    {
        if (seat is not (0 or 1) || fixture != null && !fixture.EndsWith("p" + (seat+1)))
            throw new NotSupportedException("Wrong fixture seat");
        fixtureName = fixture;
        this.seat = seat;
        other = 1-seat;
        projectileFixture = fixture != null;
        closeShot = fixture == "joint_p" + (seat+1);
        FighterDefinition enemy = Candidate.Entry;
        if (fixture != null)
        {
            if (!ReflectionHelperTests.Matrix().Any(item => (string)item[0] == fixture) && !closeShot)
                throw new NotSupportedException("Unmeasured projectile fixture");
            ProjectileDefinition? incoming = closeShot ? new("8100",
                new AttackDefinition(-155, 125, 5, 5, damage: 43, hitstopFrames: 2, hitstunFrames: 10),
                10, lifetimeFrames: 48, interaction: new(reflectable: true, clashesWithProjectiles: false)) : null;
            enemy = ReflectionHelperTests.WithOpponent(fixture, Candidate.Entry, inputShot: incoming).Roster.Fighter(other);
            if (closeShot)
            {
                // The 1005 AIR has no Clsn2. Replace the fixture receiver's local
                // boxes only while the attacking root owns the reaction script.
                var receiver = new FighterDefinition("loan", enemy.Commands,
                    [new MoveDefinition("cast", "press", 1, 3, 60, projectiles: [incoming!],
                        hurtboxTimeline: [new(64, [])])], MovementDefinition.CreateDefault());
                borrowed = Sim(Candidate.Action, receiver);
            }
        }
        BattleSimulation Sim(FighterDefinition zero, FighterDefinition receiver) => new(seat == 0 ? new FightRoster(zero, receiver)
            : new FightRoster(receiver, zero), new StageDefinition(-160, 160, 0, 30));
        entry = Sim(Candidate.Entry, enemy);
        if (seat == 1 && fixture == null)
            afterRetreat = Sim(Candidate.AfterRetreat, enemy);
        action = Sim(Candidate.Action, enemy);
    }

    internal byte[] Save(Checkpoint snapshot) =>
        JsonSerializer.SerializeToUtf8Bytes(new Image(seat, fixtureName, ReflectionSourceTests.Save(snapshot.World), snapshot.Seq));

    internal Checkpoint Load(byte[] bytes)
    {
        var image = JsonSerializer.Deserialize<Image>(bytes)!;
        if (image.Seat != seat || image.Fixture != fixtureName)
            throw new InvalidDataException("Checkpoint belongs to a different duel");
        var result = new Checkpoint(ReflectionSourceTests.Decode(image.World), image.Sequence);
        Validate(result);
        return result;
    }

    private static int Damage(int count, bool guard)
    {
        var d = Data.Damage;
        int units = Math.Max(d.Minimum, d.Base >> count);
        return (units * d.Numerators[guard ? 1 : 0] + d.Denominator-1) / d.Denominator;
    }

    private void Validate(Checkpoint snapshot)
    {
        var (world, q) = snapshot;
        var owner = world.Fighter(seat);
        if (world.StateVersion != BattleState.CurrentStateVersion || world.Round.IsFinished ||
            world.ThrowLock != null || world.PendingThrow != null || world.RoundOutro.IsActive ||
            owner.MaxModeActive || owner.Var9Latch ||
            owner.ReflectionHelper is { } h && (h.Owner != seat || h.SourceMoveId != Special ||
                h.Time > (h.Returning ? Sensor.ReturnFrames : Sensor.ListeningFrames)) ||
            world.Fighter(other).ReflectionHelper != null ||
            q.Received < -1 || q.Landing < -1 ||
            q.Contact == 1 && q.Debit == null ||
            projectileFixture && !closeShot && (q.Bank != null || q.Debit != null || q.Count != 0) ||
            closeShot && q.Guard ||
            q.Received > 0 && Data.Segments.All(s => s.Id != q.Received) ||
            q.Landing >= 0 && (q.Bank != null || q.Debit != null || q.Guard) ||
            q.Latched != (q.Bank?.State == Data.Redirect.Hit || q.Landing == 0) ||
            q.Received == Data.Redirect.TargetId && q.Debit == null && q.Bank == null && q.Landing < 0 ||
            q.Count is < 0 or > 5 || q.Contact < 0 ||
            q.Debit is { } p && (p.Id != Data.Segments[q.Count].Id || p.Target != other || p.Id != q.Received || p.Id != q.HitDef ||
                q.Damage != Damage(q.Count, false) || q.Chip != Damage(q.Count, true) ||
                !p.Guard && p.Low || p.Damage != (p.Guard ? q.Chip : q.Damage) || p.Guard != q.Guard || q.Contact != 1 || q.Bank != null) ||
            q.Bank is { } loan && (loan.Owner != seat || loan.Receiver != other || q.Received != Data.Redirect.TargetId ||
                loan.Age < 1 || loan.Age > (q.Guard ? Data.Redirect.GuardDurations.Sum() : 65) ||
                loan.State == Data.Redirect.Guard["C"] && loan.Age != 1 ||
                q.Count != 5 || world.Fighter(other).PendingReturn != null ||
                (q.Guard ? !Data.Redirect.Guard.ContainsValue(loan.State) : loan.State != Data.Redirect.Hit)) ||
            world.Projectiles.Any(p => p.IsHelperReturn && (p.OwnerFighterId != seat || p.DefinitionOwner != seat ||
                p.SourceMoveId != Special || p.ReflectionCount != 1)))
            throw new InvalidDataException("Inconsistent or unsupported action snapshot");
        if (q.Bank is { } saved)
        {
            var walk = new Sequence(Bank: new Loan(seat, other, saved.State));
            for (int i = 0; i < saved.Age; i++)
                walk = AdvanceBank(walk, walk.Bank!);
            if (walk.Bank != saved)
                throw new InvalidDataException("Borrowed motion is unreachable at this age");
        }
    }

    private static readonly ReflectionHelperProfile Sensor =
        Candidate.Action.FindMoveById(Special)!.Projectiles.Single().ReflectionHelper!;

    internal BattleSimulation ProjectileBank(Sequence q)
    {
        // TargetState runs in actionRun, before the same tick's Helper collision.
        // Resolve the previous debit's recipient before stepping the projectile bank.
        bool incomingLoan = q.Debit?.Id == Data.Redirect.TargetId;
        if (closeShot && incomingLoan && q.Debit!.Guard)
            throw new NotSupportedException("Unmeasured guard and projectile combination");
        return closeShot && (incomingLoan || q.Bank != null) ? borrowed! : action;
    }

    internal (Checkpoint Next, BattleEvent[] Events) Step(Checkpoint snapshot, FrameInput input)
    {
        Validate(snapshot);
        var (world, q) = snapshot;
        var a = world.Fighter(seat);
        var b = world.Fighter(other);
        bool active = a.MoveId == Special;
        if (b.MoveId == Special)
            throw new NotSupportedException("Simultaneous actions require a separate trade contract");
        int tick = a.MoveElapsedFrames + 1;
        var forward = a.Facing == Facing.Right ? InputBits.Right : InputBits.Left;
        var keys = input.ForPlayer(other);
        if (fixtureName != null && keys != ReflectionHelperTests.Input(fixtureName,world.Frame).ForPlayer(other))
            throw new NotSupportedException("Unmeasured fixture input");
        int distance = ((b.PositionX - a.PositionX) * (int)a.Facing).ToIntTruncated();
        if (active && tick == 1 && (closeShot ? distance != 40 :
            projectileFixture ? distance != 220 : distance is not (40 or 230)))
            throw new NotSupportedException("Unproven start spacing");
        // Keep a guarding/borrowed receiver from also walking with the same input.
        bool occupied = !projectileFixture && (active && distance == 40 || q.Bank != null || q.Landing >= 0);
        if (occupied && keys != InputBits.None && keys != forward && keys != (forward | InputBits.Down))
            throw new NotSupportedException("Unexpected input while the target is occupied");
        if (occupied)
            input = other == 0 ? new(input.Frame, 0, input.Player2) : new(input.Frame, input.Player1, 0);
        bool needsAction = active || closeShot && q.Bank != null || a.ReflectionHelper != null ||
            world.Projectiles.Any(p => p.IsHelperReturn) || b.PendingReturn != null;
        var sim = needsAction ? ProjectileBank(q) : entry;
        if (sim == entry && afterRetreat != null && keys == forward &&
            input.Player2 == InputBits.HeavyPunch && b.LogicState == FighterLogicState.Standing &&
            a.LogicState == FighterLogicState.Standing)
            sim = afterRetreat;
        var step = sim.Step(world, input);
        var current = step.State;
        if (current.Fighter(other).MoveId == Special)
            throw new NotSupportedException("Unverified competing action");
        if (world.SuperPause.IsActive || world.ScriptedPause.IsActive)
            return (new(current, q), step.Events.ToArray());

        var actors = current.Fighters.ToArray();
        var redirect = Data.Redirect;
        if (q.Landing >= 0)
        {
            int next = q.Landing + 1;
            q = q with { Landing = next, Received = next >= ClearTargetAt ? 0 : q.Received };
        }
        q = q with { Latched = q.Bank?.State == redirect.Hit };
        if (q.Debit is { } pending)
        {
            if (b.PendingReturn != null || current.Fighter(other).PendingReturn != null ||
                current.Fighter(other).Health != b.Health || current.Fighter(seat).Health != a.Health)
                throw new NotSupportedException("Competing damage to the same root");
            int outcome = pending.Guard ? 1 : 0;
            actors[other] = actors[other] with { Health = b.Health - pending.Damage,
                Power = b.Power + Data.Common.Give[outcome] };
            actors[seat] = actors[seat] with { Power = a.Power + Data.Common.Get[outcome] };
            var rule = Data.Segments.Single(s => s.Id == pending.Id);
            q = q with { Debit = null, Count = q.Count + (rule.Increment ? 1 : 0) };
            if (pending.Id == redirect.TargetId)
            {
                int dest = pending.Guard ? redirect.Guard[pending.Low ? "C" : "S"] : redirect.Hit;
                q = q with { Bank = new Loan(seat, other, dest), Latched = !pending.Guard };
            }
        }
        if (q.Bank is { } bank)
        {
            if (current.Fighter(other).PendingReturn != null)
                throw new NotSupportedException("Return contact during borrowed state");
            q = AdvanceBank(q, bank);
        }

        if (active)
        {
            if (q.Contact > 0)
                q = q with { Contact = q.Contact + 1 };
            if (q.Guard && q.Contact == 3 && q.Bank == null)
                q = q with { Received = 0 };
            if (Segments.TryGetValue(tick, out var segment) && !q.Latched)
            {
                q = q with { HitDef = segment.Id, Damage = Damage(q.Count,false), Chip = Damage(q.Count,true) };
                if (StrikeOverlaps(a, b))
                {
                    if (projectileFixture && !closeShot || q.Bank != null || current.Fighter(other).PendingReturn != null ||
                        segment.Id != Data.Segments[q.Count].Id)
                        throw new NotSupportedException("Unverified contact combination");
                    bool guard = (keys & forward) != 0;
                    var debit = new Pending(segment.Id, other, guard ? q.Chip : q.Damage, guard, (keys & InputBits.Down) != 0);
                    q = q with { Debit = debit, Contact = 1, Received = segment.Id, Guard = guard };
                }
            }
        }
        if (actors[seat].MoveId != Special)
            q = q with { Contact = 0, HitDef = 0, Damage = 0, Chip = 0 };

        var result = new BattleState(current.Frame, actors, current.StateVersion, current.Round, current.Projectiles,
            current.NextProjectileId, current.RoundTimerRemainingFrames, current.PendingThrow, current.ScriptedPause,
            current.ThrowLock, current.SuperPause, current.RoundOutro);
        return (new(result, q), step.Events.ToArray());
    }

    private static bool StrikeOverlaps(FighterState a, FighterState b)
    {
        var box = StrikeBox;
        var attack = a.Facing == Facing.Right
            ? new FixedRect(a.PositionX+box.MinX, a.PositionX+box.MaxX, box.MinY, box.MaxY)
            : new FixedRect(a.PositionX-box.MaxX, a.PositionX-box.MinX, box.MinY, box.MaxY);
        return FighterBoxes.GetHurtboxes(b, Candidate.Entry).Any(attack.Overlaps);
    }

    // All six active Clsn1 rectangles are equal. check_integration.py verifies the AIR.
    private static readonly FixedRect StrikeBox = new(24, 78, 29, 108);

    private static Sequence AdvanceBank(Sequence q, Loan bank)
    {
        var r = Data.Redirect;
        if (bank.State == r.Hit)
        {
            if (bank.Vy > 0 && bank.Height >= 0)
                return q with { Bank = null, Landing = 0 };
            if (bank.Age == r.HitLaunchTime)
                bank = bank with { Vx = r.HitVelocity[0], Vy = r.HitVelocity[1] };
            if (bank.Age >= r.HitLaunchTime)
            {
                decimal vy = bank.Vy + r.Gravity;
                bank = bank with { Vy = vy, Height = bank.Height + vy };
            }
        }
        else
        {
            // 1007 declares standing. The next parent's controller redirects once.
            if (bank.State == r.Guard["C"] && bank.Age > 0)
                bank = new Loan(bank.Owner, bank.Receiver, r.Guard["S"]);
            var spans = r.GuardDurations;
            if (bank.Age == spans.Sum())
                return q with { Bank = null, Received = 0 };
            if (bank.Age >= spans.Take(2).Sum() && bank.Age < spans.Take(4).Sum())
                bank = bank with { Vx = r.GuardVelocity };
        }
        return q with { Bank = bank with { Age = bank.Age + 1, Travel = bank.Travel - bank.Vx } };
    }
}
