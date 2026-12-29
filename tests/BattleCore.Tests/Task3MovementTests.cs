using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Training;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class Task3MovementTests
{
    private static FightRoster Roster(string mode)
    {
        string path = Path.GetFullPath($"../../../../../data/characters/terry98-mvp-d-{mode}/{mode}.fighter.json",
            AppContext.BaseDirectory);
        var terry = FighterDataLoader.Load(File.ReadAllText(path), path);
        return new FightRoster(terry, terry, usePlayerRecoveryRules: true);
    }

    public static IEnumerable<object[]> Cases() =>
        from mode in new[] { "default", "mode1", "mode2" }
        from seat in new[] { 0, 1 }
        select new object[] { mode, seat };

    private static FighterState[] Whiff(FightRoster roster, int seat, Func<int, InputBits> afterPunch)
    {
        var simulation = new BattleSimulation(roster);
        var state = BattleState.CreateDefault();
        var log = new FighterState[42];
        for (int frame = 0; frame < log.Length; frame++)
        {
            var bits = frame == 0 ? InputBits.HeavyPunch : afterPunch(frame);
            state = simulation.Step(state, new FrameInput(frame, seat == 0 ? bits : 0, seat == 1 ? bits : 0)).State;
            log[frame] = state.Fighter(seat);
        }
        Assert.Contains(log, f => f.MoveId == "TerryStandHeavyPunch210");
        return log;
    }

    [Theory, MemberData(nameof(Cases))]
    public void ReleasedBufferedRunNeedsTwoFreshForwardTapsWithinTheOldWindow(string mode, int seat)
    {
        var roster = Roster(mode);
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        // After 5C, tap twice and release both. One more 6 is still inside the ten-frame window.
        var single = Whiff(roster, seat, t => t is 15 or 17 or >= 19 ? forward : 0);
        Assert.Equal(RecoveryInputKind.Run, single[17].RecoveryInput?.Kind);
        Assert.True(single[18].RecoveryInput?.ForwardReleased);
        Assert.DoesNotContain(FighterLogicState.Running, single.Select(f => f.LogicState));

        var fresh = Whiff(roster, seat, t => t is 15 or 17 or 19 or >= 21 ? forward : 0);
        Assert.Equal(21, fresh[21].RecoveryInput?.CompletedAt);
        Assert.Contains(fresh, f => f.LogicState == FighterLogicState.Running);
    }

    [Theory, MemberData(nameof(Cases))]
    public void ReleasedAirborneRunDoesNotSupplyOneTapAfterLanding(string mode, int seat)
    {
        var roster = Roster(mode);
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        var session = new BattleSession(simulation: new BattleSimulation(roster));
        FrameInput Script(int t)
        {
            var bits = t switch
            {
                0 => InputBits.Up,
                29 or 31 or 35 or 37 => forward,
                _ => InputBits.None,
            };
            return new(t, seat == 0 ? bits : 0, seat == 1 ? bits : 0);
        }
        session.StepExact(35, Script);
        var landed = session.CurrentState.Fighter(seat);
        Assert.Equal(FighterLogicState.Standing, landed.LogicState);
        Assert.True(landed.RecoveryInput?.ForwardReleased);
        session.StepExact(1, Script);
        Assert.Equal(FighterLogicState.Standing, session.CurrentState.Fighter(seat).LogicState);
        session.StepExact(2, Script);
        Assert.Equal(FighterLogicState.Running, session.CurrentState.Fighter(seat).LogicState);
    }

    [Theory, MemberData(nameof(Cases))]
    public void BufferedHyperHopKeepsTheSimultaneousDownHorizontalEdge(string mode, int seat)
    {
        var roster = Roster(mode);
        foreach (var direction in new[] { InputBits.Right, InputBits.Left })
        {
            var log = Whiff(roster, seat, t => t switch
            {
                20 => InputBits.Down | direction,
                21 => InputBits.Up,
                _ => InputBits.None,
            });
            var launch = log.First(f => f.LogicState == FighterLogicState.Airborne);
            Assert.Equal(JumpKind.HyperHop, launch.JumpKind);
            Assert.Equal(FixedPoint.FromFraction(direction == InputBits.Right ? 21 : -21, 4), launch.VelocityX);
        }
    }

    public static IEnumerable<object[]> PairedCases() =>
        from entry in Cases()
        from back in new[] { false, true }
        select new object[] { entry[0], entry[1], back };

    [Theory, MemberData(nameof(PairedCases))]
    public void PairedTapStillDirectsAHyperHopWithoutExtendingItsWindow(string mode, int seat, bool back)
    {
        var roster = Roster(mode);
        var direction = (seat == 0) ^ back ? InputBits.Right : InputBits.Left;
        var velocity = FixedPoint.FromFraction(direction == InputBits.Right ? 21 : -21, 4);
        foreach (int gap in new[] { 10, 11 })
        {
            // 6 in 268 can also complete 66, and 4 in 248 can complete 44.
            // The jump direction window still starts at the actual tap.
            var log = Whiff(roster, seat, t => t is 12 or 14 ? direction
                : t == 13 ? InputBits.Down : t == 14 + gap ? InputBits.Up : 0);
            Assert.Equal(back ? RecoveryInputKind.BackDash : RecoveryInputKind.Run, log[14].RecoveryInput?.Kind);
            var launch = log.First(f => f.LogicState == FighterLogicState.Airborne);
            Assert.Equal(JumpKind.HyperHop, launch.JumpKind);
            Assert.Equal(gap == 10 ? velocity : FixedPoint.Zero, launch.VelocityX);
        }

        // A second tap during pre-jump also needs to survive until liftoff.
        var session = new BattleSession(simulation: new BattleSimulation(roster));
        session.StepExact(8, t =>
        {
            var bits = t switch
            {
                0 or 4 => direction,
                1 => InputBits.Down,
                2 => InputBits.Up,
                _ => InputBits.None,
            };
            return new FrameInput(t, seat == 0 ? bits : 0, seat == 1 ? bits : 0);
        });
        Assert.Equal(JumpKind.HyperHop, session.CurrentState.Fighter(seat).JumpKind);
        Assert.Equal(velocity, session.CurrentState.Fighter(seat).VelocityX);

        // With no Down prefix, retain the existing short-hop fallback: a 44
        // already spent its last edge, whereas ordinary 66 kept the forward tap.
        var ordinary = new BattleSession(simulation: new BattleSimulation(roster));
        ordinary.StepExact(7, t =>
        {
            var bits = t is 0 or 3 ? direction : t == 1 ? InputBits.Up : 0;
            return new FrameInput(t, seat == 0 ? bits : 0, seat == 1 ? bits : 0);
        });
        Assert.Equal(JumpKind.ShortHop, ordinary.CurrentState.Fighter(seat).JumpKind);
        Assert.Equal(back ? FixedPoint.Zero : FixedPoint.FromFraction(seat == 0 ? 7 : -7, 2),
            ordinary.CurrentState.Fighter(seat).VelocityX);
    }

    [Theory, MemberData(nameof(Cases))]
    public void BothSeatsReplayTheCrossoverDashRunAndReturnHopOneFrameAtATime(string mode, int seat)
    {
        var roster = Roster(mode);
        var initial = new BattleState(0,
            [FighterState.Create(0, 1000, -20, Facing.Right), FighterState.Create(1, 1000, 20, Facing.Left)],
            BattleState.CurrentStateVersion);
        var firstForward = seat == 0 ? InputBits.Right : InputBits.Left;
        var newForward = seat == 0 ? InputBits.Left : InputBits.Right;
        FrameInput Script(int t)
        {
            // Cross a crouching opponent with 268. After both turn, 44 + a lone 4,
            // then 66 held, followed by a released 248 in the new facing.
            InputBits jumper = t switch
            {
                0 or 112 => InputBits.Down,
                1 or 47 or 49 or 51 or 113 => firstForward,
                2 or 114 => InputBits.Up,
                80 or >= 82 and <= 89 => newForward,
                _ => InputBits.None,
            };
            InputBits other = t switch
            {
                < 45 => InputBits.Down,
                47 or 49 or 51 => newForward,
                80 or >= 82 and <= 89 => firstForward,
                _ => InputBits.None,
            };
            return seat == 0 ? new(t, jumper, other) : new(t, other, jumper);
        }

        var p1 = new DummyRecorder();
        var p2 = new DummyRecorder();
        p1.StartRecording(0);
        p2.StartRecording(0);
        var live = new BattleSession(initial, simulation: new BattleSimulation(roster),
            frameCommitted: (input, before) =>
            {
                p1.Record(input.Player1, before.Fighter(0).Facing);
                p2.Record(input.Player2, before.Fighter(1).Facing);
            });
        var states = new BattleState[124];
        for (int t = 0; t < states.Length; t++)
        {
            Assert.Equal(1, live.Advance(1.0 / 60, Script));
            states[t] = live.CurrentState;
        }
        Assert.Equal(JumpKind.HyperHop, states[7].Fighter(seat).JumpKind);
        Assert.True(states[45].Fighter(0).PositionX > states[45].Fighter(1).PositionX);
        Assert.Equal(Facing.Left, states[45].Fighter(0).Facing);
        Assert.Equal(Facing.Right, states[45].Fighter(1).Facing);
        foreach (int player in new[] { 0, 1 })
        {
            var launches = states.Where(s => s.Fighter(player) is
                { LogicState: FighterLogicState.BackDash, MovementTicks: 0 });
            Assert.Equal(50, Assert.Single(launches).Frame);
            Assert.Equal(FighterLogicState.Running, states[82].Fighter(player).LogicState);
        }
        Assert.Equal(JumpKind.HyperHop, states[119].Fighter(seat).JumpKind);
        Assert.Equal(FixedPoint.FromFraction(seat == 0 ? 21 : -21, 4), states[119].Fighter(seat).VelocityX);

        foreach (var modeOfReplay in new[] { DummyRecordDirectionMode.Relative, DummyRecordDirectionMode.World })
        {
            p1.DirectionMode = p2.DirectionMode = modeOfReplay;
            Assert.True(p1.StartPlayback(false));
            Assert.True(p2.StartPlayback(false));
            var replay = new BattleSession(initial, simulation: new BattleSimulation(roster));
            foreach (var expected in states)
            {
                Assert.True(p1.TryNext(replay.CurrentState.Fighter(0).Facing, out var a));
                Assert.True(p2.TryNext(replay.CurrentState.Fighter(1).Facing, out var b));
                replay.StepExact(1, t => new FrameInput(t, a, b));
                Assert.Equal(BattleCheckpoint.Write(expected), BattleCheckpoint.Write(replay.CurrentState));
            }
            Assert.False(p1.Playing || p2.Playing);
        }
    }
}
