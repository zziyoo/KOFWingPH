using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// Pinned regressions for State 260/265 幻魔刻翔.  Native Ikemen probes recorded in
/// docs/clone-zero-import/native-probe.json prove these moves need shared runtime
/// capabilities that the engine still lacks; the moves stay unimplemented instead of
/// being faked with constants.  Flip these assertions when the shared interfaces land.
/// </summary>
public sealed class CloneZeroSpecialBlockersTests
{
    private static FighterDefinition Zero() => FighterDataLoader.Load(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17", "CloneZero2000.json")),
        "CloneZero2000");

    private static AttackDefinition Strike() => new(
        FixedPoint.FromInt(45), FixedPoint.FromInt(60), FixedPoint.FromInt(20), FixedPoint.FromInt(20),
        firstActiveFrame: 0, lastActiveFrame: 3, AttackHeight.Mid, damage: 10, hitstunFrames: 20,
        blockstunFrames: 10, hitstopFrames: 0);

    private static BattleState Step(BattleSimulation sim, BattleState state, InputBits p1, InputBits p2 = InputBits.None) =>
        sim.Step(state, new FrameInput(state.Frame, p1, p2)).State;

    [Fact]
    public void State260And265AreNotFakedInCharacterData()
    {
        FighterDefinition fighter = Zero();
        Assert.Null(fighter.FindMoveById("CloneZero2000Special260"));
        Assert.Null(fighter.FindMoveById("CloneZero2000Special265"));
        Assert.Empty(fighter.FindMoves("6A"));
        Assert.Equal(19, fighter.Moves.Count);
    }

    [Fact]
    public void NeutralSixAFallsBackToFiveAUntilState260Exists()
    {
        // Native Ikemen neutral forward+LP enters State 260 (native-probe special260_hit).
        // NewKOF has no 6A command/move yet, so the bare 5A command is the current fallback.
        FighterDefinition fighter = Zero();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0, new[] {
            FighterState.Create(0, 1000, -30, Facing.Right),
            FighterState.Create(1, 1000, 30, Facing.Left) }, BattleState.CreateDefault().StateVersion);
        state = Step(sim, state, InputBits.Right | InputBits.LightPunch);
        Assert.Equal("CloneZero2000Normal200", state.Fighter(0).MoveId);
    }

    [Fact]
    public void State260NeedsDownwardGroundVelocityAndGroundBounceReaction()
    {
        // Native State 260 ground hit: P2 5000 -> 5030(y=20) -> 5050(y=41.1) -> 5100 -> 5101 -> 5110 -> 5120,
        // 94 frames from hit to neutral.  AttackDefinition only accepts non-negative launch magnitudes;
        // DiveSlam additionally requires launchOnAirborneOnly (air-only), so no ground slam exists.
        Assert.Throws<ArgumentOutOfRangeException>(() => new AttackDefinition(
            FixedPoint.FromInt(30), FixedPoint.FromInt(50), FixedPoint.FromInt(20), FixedPoint.FromInt(20),
            firstActiveFrame: 0, lastActiveFrame: 0, AttackHeight.Mid, damage: 10, hitstunFrames: 10,
            blockstunFrames: 10, hitstopFrames: 0, launchVelocityY: FixedPoint.FromInt(-20)));
        Assert.Throws<ArgumentException>(() => new AttackDefinition(
            FixedPoint.FromInt(30), FixedPoint.FromInt(50), FixedPoint.FromInt(20), FixedPoint.FromInt(20),
            firstActiveFrame: 0, lastActiveFrame: 0, AttackHeight.Mid, damage: 10, hitstunFrames: 10,
            blockstunFrames: 10, hitstopFrames: 0, launchVelocityY: FixedPoint.FromInt(20),
            knockdownFrames: 5, launchOnAirborneOnly: false,
            launchReaction: new LaunchReactionProfile(
                impactFrames: 1, bounceHorizontalRetention: FixedPoint.One,
                bounceVerticalVelocity: FixedPoint.FromInt(5), bounceGravity: FixedPoint.FromInt(1),
                lieDownFrames: 4, wakeupFrames: 4, riseFrames: 1, lieImpactFrames: 1,
                transitionGravitySteps: 1, diveSlam: new LaunchDiveSlam(FixedPoint.One))));
    }

    [Fact]
    public void CancelOnlyCommandTargetRoutingIsNotAvailable()
    {
        // State 265 is only reachable through contact-cancel routes (CMD State -1), never neutral 6A.
        // NewKOF's FindMoves excludes IsFollowUp moves, and TryCancel matches targets through
        // FindMoves(commandId), so a follow-up move cannot be a cancel target yet.
        var commands = new[] {
            new CommandDefinition("5A", Array.Empty<CommandDirection>(), InputBits.LightPunch, priority: 5, bufferLifetimeFrames: 8),
            new CommandDefinition("5B", Array.Empty<CommandDirection>(), InputBits.HeavyPunch, priority: 5, bufferLifetimeFrames: 8),
        };
        var cancel = new CancelDefinition("Target", 0, 20, MoveCancelPhases.Active | MoveCancelPhases.Recovery,
            requiresHitConfirm: true, requiresBlockConfirm: true, minimumContactAge: 1, maximumContactAge: 5);
        var source = new MoveDefinition("Jab", "5A", 1, 4, 8, attacks: [Strike()], cancels: [cancel]);
        var target = new MoveDefinition("Target", "5B", 1, 4, 2, attacks: [Strike()], isFollowUp: true);
        var fighter = new FighterDefinition("CancelOnlyProbe", commands, [source, target]);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = new(0, new[] {
            FighterState.Create(0, 1000, -60, Facing.Right),
            FighterState.Create(1, 1000, 0, Facing.Left) }, BattleState.CreateDefault().StateVersion);
        state = Step(sim, state, InputBits.LightPunch);
        int guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 10)
            state = Step(sim, state, InputBits.None);
        int contactTick = state.Fighter(0).LastContactMoveTick!.Value;
        while (state.Fighter(0).MoveElapsedFrames < contactTick + 1)
            state = Step(sim, state, InputBits.None);
        state = Step(sim, state, InputBits.HeavyPunch);
        Assert.Equal("Jab", state.Fighter(0).MoveId);
        Assert.True(fighter.FindMoveById("Target")!.IsFollowUp);
        Assert.Empty(fighter.FindMoves("5B"));
    }
}
