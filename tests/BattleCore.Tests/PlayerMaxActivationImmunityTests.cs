using System.Text.Json;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class PlayerMaxActivationImmunityTests
{
    private const string Burst = "TerryMaxActivate750";
    private const InputBits Abc = InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch;
    private const int EffectTicks = 9;

    public static IEnumerable<object[]> ContactCases()
    {
        foreach (string mode in new[] { "default", "mode2" })
        foreach (int seat in new[] { 0, 1 })
        foreach (string kind in new[] { "strike", "projectile", "c-throw", "d-throw" })
        foreach (int tick in new[] { 0, 8, 9, 22 })
            yield return new object[] { mode, seat, kind, tick };
    }

    [Theory, MemberData(nameof(ContactCases))]
    public void LiveContact_IsRejectedThroughTheLastSparkFrame_ThenConnects(
        string mode, int seat, string kind, int contactTick)
    {
        FighterDefinition definition = Load(mode);
        var sim = new BattleSimulation(new FightRoster(definition, definition));
        BattleState before = BeforeTick(sim, seat, contactTick);
        int attackerSeat = 1 - seat;
        FighterState owner = before.Fighter(attackerSeat);
        ProjectileState[]? projectiles = null;
        BattleEventType connects, attempt;
        switch (kind)
        {
            case "projectile":
                string waveId = mode == "default" ? "TerryPowerWave1000" : "TerryPowerWave1050";
                var wave = Assert.Single(definition.FindMoveById(waveId)!.Projectiles);
                int direction = owner.Facing == Facing.Right ? 1 : -1;
                projectiles = new[] { new ProjectileState(1, attackerSeat, wave.ProjectileTypeId, waveId,
                    FixedPoint.FromInt((mode == "default" ? -17 : 32) * direction), FixedPoint.Zero,
                    wave.SpeedX * direction, FixedPoint.Zero, wave.LifetimeFrames, owner.Facing) };
                connects = BattleEventType.ProjectileHit;
                attempt = BattleEventType.ProjectileHit;
                break;
            default:
                var enemyMove = definition.FindMoveById(kind switch
                {
                    "strike" => "TerryStandLightPunch205", "c-throw" => "TerryHeavyPunchThrow800",
                    _ => "TerryHeavyKickThrow805",
                })!;
                owner = owner with { MoveId = enemyMove.MoveId, LogicState = FighterLogicState.Startup,
                    MoveStartedFrame = before.Frame + 1 - enemyMove.StartupFrames,
                    MoveElapsedFrames = enemyMove.StartupFrames - 1, PhaseRemainingFrames = 1 };
                connects = kind == "strike" ? BattleEventType.Hit : BattleEventType.ThrowHit;
                attempt = kind == "strike" ? BattleEventType.AttackActive : BattleEventType.ThrowAttempt;
                break;
        }
        FighterState[] fighters = before.Fighters.ToArray();
        fighters[attackerSeat] = owner;
        before = new BattleState(before.Frame, fighters, before.StateVersion,
            projectiles: projectiles, nextProjectileId: projectiles is null ? 1 : 2);
        var step = sim.Step(before, Input(before.Frame, seat, contactTick == 0 ? Abc : InputBits.None));
        var target = step.State.Fighter(seat);

        if (kind != "projectile")
        {
            if (contactTick < EffectTicks)
                Assert.DoesNotContain(step.Events, e => e.Type == attempt && e.SourceFighterId == attackerSeat);
            else
                Assert.Contains(step.Events, e => e.Type == attempt && e.SourceFighterId == attackerSeat);
        }
        if (contactTick < EffectTicks)
        {
            Assert.DoesNotContain(step.Events, e => e.Type == connects && e.TargetFighterId == seat);
            Assert.Equal(Burst, target.MoveId);
            Assert.Equal(contactTick, target.MoveElapsedFrames);
            Assert.Equal(1000, target.Health);
            Assert.Null(step.State.PendingThrow);
            Assert.Null(step.State.ThrowLock);
        }
        else
        {
            Assert.Contains(step.Events, e => e.Type == connects && e.TargetFighterId == seat);
            if (kind.EndsWith("-throw", StringComparison.Ordinal))
                Assert.Equal(FighterLogicState.Thrown, target.LogicState);
            else
                Assert.True(target.Health < 1000);
        }
    }

    [Theory]
    [InlineData("default", 0, false)]
    [InlineData("mode2", 1, true)]
    [InlineData("default", 1, true)]
    [InlineData("mode2", 0, false)]
    public void ExistingPause_DoesNotAgeLastSparkFrame_OrMoveTheVulnerableBoundary(string mode, int seat, bool super)
    {
        FighterDefinition definition = Load(mode);
        var sim = new BattleSimulation(new FightRoster(definition, definition));
        BattleState state = BeforeTick(sim, seat, EffectTicks);
        FighterState[] fighters = state.Fighters.ToArray();
        if (!super)
            fighters[seat] = fighters[seat] with { HitstopRemainingFrames = 5 };
        state = new BattleState(state.Frame, fighters, state.StateVersion,
            superPause: super ? new SuperPauseState(1 - seat, 5, 5) : default);
        for (int i = 0; i < 5; i++)
        {
            state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
            FighterState target = state.Fighter(seat);
            Assert.Equal(EffectTicks - 1, target.MoveElapsedFrames);
            foreach (HitImmunity kind in new[] { HitImmunity.Strike, HitImmunity.Projectile, HitImmunity.Throw })
                Assert.True(BattleSimulation.IsMoveInvulnerable(definition, target, kind));
        }
        state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
        Assert.Equal(EffectTicks, state.Fighter(seat).MoveElapsedFrames);
        Assert.False(BattleSimulation.IsMoveInvulnerable(definition, state.Fighter(seat), HitImmunity.All));
    }

    [Theory, InlineData("default"), InlineData("mode2")]
    public void BurstDurationMatchesEveryAuthoredVisualFrame_WithoutChangingCostOrMoveLength(string mode)
    {
        FighterDefinition definition = Load(mode);
        MoveDefinition burst = definition.FindMoveById(Burst)!;
        Assert.Equal(27, burst.TotalFrames);
        Assert.Null(burst.SuperPause);
        Assert.Equal(6, burst.MaxMode!.PowerCostFrame);
        Assert.Equal(6, burst.MaxMode.EffectivePowerCostFrame);
        var binding = SpriteBinding.Parse(File.ReadAllText(Path.Combine(Profile(mode), "binding.json")),
            $"terry98-mvp-d-{mode}");
        SpriteEffectBinding effect = Assert.Single(binding.EffectsFor(Burst));
        Assert.Equal(0, effect.Tick);
        SpriteClipBinding clip = binding.Clips[effect.Clip];
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(Profile(mode), "manifest.json")));
        JsonElement action = Assert.Single(manifest.RootElement.GetProperty("actions").EnumerateArray(),
            a => a.GetProperty("action").GetInt32() == clip.Action);
        int[] durations = action.GetProperty("frames").EnumerateArray().Select(f => f.GetProperty("time").GetInt32()).ToArray();
        Assert.Equal(13, durations.Sum());
        Assert.Equal(13, effect.Duration);
        Assert.Equal(EffectTicks, burst.MaxMode.ActivationEffectFrames);
        Assert.Equal(new[] { 0, 1, 3, 4, 6, 7, 9, 10, 12 }, Enumerable.Range(0, EffectTicks)
            .Select(t => burst.MaxMode.ActivationEffectSourceTick(t, effect.Duration)));
        Assert.NotEqual(EffectTicks, burst.TotalFrames);

        var sim = new BattleSimulation(new FightRoster(definition, definition));
        BattleState state = BeforeTick(sim, 0, 0);
        for (int tick = 0; tick < burst.TotalFrames; tick++)
        {
            state = sim.Step(state, Input(state.Frame, 0, tick == 0 ? Abc : InputBits.None)).State;
            FighterState fighter = state.Fighter(0);
            Assert.Equal(Burst, fighter.MoveId);
            Assert.Equal(tick, fighter.MoveElapsedFrames);
            Assert.Equal(tick < 6 ? 2000 : 1000, fighter.Power);
            Assert.Equal(tick < 6 ? 0 : 1200 - (tick - 6), fighter.MaxModeRemainingFrames);
            Assert.False(state.SuperPause.IsActive);
            Assert.NotEmpty(FighterBoxes.GetHurtboxes(fighter, definition));
        }
        state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
        Assert.Null(state.Fighter(0).MoveId);
    }

    [Theory, InlineData(0), InlineData(1)]
    public void NoAirActivationOrProtectionBeforeARealEligibleGroundActivation(int seat)
    {
        FighterDefinition definition = Load(seat == 0 ? "default" : "mode2");
        var sim = new BattleSimulation(new FightRoster(definition, definition));
        BattleState initial = BeforeTick(sim, seat, 0);
        FighterState[] fighters = initial.Fighters.ToArray();
        fighters[seat] = fighters[seat] with { LogicState = FighterLogicState.Airborne,
            PositionY = FixedPoint.FromInt(60), JumpKind = JumpKind.ShortHop };
        var result = sim.Step(new BattleState(initial.Frame, fighters, initial.StateVersion), Input(initial.Frame, seat, Abc));
        Assert.NotEqual(Burst, result.State.Fighter(seat).MoveId);
        Assert.Equal(2000, result.State.Fighter(seat).Power);
        Assert.False(BattleSimulation.IsMoveInvulnerable(definition, result.State.Fighter(seat), HitImmunity.All));
    }

    [Theory]
    [InlineData("default", 0, false, 0)]
    [InlineData("default", 1, true, 8)]
    [InlineData("mode2", 1, false, 8)]
    [InlineData("mode2", 0, true, 0)]
    [InlineData("default", 0, false, 9)]
    [InlineData("default", 1, true, 9)]
    [InlineData("mode2", 1, false, 9)]
    [InlineData("mode2", 0, true, 9)]
    public void CommandGrabAndStrikeTriggeredCapture_UseRealInputAndDoNotCaptureImmuneBurst(
        string mode, int seat, bool strike, int tick)
    {
        FighterDefinition terry = Load(mode);
        const string command = "236Grab", plainGrab = "CommandGrab", strikeGrab = "StrikeGrab",
            capture = "StrikeGrabCapture";
        var grab = new ThrowDefinition("Capture", FixedPoint.FromInt(100), damage: 25, techable: false);
        var attacker = new FighterDefinition("TestGrappler", new[] {
            new CommandDefinition(command,
                new[] { CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward },
                InputBits.HeavyKick, maxSequenceFrames: 6),
        }, strike ? new[] {
            new MoveDefinition(strikeGrab, command, 1, 1, 6,
                attacks: new[] { new AttackDefinition(FixedPoint.FromInt(30), FixedPoint.FromInt(55),
                    FixedPoint.FromInt(65), FixedPoint.FromInt(60), height: AttackHeight.Mid, damage: 5, hitstunFrames: 20, blockstunFrames: 8) },
                contactTransition: new MoveContactTransition(capture, 2, 7)),
            new MoveDefinition(capture, command, 1, 1, 2, throws: new[] { grab }, isFollowUp: true),
        } : new[] { new MoveDefinition(plainGrab, command, 1, 1, 4, throws: new[] { grab }) });
        int aggressor = 1 - seat;
        var sim = new BattleSimulation(seat == 0 ? new FightRoster(terry, attacker) : new FightRoster(attacker, terry));
        BattleState state = new(97, new[] {
            FighterState.Create(0, 1000, -17, Facing.Right) with { Power = 2000 },
            FighterState.Create(1, 1000, 17, Facing.Left) with { Power = 2000 },
        }, BattleState.CurrentStateVersion);
        InputBits forward = aggressor == 0 ? InputBits.Right : InputBits.Left;
        var contacts = new List<BattleEvent>();
        for (int t = -3; t <= Math.Max(tick, EffectTicks) + 8; t++)
        {
            InputBits attack = (t - tick) switch
            {
                -3 => InputBits.Down, -2 => InputBits.Down | forward,
                -1 => forward | InputBits.HeavyKick, _ => InputBits.None,
            };
            InputBits defense = t == 0 ? Abc : InputBits.None;
            var res = sim.Step(state, seat == 0 ? new(state.Frame, defense, attack) : new(state.Frame, attack, defense));
            state = res.State;
            contacts.AddRange(res.Events);
        }
        Assert.Contains(contacts, e => e.Type == BattleEventType.MoveStarted &&
            e.MoveId == (strike ? strikeGrab : plainGrab));
        // Real pre-inputs can be executed after thaw. Neither capture path may settle
        // before the first vulnerable action frame, but both must still work on returning to play.
        var caught = Assert.Single(contacts, e => e.Type == BattleEventType.ThrowHit && e.TargetFighterId == seat);
        Assert.True(caught.Frame >= 100 + EffectTicks);
        var hits = contacts.Where(e => e.Type == BattleEventType.Hit && e.TargetFighterId == seat).ToArray();
        if (strike)
            Assert.True(Assert.Single(hits).Frame >= 100 + EffectTicks);
        else
            Assert.Empty(hits);
    }

    [Fact]
    public void NoEarlyExpiryDuringExistingScriptedWorldPause()
    {
        FighterDefinition definition = Load("default");
        var sim = new BattleSimulation(new FightRoster(definition, definition));
        BattleState before = BeforeTick(sim, 0, EffectTicks);
        before = new BattleState(before.Frame, before.Fighters, before.StateVersion,
            scriptedPause: new ScriptedPauseState(5, 5, true));
        var frozen = sim.Step(before, FrameInput.Empty(before.Frame)).State;
        Assert.Equal(EffectTicks - 1, frozen.Fighter(0).MoveElapsedFrames);
        Assert.True(BattleSimulation.IsMoveInvulnerable(definition, frozen.Fighter(0), HitImmunity.All));
        var resumed = sim.Step(frozen, FrameInput.Empty(frozen.Frame)).State;
        Assert.Equal(EffectTicks, resumed.Fighter(0).MoveElapsedFrames);
        Assert.False(BattleSimulation.IsMoveInvulnerable(definition, resumed.Fighter(0), HitImmunity.All));
    }

    private static BattleState BeforeTick(BattleSimulation sim, int seat, int tick)
    {
        BattleState state = new(100, new[] {
            FighterState.Create(0, 1000, -17, Facing.Right) with { Power = 2000 },
            FighterState.Create(1, 1000, 17, Facing.Left) with { Power = 2000 },
        }, BattleState.CurrentStateVersion);
        for (int t = 0; t < tick; t++)
        {
            state = sim.Step(state, Input(state.Frame, seat, t == 0 ? Abc : InputBits.None)).State;
            Assert.Equal(t, state.Fighter(seat).MoveElapsedFrames);
            Assert.Equal(Burst, state.Fighter(seat).MoveId);
        }
        return state;
    }

    private static FrameInput Input(int frame, int seat, InputBits bits) =>
        seat == 0 ? new FrameInput(frame, bits, InputBits.None) : new FrameInput(frame, InputBits.None, bits);

    private static string Profile(string mode) => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
        "..", "..", "..", "..", "..", "data", "characters", $"terry98-mvp-d-{mode}"));

    private static FighterDefinition Load(string mode)
    {
        string path = Path.Combine(Profile(mode), $"{mode}.fighter.json");
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }
}
