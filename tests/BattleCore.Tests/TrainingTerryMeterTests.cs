using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using Xunit;
using Xunit.Abstractions;

namespace NewKOF.BattleCore.Tests;

public sealed class TrainingTerryMeterTests(ITestOutputHelper output)
{
    public static IEnumerable<object[]> Seats() =>
        from mode in new[] { "default", "mode2", "mode1" }
        from seat in new[] { 0, 1 }
        select new object[] { mode, seat };

    public static IEnumerable<object[]> Cases() =>
        from pair in Seats()
        from outcome in new[] { "whiff", "hit", "block" }
        select new object[] { pair[0], pair[1], outcome };

    private static FightRoster Load(string mode)
    {
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data/characters",
            $"terry98-mvp-d-{mode}", $"{mode}.fighter.json"));
        var fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
        return new FightRoster(fighter, fighter, usePlayerRecoveryRules: true);
    }

    [Theory, MemberData(nameof(Seats))]
    public void WhiffCancelMarkerFollowsTheTransitionToPowerWave(string mode, int seat)
    {
        var roster = Load(mode);
        var row = Assert.Single(MoveListBuilder.BuildRows(roster, seat), r => r.Move.MoveId == "TerryBackKnuckle300");
        Assert.True(row.CancelCoversWholeMove);
        var simulation = new BattleSimulation(roster);
        var meter = new TrainingMeterHistory();
        var state = new BattleState(0, [FighterState.Create(0, 1000, -240, Facing.Right),
            FighterState.Create(1, 1000, 240, Facing.Left)], BattleState.CurrentStateVersion);
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        InputBits[] inputs = [forward, forward | InputBits.LightPunch, forward, InputBits.Down,
            InputBits.Down | forward, forward | InputBits.LightPunch];
        string wave = mode == "default" ? "TerryPowerWave1000" : "TerryPowerWave1050";
        bool transitioned = false;
        for (int i = 0; i < inputs.Length + 8; i++)
        {
            var bits = inputs.ElementAtOrDefault(i);
            var input = seat == 0 ? new FrameInput(i, bits, 0) : new FrameInput(i, 0, bits);
            var result = simulation.Step(state, input);
            meter.Observe(new PresentationFrame(1, i, state, result.State, result.Events), roster);
            var cell = meter.Latest.Side(seat);
            var old = state.Fighter(seat);
            var actor = result.State.Fighter(seat);
            output.WriteLine($"F{i} {bits} {old.MoveId} -> {actor.MoveId} {cell.Phase} [{cell.Marks}]");
            Assert.False(cell.Has(MeterMark.Contact));
            Assert.Equal(old.MoveId == row.Move.MoveId, cell.Has(MeterMark.Cancel));
            if (old.MoveId == row.Move.MoveId && actor.MoveId == wave)
            {
                transitioned = true;
                Assert.Equal(MeterPhase.Startup, cell.Phase);
                Assert.Equal(0, actor.MoveElapsedFrames);
                Assert.Equal(1, cell.Run);
            }
            state = result.State;
        }
        Assert.True(transitioned);
        Assert.Equal(wave, state.Fighter(seat).MoveId);
        Assert.False(meter.Latest.Side(seat).Has(MeterMark.Cancel));
    }

    [Theory, MemberData(nameof(Cases))]
    public void FarHeavyPunchMatchesMoveListAndCommittedTimeline(string mode, int seat, string outcome)
    {
        var roster = Load(mode);
        var fighter = roster.Fighter(seat);
        var rows = MoveListBuilder.BuildRows(roster, seat);
        Assert.Equal(fighter.Moves.Select(m => m.MoveId).Order(), rows.Select(r => r.Move.MoveId).Order());
        var row = Assert.Single(rows, r => r.Move.MoveId == "TerryStandHeavyPunch210");
        var strike = Assert.Single(row.FrameData.StunWindows);
        Assert.Empty(row.CancelWhiffWindows);
        Assert.NotEmpty(row.CancelHitWindows);
        Assert.Equal(row.CancelHitWindows, row.CancelBlockWindows);

        var simulation = new BattleSimulation(roster);
        var meter = new TrainingMeterHistory();
        int x = outcome == "whiff" ? 120 : 33;
        var state = new BattleState(0, [FighterState.Create(0, 1000, -x, Facing.Right),
            FighterState.Create(1, 1000, x, Facing.Left)], BattleState.CurrentStateVersion);
        var back = seat == 0 ? InputBits.Right : InputBits.Left;
        var frames = new List<MeterFrame>();
        int?[] ready = new int?[2];
        output.WriteLine($"rows={rows.Count} move={row.Move.MoveId} {row.StartupFrames}/{row.ActiveFrames}/{row.RecoveryFrames} " +
            $"hit={strike.HitstunFrames} block={strike.BlockstunFrames} contactCancel={string.Join(",", row.CancelHitWindows)}");
        for (int i = 0; i < 56; i++)
        {
            var old = state.Fighter(seat);
            var punch = i == 0 ? InputBits.HeavyPunch : InputBits.None;
            var guard = outcome == "block" && old.PhaseRemainingFrames == 1 && old.LogicState == FighterLogicState.Startup
                ? back : InputBits.None;
            var input = seat == 0 ? new FrameInput(i, punch, guard) : new FrameInput(i, guard, punch);
            var result = simulation.Step(state, input);
            meter.Observe(new PresentationFrame(1, i, state, result.State, result.Events), roster);
            var cell = meter.Latest.Side(seat);
            var target = meter.Latest.Side(1 - seat);
            var actor = result.State.Fighter(seat);
            output.WriteLine($"F{i} {actor.MoveId} tick={actor.MoveElapsedFrames} {cell.Phase} [{cell.Marks}] " +
                $"vs {target.Phase} [{target.Marks}] stun={result.State.Fighter(1 - seat).StunRemainingFrames} boxes={result.ContactBoxes.Count}");
            Assert.Equal(result.ContactBoxes.Count > 0, cell.Has(MeterMark.Contact));
            Assert.Equal(old.HitstopRemainingFrames > 0, cell.Frozen);
            Assert.Equal(state.Fighter(1 - seat).HitstopRemainingFrames > 0, target.Frozen);
            Assert.Equal(result.State.Fighter(1 - seat).StunRemainingFrames > 0, target.Phase is MeterPhase.Block or MeterPhase.Hit);
            if (old.IsInMove && !actor.IsInMove) ready[seat] = i;
            if (state.Fighter(1 - seat).StunRemainingFrames == 1 && result.State.Fighter(1 - seat).StunRemainingFrames == 0)
                ready[1 - seat] = i;
            int moveFrame = actor.MoveElapsedFrames + 1;
            bool inWindow = row.CancelHitWindows.Any(w => w.First <= moveFrame && moveFrame <= w.Last);
            Assert.Equal(old.IsInMove && !cell.Frozen && inWindow &&
                (old.HitConfirmFrame >= old.MoveStartedFrame || old.BlockConfirmFrame >= old.MoveStartedFrame),
                cell.Has(MeterMark.Cancel));
            if (actor.IsInMove) Assert.Equal(row.Move.MoveId, actor.MoveId);
            frames.Add(meter.Latest);
            state = result.State;
        }

        var action = frames.Select(f => f.Side(seat)).Where(c => !c.Frozen && c.Phase != MeterPhase.Ready).ToArray();
        Assert.Equal(row.FrameData.TotalFrames, action.Length);
        Assert.Equal(row.StartupFrames, action.TakeWhile(c => c.Phase == MeterPhase.Startup).Count());
        if (outcome == "whiff")
        {
            Assert.Equal(row.ActiveFrames, action.Count(c => c.Phase == MeterPhase.Active));
            Assert.Equal(row.RecoveryFrames, Enumerable.Reverse(action).TakeWhile(c => c.Phase == MeterPhase.Recovery).Count());
            Assert.DoesNotContain(frames, f => f.Side(seat).Has(MeterMark.Contact | MeterMark.Cancel));
            Assert.Null(meter.AdvantageP1);
            return;
        }

        // A single hit consumes this entire contact group. The static interval
        // remains in the move list, but only the impact cell should be red.
        Assert.Single(action, c => c.Phase == MeterPhase.Active);
        var contact = Assert.Single(frames, f => f.Side(seat).Has(MeterMark.Contact));
        Assert.Equal(strike.OwnerFrames.First - 1, contact.Frame - frames.First(f => f.Side(seat).Phase == MeterPhase.Startup).Frame);
        Assert.False(contact.Side(seat).Has(MeterMark.Cancel));
        Assert.Contains(action, c => c.Has(MeterMark.Cancel));
        var expected = outcome == "block" ? MeterPhase.Block : MeterPhase.Hit;
        int stun = frames.Count(f => f.Side(1 - seat).Phase == expected && !f.Side(1 - seat).Frozen);
        Assert.Equal(outcome == "block" ? strike.BlockstunFrames : strike.HitstunFrames, stun);
        Assert.NotNull(ready[0]);
        Assert.NotNull(ready[1]);
        Assert.Equal(ready[1] - ready[0], meter.AdvantageP1);
        output.WriteLine($"P1 advantage={meter.AdvantageP1}");
    }
}
