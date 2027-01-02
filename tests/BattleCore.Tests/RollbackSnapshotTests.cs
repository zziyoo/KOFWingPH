using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class RollbackSnapshotTests
{
    [Fact]
    public void ProtocolThreeHasStableReferenceHash()
    {
        Assert.Equal(3, RollbackCheckpoint.ProtocolVersion);
        Assert.Equal(0x97D5D2AE2A54F83FUL, RollbackCheckpoint.ComputeHash(BattleState.CreateDefault()));
    }

    [Fact]
    public void VariableBankOrderIsCanonicalAndLinkedProgramsAreNotRoomStates()
    {
        var state = BattleState.CreateDefault();
        ulong Hash(Dictionary<string, int> variables)
        {
            var action = new SourceActionState(null, 0, variables, [], -1, "I", "S");
            return RollbackCheckpoint.ComputeHash(new BattleState(1,
                [state.Fighter(0) with { SourceAction = action }, state.Fighter(1)], BattleState.CurrentStateVersion));
        }
        var first = Hash(new() { ["var(0)"] = 1, ["var(1)"] = -1 });
        Assert.Equal(first, Hash(new() { ["var(1)"] = -1, ["var(0)"] = 1 }));
        Assert.NotEqual(first, Hash(new() { ["var(1)"] = 1, ["var(0)"] = 1 }));
        var linked = state with { RootThrow = new RootThrowRound(1500, 1500, 0, null, null) };
        Assert.Throws<NotSupportedException>(() => RollbackCheckpoint.ComputeHash(linked));
        Assert.Throws<ArgumentException>(() => new RollbackSession(new BattleSimulation(), linked, 0));
        // A research authority is never silently treated as a normal room snapshot.
        var admitted = state with { SourceAdmittedRoute = new SourceAdmittedRouteHostState(0, null!) };
        Assert.Throws<NotSupportedException>(() => RollbackCheckpoint.ComputeHash(admitted));
        Assert.Throws<ArgumentException>(() => new RollbackSession(new BattleSimulation(), admitted, 0));
    }

    [Fact]
    public void ChecksumIncludesPrivateRecognitionClocksAndSubpixelPosition()
    {
        var f = BattleState.CreateDefault().Fighters;
        ulong Hash(FighterState first) =>
            RollbackCheckpoint.ComputeHash(new BattleState(1, [first, f[1]], BattleState.CurrentStateVersion));
        FighterState WithCommand(bool frozen)
        {
            var match = new CommandMatch("5A", 0, 0, -1, -1, 0, 1, 0, 6, []);
            return f[0] with
            {
                RecoveryInput = new RecoveryBufferedInput(RecoveryInputKind.Command, 0,
                    BufferedResult.UnscopedRecognition(match, inSuperPause: frozen))
            };
        }

        Assert.Equal(Hash(WithCommand(false)), Hash(WithCommand(false)));
        Assert.NotEqual(Hash(WithCommand(false)), Hash(WithCommand(true)));
        Assert.NotEqual(Hash(f[0]), Hash(f[0] with { PositionX = f[0].PositionX + FixedPoint.FromRaw(1) }));
        Assert.NotEqual(Hash(f[0]), Hash(f[0] with { HitstopRemainingFrames = 1 }));
        Assert.NotEqual(Hash(f[0] with { DamageScript = DamageScriptState.FromSeed(700, 0) }),
            Hash(f[0] with { DamageScript = DamageScriptState.FromSeed(701, 0) }));
    }

    [Fact]
    public void ChecksumIncludesProjectilesAllocatorPausesAndTimer()
    {
        var f = BattleState.CreateDefault().Fighters;
        var p = new ProjectileState(1, 0, "wave", "move", 10, 0, 2, 0, 60);
        ulong Hash(ProjectileState projectile, int next = 2, int? timer = null,
            ScriptedPauseState pause = default, SuperPauseState super = default) =>
            RollbackCheckpoint.ComputeHash(new BattleState(1, f, BattleState.CurrentStateVersion,
                projectiles: [projectile], nextProjectileId: next, roundTimerRemainingFrames: timer,
                scriptedPause: pause, superPause: super));

        var variants = new[]
        {
            Hash(p), Hash(p, next: 3), Hash(p, timer: 0), Hash(p, timer: 1),
            Hash(p, pause: new(1, 0, true)), Hash(p, super: new(0, 10, 0)),
            Hash(p with { DynamicDamagePayload = 17 }), Hash(p with { EntityHitstopRemainingFrames = 1 }),
            Hash(p with { TypeId = "wav", SourceMoveId = "emove" })
        };
        Assert.Equal(variants.Length, variants.Distinct().Count());
    }

    [Fact]
    public void RestoringDuringPauseReplaysBothSeatRandomStreamsAndInputHistory()
    {
        static BattleSimulation NewSimulation()
        {
            var rules = new DynamicDamageRules(DamageRatio.One, DamageRatio.One, DamageRatio.One,
                DamageRatio.One, varianceMaximum: 8, counterGraceTicks: 2);
            var fighter = new FighterDefinition("snapshot-test", [], [], damageRules: rules);
            return new BattleSimulation(new FightRoster(fighter, fighter));
        }

        var sim = NewSimulation();
        var initial = new BattleState(0, BattleState.CreateDefault().Fighters, BattleState.CurrentStateVersion,
            roundTimerRemainingFrames: 1000, superPause: new SuperPauseState(0, 5, 0));
        var checkpoint = new RollbackCheckpoint(sim.Step(initial, new FrameInput(0, InputBits.Down, InputBits.Up)).State);
        ulong original = checkpoint.ComputeHash();
        Assert.True(checkpoint.State.SuperPause.IsActive);
        var inputs = Enumerable.Range(1, 120)
            .Select(i => new FrameInput(i, i % 2 == 0 ? InputBits.Right : InputBits.LightKick,
                i % 3 == 0 ? InputBits.Down : InputBits.HeavyPunch)).ToArray();

        ulong[] Replay(BattleSimulation simulation)
        {
            BattleState state = checkpoint.State;
            var hashes = new List<ulong>();
            foreach (FrameInput input in inputs)
            {
                state = simulation.Step(state, input).State;
                hashes.Add(RollbackCheckpoint.ComputeHash(state));
            }
            Assert.NotEqual(0u, state.Fighter(0).DamageScript.RandomState);
            Assert.NotEqual(state.Fighter(0).DamageScript.RandomState, state.Fighter(1).DamageScript.RandomState);
            return hashes.ToArray();
        }

        ulong[] expected = Replay(sim);
        Assert.Equal(original, checkpoint.ComputeHash());
        Assert.Equal(expected, Replay(NewSimulation()));
        Assert.Equal(original, checkpoint.ComputeHash());
    }
}
