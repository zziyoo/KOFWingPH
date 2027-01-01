using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.O2;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class Q2ReplayTests
{
    [Fact]
    public void FirstKMatchPreservesTheSampleAcrossPruningAndRollback()
    {
        var file = Path.GetFullPath("../../../../../data/characters/terry98-mvp-d-default/default.fighter.json",
            AppContext.BaseDirectory);
        var fighter = FighterDataLoader.LoadDocument(File.ReadAllText(file), file).Definition;
        var roster = new FightRoster(fighter, fighter, usePlayerRecoveryRules: false);
        var initial = BattleState.CreateDefault();
        var state = new BattleState(0, initial.Fighters, initial.StateVersion,
            roundTimerRemainingFrames: 99 * BattleCoreInfo.LogicFrameRate);
        var expert = AiDifficultyProfile.For(AiDifficulty.Expert);
        var ai = new AiInputSource(() => state, roster, new InputBuffer(),
            new AiController(expert, AiTactic.Offensive), new AiController(expert), 7u);
        var sim = new BattleSimulation(roster, playRoundEndOutro: false);
        var fields = ReplayV29.ForRoster(roster);
        byte[] Stored(object value) => JsonSerializer.SerializeToUtf8Bytes(value, fields);
        for (int t = 0; t <= 34; t++)
        {
            var input = ai.Prepare(t);
            var wire = BattleCheckpoint.Write(state);
            var loaded = BattleCheckpoint.Read(wire);
            Assert.Equal(wire, BattleCheckpoint.Write(loaded));
            Assert.Equal(Stored(state), Stored(loaded));
            var step = sim.Step(state, input);
            var fork = new BattleSimulation(roster).Step(loaded, input);
            Assert.Equal(Stored(step), Stored(fork));
            Assert.Equal(BattleCheckpoint.Write(step.State), BattleCheckpoint.Write(fork.State));
            ai.Commit(input);
            state = step.State;
            if (t is 33 or 34)
            {
                // Read directly from the original 982f706d… tape, frame index zero-based.
                string expected = t == 33 ? "972D2A07BD3E56237C15749BDB689298E508760E8FE3561F2C31A67FEBD87A09"
                    : "853466B91EA6B47752ED340FA34A2C3DEB76B588F9C6532DE36F28ED3CA6070F";
                Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Stored(step))));
                var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(state));
                Assert.Equal(Stored(state), Stored(restored));
                foreach (var f in restored.Fighters)
                {
                    var recognition = f.RecognitionState;
                    Assert.Equal(25, recognition.Last!.ButtonFrame);
                    Assert.False(recognition.Last.AirInputUnlocked);
                    Assert.False(recognition.Buffer[0].Match.AirInputUnlocked);
                    Assert.Equal(t == 33, recognition.Presses.Any(p => p.Frame == 25));
                }
            }
        }
    }

    // The same pruning boundary has a distinct contract on the standalone
    // D10 host. Hashes come from integration-q/legacy-steps.json, before Q2.
    [Theory]
    [InlineData(0, "612A388F65AF26568DA8D90E1ECFBB07A656D053C9A54FDAC61CDE3A11F65774")]
    [InlineData(1, "3C357428E6E75E81D37427A7C9C6DE43AC6B750FE9AB58841ABE9654C54F0106")]
    public async Task StandaloneLiteralRetainsD10StepNine(int seat, string digest)
    {
        var fixture = new R19LiteralLiveTests();
        await fixture.InitializeAsync();
        var roster = fixture.Roster("override", seat);
        var sim = new BattleSimulation(roster, experimentalLiteralRoot: true);
        var state = R19LiteralLiveTests.Birth();
        for (int t = 0; t < 9; t++)
            state = sim.Step(state, R19LiteralLiveTests.Input(t, seat)).State;
        var input = R19LiteralLiveTests.Input(9, seat);
        var loaded = BattleCheckpoint.Read(BattleCheckpoint.WriteHistorical(state));
        var fork = new BattleSimulation(roster, experimentalLiteralRoot: true).Step(loaded, input);
        Assert.Equal(BattleCheckpoint.Write(sim.Step(state, input).State), BattleCheckpoint.Write(fork.State));
        Assert.Equal(digest, Convert.ToHexString(SHA256.HashData(BattleCheckpoint.WriteHistorical(fork.State))));
    }

    [Fact]
    public void PassivePairHasExactlyTheImplicitEmptyFirstRoundDomain()
    {
        var roster = FightRoster.CreateEmpty();
        var step = new BattleSimulation(roster).Step(BattleState.CreateDefault(), FrameInput.Empty(0));
        var options = ReplayV29.ForRoster(roster);
        var state = step.State;
        Assert.Empty(state.SourceTargets!);
        Assert.Empty(state.SourceTargetedBy!);
        Assert.Equal(1, state.SourceTargetRoundSerial);
        _ = JsonSerializer.SerializeToUtf8Bytes(step, options);
        void Reject(BattleState s) => Assert.Throws<NotSupportedException>(() =>
            JsonSerializer.SerializeToUtf8Bytes(s, options));
        Reject(state with { SourceTargetRoundSerial = 2 });
        Reject(state with { SourceTargets = null });
        Reject(state with { SourceTargetedBy = null });
        var row = new SourceTargetRelation(SourceTargetRelations.Identity(state, 0),
            SourceTargetRelations.Identity(state, 1), 0);
        Reject(state with { SourceTargets = [row], SourceTargetedBy = [row] });
        Reject(state with { SourceTargetSelection = false });
        Assert.Throws<NotSupportedException>(() => JsonSerializer.SerializeToUtf8Bytes(state, ReplayV29.Fields));
    }

    [Fact]
    public void NondefaultExtensionsCannotEnterEitherHistoricalEncoding()
    {
        var s = BattleState.CreateDefault();
        var f = s.Fighter(0) with { LastHitContactEpoch = 1 };
        var changed = new BattleState(0, [f, s.Fighter(1)], s.StateVersion);
        foreach (var options in new[] { ReplayV29.Trace, ReplayV29.Fields })
        {
            void Reject(object value) => Assert.Throws<NotSupportedException>(() =>
                JsonSerializer.SerializeToUtf8Bytes(value, options));
            Reject(changed);
            Reject(s with { SourceGameTimeBase = 0 });
            Reject(new EventAnchor(1, default, default, SourceObjectId: 1));
            Reject(new AttackContactBox(0, "hit", default, SourceObjectId: 3));
            Reject(new ScriptedPauseState(0, 0, true) { BufferSourceCommandsThisTick = true });
            Reject(new SuperPauseState(0, 2, 0) { EndCommandBufferFrames = 1 });
        }
    }
    [Fact]
    public void ImportedExtensionsAreRejectedWithoutChangingThePinnedV29Layout()
    {
        var s = BattleState.CreateDefault();
        var step = new BattleStepResult(0, 0, default, s);
        var cue = new BattleEvent(0, 0, BattleEventType.MoveStarted, 0, 1, null, 0);
        foreach (var options in new[] { ReplayV29.Trace, ReplayV29.Fields })
        {
            void Reject(object value) => Assert.Throws<NotSupportedException>(() =>
                JsonSerializer.SerializeToUtf8Bytes(value, options));
            _ = JsonSerializer.SerializeToUtf8Bytes(step, options);
            Reject(step with { OwnedSchedule = [] });
            Reject(step with { PublicOpeningRequests = [] });
            Reject(step with { SourceContactWrites = [] });
            Reject(cue with { ActualSound = new(1, 2, 3, 4) });
            Reject(cue with { ActualAux = new("shake", 1, 0, 0, 0, 0) });
        }
    }
}
