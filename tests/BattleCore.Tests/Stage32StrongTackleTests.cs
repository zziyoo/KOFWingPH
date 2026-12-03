using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using System.IO;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// 阶段 32 强版 1210/1215 候选：生成配置的真实加载、输入入口、边界飞行与生成期 HitDef 载荷。
/// </summary>
public sealed class Stage32StrongTackleTests
{
    private const string MoveId = "TerryRisingTackle1210";

    private static FighterDefinition Load(string mode = "default")
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "data", "imported-characters", "terry98-stage32-tackle-r1", $"{mode}.fighter.json");
        Assert.True(File.Exists(path), $"missing generated profile {path}");
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    private static BattleState Step(BattleSimulation sim, BattleState state) =>
        sim.Step(state, FrameInput.Empty(state.Frame)).State;

    private static BattleState IntoMove(FighterDefinition definition, out BattleSimulation sim)
    {
        sim = new BattleSimulation(new FightRoster(definition, definition));
        FighterState attacker = FighterState.Create(0, 1000, -300, Facing.Right) with
        {
            LogicState = FighterLogicState.Startup,
            MoveId = MoveId,
            MoveStartedFrame = 0,
            MoveElapsedFrames = 0,
            PhaseRemainingFrames = definition.FindMoveById(MoveId)!.StartupFrames,
        };
        return new BattleState(0, [attacker, FighterState.Create(1, 1000, 600, Facing.Left)],
            BattleState.CurrentStateVersion);
    }

    [Fact]
    public void GeneratedProfilePublishesTheAuditedStrongContract()
    {
        FighterDefinition definition = Load();
        MoveDefinition move = definition.FindMoveById(MoveId)!;
        Assert.Equal((5, 25, 38), (move.StartupFrames, move.ActiveFrames, move.RecoveryFrames));
        Assert.Equal(68, move.TotalFrames);
        Assert.Equal([5, 9, 12, 16, 20, 24, 28], move.ContactResetTicks);
        Assert.Equal(5, move.InvulnerableFrames);
        Assert.Equal((2, 4), (move.Reversals[0].FirstFrame, move.Reversals[0].LastFrame));
        Assert.Equal(30, move.GuardThreatFrames);

        MoveAirMotion flight = move.AirMotion!;
        Assert.Equal((9, 52), (flight.TakeoffFrame, flight.LandingFrame));
        Assert.Equal(FixedPoint.FromInt(6), flight.ForwardVelocity);
        Assert.Equal(FixedPoint.FromFraction(21, 2), flight.UpwardVelocity);
        Assert.Equal(FixedPoint.FromFraction(1, 2), flight.Gravity);
        Assert.Equal(FixedPoint.FromFraction(9, 10), flight.HorizontalRetention);

        Assert.Equal(7, move.Attacks.Count);
        Assert.Equal([1, 2, 3, 4, 5, 6, 6], move.Attacks.Select(attack => attack.ContactGroup));
        Assert.Equal([0, 4, 7, 11, 15, 19, 23], move.Attacks.Select(attack => attack.FirstActiveFrame));
        Assert.Equal(["strongGround", "strongAir1", "strongAir2", "strongAir3", "strongAir4", "strongAir5", "strongAir5"],
            move.Attacks.Select(attack => attack.RetainedHitDef!.Identity));
        Assert.All(move.Attacks, attack => Assert.True(attack.RetainedHitDef!.OnlyWhileUnconfirmed));
        Assert.Equal([5, 6, 7, 8], move.Attacks[0].RetainedHitDef!.Ticks);
        Assert.Equal([24, 25], move.Attacks[5].RetainedHitDef!.Ticks);
        Assert.Equal([24, 25], move.Attacks[6].RetainedHitDef!.Ticks);
        Assert.Equal(AttackHeight.Mid, move.Attacks[0].Height);
        Assert.True(move.Attacks[0].GroundGuardOnly);
        Assert.False(move.Attacks[1].GroundGuardOnly);
        Assert.Equal(11, move.Attacks[0].HitstopByOutcome!.Value.Hit.AttackerFrames);
        Assert.Equal(13, move.Attacks[0].HitstopByOutcome!.Value.Hit.DefenderFrames);
        Assert.Equal(3, move.Attacks[1].HitstopByOutcome!.Value.Hit.AttackerFrames);
        Assert.Equal(5, move.Attacks[1].HitstopByOutcome!.Value.Hit.DefenderFrames);
        Assert.Equal(17, move.Attacks[1].HitstunFrames);
        Assert.Equal(3, move.Attacks[1].HitstopByOutcome!.Value.Block.DefenderFrames);
        Assert.Equal(68, move.HurtboxTimeline!.Sum(span => span.Frames));
        Assert.Equal([2, 3, 4, 1, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 5, 6, 11, 2, 14],
            move.HurtboxTimeline!.Select(span => span.Frames));
        Assert.Equal([0, 2, 5], move.PositionSteps.Select(step => step.Frame));
    }

    [Fact]
    public void ModeTwoProfileKeepsTheStrongTackleOut()
    {
        FighterDefinition definition = Load("mode2");
        Assert.Null(definition.FindMoveById(MoveId));
        Assert.DoesNotContain(definition.Commands, command => command.CommandId == MoveId);
    }

    [Fact]
    public void StrongCommandStartsTheMoveFromTheNativeMotion()
    {
        FighterDefinition definition = Load();
        InputBits[] schedule = [InputBits.Right, InputBits.Down, InputBits.Right | InputBits.Down,
            InputBits.HeavyPunch];
        RecognitionState recognition = RecognitionState.Empty;
        FighterActionTick? started = null;
        for (int frame = 0; frame < 12 && started is null; frame++)
        {
            InputBits bits = frame < schedule.Length ? schedule[frame] : InputBits.None;
            recognition = recognition.Advance(bits, Facing.Right, frame, 0, definition.Commands,
                useCommandPriority: definition.UseCommandPriority);
            FighterActionTick tick = FighterStateMachine.Tick(FighterLogicState.Standing, null, 0,
                DirectionResolver.Resolve(bits, Facing.Right), recognition, definition, frame,
                opponentDistance: FixedPoint.FromInt(200), opponentBodyDistance: FixedPoint.FromInt(120),
                opponentGroundedNonHitstun: true);
            if (tick.MoveId is not null)
            {
                started = tick;
                Assert.Equal(frame, tick.MoveStartedFrame);
            }
        }

        Assert.NotNull(started);
        Assert.Equal(MoveId, started!.Value.MoveId);
        Assert.Equal(FighterLogicState.Startup, started.Value.State);
        Assert.Equal(5, started.Value.PhaseRemainingFrames);
    }

    [Fact]
    public void StrongFlightReachesTheFloorExactlyOnTheLastAirTick()
    {
        FighterDefinition definition = Load();
        BattleState state = IntoMove(definition, out BattleSimulation sim);
        int takeoffHeight = 0;
        for (int tick = 1; tick < 52; tick++)
        {
            state = Step(sim, state);
            FighterState fighter = state.Fighter(0);
            Assert.Equal(tick, fighter.MoveElapsedFrames);
            if (tick == 9)
            {
                takeoffHeight = fighter.PositionY.ToIntTruncated();
                Assert.Equal(FixedPoint.FromFraction(21, 2), fighter.PositionY);
                Assert.Equal(FixedPoint.FromFraction(21, 2), fighter.VelocityY);
                Assert.True(fighter.IsAirborne);
            }

            if (tick is >= 10 and <= 51)
            {
                Assert.Equal(tick < 52, fighter.AuthoredAirMotion);
                Assert.True(fighter.IsAirborne);
            }
        }

        Assert.Equal(10, takeoffHeight);
        FighterState boundary = state.Fighter(0);
        Assert.Equal(51, boundary.MoveElapsedFrames);
        Assert.Equal(FixedPoint.Zero, boundary.PositionY);
        Assert.Equal(-FixedPoint.FromFraction(21, 2), boundary.VelocityY);
        Assert.True(boundary.AuthoredAirMotion);
        Assert.True(boundary.IsAirborne);

        state = Step(sim, state);
        FighterState landed = state.Fighter(0);
        Assert.Equal(52, landed.MoveElapsedFrames);
        Assert.Equal(FixedPoint.Zero, landed.PositionY);
        Assert.Equal(FixedPoint.Zero, landed.VelocityY);
        Assert.Equal(FixedPoint.Zero, landed.VelocityX);
        Assert.False(landed.AuthoredAirMotion);
        Assert.False(landed.IsAirborne);

        while (state.Fighter(0).MoveElapsedFrames < 67)
            state = Step(sim, state);
        state = Step(sim, state);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
        Assert.Null(state.Fighter(0).MoveId);
    }

    [Fact]
    public void BoundaryTickDoesNotConsumeTheGroundCommand()
    {
        FighterDefinition definition = Load();
        BattleState state = IntoMove(definition, out BattleSimulation sim);
        while (state.Fighter(0).MoveElapsedFrames < 50)
            state = sim.Step(state, FrameInput.Empty(state.Frame)).State;

        int started = state.Fighter(0).MoveStartedFrame;
        BattleStepResult boundary = sim.Step(state, new FrameInput(state.Frame, InputBits.LightPunch, InputBits.None));
        Assert.Equal(51, boundary.State.Fighter(0).MoveElapsedFrames);
        Assert.Equal(FixedPoint.Zero, boundary.State.Fighter(0).PositionY);
        Assert.Equal(MoveId, boundary.State.Fighter(0).MoveId);
        Assert.Equal(started, boundary.State.Fighter(0).MoveStartedFrame);
        Assert.Contains(boundary.State.Fighter(0).RecognitionState.Buffer,
            result => result.Match.CommandId == "5A" && !result.Consumed);

        // 落地首帧（1215）同样只由脚本转换，不消费地面指令。
        BattleStepResult landing = sim.Step(boundary.State, FrameInput.Empty(boundary.State.Frame));
        Assert.Equal(52, landing.State.Fighter(0).MoveElapsedFrames);
        Assert.Equal(started, landing.State.Fighter(0).MoveStartedFrame);
        Assert.Equal(FixedPoint.Zero, landing.State.Fighter(0).VelocityY);

        // 缓冲不会在恢复期内补发：整个剩余招式实例保持不变，恢复结束回到待机。
        BattleState later = landing.State;
        while (later.Fighter(0).MoveId is not null)
        {
            later = Step(sim, later);
            if (later.Fighter(0).MoveId is not null)
                Assert.Equal(started, later.Fighter(0).MoveStartedFrame);
        }
        Assert.Equal(FighterLogicState.Standing, later.Fighter(0).LogicState);
        Assert.Null(later.Fighter(0).MoveId);
        Assert.Equal(-1, later.Fighter(0).MoveStartedFrame);
    }

    [Fact]
    public void LateContactSettlesTheRetainedGenerationPayload()
    {
        FighterDefinition definition = Load();
        BattleState state = IntoMove(definition, out BattleSimulation sim);
        while (state.Fighter(0).MoveElapsedFrames < 26)
            state = Step(sim, state);

        HitDefPayload payload = state.Fighter(0).HitDefPayloads!.Find("strongAir5")!.Value;
        Assert.Equal(25, payload.ExecutedTick);
        Assert.NotNull(payload.Damage);
        int generationVariance = state.Fighter(0).DamageScript.Variance;

        // 目标在最后一个窗口之前不可接触：把一名已经处于空中的对手放到窗口内的位置。
        FixedPoint attackerX = state.Fighter(0).PositionX;
        FighterState victim = FighterState.Create(1, 1000, 0, Facing.Left) with
        {
            PositionX = attackerX + FixedPoint.FromInt(20),
            PositionY = FixedPoint.FromInt(150),
            VelocityY = FixedPoint.Zero,
            LogicState = FighterLogicState.Airborne,
            JumpKind = JumpKind.HighJump,
        };
        state = new BattleState(state.Frame, [state.Fighter(0), victim], state.StateVersion);

        state = Step(sim, state);
        Assert.Equal(27, state.Fighter(0).MoveElapsedFrames);
        Assert.Equal(1000, state.Fighter(1).Health);

        BattleStepResult contact = sim.Step(state, FrameInput.Empty(state.Frame));
        state = contact.State;
        Assert.Equal(28, state.Fighter(0).MoveElapsedFrames);
        Assert.Contains(contact.Events, e => e.Type == BattleEventType.Hit);
        int applied = 1000 - state.Fighter(1).Health;
        int expected = definition.DamageRules!.ApplyPayload(payload.Damage!.Value,
            definition.DamageRules, defenderInHitReaction: false);
        Assert.Equal(expected, applied);
        Assert.NotEqual(0, applied);

        // 载荷仍然属于生成 tick，并在接触时没有被重新求值。
        Assert.Equal(25, state.Fighter(0).HitDefPayloads!.Find("strongAir5")!.Value.ExecutedTick);
        Assert.NotEqual(generationVariance, state.Fighter(0).DamageScript.Variance);
    }
}
