using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using Xunit.Abstractions;

namespace NewKOF.BattleCore.Tests;

public sealed class CloneZeroAirComboTests(ITestOutputHelper output)
{
    private const string N250 = "CloneZero2000Normal250";
    private const string N255 = "CloneZero2000Normal255";
    private const string N230 = "CloneZero2000Normal230";
    private const string N640 = "CloneZero2000Normal640";

    private static readonly string RepoRoot = FindRepoRoot();

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "tools", "CloneZero", "build_clone_zero.py")))
                return dir.FullName;
            dir = dir.Parent!;
        }
        return AppContext.BaseDirectory;
    }

    private static FighterDefinition Zero() => FighterDataLoader.Load(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17", "CloneZero2000.json")),
        "CloneZero2000");

    private static string BundlePath =>
        Path.Combine(AppContext.BaseDirectory, "data", "clone-zero-air-combo-native.json");

    public sealed record FrameRow(
        int f, int p1st, int p1tm, double p1x, double p1y, int p1hp, int p1spt, int p1pw, int p1v9,
        int p2st, int p2tm, double p2x, double p2y, int p2lf, int p2sh, string? p2stt);

    private sealed record ReplayCase(string Name, string Kind, JsonElement Root, List<FrameRow> Frames);

    private static List<ReplayCase> LoadReplayCases()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(BundlePath));
        var list = new List<ReplayCase>();
        foreach (var item in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var rows = item.GetProperty("frames").EnumerateArray().Select(el => new FrameRow(
                el.GetProperty("f").GetInt32(),
                el.GetProperty("p1st").GetInt32(), el.GetProperty("p1tm").GetInt32(),
                el.GetProperty("p1x").GetDouble(), el.GetProperty("p1y").GetDouble(),
                el.GetProperty("p1hp").GetInt32(), el.GetProperty("p1spt").GetInt32(),
                el.GetProperty("p1pw").GetInt32(), el.GetProperty("p1v9").GetInt32(),
                el.GetProperty("p2st").GetInt32(), el.GetProperty("p2tm").GetInt32(),
                el.GetProperty("p2x").GetDouble(), el.GetProperty("p2y").GetDouble(),
                el.GetProperty("p2lf").GetInt32(), el.GetProperty("p2sh").GetInt32(),
                el.TryGetProperty("p2stt", out var stt) && stt.ValueKind == JsonValueKind.String ? stt.GetString() : null
            )).ToList();
            list.Add(new ReplayCase(item.GetProperty("case").GetString()!,
                item.GetProperty("kind").GetString()!, item.Clone(), rows));
        }
        return list;
    }

    public static IEnumerable<object[]> BundleNames() =>
        LoadReplayCases().Select(c => new object[] { c.Name });

    private static InputBits MapButton(string b) => b switch
    {
        "x" => InputBits.LightPunch,
        "y" => InputBits.HeavyPunch,
        "a" => InputBits.LightKick,
        "b" => InputBits.HeavyKick,
        "left" => InputBits.Left,
        "right" => InputBits.Right,
        "up" => InputBits.Up,
        "down" => InputBits.Down,
        _ => throw new InvalidOperationException($"Unknown probe button {b}"),
    };

    private static (List<(int Seat, int Start, int Len, InputBits Bits)> Windows, BattleSimulation Sim, BattleState State)
        SetupReplay(ReplayCase rc, bool outro = false)
    {
        var def = Zero();
        var sim = new BattleSimulation(new FightRoster(def, def),
            new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000), FixedPoint.Zero, FixedPoint.Zero),
            playRoundEndOutro: outro);
        var stage = rc.Root.GetProperty("stage");
        var scenario = rc.Root.GetProperty("scenario");
        var windows = new List<(int, int, int, InputBits)>();
        foreach (var w in scenario.GetProperty("inputs").EnumerateArray())
        {
            InputBits bits = InputBits.None;
            foreach (var b in w.GetProperty("buttons").EnumerateArray())
                bits |= MapButton(b.GetString()!);
            windows.Add((w.GetProperty("seat").GetInt32(), w.GetProperty("startRS2").GetInt32(),
                w.GetProperty("lenRS2").GetInt32(), bits));
        }
        int p1X = (int)Math.Round(stage.GetProperty("p1_x").GetDouble());
        int p2X = (int)Math.Round(stage.GetProperty("p2_x").GetDouble());
        int p1Life = rc.Root.GetProperty("p1Life0").GetInt32();
        int p2Life = rc.Root.GetProperty("p2Life0").GetInt32();
        int initPw = scenario.TryGetProperty("p1Power", out var pw) ? pw.GetInt32() : 0;
        var p1 = FighterState.Create(0, 1500, p1X, Facing.Right) with { Health = p1Life, Power = initPw };
        var p2 = FighterState.Create(1, 1500, p2X, Facing.Left) with { Health = p2Life };
        var state = new BattleState(0, [p1, p2], BattleState.CurrentStateVersion);
        return (windows, sim, state);
    }

    private static (InputBits P1, InputBits P2) BitsAt(
        List<(int Seat, int Start, int Len, InputBits Bits)> windows, int rel)
    {
        InputBits b0 = InputBits.None, b1 = InputBits.None;
        foreach (var (seat, start, len, bits) in windows)
            if (rel >= start && rel < start + len)
            {
                if (seat == 0) b0 |= bits; else b1 |= bits;
            }
        return (b0, b1);
    }

    [Fact]
    public void MoveDataMatchesSourceHitDefCmdAndSuperPauseContract()
    {
        var def = Zero();
        var m250 = def.FindMoveById(N250)!;
        var m255 = def.FindMoveById(N255)!;
        var m230 = def.FindMoveById(N230)!;
        var m640 = def.FindMoveById(N640)!;

        Assert.Equal("jCD", m250.CommandId);
        Assert.True((m250.AllowedFrom & MoveAllowedStates.Standing) != 0);
        Assert.True((m250.AllowedFrom & MoveAllowedStates.Crouching) != 0);
        Assert.False((m250.AllowedFrom & MoveAllowedStates.Airborne) != 0);
        Assert.Equal((9, 7, 36), (m250.StartupFrames, m250.ActiveFrames, m250.RecoveryFrames));
        Assert.Null(m250.GuardCancel);
        Assert.Equal(0, m250.PowerCost);
        Assert.Empty(m250.Cancels);
        Assert.All(m250.Attacks, a =>
        {
            Assert.Equal(250, a.SourceHitDefId);
            Assert.True(a.RequiresVar9Clear);
            Assert.True(a.ForceKnockdown);
            Assert.True(a.LaunchReaction?.AirCombo == true);
            Assert.Equal((10, 0), (a.ResolveMeleeHitstop(false).AttackerFrames, a.ResolveMeleeHitstop(false).DefenderFrames));
            Assert.Equal((10, 9), (a.ResolveMeleeHitstop(true).AttackerFrames, a.ResolveMeleeHitstop(true).DefenderFrames));
            Assert.Equal(22, a.BlockstunFrames);
            Assert.Equal(166, a.GetPowerHit);
            Assert.Equal(20, a.GivePowerHit);
        });
        Assert.Equal(21, m250.Attacks[0].DynamicDamage!.NormalBase);
        Assert.Equal(24, m250.Attacks[0].DynamicDamage!.CounterBase);

        Assert.Equal("gcCD", m255.CommandId);
        Assert.Equal((8, 6, 30), (m255.StartupFrames, m255.ActiveFrames, m255.RecoveryFrames));
        Assert.NotNull(m255.GuardCancel);
        Assert.Equal(1000, m255.GuardCancel!.PowerCost);
        Assert.True(m255.GuardCancel.AllowDuringBlockShake);
        Assert.Equal(0, m255.PowerCost); // Cost comes solely from guardCancel (source PowerAdd once at Time=0).
        Assert.Equal(0, m255.PowerCostInMaxMode ?? 0);
        Assert.NotNull(m255.SuperPause);
        Assert.Equal((10, 10), (m255.SuperPause!.TimeFrames, m255.SuperPause.MoveTimeFrames));
        var win = Assert.Single(m255.InvulnerabilityWindows);
        Assert.Equal((0, 12, HitImmunity.All), (win.FirstFrame, win.LastFrame, win.Immunity));
        Assert.Empty(m255.Cancels);
        Assert.All(m255.Attacks, a =>
        {
            Assert.Equal(255, a.SourceHitDefId);
            Assert.True(a.RequiresVar9Clear);
            Assert.True(a.LaunchReaction?.AirCombo == true);
            Assert.Equal(0, a.DynamicDamage!.NormalBase);
            Assert.Equal(0, a.DynamicDamage.CounterBase);
            Assert.Equal(166, a.GetPowerHit);
            Assert.Equal((10, 0), (a.ResolveMeleeHitstop(false).AttackerFrames, a.ResolveMeleeHitstop(false).DefenderFrames));
        });

        Assert.True(m230.Attacks[0].LaunchReaction?.AirCombo == true);
        Assert.True(m640.Attacks[0].LaunchReaction?.AirCombo == true);
        Assert.Equal((10, 0), (m230.Attacks[0].ResolveMeleeHitstop(false).AttackerFrames, m230.Attacks[0].ResolveMeleeHitstop(false).DefenderFrames));
        Assert.Equal((10, 0), (m640.Attacks[0].ResolveMeleeHitstop(false).AttackerFrames, m640.Attacks[0].ResolveMeleeHitstop(false).DefenderFrames));
    }

    [Fact]
    public void SharedChordJcdSelectsGround250Crouch250AndAir640Never255()
    {
        var def = Zero();
        const InputBits cd = InputBits.HeavyPunch | InputBits.HeavyKick;

        foreach (bool crouch in new[] { false, true })
        {
            var sim = new BattleSimulation(new FightRoster(def, def));
            var state = new BattleState(0, [
                FighterState.Create(0, 1500, -70, Facing.Right) with
                { LogicState = crouch ? FighterLogicState.Crouching : FighterLogicState.Standing },
                FighterState.Create(1, 1500, -20, Facing.Left)], BattleState.CurrentStateVersion);
            var input = cd | (crouch ? InputBits.Down : InputBits.None);
            state = sim.Step(state, new FrameInput(0, input, InputBits.None)).State;
            Assert.Equal(N250, state.Fighter(0).MoveId);
        }

        // Airborne same chord enters 640, not 250.
        var airSim = new BattleSimulation(new FightRoster(def, def));
        var airState = new BattleState(0, [
            FighterState.Create(0, 1500, -70, Facing.Right) with
            { LogicState = FighterLogicState.Airborne, PositionY = FixedPoint.FromInt(60), JumpKind = JumpKind.HighJump },
            FighterState.Create(1, 1500, -20, Facing.Left)], BattleState.CurrentStateVersion);
        airState = airSim.Step(airState, new FrameInput(0, cd, InputBits.None)).State;
        Assert.Equal(N640, airState.Fighter(0).MoveId);

        // gcCD candidates never start 255 through ordinary selection.
        Assert.All(def.FindMoves("gcCD"), m => Assert.NotNull(m.GuardCancel));
        Assert.Null(EligibleOrdinary255(def));
    }

    private static MoveDefinition? EligibleOrdinary255(FighterDefinition def) =>
        def.FindMoves("gcCD").FirstOrDefault(m => m.GuardCancel is null);

    [Theory]
    [InlineData(28, 14, FighterLogicState.Running)]
    [InlineData(13, 22, FighterLogicState.Running)]
    [InlineData(13, 23, FighterLogicState.RunStop)]
    public void GroundCdUsesExistingRunCancelRoute(int forwardHold, int chordFrame, FighterLogicState preChord)
    {
        FighterDefinition zero = Zero();
        var sim = new BattleSimulation(new FightRoster(zero, zero));
        var state = new BattleState(0, [FighterState.Create(0, 1500, -70, Facing.Right),
            FighterState.Create(1, 1500, 275, Facing.Left)], BattleState.CurrentStateVersion);
        for (int frame = 0; frame < chordFrame; frame++)
        {
            InputBits input = frame == 5 || frame >= 8 && frame < 8 + forwardHold
                ? InputBits.Right : InputBits.None;
            state = sim.Step(state, new FrameInput(frame, input, InputBits.None)).State;
        }
        Assert.Equal(preChord, state.Fighter(0).LogicState);
        InputBits cd = InputBits.HeavyPunch | InputBits.HeavyKick;
        if (chordFrame < 8 + forwardHold)
            cd |= InputBits.Right;
        var started = sim.Step(state, new FrameInput(state.Frame, cd, InputBits.None));
        Assert.Equal(N250, started.State.Fighter(0).MoveId);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    public void GuardCancelReadsPowerBeforeBlockRewardOnFirstShakeTick(bool crouching, int defender)
    {
        for (int power = 979; power <= 1000; power++)
        {
            foreach (int edge in new[] { 13, 14, 22, 23 })
            {
                var (state, started) = PlayGuardCancel(power, edge, crouching, defender);
                bool expected = edge == 13 ? power >= 1000 : edge <= 22 && power >= 980;
                Assert.True(started == expected,
                    $"seat={defender}, crouching={crouching}, power={power}, chord={edge}: 255={started}, frame={state.Frame}");
                Assert.Equal(power + 20 - (expected ? 1000 : 0), state.Fighter(defender).Power);
                Assert.Equal(1500, state.Fighter(defender).Health);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrecontactGuardChordDoesNotStartGroundCd(bool crouching)
    {
        var (state, started) = PlayGuardCancel(1000, 12, crouching, defender: 0);
        Assert.False(started);
        Assert.Equal(1500, state.Fighter(0).Health);
        Assert.Equal(1020, state.Fighter(0).Power);
    }

    [Theory]
    [InlineData(true, 54, N640)]
    [InlineData(false, 44, N640)]
    [InlineData(false, 44, "CloneZero2000Normal610")]
    public void AirAttacksLandWhenSharedFixedPointIntegrationCrossesGround(bool hit, int landingFrame,
        string moveId)
    {
        ReplayCase replay = LoadReplayCases().Single(c => c.Name == "hit_640");
        var (windows, sim, state) = SetupReplay(replay);
        if (!hit)
            state = new BattleState(0, [state.Fighter(0), state.Fighter(1) with { PositionX = 140 }], state.StateVersion);
        output.WriteLine("rs2,state,hitstop,yRaw,vyRaw");
        for (int rel = 0; rel <= landingFrame + 5; rel++)
        {
            FighterState actor = state.Fighter(0);
            output.WriteLine($"{rel},{actor.LogicState},{actor.HitstopRemainingFrames},{actor.PositionY.RawValue},{actor.VelocityY.RawValue}");
            if (rel == landingFrame - 1)
            {
                Assert.Equal(moveId, actor.MoveId);
                Assert.Equal(396, actor.PositionY.RawValue);
                Assert.True(AirborneMovement.Integrate(actor.PositionX, actor.PositionY, actor.VelocityX,
                    actor.VelocityY, Zero().Movement.JumpGravity, velocityBeforeGravity: true).Landed);
            }
            if (rel == landingFrame)
            {
                Assert.Equal(FighterLogicState.Landing, actor.LogicState);
                Assert.Equal(FixedPoint.Zero, actor.PositionY);
                Assert.Equal(5, actor.StunRemainingFrames);
            }
            var (p1, p2) = BitsAt(windows, rel);
            if (moveId != N640)
                p1 &= ~InputBits.HeavyKick;
            state = sim.Step(state, new FrameInput(rel, p1, p2)).State;
        }
    }

    [Fact]
    public void GuardCancelCannotUseProjectileBlockRewardBeforeFirstShakeAction()
    {
        FighterDefinition zero = Zero();
        var hit = new AttackDefinition(FixedPoint.Zero, FixedPoint.Zero, 14, 14, blockstunFrames: 22,
            hitstopFrames: 9, givePowerGuard: 20);
        var sim = new BattleSimulation(new FightRoster(zero, ProjectileShooter(hit)));
        var state = new BattleState(0,
            [FighterState.Create(0, 1500, -70, Facing.Right) with { Power = 980 },
             FighterState.Create(1, 1500, -10, Facing.Left)], BattleState.CurrentStateVersion,
            projectiles: [new ProjectileState(1, 1, "TestShot", "Shoot", -70, 35, FixedPoint.Zero,
                FixedPoint.Zero, 30, Facing.Left)], nextProjectileId: 2);
        var guard = sim.Step(state, new FrameInput(0, InputBits.Left, InputBits.None));
        Assert.Contains(guard.Events, e => e.Type == BattleEventType.ProjectileBlocked);

        var chord = InputBits.Left | InputBits.HeavyPunch | InputBits.HeavyKick;
        var rejected = sim.Step(guard.State, new FrameInput(1, chord, InputBits.None));
        Assert.Equal(FighterLogicState.Blockstun, rejected.State.Fighter(0).LogicState);
        Assert.Equal(1000, rejected.State.Fighter(0).Power);
    }

    [Fact]
    public void AirComboWakeupProtectsExitAndNextTwoCollisionSteps()
    {
        ReplayCase replay = LoadReplayCases().Single(c => c.Name == "ac_250_far_hit");
        var (windows, original, state) = SetupReplay(replay);
        while (state.Frame < 105)
        {
            var (p1, p2) = BitsAt(windows, state.Frame);
            state = original.Step(state, new FrameInput(state.Frame, p1, p2)).State;
        }
        FighterState victim = state.Fighter(1);
        Assert.Equal(LaunchReactionPhase.AirCombo5120, victim.LaunchReaction?.Phase);
        Assert.Equal(27, victim.LaunchReaction?.Ticks);
        var hit = new AttackDefinition(FixedPoint.Zero, FixedPoint.Zero, 24, 24, damage: 10);
        var roster = new FightRoster(ProjectileShooter(hit), Zero());
        var sim = new BattleSimulation(roster, original.Stage);
        var restored = new BattleSimulation(roster, original.Stage);
        state = new BattleState(state.Frame, [state.Fighter(0), victim], state.StateVersion, state.Round,
            [new ProjectileState(1, 0, "TestShot", "Shoot", victim.PositionX, 35, FixedPoint.Zero,
                FixedPoint.Zero, 30, Facing.Right)], nextProjectileId: 2);

        for (int offset = 0; offset < 3; offset++)
        {
            FrameInput input = FrameInput.Empty(state.Frame);
            var next = sim.Step(state, input);
            Assert.Equal(victim.Health, next.State.Fighter(1).Health);
            Assert.Equal(2 - offset, next.State.Fighter(1).RecoveryProtectionRemainingFrames);
            Assert.Equal(next.State.Fighter(1), restored.Step(state, input).State.Fighter(1));
            state = next.State;
        }
        var vulnerable = sim.Step(state, FrameInput.Empty(state.Frame));
        Assert.Contains(vulnerable.Events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal(victim.Health - 10, vulnerable.State.Fighter(1).Health);
    }

    private static FighterDefinition ProjectileShooter(AttackDefinition hit) => new("Shooter",
        [new CommandDefinition("ShotCommand", [], InputBits.LightPunch)],
        [new MoveDefinition("Shoot", "ShotCommand", 1, 1, 1,
            projectiles: [new ProjectileDefinition("TestShot", hit, FixedPoint.Zero)])]);

    [Fact]
    public void AirComboProfilesCannotEnterProjectileRoutes()
    {
        var profile = Zero().FindMoveById(N250)!.Attacks[0].LaunchReaction!;
        var gravity = FixedPoint.FromFraction(2, 5);
        var hit = new AttackDefinition(FixedPoint.Zero, FixedPoint.Zero, 10, 10,
            launchVelocityX: 4, launchVelocityY: 5, knockdownFrames: 29, wakeupFrames: 27,
            launchGravity: gravity, forceKnockdown: true);
        var direct = new AttackDefinition(FixedPoint.Zero, FixedPoint.Zero, 10, 10,
            launchVelocityX: 4, launchVelocityY: 5, knockdownFrames: 29, wakeupFrames: 27, launchGravity: gravity,
            launchReaction: profile, forceKnockdown: true);
        var box = new FixedRect(0, 20, 0, 20);

        Assert.Throws<ArgumentException>(() => new ProjectileDefinition("TestShot", direct, FixedPoint.Zero));
        Assert.Throws<ArgumentException>(() => new ProjectileHitSpan(1, 2, box, direct));
        Assert.Throws<ArgumentException>(() => new ProjectileHitSpan(1, 2, box, hit,
            launchGravity: gravity, launchReaction: profile));
        Assert.Throws<ArgumentException>(() => new ProjectileHitSpan(1, 2, box, hit,
            launchGravity: gravity, airLaunchReaction: profile));
    }

    [Theory]
    [InlineData(LaunchReactionPhase.AirCombo231)]
    [InlineData(LaunchReactionPhase.AirCombo232)]
    [InlineData(LaunchReactionPhase.AirCombo5120)]
    public void LaterSuperPauseFreezesAirComboAndRestoresWithSameClock(LaunchReactionPhase phase)
    {
        ReplayCase replay = LoadReplayCases().Single(c => c.Name == "ac_250_far_hit");
        var (windows, sim, state) = SetupReplay(replay);
        while (state.Fighter(1).LaunchReaction?.Phase != phase && state.Frame < 110)
        {
            var (p1, p2) = BitsAt(windows, state.Frame);
            state = sim.Step(state, new FrameInput(state.Frame, p1, p2)).State;
        }
        FighterState victim = state.Fighter(1);
        Assert.Equal(phase, victim.LaunchReaction?.Phase);
        var paused = new BattleState(state.Frame, [state.Fighter(0), victim], state.StateVersion,
            state.Round, state.Projectiles, state.NextProjectileId, state.RoundTimerRemainingFrames,
            superPause: new SuperPauseState(0, 3, 3));
        var (_, restored, _) = SetupReplay(replay);
        BattleState resumed = paused;
        for (int i = 0; i < 3; i++)
        {
            FrameInput input = FrameInput.Empty(paused.Frame);
            paused = sim.Step(paused, input).State;
            resumed = restored.Step(resumed, input).State;
            Assert.Equal(victim.LaunchReaction, paused.Fighter(1).LaunchReaction);
            Assert.Equal(victim.PositionX, paused.Fighter(1).PositionX);
            Assert.Equal(victim.PositionY, paused.Fighter(1).PositionY);
            Assert.Equal(paused.Fighter(1), resumed.Fighter(1));
        }
        var next = sim.Step(paused, FrameInput.Empty(paused.Frame)).State.Fighter(1);
        Assert.NotEqual(victim.LaunchReaction, next.LaunchReaction);
    }

    private static (BattleState State, bool Started) PlayGuardCancel(int power, int edge, bool crouching, int defender)
    {
        FighterDefinition zero = Zero();
        var sim = new BattleSimulation(new FightRoster(zero, zero),
            new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000), FixedPoint.Zero, FixedPoint.Zero));
        var state = new BattleState(0,
            [FighterState.Create(0, 1500, -70, Facing.Right) with { Power = defender == 0 ? power : 0 },
             FighterState.Create(1, 1500, -10, Facing.Left) with { Power = defender == 1 ? power : 0 }],
            BattleState.CurrentStateVersion);
        bool started = false;
        for (int frame = 0; frame <= 23; frame++)
        {
            InputBits guard = frame >= (crouching ? 0 : 10)
                ? defender == 0 ? InputBits.Left : InputBits.Right : InputBits.None;
            if (crouching)
                guard |= InputBits.Down;
            if (frame == edge)
                guard |= InputBits.HeavyPunch | InputBits.HeavyKick;
            InputBits attack = frame is 5 or 6 ? InputBits.HeavyKick : InputBits.None;
            if (frame == 13)
                Assert.Equal(power, state.Fighter(defender).BlockShakeEntryPower);
            var input = defender == 0 ? new FrameInput(frame, guard, attack) : new FrameInput(frame, attack, guard);
            var result = sim.Step(state, input);
            if (frame == 13 && edge == 13)
            {
                var restored = new BattleSimulation(sim.Roster, sim.Stage);
                Assert.Equal(result.State.Fighter(defender), restored.Step(state, input).State.Fighter(defender));
            }
            Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.MoveStarted && e.MoveId == N250);
            state = result.State;
            started |= state.Fighter(defender).MoveId == N255;
            if (started)
                break;
        }
        return (state, started);
    }

    [Theory]
    [MemberData(nameof(BundleNames))]
    public void LocalSimulationReplaysNativeFramesForAllBundleCases(string name)
    {
        var rc = LoadReplayCases().Single(c => c.Name == name);
        var def = Zero();
        var (windows, sim, state) = SetupReplay(rc);
        var byRel = rc.Frames.ToDictionary(r => r.f);
        int maxRel = rc.Frames.Max(r => r.f);
        int minP2Health = state.Fighter(1).Health;
        int maxLocalPower = state.Fighter(0).Power, minLocalPower = state.Fighter(0).Power;
        bool ever255 = false, everBlockstun = false, everAirCombo = false;
        var localVar9 = new List<int>();
        bool prevLatch = state.Fighter(0).Var9Latch;
        int last255Frame = -1, lastTrace255Frame = -1;
        int trace52First = rc.Frames.Where(r => r.p1st == 52).Select(r => (int?)r.f).Min() ?? int.MaxValue;
        int trace640Count = rc.Frames.Count(r => r.p1st == 640);
        int localAirAttackCount = 0;

        for (int rel = 0; rel <= maxRel; rel++)
        {
            Assert.True(byRel.ContainsKey(rel), $"bundle missing contiguous frame {rel}");
            var row = byRel[rel];
            foreach (var f in state.Fighters) f.Validate();
            FighterState lp1 = state.Fighter(0), lp2 = state.Fighter(1);

            if (lp1.Var9Latch != (row.p1v9 != 0))
                Assert.Fail($"{name} rel {rel}: Var9Latch {lp1.Var9Latch} != trace v9 {row.p1v9}");
            Assert.Equal(row.p1spt, state.SuperPause.RemainingFrames);

            minP2Health = Math.Min(minP2Health, lp2.Health);
            maxLocalPower = Math.Max(maxLocalPower, lp1.Power);
            minLocalPower = Math.Min(minLocalPower, lp1.Power);
            if (lp1.MoveId == N255) { ever255 = true; last255Frame = rel; }
            if (row.p1st == 255) lastTrace255Frame = rel;
            if (lp2.LogicState == FighterLogicState.Blockstun) everBlockstun = true;
            if (row.p2st is 150 or 152)
            {
                Assert.Equal(FighterLogicState.Blockstun, lp2.LogicState);
                Assert.Equal(row.p2sh, lp2.HitstopRemainingFrames);
            }

            // P1 move clock parity: 230/250/255 exact; 640 has a pre-existing 1-frame AirAttack landing offset.
            if (lp1.IsInMove && lp1.MoveId is { } mv && mv.Length >= 3)
            {
                int stateNo = int.Parse(mv[^3..]);
                if (stateNo is 230 or 250 or 255)
                {
                    Assert.True(row.p1st == stateNo, $"{name} rel {rel}: local {stateNo} vs trace {row.p1st}");
                    Assert.Equal(lp1.MoveElapsedFrames + 1, row.p1tm);
                    Assert.Equal(row.p1hp, lp1.HitstopRemainingFrames);
                }
                else if (stateNo == 640)
                {
                    localAirAttackCount++;
                    if (rel != trace52First)
                        Assert.Equal(640, row.p1st);
                }
            }

            if (lp2.LaunchReaction is { Profile.AirCombo: true } r)
            {
                everAirCombo = true;
                int expectedNativeState = r.Phase switch
                {
                    LaunchReactionPhase.AirCombo231 => 231,
                    LaunchReactionPhase.AirCombo232 => 232,
                    LaunchReactionPhase.AirCombo5120 => 5120,
                    _ => throw new InvalidOperationException("Unexpected AirCombo phase"),
                };
                Assert.True(row.p2st == expectedNativeState,
                    $"{name} rel {rel}: local {r.Phase}[{r.Ticks}] vs trace state {row.p2st} tm={row.p2tm}");
                Assert.Equal(row.p2tm, r.Ticks);
                Assert.Equal(0, lp2.HitstopRemainingFrames);
                Assert.True(Math.Abs(lp2.PositionX.ToDouble() - row.p2x) < 0.05,
                    $"{name} rel {rel}: P2 x {lp2.PositionX.ToDouble()} vs trace {row.p2x}");
                Assert.True(Math.Abs(lp2.PositionY.ToDouble() - (-row.p2y)) < 0.05,
                    $"{name} rel {rel}: P2 y {lp2.PositionY.ToDouble()} vs trace {-row.p2y}");
                int expectedStun = r.Phase switch
                {
                    LaunchReactionPhase.AirCombo232 => 30 - r.Ticks,
                    LaunchReactionPhase.AirCombo5120 => 28 - r.Ticks,
                    _ => 0,
                };
                Assert.Equal(expectedStun, lp2.StunRemainingFrames);
                Assert.Equal(FighterLogicState.Knockdown == lp2.LogicState,
                    r.Phase == LaunchReactionPhase.AirCombo232);
                // Native trace writes life delta on the following before-command row.
                if (byRel.TryGetValue(rel + 1, out var nextRow))
                    Assert.Equal(nextRow.p2lf, lp2.Health);

                // 231/232/5120 carry NotHitBy SCA in source.
                Assert.True(BattleSimulation.IsMoveInvulnerable(def, lp2, HitImmunity.Strike));
                Assert.True(BattleSimulation.IsMoveInvulnerable(def, lp2, HitImmunity.Projectile));
                Assert.True(BattleSimulation.IsMoveInvulnerable(def, lp2, HitImmunity.Throw));
            }
            else if (row.p2st is 231 or 232 or 5120)
            {
                Assert.Fail($"{name} rel {rel}: trace P2 in {row.p2st} tm={row.p2tm} but local has no AirCombo reaction ({lp2.LogicState})");
            }

            if (prevLatch != lp1.Var9Latch) { localVar9.Add(rel); prevLatch = lp1.Var9Latch; }

            var (b0, b1) = BitsAt(windows, rel);
            state = sim.Step(state, new FrameInput(state.Frame, b0, b1)).State;
        }

        // Local var(9) frame timeline (ignoring initial 0) must match the trace's nonzero onset exactly.
        var traceLatchOnsets = new List<int>();
        for (int i = 1; i < rc.Frames.Count; i++)
            if ((rc.Frames[i - 1].p1v9 != 0) != (rc.Frames[i].p1v9 != 0))
                traceLatchOnsets.Add(rc.Frames[i].f);
        Assert.Equal(traceLatchOnsets, localVar9);

        if (name == "hit_250")
            Assert.True(minP2Health < rc.Root.GetProperty("p2Life0").GetInt32());

        if (rc.Kind == "air_combo_replay")
        {
            Assert.True(everAirCombo, $"{name} never produced an AirCombo reaction");
            Assert.Equal(rc.Root.GetProperty("p2Life0").GetInt32() - rc.Root.GetProperty("damage").GetInt32(), minP2Health);
            Assert.Null(state.Fighter(0).MoveId);
            Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
            Assert.Equal(FighterLogicState.Standing, state.Fighter(1).LogicState);
        }
        else if (rc.Kind == "guard_cancel_255")
        {
            var run255 = rc.Root.GetProperty("p1Run255");
            if (run255.ValueKind == JsonValueKind.Object)
            {
                Assert.True(ever255, $"{name} expected 255 but never entered");
                int first255 = run255.GetProperty("first").GetInt32();
                Assert.Equal(first255, rc.Frames.First(r => r.p1st == 255).f);
                Assert.Equal(lastTrace255Frame, last255Frame);
                int initPower = rc.Root.GetProperty("scenario").GetProperty("p1Power").GetInt32();
                Assert.Equal(initPower - 1000 + 20, rc.Frames[first255].p1pw);
                // Local entry snapshot pays 1000 once (Power at first255 snapshot == initial +20 -1000).
                // Run a fresh check of Power at exact snapshot first255:
                var (w2, s2, st2) = SetupReplay(rc);
                for (int rel = 0; rel < first255; rel++)
                {
                    var (b0, b1) = BitsAt(w2, rel);
                    st2 = s2.Step(st2, new FrameInput(st2.Frame, b0, b1)).State;
                }
                Assert.Equal(initPower - 1000 + 20, st2.Fighter(0).Power);
                // Final settled meter matches native net total: initial +20 block givepower -1000 cost +166 getpower = initial + 86.
                Assert.Equal(initPower + 20 - 1000 + 166, state.Fighter(0).Power);
                Assert.Equal(rc.Frames.Last().p1pw, state.Fighter(0).Power);
            }
            else
            {
                Assert.False(ever255, $"{name} rejection case entered 255");
                int initPower = rc.Root.GetProperty("scenario").GetProperty("p1Power").GetInt32();
                Assert.True(minLocalPower >= initPower, $"Power dropped on rejected GC: min {minLocalPower} < {initPower}");
                if (initPower < 1000)
                    Assert.True(maxLocalPower < 1000);
                Assert.Equal(rc.Root.GetProperty("p2Life0").GetInt32(), minP2Health);
                Assert.NotEqual(FighterLogicState.Blockstun, state.Fighter(0).LogicState);
            }
        }
        else if (rc.Kind == "whiff")
        {
            Assert.False(everAirCombo);
            Assert.Equal(rc.Root.GetProperty("p2Life0").GetInt32(), minP2Health);
        }
        else if (name.StartsWith("block_", StringComparison.Ordinal))
        {
            Assert.False(everAirCombo);
            Assert.True(everBlockstun);
            Assert.Equal(rc.Root.GetProperty("p2Life0").GetInt32(), minP2Health);
        }
        else if (name == "hit_640")
        {
            Assert.True(everAirCombo);
            Assert.Equal(trace640Count + 1, localAirAttackCount);
        }
    }

    [Fact]
    public void State255InvulnerabilityWindowCoversOnlyTicks0Through12()
    {
        var def = Zero();
        var m255 = def.FindMoveById(N255)!;
        foreach (int tick in new[] { 0, 4, 12, 13, 20 })
        {
            // Synthesize a real active/startup state snapshot from a fresh move entry via local replay:
            var f = FighterState.Create(0, 1500, -70, Facing.Right) with
            {
                LogicState = tick < 8 ? FighterLogicState.Startup : FighterLogicState.Active,
                MoveId = m255.MoveId,
                PhaseRemainingFrames = tick < 8 ? m255.StartupFrames - tick : 2,
                MoveElapsedFrames = tick,
                MoveStartedFrame = 0,
            };
            Assert.True(f.IsInMove);
            Assert.Equal(tick <= 12, BattleSimulation.IsMoveInvulnerable(def, f, HitImmunity.Strike));
            Assert.Equal(tick <= 12, BattleSimulation.IsMoveInvulnerable(def, f, HitImmunity.Projectile));
            Assert.Equal(tick <= 12, BattleSimulation.IsMoveInvulnerable(def, f, HitImmunity.Throw));
            Assert.False(BattleSimulation.IsMoveInvulnerable(def, f, HitImmunity.None));
        }
    }

    [Fact]
    public void Local255WhiffExitsAtExact44TicksWithoutDoublePowerCharge()
    {
        var def = Zero();
        var m255 = def.FindMoveById(N255)!;
        // Whiff by running 255's real local Startup phase at long range: place P2 beyond hitbox reach
        // while P1 enters 255 from Startup. Cost is charged on transition (PowerCost=0 in move data).
        var p1 = FighterState.Create(0, 1500, -200, Facing.Right) with
        {
            LogicState = FighterLogicState.Startup,
            MoveId = m255.MoveId,
            PhaseRemainingFrames = m255.StartupFrames,
            MoveStartedFrame = 0,
            MoveElapsedFrames = 0,
            Power = 1020,
        };
        var p2 = FighterState.Create(1, 1500, 400, Facing.Left);
        var sim = new BattleSimulation(new FightRoster(def, def));
        var state = new BattleState(0, [p1, p2], BattleState.CurrentStateVersion);
        foreach (var f in state.Fighters) f.Validate();
        int inMoveSnapshots = 1;
        for (int i = 1; i <= 60; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            foreach (var f in state.Fighters) f.Validate();
            if (state.Fighter(0).MoveId == N255)
            {
                inMoveSnapshots++;
                Assert.Equal(1020, state.Fighter(0).Power);
            }
            else if (inMoveSnapshots < 44)
            {
                Assert.Fail($"255 ended early after {inMoveSnapshots} snapshots at step {i}");
            }
            else
            {
                break;
            }
        }
        Assert.Equal(44, inMoveSnapshots);
        Assert.Null(state.Fighter(0).MoveId);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
        Assert.Equal(1500, state.Fighter(1).Health);
        Assert.Equal(1020, state.Fighter(0).Power);
    }

    [Theory]
    [InlineData(230, -10)]
    [InlineData(250, -30)]
    public void AirComboKoLocalRoundLifecycleNeverFakes5150AndClearsLatch(int stateNo, int p2X)
    {
        InputBits attack = stateNo == 250 ? InputBits.HeavyPunch | InputBits.HeavyKick : InputBits.HeavyKick;

        // 1) Default outro lifecycle: KO triggers the engine-wide ForceKnockoutFall round-outro policy
        // (native runs 231->232->5150, which is pinned in native-probe.json; local never fakes 5150/5120).
        var (simO, stateO) = StartLocalKo(outro: true, p2X);
        bool sawAirCombo = false;
        bool saw5120Or5150 = false;
        for (int i = 0; i < 220; i++)
        {
            InputBits b0 = i >= 5 && i < 7 ? attack : InputBits.None;
            stateO = simO.Step(stateO, new FrameInput(stateO.Frame, b0, InputBits.None)).State;
            foreach (var f in stateO.Fighters) f.Validate();
            if (stateO.Fighter(1).LaunchReaction is { Profile.AirCombo: true } r)
            {
                sawAirCombo = true;
                if (r.Phase == LaunchReactionPhase.AirCombo5120) saw5120Or5150 = true;
            }
        }
        Assert.True(sawAirCombo);
        Assert.False(saw5120Or5150);
        Assert.Equal(0, stateO.Fighter(1).Health);
        Assert.False(stateO.Fighter(1).Var9Latch);
        Assert.False(stateO.Fighter(0).Var9Latch);
        Assert.Equal(FighterLogicState.Knockdown, stateO.Fighter(1).LogicState);
        Assert.Null(stateO.Fighter(1).LaunchReaction);

        // 2) Non-outro mode: lethal hit finishes the RoundState and enters terminal freeze (D89).
        var (sim, state) = StartLocalKo(outro: false, p2X);
        bool finished = false;
        for (int i = 0; i < 120; i++)
        {
            InputBits b0 = i >= 5 && i < 7 ? attack : InputBits.None;
            state = sim.Step(state, new FrameInput(state.Frame, b0, InputBits.None)).State;
            if (state.Round.IsFinished)
            {
                finished = true;
                var posAtFinish = (state.Fighter(1).PositionX, state.Fighter(1).PositionY);
                Assert.Equal(0, state.Fighter(1).Health);
                for (int k = 0; k < 10; k++)
                {
                    state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
                    Assert.Equal(posAtFinish, (state.Fighter(1).PositionX, state.Fighter(1).PositionY));
                    Assert.Equal(0, state.Fighter(1).Health);
                }
                break;
            }
        }
        Assert.True(finished, "Non-outro lethal hit should finish RoundState");
    }

    private static (BattleSimulation, BattleState) StartLocalKo(bool outro, int p2X)
    {
        var def = Zero();
        var sim = new BattleSimulation(new FightRoster(def, def),
            new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000), FixedPoint.Zero, FixedPoint.Zero),
            playRoundEndOutro: outro);
        var p1 = FighterState.Create(0, 1500, -70, Facing.Right);
        var p2 = FighterState.Create(1, 1500, p2X, Facing.Left) with { Health = 80 };
        var state = new BattleState(0, [p1, p2], BattleState.CurrentStateVersion);
        return (sim, state);
    }

    [Fact]
    public void HighAltitudeAirComboTrajectoryValidatesEveryTickUntilLanding()
    {
        var def = Zero();
        var profile = def.FindMoveById(N250)!.Attacks[0].LaunchReaction!;
        var reaction = new LaunchReactionState(profile, LaunchReactionPhase.AirCombo231, 0,
            ImpactHorizontalVelocity: FixedPoint.One);
        var p1 = FighterState.Create(0, 1500, -70, Facing.Right);
        var p2 = FighterState.Create(1, 1500, -30, Facing.Left) with
        {
            LogicState = FighterLogicState.AirHitstun,
            PositionY = FixedPoint.FromInt(300),
            VelocityX = FixedPoint.Zero,
            VelocityY = FixedPoint.Zero,
            StunRemainingFrames = 0,
            LaunchReaction = reaction,
        };
        var sim = new BattleSimulation(new FightRoster(def, def),
            new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000), FixedPoint.Zero, FixedPoint.Zero));
        var state = new BattleState(0, [p1, p2], BattleState.CurrentStateVersion);
        foreach (var f in state.Fighters) f.Validate();
        int ticksBeforeLanding = 0;
        for (int i = 0; i < 120; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            foreach (var f in state.Fighters) f.Validate();
            if (state.Fighter(1).LaunchReaction?.Phase == LaunchReactionPhase.AirCombo232)
                break;
            if (state.Fighter(1).LaunchReaction?.Phase == LaunchReactionPhase.AirCombo231)
            {
                ticksBeforeLanding++;
                Assert.True(state.Fighter(1).PositionY > state.Fighter(1).VelocityY);
            }
        }
        Assert.True(ticksBeforeLanding > 35, $"High-altitude 231 should last longer than ground 35 ticks, got {ticksBeforeLanding}");
        Assert.Equal(LaunchReactionPhase.AirCombo232, state.Fighter(1).LaunchReaction?.Phase);
        Assert.Equal(FixedPoint.Zero, state.Fighter(1).PositionY);
        Assert.Equal(FighterLogicState.Knockdown, state.Fighter(1).LogicState);
    }

    [Fact]
    public void ForgedAirComboProfilesPayloadsAndSnapshotsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new LaunchReactionProfile(
            4, FixedPoint.Zero, FixedPoint.FromFraction(9, 2), FixedPoint.FromFraction(2, 5),
            30, 27, 15, 3, 2, startInFall: true, airCombo: true));

        string json = File.ReadAllText(Path.Combine(RepoRoot, "data", "fighters", "r17", "CloneZero2000.json"));
        // 1) AirCombo payload requires forceKnockdown.
        var node = JsonNode.Parse(json)!;
        node["moves"]!.AsArray().First(m => m!["moveId"]!.GetValue<string>() == N250)!["attacks"]![0]!["forceKnockdown"] = false;
        Assert.ThrowsAny<Exception>(() => FighterDataLoader.Load(node.ToJsonString(), "bad-force.json"));

        // 2) AirCombo launchVelocityX direction carrier must be nonzero.
        node = JsonNode.Parse(json)!;
        node["moves"]!.AsArray().First(m => m!["moveId"]!.GetValue<string>() == N250)!["attacks"]![0]!["launchVelocityX"] =
            new JsonObject { ["numerator"] = 0, ["denominator"] = 1 };
        Assert.ThrowsAny<Exception>(() => FighterDataLoader.Load(node.ToJsonString(), "bad-vx.json"));

        // 3) GuardCancel powerCost must be positive.
        node = JsonNode.Parse(json)!;
        node["moves"]!.AsArray().First(m => m!["moveId"]!.GetValue<string>() == N255)!["guardCancel"]!["powerCost"] = 0;
        Assert.ThrowsAny<Exception>(() => FighterDataLoader.Load(node.ToJsonString(), "bad-cost.json"));

        // 4) Live AirCombo231 state with forged velocity / stun fails FighterState.Validate.
        var def = Zero();
        var rc = LoadReplayCases().First(c => c.Name == "ac_250_far_hit");
        var (wins, sim, state) = SetupReplay(rc);
        while (state.Fighter(1).LaunchReaction is not { Phase: LaunchReactionPhase.AirCombo231 })
        {
            var (b0, b1) = BitsAt(wins, state.Frame);
            state = sim.Step(state, new FrameInput(state.Frame, b0, b1)).State;
        }
        foreach (var f in state.Fighters) f.Validate();
        Assert.Throws<InvalidOperationException>(() =>
            (state.Fighter(1) with { VelocityY = FixedPoint.FromInt(5) }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (state.Fighter(1) with { StunRemainingFrames = 12 }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (state.Fighter(1) with { HitLaunchGravity = FixedPoint.One }).Validate());
    }
}
