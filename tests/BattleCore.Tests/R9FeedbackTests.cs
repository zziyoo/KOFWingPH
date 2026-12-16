using System.IO;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>R9 实机反馈回归：板边投射物、近身能量波、High Angle 击飞、Buster Wolf 挥空、固定伤害。</summary>
public sealed class R9FeedbackTests
{
    private static string Root => Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..");

    private static FighterDefinition Load(string relative)
    {
        string path = Path.GetFullPath(Path.Combine(Root, relative));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    private static readonly string DefaultProfile =
        Path.Combine("data", "characters", "terry98-mvp-d-default", "default.fighter.json");

    private static readonly string Mode2Profile =
        Path.Combine("data", "characters", "terry98-mvp-d-mode2", "mode2.fighter.json");

    private static StageDefinition NarrowStage() =>
        new(FixedPoint.FromInt(-200), FixedPoint.FromInt(200), FixedPoint.Zero, FixedPoint.FromInt(60));

    private static BattleState CreateState(int p1X, int p2X, int power = 1000) => new(0, new[]
    {
        FighterState.Create(0, 1000, p1X, Facing.Right) with { Power = power },
        FighterState.Create(1, 1000, p2X, Facing.Left),
    }, BattleState.CurrentStateVersion);

    private static BattleState Step(BattleSimulation sim, BattleState state, params InputBits[] sequence)
    {
        foreach (InputBits input in sequence)
            state = sim.Step(state, new FrameInput(state.Frame, input, InputBits.None)).State;
        return state;
    }

    private static readonly InputBits[] QcfPunch =
    {
        InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right | InputBits.LightPunch,
    };

    private static readonly InputBits[] DqcfKick =
    {
        InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right,
        InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right | InputBits.LightKick,
    };

    private static readonly InputBits[] DqcfPunch =
    {
        InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right,
        InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right | InputBits.LightPunch,
    };

    public static IEnumerable<object[]> PlayerMotionCases()
    {
        foreach (bool mode2 in new[] { false, true })
        foreach (int seat in new[] { 0, 1 })
        foreach (string motion in new[] { "236A", "623A", "623C" })
        foreach (string variant in new[] { "precise", "fast", "slow", "early1", "late4", "neutral", "overlap" })
            // Mode2's shipped roster currently has no Rising Tackle; do not invent a move.
            if ((!mode2 || motion == "236A") && (motion != "236A" || variant != "overlap"))
                yield return new object[] { mode2, seat, motion, variant };
    }

    [Theory]
    [MemberData(nameof(PlayerMotionCases))]
    public void PlayerCommonMotion_UsesPhysicalSequenceAndButtonWindow(bool mode2, int seat, string motion, string variant)
    {
        var fighter = Load(mode2 ? Mode2Profile : DefaultProfile);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = CreateState(-180, 180, 3000);
        var dirs = motion == "236A" ? new[] { InputBits.Down, InputBits.Down|InputBits.Right, InputBits.Right }
            : new[] { InputBits.Right, InputBits.Down, InputBits.Down|InputBits.Right };
        int duration = variant == "fast" ? 1 : variant == "slow" ? 4 : 2;
        var frames = new List<InputBits>();
        foreach (var dir in dirs) frames.AddRange(Enumerable.Repeat(dir, duration));
        if (variant == "neutral") frames.Insert(duration, InputBits.None);
        if (variant == "overlap") frames.Insert(duration, InputBits.Down|InputBits.Right);
        int completion = frames.Count-duration;
        int buttonFrame = variant == "early1" ? completion-1 : completion;
        if (variant == "late4")
        {
            frames.AddRange(Enumerable.Repeat(InputBits.None, 3));
            buttonFrame = completion+4;
        }
        InputBits button = motion == "623C" ? InputBits.HeavyPunch : InputBits.LightPunch;
        for (int index = buttonFrame; index < frames.Count; index++) frames[index] |= button;
        frames.AddRange(Enumerable.Repeat(InputBits.None, 3));
        string expected = motion == "236A" ? mode2 ? "TerryPowerWave1050" : "TerryPowerWave1000"
            : motion == "623C" ? "TerryRisingTackle1210" : "TerryRisingTackle1200";
        bool started = false;
        foreach (InputBits relative in frames)
        {
            InputBits bits = relative;
            if (seat == 1)
            {
                bits &= ~(InputBits.Left|InputBits.Right);
                if ((relative & InputBits.Left) != 0) bits |= InputBits.Right;
                if ((relative & InputBits.Right) != 0) bits |= InputBits.Left;
            }
            state = sim.Step(state, new FrameInput(state.Frame, seat == 0 ? bits : InputBits.None,
                seat == 1 ? bits : InputBits.None)).State;
            started |= state.Fighter(seat).MoveId == expected;
        }
        Assert.True(started, $"{motion}/{variant} produced {state.Fighter(seat).MoveId}");
    }

    [Fact]
    public void UsedAttackEdge_CannotCompleteAnotherMotionAfterSnapshotRestore()
    {
        var fighter = Load(DefaultProfile);
        var roster = new FightRoster(fighter, fighter);
        var sim = new BattleSimulation(roster);
        var snapshot = Step(sim, CreateState(-180, 180), QcfPunch);
        Assert.Equal("TerryPowerWave1000", snapshot.Fighter(0).MoveId);
        Assert.True(snapshot.Fighter(0).RecognitionState.Presses.Single(p => p.Frame == 2).UsedByMove);
        var restoredSim = new BattleSimulation(roster);
        var original = snapshot;
        var restored = snapshot;
        foreach (var bits in new[] { InputBits.Down|InputBits.LightPunch, InputBits.Down|InputBits.Right|InputBits.LightPunch })
        {
            original = sim.Step(original, new FrameInput(original.Frame, bits, InputBits.None)).State;
            restored = restoredSim.Step(restored, new FrameInput(restored.Frame, bits, InputBits.None)).State;
            Assert.Equal(original.Fighter(0), restored.Fighter(0));
        }
        Assert.DoesNotContain(restored.Fighter(0).RecognitionState.Buffer,
            result => result.Match.CommandId == "TerryRisingTackle1200");
    }

    [Theory]
    [InlineData("data/characters/terry98-mvp-d-default/default.fighter.json")]
    [InlineData("data/characters/terry98-mvp-d-mode2/mode2.fighter.json")]
    public void DamageVariance_IsZero(string relative)
    {
        FighterDefinition fighter = Load(relative);
        Assert.NotNull(fighter.DamageRules);
        Assert.Equal(0, fighter.DamageRules!.VarianceMaximum);
    }

    [Fact]
    public void Mode2PowerWave_AtWall_HitsCloseOpponent()
    {
        FighterDefinition fighter = Load(Mode2Profile);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter), NarrowStage());
        BattleState state = Step(sim, CreateState(170, 192), QcfPunch);

        Assert.Equal("TerryPowerWave1050", state.Fighter(0).MoveId);
        bool hit = false;
        for (int i = 0; i < 60; i++)
        {
            BattleStepResult result = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));
            state = result.State;
            hit |= result.Events.Any(e => e.Type == BattleEventType.ProjectileHit);
        }

        Assert.True(hit, "近身/板边能量波必须命中，不能在墙边直接消失");
        Assert.True(state.Fighter(1).Health < 1000);
    }

    [Fact]
    public void MaxPowerGeyser_AtWall_SpawnsInsideStageAndHits()
    {
        FighterDefinition fighter = Load(DefaultProfile);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter), NarrowStage());
        BattleState state = Step(sim, CreateState(160, 190, power: 3000),
            InputBits.Down, InputBits.Left, InputBits.Right | InputBits.LightPunch | InputBits.HeavyPunch);

        Assert.Equal("TerryMaxPowerGeyser3050", state.Fighter(0).MoveId);
        var spawnXs = new List<FixedPoint>();
        for (int i = 0; i < 120; i++)
        {
            BattleStepResult result = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));
            state = result.State;
            foreach (ProjectileState projectile in state.Projectiles)
                if (projectile.TypeId.StartsWith("TerryMaxGeyser", StringComparison.Ordinal))
                    spawnXs.Add(projectile.PositionX);
        }

        Assert.NotEmpty(spawnXs);
        Assert.All(spawnXs, x => Assert.InRange(x.ToDouble(), -200, 200));
        Assert.True(state.Fighter(1).Health < 1000, "板边 MAX 能量喷泉必须仍能命中角落对手");
    }

    [Fact]
    public void HighAngleGeyser_AtWall_LaunchesOpponent()
    {
        FighterDefinition fighter = Load(DefaultProfile);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter), NarrowStage());
        BattleState state = Step(sim, CreateState(160, 190), DqcfKick);

        Assert.Equal("TerryPowerHighAngleGeyser3100", state.Fighter(0).MoveId);
        bool projectileHit = false;
        bool launched = false;
        for (int i = 0; i < 180; i++)
        {
            BattleStepResult result = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None));
            state = result.State;
            if (!result.Events.Any(e => e.Type == BattleEventType.ProjectileHit))
                continue;
            projectileHit = true;
            FighterState target = state.Fighter(1);
            launched |= target.LogicState == FighterLogicState.AirHitstun && target.VelocityY > FixedPoint.Zero;
        }

        Assert.True(projectileHit, "High Angle 喷泉必须产生命中");
        Assert.True(launched, "High Angle 喷泉命中后必须带击飞");
    }

    [Fact]
    public void BusterWolf_WhiffSlidesAndPerformsFinisherWithoutFalseContact()
    {
        FighterDefinition fighter = Load(DefaultProfile);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Step(sim, CreateState(-300, 300), DqcfPunch);

        Assert.Equal("TerryPowerBusterWolf3200", state.Fighter(0).MoveId);
        double rushStartX = state.Fighter(0).PositionX.ToDouble();
        bool followup = false;
        for (int i = 0; i < 130; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            followup |= state.Fighter(0).MoveId == "TerryPowerBusterWolf3205";
        }

        Assert.True(followup, "冲撞挥空后仍应进入 3205 末段");
        Assert.Equal(1000, state.Fighter(1).Health);
        // Terry AIR elem11..16: 12 effective ticks, VelSet 15 then VelMul .892.
        double expected = Enumerable.Range(0, 12).Sum(t => 15 * Math.Pow(.892, t));
        Assert.InRange(state.Fighter(0).PositionX.ToDouble(), rushStartX + expected - .01, rushStartX + expected + .01);
    }

    [Fact]
    public void BusterWolf_Hit_EntersExplosionFollowup()
    {
        FighterDefinition fighter = Load(DefaultProfile);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Step(sim, CreateState(-40, 20), DqcfPunch);

        Assert.Equal("TerryPowerBusterWolf3200", state.Fighter(0).MoveId);
        bool followup = false;
        for (int i = 0; i < 130; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            followup |= state.Fighter(0).MoveId == "TerryPowerBusterWolf3205";
        }

        Assert.True(followup, "命中的 Buster Wolf 必须进入 3205 爆炸");
        Assert.True(state.Fighter(1).Health < 1000);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BusterWolf_BlockedRushPreservesGuardAcrossExplosion(bool mode2, bool max)
    {
        var fighter = Load(mode2 ? Mode2Profile : DefaultProfile);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var sequence = DqcfPunch.ToArray();
        if (max) sequence[^1] |= InputBits.HeavyPunch;
        var state = Step(sim, CreateState(-40, 20, 3000), sequence);
        bool followup = false, blocked = false;
        double? firstGuardVelocity = null;
        for (int i = 0; i < 180; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None,
                InputBits.Right | InputBits.Down)).State;
            followup |= state.Fighter(0).MoveId == (max ? "TerryMaxBusterWolf3255" : "TerryPowerBusterWolf3205");
            blocked |= state.Fighter(1).LogicState == FighterLogicState.Blockstun;
            if (state.Fighter(1).LogicState == FighterLogicState.Blockstun)
                firstGuardVelocity ??= state.Fighter(1).VelocityX.ToDouble();
            Assert.NotEqual(FighterLogicState.AirHitstun, state.Fighter(1).LogicState);
        }
        Assert.True(blocked);
        Assert.True(followup);
        // Original CNS3200/3205: floor(1*fvar(7)) chip, guard velocity10.5.
        // Fixed player variance still yields two7-damage guard contacts.
        Assert.Equal(986, state.Fighter(1).Health);
        Assert.Equal(10.5, firstGuardVelocity);
        Assert.True(state.Fighter(1).PositionX.ToDouble() > 20);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    public void BusterWolf_RushCanBeInterruptedByDescendingAirHeavy(int seat, bool heavy)
    {
        var fighter = Load(DefaultProfile);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -70, Facing.Right) with { Power = 3000 },
            FighterState.Create(1, 1000, 70, Facing.Left) with { Power = 3000 },
        }, BattleState.CurrentStateVersion);
        bool interrupted = false, explosion = false, counteredAirAttack = false;
        double? rushStart = null;
        for (int frame = 0; frame < 650; frame++)
        {
            InputBits actor = InputBits.None, target = InputBits.None;
            if (frame is >= 100 and < 102 || frame is >= 304 and < 312 || frame is >= 316 and < 324)
                actor |= seat == 0 ? InputBits.Right : InputBits.Left;
            if (frame is >= 300 and < 308 || frame is >= 312 and < 320) actor |= InputBits.Down;
            if (frame is >= 320 and < 324) actor |= heavy ? InputBits.HeavyPunch : InputBits.LightPunch;
            if (frame is >= 290 and < 297) target |= InputBits.Up;
            if (frame is >= 351 and < 355) target |= InputBits.HeavyPunch;
            var before = state.Fighter(seat);
            var targetBefore = state.Fighter(1-seat);
            state = sim.Step(state, new FrameInput(frame, seat == 0 ? actor : target, seat == 0 ? target : actor)).State;
            var after = state.Fighter(seat);
            var targetAfter = state.Fighter(1-seat);
            if (targetBefore.LogicState == FighterLogicState.AirAttack && targetAfter.Health < targetBefore.Health)
            {
                Assert.Equal(215, targetBefore.Health-targetAfter.Health);
                counteredAirAttack = true;
            }
            if (after.MoveId == "TerryPowerBusterWolf3200") rushStart ??= after.PositionX.ToDouble();
            explosion |= after.MoveId == "TerryPowerBusterWolf3205";
            if (before.MoveId == "TerryPowerBusterWolf3200" && after.Health < before.Health)
            {
                Assert.InRange(before.MoveElapsedFrames+1, 35, 46);
                Assert.True((after.PositionX.ToDouble()-rushStart!.Value)*(seat == 0 ? 1 : -1) > 1,
                    "Interruption must follow actual rush displacement, not only vulnerable startup.");
                interrupted = true;
            }
        }
        Assert.True(interrupted);
        Assert.False(explosion);
        Assert.True(counteredAirAttack);
    }
}
