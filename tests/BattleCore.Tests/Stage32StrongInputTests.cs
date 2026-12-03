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
/// 阶段 32 强版 1210 输入矩阵：与弱版/普通技竞争、Helper 时钟、取消入边与模式隔离。
/// 全部使用生成候选配置（与真实 Vulkan 加载同一份 JSON），不复制静态规则。
/// </summary>
public sealed class Stage32StrongInputTests
{
    private const string Strong = "TerryRisingTackle1210";
    private const string Weak = "TerryRisingTackle1200";
    private const string LightPunch205 = "TerryStandLightPunch205";
    private const string BackKnuckle300 = "TerryBackKnuckle300";
    private const string Blowback250 = "TerryGroundBlowback250";

    private static readonly InputBits Forward = InputBits.Right;
    private static readonly InputBits Down = InputBits.Down;
    private static readonly InputBits DownForward = InputBits.Right | InputBits.Down;

    private static FighterDefinition Load(string mode = "default")
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "data", "imported-characters", "terry98-stage32-tackle-r1", $"{mode}.fighter.json");
        Assert.True(File.Exists(path), $"missing generated profile {path}");
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    private static BattleState Idle(FighterDefinition definition, out BattleSimulation sim)
    {
        sim = new BattleSimulation(new FightRoster(definition, definition));
        return new BattleState(0, [
            FighterState.Create(0, 1000, -300, Facing.Right),
            FighterState.Create(1, 1000, 600, Facing.Left)], BattleState.CurrentStateVersion);
    }

    /// <summary>按给定输入序列推进，返回发动帧与招式（-1/null = 未发动）。</summary>
    private static (int Frame, string? MoveId, BattleState State) Run(
        FighterDefinition definition, IEnumerable<InputBits> schedule, int frames = 60)
    {
        BattleState state = Idle(definition, out BattleSimulation sim);
        InputBits[] inputs = schedule.ToArray();
        string? startedMove = null;
        int startedFrame = -1;
        for (int frame = 0; frame < frames; frame++)
        {
            InputBits bits = frame < inputs.Length ? inputs[frame] : InputBits.None;
            state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;
            if (state.Fighter(0).MoveStartedFrame == frame && state.Fighter(0).MoveId is { } move)
            {
                startedMove = move;
                startedFrame = frame;
                break;
            }
        }

        return (startedFrame, startedMove, state);
    }

    private static (int Frame, string? MoveId, BattleState State) RunGesture(
        FighterDefinition definition, InputBits button) =>
        Run(definition, [Forward, Down, DownForward, DownForward | button]);

    [Fact]
    public void StrongCommandMatchesTheAuditedContract()
    {
        FighterDefinition definition = Load();
        CommandDefinition command = definition.Commands.Single(c => c.CommandId == Strong);
        Assert.Equal(new[] { CommandDirection.Forward, CommandDirection.Down, CommandDirection.DownForward },
            command.DirectionSequence);
        Assert.Equal(InputBits.HeavyPunch, command.RequiredButtons);
        Assert.Equal(9, command.Priority);
        Assert.Equal(14, command.MaxSequenceFrames);
        Assert.Equal(0, command.ButtonToleranceFrames);
        Assert.Equal(0, command.BufferLifetimeFrames);
        Assert.True(command.ReserveGroundInput);
        Assert.True(command.MatchHeldMotion);
        Assert.True(command.MatchCompletedMotion);
        Assert.True(command.MatchInitialCardinalRelease);
        Assert.Equal(12, command.BufferPolicy!.HelperTicks);
        Assert.Equal(1, command.BufferPolicy.HelperHeldDecay);
        Assert.Equal(4, command.BufferPolicy.HelperReleasedDecay);
        Assert.True(command.BufferPolicy.PreserveDuringHitPause);
        Assert.False(command.BufferPolicy.HelperRunsDuringGlobalPause);

        // 弱版保持原审计合同：同一手势、轻拳、同优先级。
        CommandDefinition weak = definition.Commands.Single(c => c.CommandId == Weak);
        Assert.Equal(InputBits.LightPunch, weak.RequiredButtons);
        Assert.Equal(9, weak.Priority);
        Assert.Equal(command.DirectionSequence, weak.DirectionSequence);
    }

    [Fact]
    public void StrongAndWeakTackleCompeteOnTheButton()
    {
        FighterDefinition definition = Load();
        (int strongFrame, string? strongMove, _) = RunGesture(definition, InputBits.HeavyPunch);
        Assert.Equal(3, strongFrame);
        Assert.Equal(Strong, strongMove);

        (int weakFrame, string? weakMove, _) = RunGesture(definition, InputBits.LightPunch);
        Assert.Equal(3, weakFrame);
        Assert.Equal(Weak, weakMove);

        // 同帧双键：两个候选同优先级，按 CMD 顺序取先定义的弱版，且只发动一次。
        (int bothFrame, string? bothMove, BattleState state) = RunGesture(definition,
            InputBits.LightPunch | InputBits.HeavyPunch);
        Assert.Equal(3, bothFrame);
        Assert.Equal(Weak, bothMove);
        Assert.Equal(Weak, state.Fighter(0).MoveId);
        Assert.Equal(3, state.Fighter(0).MoveStartedFrame);

        // 已消费的手势在无新输入时不会再次发动。
        BattleSimulation sim = new(new FightRoster(definition, definition));
        BattleState after = state;
        for (int i = 0; i < 6; i++)
            after = sim.Step(after, FrameInput.Empty(after.Frame)).State;
        Assert.Equal(Weak, after.Fighter(0).MoveId);
        Assert.Equal(state.Fighter(0).MoveStartedFrame, after.Fighter(0).MoveStartedFrame);
    }

    [Fact]
    public void StrongGestureRequiresTheCompletedMotionInsideTheAuditedWindow()
    {
        FighterDefinition definition = Load();

        // 末方向按住时按键成立（matchHeldMotion + matchCompletedMotion）。
        Assert.Equal(Strong, RunGesture(definition, InputBits.HeavyPunch).MoveId);

        // 完成手势后的独立按键步仍属于同一手势（matchCompletedMotion），但受 14 帧跨度约束。
        Assert.Equal(Strong,
            Run(definition, [Forward, Down, DownForward, InputBits.None, InputBits.HeavyPunch]).MoveId);
        Assert.Equal(Strong, Run(definition, [Forward, Down, DownForward, .. new InputBits[11],
            InputBits.HeavyPunch]).MoveId);
        Assert.Equal(Strong, Run(definition, [Forward, Down, DownForward, .. new InputBits[12],
            InputBits.HeavyPunch]).MoveId);
        Assert.NotEqual(Strong, Run(definition, [Forward, Down, DownForward, .. new InputBits[13],
            InputBits.HeavyPunch]).MoveId);

        // 手势尚未完成（DF 之前）按键：不成立。
        Assert.NotEqual(Strong,
            Run(definition, [Forward, Down | InputBits.HeavyPunch, DownForward]).MoveId);
    }

    [Fact]
    public void HelperClockSurvivesHitPauseAndFreezesDuringGlobalPause()
    {
        FighterDefinition definition = Load();
        CommandDefinition command = definition.Commands.Single(c => c.CommandId == Strong);
        RecognitionState recognition = Recognize(definition, startFrame: 0);
        Assert.Contains(recognition.Buffer, result => result.Match.CommandId == Strong && !result.Consumed);

        // 松开按键：Helper 按 releasedDecay=4 衰减，寿命 2..4 帧。
        RecognitionState released = recognition;
        int frame = 4;
        int releasedFrames = 0;
        while (Contains(released, Strong) && releasedFrames < 40)
        {
            released = released.Advance(InputBits.None, Facing.Right, frame++, 0, definition.Commands,
                useCommandPriority: definition.UseCommandPriority);
            releasedFrames++;
        }
        Assert.InRange(releasedFrames, 2, 4);

        // 全局暂停：该 Helper 被暂停（helperRunsDuringGlobalPause=false），20 帧内不失效。
        frame = 4;
        RecognitionState paused = recognition;
        for (int i = 0; i < 20; i++)
            paused = paused.Advance(InputBits.None, Facing.Right, frame++, 0, definition.Commands,
                useCommandPriority: definition.UseCommandPriority, globalPaused: true);
        Assert.True(Contains(paused, Strong));
        int resumedFrames = 0;
        while (Contains(paused, Strong) && resumedFrames < 40)
        {
            paused = paused.Advance(InputBits.None, Facing.Right, frame++, 0, definition.Commands,
                useCommandPriority: definition.UseCommandPriority);
            resumedFrames++;
        }
        Assert.InRange(resumedFrames, 2, 4);

        // HitPause：根时钟保留（preserveDuringHitPause），20 帧停顿内输入不丢失。
        frame = 4;
        RecognitionState hitPaused = recognition;
        for (int i = 0; i < 20; i++)
            hitPaused = hitPaused.Advance(InputBits.None, Facing.Right, frame++, 0, definition.Commands,
                useCommandPriority: definition.UseCommandPriority, inHitPause: true);
        Assert.True(Contains(hitPaused, Strong));

        Assert.Equal(4, command.BufferPolicy!.HelperReleasedDecay);
    }

    private static RecognitionState Recognize(FighterDefinition definition, int startFrame)
    {
        InputBits[] motion = [Forward, Down, DownForward, DownForward | InputBits.HeavyPunch];
        RecognitionState recognition = RecognitionState.Empty;
        int frame = startFrame;
        foreach (InputBits bits in motion)
            recognition = recognition.Advance(bits, Facing.Right, frame++, 0, definition.Commands,
                useCommandPriority: definition.UseCommandPriority);
        return recognition;
    }

    private static bool Contains(RecognitionState recognition, string commandId) =>
        recognition.Buffer.Any(result => result.Match.CommandId == commandId && !result.Consumed);

    [Fact]
    public void HitPauseInputStartsTheStrongTackleAfterThaw()
    {
        FighterDefinition definition = Load();
        BattleSimulation sim = new(new FightRoster(definition, definition));
        BattleState state = new(0, [
            FighterState.Create(0, 1000, -300, Facing.Right) with { HitstopRemainingFrames = 4 },
            FighterState.Create(1, 1000, 600, Facing.Left)], BattleState.CurrentStateVersion);

        InputBits[] motion = [Forward, Down, DownForward, DownForward | InputBits.HeavyPunch];
        for (int frame = 0; frame < motion.Length; frame++)
            state = sim.Step(state, new FrameInput(state.Frame, motion[frame], InputBits.None)).State;
        Assert.Null(state.Fighter(0).MoveId);            // 停顿期间不发动，输入留在缓冲

        for (int i = 0; i < 4 && state.Fighter(0).MoveId is null; i++)
            state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
        Assert.Equal(Strong, state.Fighter(0).MoveId);
        Assert.Equal(4, state.Fighter(0).MoveStartedFrame);  // 解冻首帧提交
        Assert.Equal(0, state.Fighter(0).HitstopRemainingFrames);
    }

    [Fact]
    public void ModeTwoHasNoStrongRouteFromTheSameGesture()
    {
        FighterDefinition definition = Load("mode2");
        Assert.Null(definition.FindMoveById(Strong));
        Assert.DoesNotContain(definition.Commands, command => command.CommandId == Strong);

        (_, string? move, BattleState state) = RunGesture(definition, InputBits.HeavyPunch);
        Assert.NotEqual(Strong, move);
        Assert.NotEqual(Strong, state.Fighter(0).MoveId);
    }

    [Fact]
    public void CancelRoutesReachTheStrongTackleOnlyWhereAuthored()
    {
        FighterDefinition definition = Load();

        // 原版普通技/特殊技的强版入边：窗口与弱版严格并列（弱版已有阶段 31 证据）。
        (string Move, int First, int Last, bool Whiff)[] routes =
        [
            ("TerryStandLightPunch205", 4, 6, true),
            ("TerryStandLightPunch200", 4, 6, true),
            ("TerryStandHeavyPunch215", 4, 12, true),
            ("TerryStandLightKick235", 5, 8, true),
            ("TerryStandHeavyKick245", 4, 8, true),
            ("TerryCrouchLightPunch400", 4, 4, true),
            ("TerryCrouchHeavyPunch410", 6, 12, true),
            ("TerryCrouchHeavyKick440", 11, 17, true),
        ];
        foreach ((string moveId, int first, int last, bool whiff) in routes)
        {
            CancelDefinition[] cancels = definition.FindMoveById(moveId)!.Cancels
                .Where(cancel => cancel.TargetMoveId == Strong).ToArray();
            CancelDefinition cancel = Assert.Single(cancels);
            Assert.Equal((first, last), (cancel.WindowFirstFrame, cancel.WindowLastFrame));
            Assert.Equal(whiff, cancel.AllowWhiff);
            Assert.Equal(MoveCancelPhases.Active, cancel.Phases);
        }

        // 300：命中或格挡确认后、窗口 18..19（空挥不可）。
        CancelDefinition from300 = definition.FindMoveById(BackKnuckle300)!.Cancels
            .Single(cancel => cancel.TargetMoveId == Strong);
        Assert.Equal((18, 19), (from300.WindowFirstFrame, from300.WindowLastFrame));
        Assert.True(from300.RequiresHitConfirm);
        Assert.True(from300.RequiresBlockConfirm);
        Assert.False(from300.AllowWhiff);

        // 250：空挥窗口 24..25。
        CancelDefinition from250 = definition.FindMoveById(Blowback250)!.Cancels
            .Single(cancel => cancel.TargetMoveId == Strong);
        Assert.Equal((24, 25), (from250.WindowFirstFrame, from250.WindowLastFrame));
        Assert.True(from250.AllowWhiff);

        // 原版没有的路线不得添加：蹲轻腿、310、以及两个 Tackle 本体都没有出边。
        foreach (string source in new[] { "TerryCrouchLightKick430", "TerryRisingUpper310",
                     "TerryStandHeavyPunch210", "TerryStandLightKick230", "TerryStandHeavyKick240",
                     Weak, Strong })
        {
            MoveDefinition move = definition.FindMoveById(source)!;
            Assert.DoesNotContain(move.Cancels, cancel => cancel.TargetMoveId == Strong);
        }

        // 310 的强版许可只存在于「被反制后」的保留取消（与弱版并列），不是普通出边。
        ReservedCancelDefinition reserved = definition.FindMoveById("TerryRisingUpper310")!.ReservedCancels
            .Single(rule => rule.CommandId == Strong);
        Assert.Equal((4, 9), (reserved.WindowFirstFrame, reserved.WindowLastFrame));
        Assert.Equal(MoveCancelPhases.Active, reserved.Phases);
        Assert.True(reserved.RequiresReversalConfirm);
        Assert.True(reserved.RequiresHitConfirm);
        Assert.True(reserved.RequiresBlockConfirm);
        Assert.Equal(1, reserved.MaximumContactAge);

        // 1210/1200 自身没有出边（原版空中段不可取消）。
        Assert.Empty(definition.FindMoveById(Strong)!.Cancels);
        Assert.Empty(definition.FindMoveById(Weak)!.Cancels);
    }

    [Fact]
    public void ReversedRisingUpperCanCancelIntoTheStrongTackle()
    {
        FighterDefinition definition = Load();
        foreach (int elapsed in new[] { 4, 6, 9 })
            Assert.True(ReversedUpperCancels(definition, elapsed, reversed: true));

        // 未被反制：310 没有通往强版的普通出边。
        Assert.False(ReversedUpperCancels(definition, 5, reversed: false));
        // 接触年龄过期（elapsed − MoveTick > 1）或被反制后的下一帧窗口外：拒绝。
        Assert.False(ReversedUpperCancels(definition, 7, reversed: true, contactAge: 3));
        Assert.False(ReversedUpperCancels(definition, 10, reversed: true));
    }

    private static bool ReversedUpperCancels(FighterDefinition definition, int elapsed, bool reversed,
        int contactAge = 1)
    {
        var upper = definition.FindMoveById("TerryRisingUpper310")!;
        FighterState fighter = FighterState.Create(0, 1000, -200, Facing.Right) with
        {
            LogicState = FighterLogicState.Active,
            MoveId = upper.MoveId,
            MoveStartedFrame = 0,
            MoveElapsedFrames = elapsed,
            PhaseRemainingFrames = Math.Max(1, 10 - elapsed),
        };
        ReversalConfirmation? reversal = reversed
            ? new ReversalConfirmation(3, elapsed - contactAge, 1)
            : null;
        FighterActionTick tick = FighterStateMachine.Tick(fighter.LogicState, fighter.MoveId,
            fighter.PhaseRemainingFrames, DirectionResolver.Resolve(InputBits.None, Facing.Right),
            BufferedStrong(definition), definition, frame: 5,
            fighter.UpHeldLastFrame, fighter.StunRemainingFrames, fighter.MoveStartedFrame,
            fighter.HitConfirmFrame, fighter.BlockConfirmFrame, moveElapsedFrames: elapsed,
            opponentDistance: FixedPoint.FromInt(200), opponentBodyDistance: FixedPoint.FromInt(60),
            opponentGroundedNonHitstun: true, reversed: reversal);
        bool allowed = tick.MoveId == Strong && tick.MoveStartedFrame == 5;
        if (!allowed)
            Assert.NotEqual(Strong, tick.MoveId);
        return allowed;
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public void LightPunchCancelWindowBoundsAreExact(int elapsed, bool allowed)
    {
        // 205 的第 4..6 个有效 tick 允许取消；窗口外（含下一帧）拒绝，即使指令已缓冲。
        FighterDefinition definition = Load();
        Assert.Equal(allowed, TryCancelFromLightPunch(definition, elapsed));
    }

    [Theory]
    [InlineData(17, false)]
    [InlineData(18, true)]
    [InlineData(19, true)]
    [InlineData(20, false)]
    public void BackKnuckleCancelRequiresAConfirmedContactInsideTheWindow(int elapsed, bool allowed)
    {
        // 300 的窗口 18..19 且需要命中/格挡确认：确认帧必须来自更早帧的同一实例。
        FighterDefinition definition = Load();
        Assert.Equal(allowed, TryCancelFromBackKnuckle(definition, elapsed, confirmed: true));
        Assert.False(TryCancelFromBackKnuckle(definition, elapsed, confirmed: false));
    }

    private static RecognitionState BufferedStrong(FighterDefinition definition)
    {
        RecognitionState recognition = Recognize(definition, startFrame: 0);
        Assert.Contains(recognition.Buffer, result => result.Match.CommandId == Strong && !result.Consumed);
        return recognition;
    }

    private static bool TryCancelFromLightPunch(FighterDefinition definition, int elapsed)
    {
        FighterState fighter = FighterState.Create(0, 1000, -240, Facing.Right) with
        {
            LogicState = elapsed < 3 ? FighterLogicState.Startup
                : elapsed < 7 ? FighterLogicState.Active : FighterLogicState.Recovery,
            MoveId = LightPunch205,
            MoveStartedFrame = 0,
            MoveElapsedFrames = elapsed,
            PhaseRemainingFrames = elapsed < 3 ? 3 - elapsed : elapsed < 7 ? 7 - elapsed : 12 - elapsed,
        };
        return CancelsIntoStrong(definition, fighter, BufferedStrong(definition), frame: 3, elapsed);
    }

    private static bool TryCancelFromBackKnuckle(FighterDefinition definition, int elapsed, bool confirmed)
    {
        FighterState fighter = FighterState.Create(0, 1000, -240, Facing.Right) with
        {
            LogicState = elapsed < 20 ? FighterLogicState.Active : FighterLogicState.Recovery,
            MoveId = BackKnuckle300,
            MoveStartedFrame = 0,
            MoveElapsedFrames = elapsed,
            PhaseRemainingFrames = elapsed < 20 ? 20 - elapsed : 47 - elapsed,
            HitConfirmFrame = confirmed ? 1 : -1,
        };
        return CancelsIntoStrong(definition, fighter, BufferedStrong(definition), frame: 3, elapsed);
    }

    private static bool CancelsIntoStrong(FighterDefinition definition, FighterState fighter,
        RecognitionState recognition, int frame, int elapsed)
    {
        FighterActionTick tick = FighterStateMachine.Tick(fighter.LogicState, fighter.MoveId,
            fighter.PhaseRemainingFrames, DirectionResolver.Resolve(InputBits.None, Facing.Right), recognition,
            definition, frame, fighter.UpHeldLastFrame, fighter.StunRemainingFrames, fighter.MoveStartedFrame,
            fighter.HitConfirmFrame, fighter.BlockConfirmFrame, moveElapsedFrames: elapsed,
            opponentDistance: FixedPoint.FromInt(240), opponentBodyDistance: FixedPoint.FromInt(60),
            opponentGroundedNonHitstun: true);
        return tick.MoveId == Strong && tick.MoveStartedFrame == frame;
    }
}
