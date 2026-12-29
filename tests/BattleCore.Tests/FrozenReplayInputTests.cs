using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class FrozenReplayInputTests
{
    private const InputBits A = InputBits.LightPunch;
    private const InputBits C = InputBits.HeavyPunch;
    private const InputBits CD = C | InputBits.HeavyKick;
    private const InputBits Diagonal = InputBits.Down | InputBits.Right;

    private static BattleState Play(FightRoster roster, params InputBits[] inputs)
    {
        var sim = new BattleSimulation(roster);
        var state = BattleState.CreateDefault();
        foreach (var bits in inputs)
            state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;
        return state;
    }

    [Fact]
    public void DirectionalReservationUsesTheReplayRevisionWithoutChangingTheSharedFighter()
    {
        var fighter = new FighterDefinition("Reservation", [
            new CommandDefinition("3C", [CommandDirection.DownForward], C, priority: 2,
                buttonToleranceFrames: 0, bufferLifetimeFrames: 0, reserveGroundInput: true),
            new CommandDefinition("C", [], C)
        ], [new MoveDefinition("Heavy", "C", 3, 2, 2)], useCommandPriority: true);
        var current = new FightRoster(fighter, fighter);
        var archive = FightRoster.ForFrozenReplay(fighter, fighter);
        const InputBits input = Diagonal | CD;
        Assert.Equal("Heavy", Play(current, input).Fighter(0).MoveId);
        var recorded = Play(archive, input).Fighter(0);
        Assert.Null(recorded.MoveId);
        Assert.Contains(recorded.RecognitionState.Buffer, b => b.Match.CommandId == "3C");
        Assert.Equal("Heavy", Play(current, input).Fighter(0).MoveId);
        Assert.Null(Play(current, Diagonal | C).Fighter(0).MoveId);
    }

    [Fact]
    public void HeldMotionUsesTheOriginalEdgeAndStillRequiresItsOwnButton()
    {
        var fighter = new FighterDefinition("Motion", [
            new CommandDefinition("236A", [CommandDirection.Down, CommandDirection.DownForward,
                CommandDirection.Forward], A, buttonToleranceFrames: 0, matchHeldMotion: true)
        ], [new MoveDefinition("Wave", "236A", 3, 2, 2)], useCommandPriority: true);
        var current = new FightRoster(fighter, fighter);
        var archive = FightRoster.ForFrozenReplay(fighter, fighter);
        string? Resolve(FightRoster roster, InputBits buttons) =>
            Play(roster, InputBits.Down, Diagonal, InputBits.Right, InputBits.Right | buttons).Fighter(0).MoveId;
        Assert.Null(Resolve(current, A | CD));
        Assert.Equal("Wave", Resolve(archive, A | CD));
        Assert.Null(Resolve(archive, CD));
        Assert.Equal("Wave", Resolve(current, A));
    }

    [Fact]
    public void GroundTechPreservesOnlyTheHistoricalBufferForItsAuthoredLifetime()
    {
        var fighter = new FighterDefinition("Recovery", [
            new CommandDefinition("A", [], A, buttonToleranceFrames: 0, bufferLifetimeFrames: 2)
        ], [], useCommandPriority: true);
        var profile = new LaunchReactionProfile(2, 0, 4, 1, 10, 5, 3, 2, 1,
            groundTech: new GroundTechProfile(5, 10, 4, 2, FixedPoint.FromFraction(9, 10)));
        var falling = FighterState.Create(0, 1000, -80, Facing.Right) with
        {
            LogicState = FighterLogicState.AirHitstun, VelocityY = -1, HitLaunchGravity = 1,
            LaunchReaction = new LaunchReactionState(profile, LaunchReactionPhase.Fall, 1, GroundCrossed: true)
        };
        var initial = new BattleState(0, [falling, FighterState.Create(1, 1000, 80, Facing.Left)],
            BattleState.CurrentStateVersion);
        foreach (bool historical in new[] { false, true })
        {
            var sim = new BattleSimulation(historical ? FightRoster.ForFrozenReplay(fighter, fighter)
                : new FightRoster(fighter, fighter));
            var state = initial;
            for (int frame = 0; frame < 4; frame++)
            {
                var bits = frame == 0 ? A | InputBits.LightKick : InputBits.None;
                state = sim.Step(state, new FrameInput(frame, bits, InputBits.None)).State;
                var p = state.Fighter(0);
                Assert.Equal(LaunchReactionPhase.Tech, p.LaunchReaction?.Phase);
                Assert.Equal(historical && frame < 3, p.RecognitionState.Buffer.Any(b => b.Match.CommandId == "A"));
            }
        }
    }

    [Fact]
    public void RollbackRejectsHistoricalInputSemantics()
    {
        var current = FightRoster.CreateEmpty();
        var archive = FightRoster.ForFrozenReplay(current.Player1, current.Player2);
        Assert.Throws<ArgumentException>(() => new RollbackSession(
            new BattleSimulation(archive), BattleState.CreateDefault(), 0));
    }
}
