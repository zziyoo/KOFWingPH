using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Tests;
using Xunit;
using static CloneZero.Audit.RouteFixture;

namespace CloneZero.Audit;

public class IntegratedReplay
{
    [Theory]
    [InlineData("23x")]
    [InlineData("6x")]
    [InlineData("hit")]
    [InlineData("block")]
    [InlineData("guard215")]
    [InlineData("six_cancel")]
    public void MirroredCancelAndRecognitionReplay(string label)
    {
        var sample = Read("state1000-joint.json")["controls"]!.AsArray()
            .Single(s => (string?)s!["scenario"]!["name"] == "mirror_" + label)!;
        var changes = sample["changes"]!.AsArray();
        var last = changes.Last()!;
        int end = (int)last[0]!;
        var duel = new Duel(1);
        var s = Start((int)sample["startX"]![0]!, (int)sample["startX"]![1]!, 1);
        for (int t = 0; t < end; t++)
        {
            s = Advance(duel, s, Input(sample,t), () => new Duel(1));
            var actual = s.World.Fighter(1);
            var row = changes.Last(c => (int)c![0]! <= t+1)!;
            string? expected = (int)row[1]! switch {
                1000 => Special, 260 => "CloneZero2000Special260", 400 => Candidate.Diagonal,
                0 or 10 or 11 => null, var id => Source(id)
            };
            Assert.True(expected == actual.MoveId, $"{label} rel{t+1}: {expected} vs {actual.MoveId}");
        }
        Assert.Equal(end-1,s.World.Fighter(1).MoveStartedFrame);
        Assert.Equal((int)last[2]!,s.World.Fighter(1).Power);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SameTickBorrowAndReflection(int seat)
    {
        string name = "joint_p" + (seat+1);
        var doc = Read("state1000-joint.json");
        var sample = doc["cases"]![seat]!;
        Assert.Equal(seat, (int)sample["seat"]!);
        Assert.Equal(212, sample["frames"]!.AsArray().Count);
        var labels = doc["fields"]!.AsArray().Select(x => (string)x!).ToArray();
        var duel = new Duel(seat,name);
        var s = seat == 0 ? Start(-70,-30,0) : Start(30,70,1);
        var fired = new HashSet<int>();
        foreach (var row in sample["frames"]!.AsArray())
        {
            var (world, q) = s;
            int t = world.Frame;
            var a = world.Fighter(seat);
            var b = world.Fighter(1-seat);
            int Expected(string key) => (int)row![Array.IndexOf(labels,key)]!;
            void Check(string key, int actual)
            {
                int expected = Expected(key);
                Assert.True(expected == actual, $"{name} rel{t} {key}: {expected} vs {actual}");
            }
            Assert.Equal(Expected("aState") == 1000, a.MoveId == Special);
            if (a.MoveId == Special) Check("aTime", a.MoveElapsedFrames + 1);
            Check("aPower", a.Power);
            Check("bLife", b.Health);
            Check("bPower", b.Power);
            Check("received", q.Received);
            Check("stateOwner", (q.Bank?.Owner ?? 1-seat)+1);
            if (q.Bank is { } loan)
            {
                Check("bState", loan.State);
                Check("bTime", loan.Age);
                Assert.Null(b.PendingReturn);
            }
            Check("v9", q.Latched ? 1 : 0);
            Check("v6", q.Count);
            Check("hitDef", q.HitDef);
            Check("contact", q.Contact);
            bool helperPresent = row![Array.IndexOf(labels,"hState")]!.ToString() != "";
            Assert.Equal(helperPresent, a.ReflectionHelper != null);
            if (a.ReflectionHelper is { } h)
            {
                Check("hState", h.Returning ? 9001 : 9000);
                Check("hTime", h.Time);
                Assert.Equal(seat, h.Owner);
            }
            var shot = sample["projectiles"]![t]!.AsArray();
            if (shot.Count == 0)
                Assert.Empty(world.Projectiles);
            else
            {
                var p = Assert.Single(world.Projectiles);
                Assert.Equal((int)shot[0]!, 56+p.OwnerFighterId);
                Assert.Equal((int)shot[1]!, int.Parse(p.TypeId));
                Assert.Equal((int)shot[2]! * (int)shot[3]!, p.VelocityX.ToIntTruncated());
                Assert.Equal(p.OwnerFighterId,p.DefinitionOwner);
                if (p.IsHelperReturn)
                {
                    fired.Add(p.ProjectileId);
                    Assert.Equal(seat,p.OwnerFighterId);
                    Assert.Equal(111L,p.DynamicDamagePayload);
                }
            }
            var input = JointInput(sample,seat,name,t);
            s = Advance(duel,s,input,() => new Duel(seat,name));
        }
        Assert.Single(fired);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FreezeAfterOverrideBeforeSpawn(int seat)
    {
        string name = "joint_p" + (seat+1);
        var sample = Read("state1000-joint.json")["cases"]![seat]!;
        var duel = new Duel(seat,name);
        var s = seat == 0 ? Start(-70,-30,0) : Start(30,70,1);
        for (int t = 0; t < 38; t++) s = duel.Step(s, JointInput(sample,seat,name,t)).Next;
        var world = s.World;
        Assert.Equal(0, world.Fighter(seat).ReflectionHelper!.Time);
        Assert.NotNull(s.Seq.Bank);
        var frozen = new BattleState(world.Frame, world.Fighters, world.StateVersion,
            projectiles: world.Projectiles, nextProjectileId: world.NextProjectileId,
            scriptedPause: new ScriptedPauseState(1,0,true));
        var after = Advance(duel,s with { World = frozen },FrameInput.Empty(38),() => new Duel(seat,name));
        Assert.Equal(s.Seq, after.Seq);
        Assert.Equal(world.Fighter(seat).ReflectionHelper, after.World.Fighter(seat).ReflectionHelper);
        Assert.Empty(after.World.Projectiles);
        var fired = Advance(duel,after,FrameInput.Empty(39),() => new Duel(seat,name));
        var shot = Assert.Single(fired.World.Projectiles);
        Assert.Equal(seat,shot.OwnerFighterId);
        Assert.Equal(seat,fired.Seq.Bank!.Owner);
        Assert.Equal(world.NextProjectileId,shot.ProjectileId);
    }

    [Fact]
    public void IdenticalGuardWindowCrossesNearPunchThresholdOnlyForSecondSeat()
    {
        var sample = Read("state1000-joint.json")["controls"]!.AsArray()
            .Single(s => (string?)s!["scenario"]!["name"] == "mirror_block")!;
        var unadjusted = RouteTests.Replay(Candidate.Entry,sample,6);
        Assert.Equal(Source(215),unadjusted.Fighter(1).MoveId);
        Assert.Equal(210,(int)sample["changes"]![1]![1]!);
        var first = RouteTests.Replay(Candidate.Entry,RouteTests.Control("block"),6);
        Assert.Equal(Source(215),first.Fighter(0).MoveId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ReplayFromUnpaidFinalHitAndCompareLocalReceiver(int seat)
    {
        string name = "joint_p" + (seat+1);
        var sample = Read("state1000-joint.json")["cases"]![seat]!;
        var tape = Enumerable.Range(0,212).Select(t => JointInput(sample,seat,name,t)).ToArray();
        var duel = new Duel(seat,name);
        var s = seat == 0 ? Start(-70,-30,0) : Start(30,70,1);
        foreach (var input in tape.Take(37)) s = duel.Step(s,input).Next;
        Assert.NotNull(s.Seq.Debit);
        var pendingBank = duel.ProjectileBank(s.Seq).Roster;
        Assert.Empty(FighterBoxes.GetHurtboxes(s.World.Fighter(1-seat),pendingBank.Fighter(1-seat)));
        Assert.Throws<NotSupportedException>(() => duel.Step(s, new FrameInput(37,
            seat == 1 ? InputBits.LightPunch : 0, seat == 0 ? InputBits.LightPunch : 0)));
        var fresh = new Duel(seat,name);
        var replay = fresh.Load(duel.Save(s));
        foreach (var input in tape.Skip(37))
        {
            var live = duel.Step(s,input);
            var again = fresh.Step(replay,input);
            Assert.Equal(live.Events,again.Events);
            s = live.Next;
            replay = again.Next;
            Assert.Equal(duel.Save(s),fresh.Save(replay));
            if (s.World.Frame != 38) continue;

            // A miss alone cannot distinguish the two banks at this spacing.
            // Inspect the very roster used by the projectile pass.
            var target = s.World.Fighter(1-seat);
            var borrowed = duel.ProjectileBank(s.Seq).Roster;
            Assert.Same(Candidate.Action,borrowed.Fighter(seat));
            Assert.Empty(FighterBoxes.GetHurtboxes(target,borrowed.Fighter(1-seat)));
            var local = duel.ProjectileBank(new Sequence()).Roster;
            Assert.NotEmpty(FighterBoxes.GetHurtboxes(target,local.Fighter(1-seat)));
        }
        Assert.Null(replay.Seq.Bank);
        Assert.Equal(0,replay.Seq.Received);
        Assert.Equal(1333,replay.World.Fighter(1-seat).Health);
    }

    [Fact]
    public void RejectTamperedBanksAndCompetingActions()
    {
        var sample = Read("state1000.json")["cases"]![0]!;
        var duel = new Duel(0);
        var start = Start(-70,-30,0);
        var s = start;
        for (int t = 0; t < 37; t++) s = duel.Step(s, Input(sample,t)).Next;
        Assert.NotNull(s.Seq.Debit);
        void Reject(Sequence q) =>
            Assert.Throws<InvalidDataException>(() => duel.Load(duel.Save(s with { Seq = q })));
        Reject(s.Seq with { Debit = s.Seq.Debit! with { Target = 0 } });
        Reject(s.Seq with { Debit = null });
        Reject(s.Seq with { Debit = s.Seq.Debit! with { Damage = 111 } });
        Reject(s.Seq with { Damage = 111, Debit = s.Seq.Debit! with { Damage = 111 } });
        s = duel.Step(s, Input(sample,37)).Next;
        Assert.NotNull(s.Seq.Bank);
        Reject(s.Seq with { Bank = s.Seq.Bank! with { Owner = 1 } });
        Reject(s.Seq with { Bank = s.Seq.Bank! with { State = 1502 } });
        Reject(s.Seq with { Bank = s.Seq.Bank! with { Age = 0 } });
        Reject(s.Seq with { Bank = s.Seq.Bank! with { Height = -5 } });
        Reject(s.Seq with { Bank = null });
        Assert.Throws<NotSupportedException>(() => duel.Step(s, new FrameInput(38, 0, InputBits.LightPunch)));
        Assert.Throws<InvalidDataException>(() => new Duel(1).Load(duel.Save(s)));
        Assert.Throws<InvalidDataException>(() => new Duel(0,"repeat_p1").Load(duel.Save(s)));
        Assert.Throws<NotSupportedException>(() => new Duel(0, "re_reflect_p1"));
        var clash = Read("state1000.json")["clashes"]![0]!;
        var trade = start;
        for (int t = 0; t < 12; t++) trade = duel.Step(trade, Input(clash,t)).Next;
        Assert.Throws<NotSupportedException>(() => duel.Step(trade, Input(clash,12)));
    }

    private static FrameInput Input(JsonNode sample, int t)
    {
        var windows = sample["scenario"]!["inputs"]!.AsArray();
        InputBits Keys(int side) => windows.Where(w => (int)w!["seat"]! == side &&
            t >= (int)w["startRS2"]! && t < (int)w["startRS2"]! + (int)w["lenRS2"]!)
            .Aggregate(InputBits.None, (bits,w) => bits | RouteTests.Keys(w!));
        return new FrameInput(t, Keys(0), Keys(1));
    }

    private static FrameInput JointInput(JsonNode sample, int seat, string name, int t)
    {
        var motion = Input(sample,t);
        var enemy = ReflectionHelperTests.Input(name,t);
        return seat == 0 ? new FrameInput(t,motion.Player1,enemy.Player2)
            : new FrameInput(t,enemy.Player1,motion.Player2);
    }

    private static Checkpoint Start(int x, int y, int seat, int hp = 1500) => new(new BattleState(0, [
        FighterState.Create(0, seat == 0 ? 1500 : hp, x, x < y ? Facing.Right : Facing.Left),
        FighterState.Create(1, seat == 1 ? 1500 : hp, y, x < y ? Facing.Left : Facing.Right)
    ], BattleState.CurrentStateVersion), new());

    private static Checkpoint Advance(Duel duel, Checkpoint s, FrameInput input, Func<Duel> recreate)
    {
        var (next, events) = duel.Step(s, input);
        var fresh = recreate();
        var restored = fresh.Load(duel.Save(s));
        var replay = fresh.Step(restored, input);
        Assert.Equal(events, replay.Events);
        Assert.Equal(duel.Save(next), duel.Save(replay.Next));
        return next;
    }

    public static IEnumerable<object[]> Samples() => Read("state1000.json")["cases"]!.AsArray()
        .Select(s => new object[] { (string)s!["scenario"]!["name"]! });

    [Theory, MemberData(nameof(Samples))]
    public void SixSegmentsAcrossSeatsAndSides(string name)
    {
        var sample = Read("state1000.json")["cases"]!.AsArray().Single(c => (string?)c!["scenario"]!["name"] == name)!;
        int seat = (int)sample["scenario"]!["inputs"]![0]!["seat"]!;
        var s = Start((int)sample["startX"]![0]!, (int)sample["startX"]![1]!, seat);
        var duel = new Duel(seat);
        var lines = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "state1000.csv"));
        var header = lines.First().Split(',');
        foreach (string line in lines.Where(l => l.StartsWith(name + ",")))
        {
            var cells = line.Split(',');
            string Value(string key) => cells[Array.IndexOf(header, key)];
            int t = int.Parse(Value("rel"));
            void Check(string key, decimal actual)
            {
                string expected = Value(key);
                Assert.True(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture) == actual,
                    $"{name} rel{t} {key}: {expected} vs {actual}");
            }
            var (world, q) = s;
            var a = world.Fighter(seat);
            var b = world.Fighter(1-seat);
            Assert.Equal(t, world.Frame);
            Assert.Equal(Value("aState") == "1000", a.MoveId == Special);
            if (a.MoveId == Special) Check("aTime", a.MoveElapsedFrames + 1);
            Check("aPower", a.Power);
            Check("bPower", b.Power);
            Check("bLife", b.Health);
            Check("hitDef", q.HitDef);
            Check("damage", q.Damage);
            Check("guardDamage", q.Chip);
            Check("contact", q.Contact);
            Check("hit", q.Guard ? 0 : q.Contact);
            Check("guarded", q.Guard ? q.Contact : 0);
            Check("v6", q.Count);
            Check("v9", q.Latched ? 1 : 0);
            Check("shake", q.Debit == null ? 0 : 1);
            Check("received", q.Received);
            Assert.Equal(Value("target") == Value("bId"), q.Received > 0);
            Check("stateOwner", (q.Bank?.Owner ?? 1-seat) + 1);
            if (q.Bank is { } loan)
            {
                Check("bState", loan.State);
                Check("bTime", loan.Age);
                Check("bVx", loan.Vx);
                Check("bVy", loan.Vy);
                Check("bY", loan.Height);
                Check("bX", (int)sample["startX"]![1-seat]! + (int)a.Facing * loan.Travel);
                Check("bCtrl", 0);
            }
            if (q.Landing >= 0)
            {
                int body = Duel.Data.Observed.LandingReaction.Last(x => x[0] <= q.Landing)[1];
                Check("bState", body);
                Check("bCtrl", body == 0 ? 1 : 0);
            }
            Assert.Equal(Value("hState") == "9000", a.ReflectionHelper != null);
            if (a.ReflectionHelper is { } h)
            {
                Check("hTime", h.Time);
                Check("hX", h.X.ToIntTruncated());
                Check("hFacing", (int)h.Facing);
                Assert.Equal(seat, h.Owner);
                Assert.False(h.Returning);
            }
            Assert.Empty(world.Projectiles);
            s = Advance(duel, s, Input(sample,t), () => new Duel(seat));
        }
        Assert.Equal((int)sample["frames"]!, s.World.Frame);
    }

    [Theory, MemberData(nameof(ReflectionHelperTests.Matrix), MemberType = typeof(ReflectionHelperTests))]
    public void NativeMotionWithProjectileFixture(string name)
    {
        int seat = name.EndsWith("p1") ? 0 : 1;
        var duel = new Duel(seat, name);
        var s = Start(-110,110,seat,1000);
        var sample = Read("state1000.json")["cases"]!.AsArray().Single(c =>
            (string?)c!["scenario"]!["name"] == (seat == 0 ? "cz1000_p1_right_whiff" : "cz1000_p2_left_whiff"))!;
        int seen = 0;
        foreach (var row in ReflectionHelperTests.Cases.GetProperty(name).GetProperty("frames").EnumerateArray())
        {
            int t = row[0].GetInt32();
            if (t == 34 && name.StartsWith("pause"))
                s = s with { World = ReflectionHelperTests.Copy(s.World, new SuperPauseState(1-seat,4,4)) };
            var world = s.World;
            Assert.Equal(t, world.Frame);
            Assert.Equal(row[3].GetInt32(), world.SuperPause.RemainingFrames);
            Assert.Equal(row[4][7].GetInt32(), world.Fighter(seat).Power);
            Assert.Equal(row[5][7].GetInt32(), world.Fighter(1-seat).Power);
            Assert.Equal(row[5][6].GetInt32(), world.Fighter(1-seat).Health);
            Assert.Equal(row[9].GetArrayLength(), world.Projectiles.Count);
            ReflectionHelperTests.CompareFrame(name, seat, world, row, Special);
            Assert.Null(s.Seq.Bank);
            Assert.Equal(0, s.Seq.Count);
            if (world.Fighter(seat).ReflectionHelper is { Returning: true, Time: 0 }) seen++;
            var input = JointInput(sample,seat,name,t);
            s = Advance(duel, s, input, () => new Duel(seat,name));
        }
        Assert.Equal(name.StartsWith("strike") ? 0 : 1, seen);
    }
}
