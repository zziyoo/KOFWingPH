using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using System.Text.Json.Nodes;
using Xunit.Abstractions;
using NewKOF.BattleCore.Commands;

namespace NewKOF.BattleCore.Tests;

public sealed class R18BSpecialMoveTests
{
    private readonly ITestOutputHelper _output;
    public R18BSpecialMoveTests(ITestOutputHelper output) => _output = output;
    private static string Profile(string mode, string name) => Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "../../../../../data/characters", "terry98-mvp-d-" + mode, name));

    private static FighterDefinition Load(string mode)
    {
        var path = Profile(mode, mode + ".fighter.json");
        Assert.True(File.Exists(path), "Required player profile absent: " + path);
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    private static string Id(int state) => "Terry" + (state < 1200 ? "BurnKnuckle" : "CrackShoot") + state;
    private static InputBits Button(int state) => state switch {
        1100 => InputBits.LightPunch, 1110 => InputBits.HeavyPunch,
        1300 => InputBits.LightKick, _ => InputBits.HeavyKick
    };

    public static IEnumerable<object[]> Slots() =>
        from mode in new[] { "default", "mode2" }
        from state in new[] { 1100, 1110, 1300, 1310 }
        select new object[] { mode, state };

    private static BattleState Step(BattleSimulation sim, BattleState s, int seat, InputBits key = InputBits.None,
        InputBits other = InputBits.None) => sim.Step(s,
            new FrameInput(s.Frame, seat == 0 ? key : other, seat == 1 ? key : other)).State;

    private static BattleState Input(BattleSimulation sim, BattleState s, int seat, int state)
    {
        var back = s.Fighter(seat).Facing == Facing.Right ? InputBits.Left : InputBits.Right;
        s = Step(sim, s, seat, InputBits.Down);
        s = Step(sim, s, seat, InputBits.Down | back);
        return Step(sim, s, seat, back | Button(state));
    }

    [Theory]
    [MemberData(nameof(Slots))]
    public void PhysicalQuarterCircleBackStartsEachAuditedModeSlot(string mode, int state)
    {
        var f = Load(mode);
        var sim = new BattleSimulation(new FightRoster(f, f, usePlayerRecoveryRules: true));
        var s = new BattleState(0, [FighterState.Create(0, 1000, -120, Facing.Right),
            FighterState.Create(1, 1000, 120, Facing.Left)], BattleState.CurrentStateVersion);
        s = Input(sim, s, 0, state);
        Assert.Equal(Id(state), s.Fighter(0).MoveId);
        Assert.Equal(state < 1200 ? 109 : 93, s.Fighter(0).Power);
        var move = f.FindMoveById(Id(state))!;
        Assert.Equal(5, move.ActionBufferFrames);
        Assert.Empty(move.Cancels);
        Assert.NotEmpty(move.Attacks);
        var row = Assert.Single(MoveListBuilder.BuildRows(sim.Roster, 0), r => r.Move == move);
        Assert.Equal(5, row.ActionBufferFrames);
        Assert.NotEmpty(row.FrameData.StrikeWindows);
        Assert.NotEmpty(row.FrameData.StunWindows);
    }

    [Fact]
    public void ExplicitGroundClampPreservesAirQualificationUntilAuthoredLanding()
    {
        var json = JsonNode.Parse(File.ReadAllText(Profile("default", "default.fighter.json")))!;
        var moveJson = json["moves"]!.AsArray().Single(m => (string?)m!["moveId"] == "TerryRisingTackle1200")!;
        moveJson["airMotion"] = JsonNode.Parse("""
            {"takeoffFrame":13,"landingFrame":23,"forwardVelocity":{"numerator":15,"denominator":2},
             "upwardVelocity":{"numerator":4,"denominator":5},"gravity":{"numerator":1,"denominator":5},
             "horizontalRetention":{"numerator":1,"denominator":1},"clampAtGround":true}
            """);
        var loaded = FighterAuthoring.Load(json.ToJsonString());
        Assert.True(loaded.Ok, loaded.Diagnostic?.Reason);
        Assert.Contains("\"clampAtGround\":true", loaded.View!.ToJson());
        var f = FighterDataLoader.Load(json.ToJsonString());
        var sim = new BattleSimulation(new FightRoster(f, f), new StageDefinition(-1000, 1000, 0, 32));
        var actors = new[] { FighterState.Create(0, 1000, -600, Facing.Right), FighterState.Create(1, 1000, 600, Facing.Left) };
        actors[0] = actors[0] with { LogicState = FighterLogicState.Startup, MoveId = "TerryRisingTackle1200",
            MoveStartedFrame = 0, MoveElapsedFrames = 0, PhaseRemainingFrames = 5 };
        var s = new BattleState(0, actors, BattleState.CurrentStateVersion);
        while (s.Fighter(0).MoveElapsedFrames < 22) s = Step(sim, s, 0);
        Assert.Equal(FixedPoint.Zero, s.Fighter(0).PositionY);
        Assert.True(s.Fighter(0).IsAirborne);
        Assert.True(s.Fighter(0).AuthoredAirMotion);
        Assert.True(s.Fighter(0).VelocityY < FixedPoint.Zero);
        s = Step(sim, s, 0);
        Assert.Equal(23, s.Fighter(0).MoveElapsedFrames);
        Assert.False(s.Fighter(0).IsAirborne);
        Assert.Equal(FixedPoint.Zero, s.Fighter(0).VelocityX);
        Assert.Equal(FixedPoint.Zero, s.Fighter(0).VelocityY);
        // Removing the explicit option retains the previous validation contract.
        moveJson["airMotion"]!.AsObject().Remove("clampAtGround");
        Assert.False(FighterAuthoring.Load(json.ToJsonString()).Ok);
    }

    public static IEnumerable<object[]> GroundCases() =>
        from slot in Slots()
        from seat in new[] { 0, 1 }
        from distance in new[] { 40, 110, 400 }
        from guard in new[] { false, true }
        select new object[] { slot[0], slot[1], seat, distance, guard };

    private static BattleState Scene(int distance = 110) => new(0,
        [FighterState.Create(0, 1000, -distance/2, Facing.Right),
         FighterState.Create(1, 1000, distance/2, Facing.Left)], BattleState.CurrentStateVersion);

    private static BattleState Copy(BattleState s, IReadOnlyList<FighterState>? fighters = null,
        SuperPauseState? pause = null) => new(s.Frame, fighters ?? s.Fighters, s.StateVersion,
            round: s.Round, projectiles: s.Projectiles, nextProjectileId: s.NextProjectileId,
            roundTimerRemainingFrames: s.RoundTimerRemainingFrames, pendingThrow: s.PendingThrow,
            scriptedPause: s.ScriptedPause, throwLock: s.ThrowLock, superPause: pause ?? s.SuperPause,
            roundOutro: s.RoundOutro);

    [Theory]
    [MemberData(nameof(GroundCases))]
    public void GroundDistanceHitGuardAndWhiffMirrorMatrix(string mode, int state, int seat, int distance, bool guard)
    {
        var f = Load(mode);
        var sim = new BattleSimulation(new FightRoster(f, f, usePlayerRecoveryRules: true), new StageDefinition(-1000, 1000, 0, 32));
        var s = Input(sim, Scene(distance), seat, state);
        Assert.Equal(Id(state), s.Fighter(seat).MoveId);
        var events = new List<BattleEvent>();
        var back = seat == 0 ? InputBits.Right : InputBits.Left;
        for (int t = 0; t < 180; t++)
        {
            var key = guard ? back : InputBits.None;
            var result = sim.Step(s, new FrameInput(s.Frame, seat == 0 ? InputBits.None : key,
                seat == 1 ? InputBits.None : key));
            s = result.State;
            events.AddRange(result.Events);
            Assert.All(s.Fighters, actor => actor.Validate());
        }
        var contacts = events.Where(e => e.Type is BattleEventType.Hit or BattleEventType.Blocked).ToArray();
        _output.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { mode, state, seat, distance, guard,
            health = s.Fighter(1-seat).Health, power = s.Fighter(seat).Power,
            contacts = contacts.Select(e => new { e.Frame, e.Type, e.Amount }) }));
        if (distance == 400)
        {
            Assert.Empty(contacts);
            Assert.Equal(1000, s.Fighter(1-seat).Health);
            Assert.Equal(state < 1200 ? 109 : 93, s.Fighter(seat).Power);
        }
        else
        {
            Assert.NotEmpty(contacts);
            Assert.All(contacts, e => Assert.Equal(guard ? BattleEventType.Blocked : BattleEventType.Hit, e.Type));
            Assert.True(s.Fighter(1-seat).Health < 1000);
            if (state < 1200) Assert.Single(contacts);
        }
        Assert.All(s.Fighters, actor => Assert.False(actor.IsInMove));
    }

    public static IEnumerable<object[]> MirrorSlots() =>
        from slot in Slots() from seat in new[] { 0, 1 }
        select new object[] { slot[0], slot[1], seat };

    [Theory]
    [MemberData(nameof(MirrorSlots))]
    public void IndependentWhiffTrajectoryLandingAndFrameData(string mode, int state, int seat)
    {
        var f = Load(mode);
        var move = f.FindMoveById(Id(state))!;
        var (takeoff, landing, total, start, active, recovery, distance) = state switch {
            1100 => (13, 23, 41, 13, 10, 18, 75.0),
            1110 => (17, 36, 56, 17, 19, 20, 180.5),
            1300 => (7, 25, 38, 5, 12, 21, 79.0),
            _ => (11, 35, 48, 9, 20, 19, 136.0)
        };
        var data = MoveFrameData.From(move);
        Assert.Equal((start, active, recovery, total), (data.StartupFrames, data.ActiveFrames, data.RecoveryFrames, data.TotalFrames));
        Assert.All(data.StunWindows, w => Assert.Equal(18, w.BlockstunFrames));
        var sim = new BattleSimulation(new FightRoster(f, f), new StageDefinition(-1000, 1000, 0, 32));
        var s = Input(sim, Scene(1400), seat, state);
        var origin = s.Fighter(seat).PositionX;
        var binding = SpriteBinding.Parse(File.ReadAllText(Profile(mode, "binding.json")), "terry98-mvp-d-"+mode);
        int sampled = 0;
        while (s.Fighter(seat).IsInMove)
        {
            var actor = s.Fighter(seat);
            Assert.Equal(sampled, actor.MoveElapsedFrames);
            Assert.Equal(sampled >= takeoff && sampled < landing, actor.AuthoredAirMotion);
            Assert.Equal(sampled >= start && sampled < start+active, FighterBoxes.GetActiveHitboxes(actor, f).Count > 0);
            Assert.True(actor.PositionY >= FixedPoint.Zero);
            if (sampled == takeoff) Assert.Equal(state switch {1100 => .8, 1110 => 1.8, 1300 => 6, _ => 7.5}, actor.PositionY.ToDouble(), 3);
            if (sampled == landing)
            {
                Assert.Equal(FixedPoint.Zero, actor.PositionY);
                Assert.Equal(FixedPoint.Zero, actor.VelocityX);
                Assert.Equal(FixedPoint.Zero, actor.VelocityY);
                var resolved = binding.ResolveMoveClip("", actor.MoveId, actor.LogicState.ToString(), sampled);
                Assert.Equal(state+5, binding.Clips[resolved.Clip].Action);
            }
            sampled++;
            s = Step(sim, s, seat);
        }
        Assert.Equal(total, sampled);
        Assert.InRange(Math.Abs((s.Fighter(seat).PositionX-origin).ToDouble()), distance-.002, distance+.002);
        _output.WriteLine($"state={state} mode={mode} seat={seat} total={sampled} landing={landing} displacement={distance}");
    }

    [Theory]
    [MemberData(nameof(MirrorSlots))]
    public void NormalCancelAndCrossedSideInputUseCurrentFacing(string mode, int state, int seat)
    {
        var f = Load(mode);
        var sim = new BattleSimulation(new FightRoster(f, f));
        foreach (bool crossed in new[] {false, true})
        {
            var actors = Scene(300).Fighters.ToArray();
            if (crossed)
                actors = actors.Select(a => a with {PositionX = -a.PositionX, Facing = a.Facing == Facing.Left ? Facing.Right : Facing.Left}).ToArray();
            var jab = f.FindMoveById("TerryStandLightPunch205")!;
            actors[seat] = actors[seat] with {LogicState = FighterLogicState.Startup, MoveId = jab.MoveId,
                MoveStartedFrame = 0, MoveElapsedFrames = 0, PhaseRemainingFrames = jab.StartupFrames};
            var s = Input(sim, new BattleState(0, actors, BattleState.CurrentStateVersion), seat, state);
            for (int t = 0; t < 5 && s.Fighter(seat).MoveId != Id(state); t++) s = Step(sim, s, seat);
            Assert.Equal(Id(state), s.Fighter(seat).MoveId);
            Assert.Equal(state < 1200 ? 109 : 93, s.Fighter(seat).Power);
            Assert.Empty(f.FindMoveById(Id(state))!.Cancels);
        }
    }

    [Theory]
    [MemberData(nameof(MirrorSlots))]
    public void FlightHitstopSuperPauseMaxFreezeAndSnapshotReplay(string mode, int state, int seat)
    {
        var f = Load(mode);
        var stage = new StageDefinition(-1000, 1000, 0, 32);
        var roster = new FightRoster(f, f, usePlayerRecoveryRules: true);
        var sim = new BattleSimulation(roster, stage);
        var original = Input(sim, Scene(1400), seat, state);
        var move = f.FindMoveById(Id(state))!;
        while (original.Fighter(seat).MoveElapsedFrames < move.AirMotion!.TakeoffFrame) original = Step(sim, original, seat);
        for (int kind = 0; kind < 3; kind++)
        {
            var actors = original.Fighters.ToArray();
            if (kind == 0) actors[seat] = actors[seat] with {HitstopRemainingFrames = 3};
            if (kind == 2)
            {
                var burst = f.FindMoveById("TerryMaxActivate750")!;
                actors[1-seat] = actors[1-seat] with {LogicState = FighterLogicState.Startup, MoveId = burst.MoveId,
                    MoveStartedFrame = original.Frame-1, MoveElapsedFrames = 0, PhaseRemainingFrames = burst.StartupFrames, Power = 2000};
            }
            var s = Copy(original, actors, kind == 1 ? new SuperPauseState(1-seat, 3, 0) : null);
            var snapshot = Copy(s);
            var replay = new BattleSimulation(roster, stage);
            for (int t = 0; t < 140; t++)
            {
                var input = FrameInput.Empty(s.Frame);
                var a = sim.Step(s, input);
                var b = replay.Step(snapshot, input);
                Assert.Equal(a.State.Fighters, b.State.Fighters);
                Assert.Equal(a.State.Projectiles, b.State.Projectiles);
                Assert.Equal(a.Events, b.Events);
                if (t < 3)
                {
                    Assert.Equal(original.Fighter(seat).PositionX, a.State.Fighter(seat).PositionX);
                    Assert.Equal(original.Fighter(seat).PositionY, a.State.Fighter(seat).PositionY);
                    Assert.Equal(original.Fighter(seat).MoveElapsedFrames, a.State.Fighter(seat).MoveElapsedFrames);
                }
                s = a.State; snapshot = b.State;
            }
            Assert.False(s.Fighter(seat).IsInMove);
            Assert.Equal(state < 1200 ? 109 : 93, s.Fighter(seat).Power);
        }
    }

    public static IEnumerable<object[]> CornerCases() =>
        from slot in MirrorSlots() from guard in new[] {false, true}
        select new object[] {slot[0], slot[1], slot[2], guard};

    [Theory]
    [MemberData(nameof(CornerCases))]
    public void BothWallContactsPushWithoutEscapingFixedScreen(string mode, int state, int seat, bool guard)
    {
        var f = Load(mode);
        var sim = new BattleSimulation(new FightRoster(f, f, usePlayerRecoveryRules: true), new StageDefinition(-235, 235, 0, 32));
        var actors = new[] {FighterState.Create(0, 1000, seat == 0 ? 205 : -235, Facing.Right),
            FighterState.Create(1, 1000, seat == 0 ? 235 : -205, Facing.Left)};
        var s = Input(sim, new BattleState(0, actors, BattleState.CurrentStateVersion), seat, state);
        var events = new List<BattleEvent>();
        for (int t = 0; t < 180; t++)
        {
            var back = guard ? seat == 0 ? InputBits.Right : InputBits.Left : InputBits.None;
            var r = sim.Step(s, new FrameInput(s.Frame, seat == 0 ? InputBits.None : back, seat == 1 ? InputBits.None : back));
            s = r.State; events.AddRange(r.Events);
            Assert.All(s.Fighters, a => Assert.InRange(a.PositionX.ToDouble(), -235, 235));
        }
        Assert.Contains(events, e => e.Type == (guard ? BattleEventType.Blocked : BattleEventType.Hit));
        Assert.DoesNotContain(events, e => e.Type == (guard ? BattleEventType.Hit : BattleEventType.Blocked));
        Assert.True(s.Fighter(1-seat).Health < 1000);
        Assert.False(s.Fighter(seat).IsInMove);
        Assert.InRange(Math.Abs((s.Fighter(0).PositionX-s.Fighter(1).PositionX).ToDouble()), 30, 470);
    }

    [Theory]
    [MemberData(nameof(MirrorSlots))]
    public void RealActiveBoxesHitAnAirborneTargetAndKeepSpecialRecoveryRules(string mode, int state, int seat)
    {
        var f = Load(mode);
        var sim = new BattleSimulation(new FightRoster(f, f, usePlayerRecoveryRules: true));
        var move = f.FindMoveById(Id(state))!;
        var actors = Scene().Fighters.ToArray();
        int sign = seat == 0 ? 1 : -1;
        actors[seat] = actors[seat] with {PositionX = FixedPoint.Zero, LogicState = FighterLogicState.Startup,
            MoveId = move.MoveId, MoveStartedFrame = 0, MoveElapsedFrames = move.StartupFrames-1, PhaseRemainingFrames = 1};
        actors[1-seat] = actors[1-seat] with {PositionX = FixedPoint.FromInt((state < 1200 ? 40 : -35)*sign),
            PositionY = FixedPoint.FromInt(25), VelocityY = FixedPoint.Zero, JumpKind = JumpKind.HighJump,
            LogicState = FighterLogicState.Airborne};
        var s = new BattleState(30, actors, BattleState.CurrentStateVersion);
        var r = sim.Step(s, FrameInput.Empty(s.Frame));
        Assert.Contains(r.Events, e => e.Type == BattleEventType.Hit && e.MoveId == move.MoveId);
        var target = r.State.Fighter(1-seat);
        Assert.True(target.Health < 1000);
        Assert.Equal(FighterLogicState.AirHitstun, target.LogicState);
        Assert.False(target.IsInAirTech);
        Assert.NotNull(target.LaunchReaction);
        Assert.False(Assert.Single(move.Attacks.Select(a => a.ForceKnockdown).Distinct()));
        Assert.All(move.Attacks, a => Assert.False(a.UniversalFollowUp));
    }

    [Theory]
    [MemberData(nameof(MirrorSlots))]
    public void TakingACounterHitInterruptsFlightAndDiscardsRemainingAuthoredMotion(string mode, int state, int seat)
    {
        var f = Load(mode);
        var strike = new MoveDefinition("Interrupt", "Interrupt", 1, 2, 4, attacks: [
            new AttackDefinition(0, 65, 180, 150, damage: 25, hitstunFrames: 12, blockstunFrames: 10,
                launchVelocityX: 2, launchVelocityY: 7, knockdownFrames: 12, wakeupFrames: 8, hitstopFrames: 2,
                forceKnockdown: true)]);
        var enemy = new FighterDefinition("TestInterrupt", [new CommandDefinition("Interrupt", [], InputBits.LightPunch)], [strike]);
        var roster = seat == 0 ? new FightRoster(f, enemy, usePlayerRecoveryRules: true) : new FightRoster(enemy, f, usePlayerRecoveryRules: true);
        var sim = new BattleSimulation(roster);
        var move = f.FindMoveById(Id(state))!;
        var actors = Scene(110).Fighters.ToArray();
        actors[seat] = actors[seat] with {LogicState = FighterLogicState.Active, MoveId = move.MoveId,
            MoveStartedFrame = 0, MoveElapsedFrames = move.AirMotion!.TakeoffFrame,
            PhaseRemainingFrames = move.StartupFrames+move.ActiveFrames-move.AirMotion.TakeoffFrame,
            PositionY = FixedPoint.FromInt(3), VelocityX = FixedPoint.FromInt(seat == 0 ? 8 : -8),
            VelocityY = FixedPoint.FromInt(1), AuthoredAirMotion = true};
        actors[1-seat] = actors[1-seat] with {LogicState = FighterLogicState.Active, MoveId = strike.MoveId,
            MoveStartedFrame = 0, MoveElapsedFrames = 1, PhaseRemainingFrames = 2};
        var s = new BattleState(30, actors, BattleState.CurrentStateVersion);
        var r = sim.Step(s, FrameInput.Empty(s.Frame));
        Assert.Contains(r.Events, e => e.Type == BattleEventType.Hit && e.MoveId == "Interrupt");
        Assert.False(r.State.Fighter(seat).IsInMove);
        Assert.False(r.State.Fighter(seat).AuthoredAirMotion);
        Assert.Equal(FighterLogicState.AirHitstun, r.State.Fighter(seat).LogicState);
        Assert.Equal(975, r.State.Fighter(seat).Health);
        s = r.State;
        for (int t = 0; t < 140; t++)
        {
            s = Step(sim, s, seat);
            Assert.NotEqual(move.MoveId, s.Fighter(seat).MoveId);
        }
        Assert.False(s.Fighter(seat).IsAirborne);
    }

    [Fact]
    public void BindingPreservesExplicitOwnerBindingForMovingFlames()
    {
        const string json = """
            {"schemaVersion":2,"visualId":"Probe","scale":1,
             "clips":{"flame":{"action":1101,"clock":"phase","loop":true}},
             "effects":{"Flight":[{"tick":13,"clip":"flame","duration":10,"followOwner":true}]}}
            """;
        var binding = SpriteBinding.Parse(json, "Probe");
        var effect = Assert.Single(binding.EffectsFor("Flight"));
        var encoded = System.Text.Json.JsonSerializer.Serialize(effect,
            new System.Text.Json.JsonSerializerOptions {PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase});
        Assert.Contains("\"followOwner\":true", encoded);
    }

    [Fact]
    public void BoundEffectSamplesOwnerPositionClockAndInterruptionWithoutChangingBattleState()
    {
        var effect = new SpriteEffectBinding(13, "flame", 3, -2, 1, 1, 5, 10, false, null, FollowOwner: true);
        var owner = FighterState.Create(0, 1000, 50, Facing.Right) with {
            LogicState = FighterLogicState.Active, MoveId = "Flight", MoveStartedFrame = 4,
            MoveElapsedFrames = 15, PhaseRemainingFrames = 8, AuthoredAirMotion = true,
            PositionY = FixedPoint.FromInt(2), HitstopRemainingFrames = 3 };
        Assert.Equal(new OwnerEffectSample(2, 53, 4, Facing.Right), effect.SampleOwner(owner, "Flight", 4));
        var moved = owner with {PositionX = 70, Facing = Facing.Left, MoveElapsedFrames = 16};
        Assert.Equal(new OwnerEffectSample(3, 67, 4, Facing.Left), effect.SampleOwner(moved, "Flight", 4));
        Assert.Equal(effect.SampleOwner(owner, "Flight", 4), effect.SampleOwner(owner, "Flight", 4));
        Assert.Null(effect.SampleOwner(owner with {MoveElapsedFrames = 23}, "Flight", 4));
        Assert.Null(effect.SampleOwner(owner with {MoveId = "Other"}, "Flight", 4));
        Assert.Null(effect.SampleOwner(owner with {MoveStartedFrame = 9}, "Flight", 4));
        Assert.Null((effect with {FollowOwner = false}).SampleOwner(owner, "Flight", 4));
        owner.Validate();
    }

    [Theory]
    [MemberData(nameof(MirrorSlots))]
    public void FiveFramePreinputDoesNotCreateAnEarlySpecialCancel(string mode, int state, int seat)
    {
        var f = Load(mode);
        var sim = new BattleSimulation(new FightRoster(f, f), new StageDefinition(-1000, 1000, 0, 32));
        var move = f.FindMoveById(Id(state))!;
        foreach (int remaining in new[] {6, 12})
        {
            // After the three-sample motion, six remaining ticks is within the five-tick queue; twelve is outside.
            int elapsed = move.TotalFrames-remaining;
            var s = Input(sim, Scene(1400), seat, state);
            while (s.Fighter(seat).MoveElapsedFrames < elapsed) s = Step(sim, s, seat);
            int originalStart = s.Fighter(seat).MoveStartedFrame;
            s = Input(sim, s, seat, state);
            Assert.Equal(originalStart, s.Fighter(seat).MoveStartedFrame);
            bool restarted = false;
            for (int t = 0; t < 30; t++)
            {
                s = Step(sim, s, seat);
                if (s.Fighter(seat).MoveId == move.MoveId && s.Fighter(seat).MoveStartedFrame > originalStart)
                {
                    Assert.True(t >= remaining-4, "Preinput bypassed natural recovery");
                    restarted = true;
                    break;
                }
            }
            Assert.Equal(remaining == 6, restarted);
        }
    }

    [Theory]
    [MemberData(nameof(Slots))]
    public void GroundReactionClipsRespectLowPunchAndHighKickHitDefinitions(string mode, int state)
    {
        var binding = SpriteBinding.Parse(File.ReadAllText(Profile(mode, "binding.json")), "terry98-mvp-d-"+mode);
        Assert.Equal(state < 1200 ? "stage23_waveLow_initial" : "stage23_standing_initial",
            binding.ResolveHitReaction(Id(state), 0)!.Value.Clip);
        Assert.Equal("stage23_crouching_initial", binding.ResolveHitReaction(Id(state), 0, crouching: true)!.Value.Clip);
    }

    [Theory]
    [InlineData("default", 0)]
    [InlineData("default", 1)]
    [InlineData("mode2", 0)]
    [InlineData("mode2", 1)]
    public void StrongCrackShootCanCrossACrouchingOpponentAndNextInputUsesTheNewSide(string mode, int seat)
    {
        var f = Load(mode);
        var sim = new BattleSimulation(new FightRoster(f, f, usePlayerRecoveryRules: true));
        var s = Scene(40);
        var back = seat == 0 ? InputBits.Left : InputBits.Right;
        s = Step(sim, s, seat, InputBits.Down, InputBits.Down);
        s = Step(sim, s, seat, InputBits.Down | back, InputBits.Down);
        s = Step(sim, s, seat, back | InputBits.HeavyKick, InputBits.Down);
        Assert.Equal(Id(1310), s.Fighter(seat).MoveId);
        while (s.Fighter(seat).IsInMove)
        {
            _output.WriteLine($"t={s.Fighter(seat).MoveElapsedFrames} x={s.Fighter(seat).PositionX.ToDouble()} y={s.Fighter(seat).PositionY.ToDouble()} targetX={s.Fighter(1-seat).PositionX.ToDouble()} target={s.Fighter(1-seat).LogicState}");
            s = Step(sim, s, seat, other: InputBits.Down);
        }
        for (int t = 0; t < 3; t++) s = Step(sim, s, seat, other: InputBits.Down);
        // At t16 the fixed-point path is 36.000137 high. Its hurtboxes separate
        // one tick before the float32 reference's touching edge (100 / 36 final X).
        Assert.Equal(seat == 0 ? 102.5 : -102.5, s.Fighter(seat).PositionX.ToDouble(), 3);
        Assert.Equal(seat == 0 ? 33.5 : -33.5, s.Fighter(1-seat).PositionX.ToDouble(), 3);
        Assert.True(seat == 0 ? s.Fighter(seat).PositionX > s.Fighter(1-seat).PositionX
            : s.Fighter(seat).PositionX < s.Fighter(1-seat).PositionX);
        Assert.Equal(seat == 0 ? Facing.Left : Facing.Right, s.Fighter(seat).Facing);
        s = Input(sim, s, seat, 1100);
        Assert.Equal(Id(1100), s.Fighter(seat).MoveId);
    }

    [Theory]
    [MemberData(nameof(Slots))]
    public void CounterContactsUseEachSourcePayloadInsteadOfTheNormalDamage(string mode, int state)
    {
        var f = Load(mode);
        var move = f.FindMoveById(Id(state))!;
        var targetMove = f.FindMoveById("TerryStandHeavyKick240")!;
        var actors = Scene().Fighters.ToArray();
        actors[0] = actors[0] with {PositionX = FixedPoint.Zero, LogicState = FighterLogicState.Startup,
            MoveId = move.MoveId, MoveStartedFrame = 0, MoveElapsedFrames = move.StartupFrames-1, PhaseRemainingFrames = 1};
        actors[1] = actors[1] with {PositionX = FixedPoint.FromInt(state < 1200 ? 40 : -35),
            LogicState = FighterLogicState.Startup, MoveId = targetMove.MoveId, MoveStartedFrame = 0,
            MoveElapsedFrames = 0, PhaseRemainingFrames = targetMove.StartupFrames};
        var s = new BattleState(30, actors, BattleState.CurrentStateVersion);
        var sim = new BattleSimulation(new FightRoster(f, f, usePlayerRecoveryRules: true));
        var r = sim.Step(s, FrameInput.Empty(s.Frame));
        int expected = state switch {1100 => 177, 1110 => 230, 1300 => 77, _ => 84};
        Assert.Equal(expected, Assert.Single(r.Events, e => e.Type == BattleEventType.Hit).Amount);
        Assert.Equal(1000-expected, r.State.Fighter(1).Health);
    }
}
