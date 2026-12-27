using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class R19CommandBranchTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Q6TargetStateRejectsUnprovedOrdinaryAcquisitionRecording(int seat)
    {
        var (sim, start, tape) = HiddenSequenceTests.Joint(seat);
        // The Q5 recorder models a different, ordinary root acquisition.
        // It has no evidence for this borrowed bank or its release clock.
        Assert.Throws<NotSupportedException>(() =>
        {
            var mixed = new BattleSimulation(sim.Roster, sim.Stage, recordTargetAcquisitions: true);
            var state = start;
            for (int t = 0; t < 38; t++)
                state = mixed.Step(state, tape[t]).State;
            Assert.True(state.Fighter(1-seat).SequenceReaction!.Borrowed);
            Assert.Fail($"Already borrowed, Q5 history = {state.TargetAcquisitions?.Records.Count}.");
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Q6RejectsUnverifiedPeerAndReturnIdentity(int seat)
    {
        var (sim, state, tape) = HiddenSequenceTests.Joint(seat);
        var zero = HiddenRuntime.Zero;
        var unknown = new ProjectileDefinition("8100",
            new AttackDefinition(-155,125,5,5,damage:44,hitstopFrames:2,hitstunFrames:10),
            10,lifetimeFrames:48,interaction:new(reflectable:true,clashesWithProjectiles:false));
        var peer = ReflectionHelperTests.WithOpponent("joint_p" + (seat + 1), zero, inputShot: unknown);
        Assert.Throws<NotSupportedException>(() => new BattleSimulation(peer.Roster,sim.Stage));
        Assert.Throws<NotSupportedException>(() => new BattleSimulation(
            new FightRoster(zero,zero,usePlayerRecoveryRules:true),sim.Stage));
        for (int i = 0; i < 39; i++) state = sim.Step(state, tape[i]).State;
        var shot = Assert.Single(state.Projectiles);
        var before = BattleCheckpoint.Write(state);
        BattleState Replace(params ProjectileState[] shots) => new(state.Frame, state.Fighters, state.StateVersion,
            projectiles: shots, nextProjectileId: state.NextProjectileId + 1);
        Assert.Throws<ArgumentException>(() => Replace(shot, shot with {ProjectileId = state.NextProjectileId}));
        Assert.Throws<InvalidOperationException>(() => sim.Step(Replace(shot with {DynamicDamagePayload = 112}), tape[39]));
        Assert.Throws<InvalidOperationException>(() => sim.Step(Replace(shot with {IsHelperReturn = false}), tape[39]));
        Assert.Equal(before, BattleCheckpoint.Write(state));
    }

    [R19NormalPursuitTests.PursuitTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void Q6RejectOverlappingOwnersBeforeAnySettlement(int seat)
    {
        var (sim, start, tape) = HiddenSequenceTests.Joint(seat);
        var state = start;
        var run = R19NormalPursuitTests.Program().Open(true, new NormalThrowSettings(seat) { Pursue = true });
        var d = Start(seat, "pause");
        var host = BattleSimulation.ForRootReversal(Plan(seat, "pause"));
        for (int i = 0; i < 37; i++)
        {
            state = sim.Step(state, tape[i]).State;
            run.StepExact(1, t => R19NormalPursuitTests.Tape(t, seat, 216, true));
            d = host.Step(d, Input(seat, "pause", i)).State;
        }
        Assert.True(state.Fighter(seat).StrikeSequence!.Pending);
        Assert.NotNull(state.Fighter(seat).ReflectionHelper);
        Assert.NotNull(run.CurrentState.NormalThrow);
        Assert.NotNull(d.Fighter(seat).RootReversal);
        var mixed = state with { NormalThrow = run.CurrentState.NormalThrow };
        Assert.Throws<NotSupportedException>(() => sim.Step(mixed, tape[37]));
        Assert.Throws<NotSupportedException>(() => sim.Step(
            state with { SourceGameTimeBase = 100 }, tape[37]));
        Assert.Throws<NotSupportedException>(() => new BattleSimulation(sim.Roster, sim.Stage,
            recordTargetAcquisitions: true));
        Assert.Throws<NotSupportedException>(() => BattleCheckpoint.Write(mixed));
        var actors = state.Fighters.Select((f, i) => f with { RootReversal = d.Fighter(i).RootReversal }).ToArray();
        var dispatch = new BattleState(37, actors, state.StateVersion, projectiles: state.Projectiles,
            nextProjectileId: state.NextProjectileId);
        Assert.Throws<NotSupportedException>(() => host.Step(dispatch, tape[37]));
        Assert.Throws<NotSupportedException>(() => sim.Step(dispatch, tape[37]));
        Assert.Throws<NotSupportedException>(() => BattleCheckpoint.Write(dispatch));
        byte[] saved = BattleCheckpoint.Write(state);
        Assert.Throws<JsonException>(() => BattleCheckpoint.WriteHistorical(state));
        var forged = JsonNode.Parse(saved)!;
        Assert.Equal("Q6/E/GroundReflection", (string?)forged["RootSchema"]);
        forged["RootSchema"] = "Q3/F/NormalThrow+Pursuit";
        Assert.Throws<JsonException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(forged)));
        var after = sim.Step(BattleCheckpoint.Read(saved), tape[37]).State;
        Assert.True(after.Fighter(1-seat).SequenceReaction!.Borrowed);
        Assert.Equal(1333, after.Fighter(1-seat).Health);
        Assert.Equal(saved, BattleCheckpoint.Write(state));
    }
}
