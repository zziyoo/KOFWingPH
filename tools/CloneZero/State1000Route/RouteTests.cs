using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static CloneZero.Audit.RouteFixture;

namespace CloneZero.Audit;

public class RouteTests
{
    private const string Six = "CloneZero2000Special260";
    private const InputBits A = InputBits.LightPunch, D = InputBits.Down, F = InputBits.Right;
    private static readonly FighterDefinition Probe = Load(enabled: true);
    private static readonly FighterDefinition Default = Load();

    internal static InputBits Keys(JsonNode window) =>
        window["buttons"]!.AsArray().Aggregate(InputBits.None, (bits, name) => bits | ((string?)name switch
        {
            "right" => F, "left" => InputBits.Left, "down" => D, "x" => A, "y" => InputBits.HeavyPunch,
            "a" => InputBits.LightKick, "b" => InputBits.HeavyKick,
            _ => throw new InvalidDataException(name!.ToString())
        }));

    internal static BattleState Replay(FighterDefinition fighter, JsonNode sample, int until)
    {
        var sim = new BattleSimulation(new FightRoster(fighter, fighter), new StageDefinition(-1000, 1000, 0, 30));
        int x = (int)sample["startX"]![0]!, y = (int)sample["startX"]![1]!;
        var state = new BattleState(0, [
            FighterState.Create(0, 1500, x, x < y ? Facing.Right : Facing.Left),
            FighterState.Create(1, 1500, y, x < y ? Facing.Left : Facing.Right)
        ], BattleState.CurrentStateVersion);
        var windows = sample["scenario"]!["inputs"]!.AsArray();
        InputBits Input(int seat, int t) => windows.Where(w => (int)w!["seat"]! == seat &&
            t >= (int)w["startRS2"]! && t < (int)w["startRS2"]! + (int)w["lenRS2"]!)
            .Aggregate(InputBits.None, (bits, w) => bits | Keys(w!));
        for (int t = 0; t < until; t++)
            state = sim.Step(state, new FrameInput(t, Input(0, t), Input(1, t))).State;
        return state;
    }

    [Fact]
    public void DefaultKeepsOriginalFailureAndCharacterHidden()
    {
        Assert.Null(Default.FindMoveById(Special));
        Assert.DoesNotContain(Default.Commands, c => c.CommandId == "236A");
        Assert.Empty(Probe.FindMoveById(Special)!.Attacks);
        var zero = Read("roster.json")["characters"]!.AsArray().Single(x => (string?)x!["fighterId"] == "CloneZero2000");
        Assert.True((bool)zero!["hidden"]!);
        var original = Replay(Default, Read("state1000.json")["cases"]![0]!, 13).Fighter(0);
        Assert.Equal((Six, 0), (original.MoveId, original.Power));
    }

    [Fact]
    public void ActualInputsAcrossBothSeatsAndFacingsChooseMotionBeforeSixA()
    {
        var data = Read("state1000.json");
        int roles = 0;
        foreach (var sample in data["cases"]!.AsArray().Concat(data["clashes"]!.AsArray()))
        {
            var before = Replay(Probe, sample!, 12);
            var entered = Replay(Probe, sample!, 13);
            var held = Replay(Probe, sample!, 14);
            foreach (var w in sample!["scenario"]!["inputs"]!.AsArray().Where(w => Keys(w!).HasFlag(A)))
            {
                int seat = (int)w!["seat"]!;
                var start = before.Fighter(seat);
                Assert.Null(start.MoveId);
                Assert.Equal(0, start.Power);
                var candidates = start.RecognitionState.Advance(Keys(w), start.Facing, 12, seat,
                    Probe.Commands, useCommandPriority: true).Buffer.Select(b => b.Match).ToArray();
                var motion = Assert.Single(candidates, m => m.CommandId == "236A");
                Assert.Equal(new[] {10, 10, 12}, motion.DirectionFrames);
                Assert.Equal((seat, 12, 12), (motion.PlayerIndex, motion.ButtonFrame, motion.RecognizedFrame));
                Assert.True(motion.Priority > Assert.Single(candidates, m => m.CommandId == "6A").Priority);
                foreach (var state in new[] { entered, held })
                {
                    var a = state.Fighter(seat);
                    Assert.Equal((Special, 12, 208), (a.MoveId, a.MoveStartedFrame, a.Power));
                    Assert.Equal(Keys(w).HasFlag(F) ? Facing.Right : Facing.Left, a.Facing);
                }
                roles++;
            }
        }
        Assert.Equal(20, roles);
    }

    [Theory]
    [InlineData("6x", 260)]
    [InlineData("26x", 260)]
    [InlineData("36x", 260)]
    [InlineData("23x", 400)]
    [InlineData("623x", 1200)]
    [InlineData("236y", 1100)]
    [InlineData("236a", 1400)]
    [InlineData("236b", 1400)]
    public void AdjacentInputsDoNotStealTheRoute(string label, int native)
    {
        var sample = Control(label);
        Assert.Equal(native, (int)sample["changes"]!.AsArray().Last()![1]!);
        var on = Replay(Probe, sample, 13).Fighter(0);
        var off = Replay(Default, sample, 13).Fighter(0);
        Assert.Equal((off.MoveId, off.Power), (on.MoveId, on.Power));
        Assert.NotEqual(Special, on.MoveId);
        if (native == 260) Assert.Equal((Six, 0), (on.MoveId, on.Power));
        // 23A is already missing the native Down+diagonal fallback in the unmodified fighter.
        if (native == 400) Assert.Null(on.MoveId);
    }

    [Theory]
    [InlineData(1)] [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)]
    public void ReleaseDownStartsTenFrameClock(int delay)
    {
        var sample = Control("late" + delay);
        var last = sample["changes"]!.AsArray().Last()!;
        Assert.Equal(13+delay, (int)last[0]!);
        Assert.Equal(delay <= 8 ? 1000 : 260, (int)last[1]!);
        var a = Replay(Probe, sample, 13+delay).Fighter(0);
        Assert.Equal((delay <= 8 ? Special : Six, (int)last[2]!), (a.MoveId, a.Power));
    }

    [Fact]
    public void SixAAloneOnBothSeatsAndFacings()
    {
        foreach (var sample in Read("state1000.json")["cases"]!.AsArray())
        {
            var inputs = sample!["scenario"]!["inputs"]!.AsArray();
            inputs.RemoveAt(0);
            inputs.RemoveAt(0);
            int seat = (int)inputs[0]!["seat"]!;
            var a = Replay(Probe, sample, 13).Fighter(seat);
            Assert.Equal((Six, 0), (a.MoveId, a.Power));
        }
    }

    internal static JsonNode Control(string label) => Read("state1000-route.json").AsArray()
        .Single(x => (string?)x!["scenario"]!["name"] == "cz_route_" + label)!;

    [Theory]
    [InlineData("hit", 215, 1000)]
    [InlineData("block", 215, 1000)]
    [InlineData("whiff", 210, 1000)]
    [InlineData("cd", 250, 1000)]
    [InlineData("six_cancel", 215, 265)]
    public void ReplayNativeCancel(string label, int source, int target)
    {
        var sample = Control(label);
        var last = sample["changes"]!.AsArray().Last()!;
        Assert.Equal(target, (int)last[1]!);
        int end = (int)last[0]!;
        // The existing 215 stop ends one Step later in both the 6A control and motion paths.
        if (source == 215)
        {
            var frozen = Replay(Probe, sample, end-1).Fighter(0);
            Assert.Equal(1, frozen.HitstopRemainingFrames);
            Assert.Equal(1, Replay(Default, sample, end-1).Fighter(0).HitstopRemainingFrames);
            Assert.Equal(0, Replay(Probe, sample, end).Fighter(0).HitstopRemainingFrames);
            end++;
        }
        var prev = Replay(Probe, sample, end-1).Fighter(0);
        var next = Replay(Probe, sample, end).Fighter(0);
        Assert.Equal(Source(source), prev.MoveId);
        Assert.Equal(target == 1000 ? Special : Source(265), next.MoveId);
        Assert.Equal(end-1, next.MoveStartedFrame);
        Assert.Equal((int)last[2]!, next.Power);
    }

    private static RecognitionState Recognize(bool motion = true)
    {
        var r = RecognitionState.Empty;
        for (int t = 0; t <= 40; t++)
        {
            var bits = t switch {36 or 37 when motion => D, 38 or 39 when motion => D|F, 40 => F|A, _ => InputBits.None};
            r = r.Advance(bits, Facing.Right, t, 0, Probe.Commands, useCommandPriority: true);
        }
        return r;
    }

    [Fact]
    public void GroundRunAndProjectileGates()
    {
        var r = Recognize();
        string? Start(FighterLogicState state, int projectiles = 0) =>
            FighterStateMachine.Tick(state, null, 0, DirectionResolver.Resolve(F|A, Facing.Right),
                r, Probe, 40, activeProjectiles: projectiles, movementTicks: 1, stunRemainingFrames: 5).MoveId;
        foreach (var state in new[] {FighterLogicState.Standing, FighterLogicState.Crouching,
                                     FighterLogicState.Running, FighterLogicState.RunStop})
        {
            Assert.Equal(Special, Start(state));
            Assert.Equal(Six, Start(state, 1));
        }
        Assert.NotEqual(Special, Start(FighterLogicState.Airborne));
        Assert.NotEqual(Special, Start(FighterLogicState.Hitstun));
    }

    [Theory]
    [InlineData(200, 3)] [InlineData(205, 3)] [InlineData(210, 5)] [InlineData(215, 5)]
    [InlineData(220, 3)] [InlineData(225, 3)] [InlineData(230, 5)] [InlineData(235, 5)]
    [InlineData(250, 5)] [InlineData(265, 5)] [InlineData(400, 5)] [InlineData(410, 5)]
    [InlineData(420, 5)] [InlineData(430, 5)]
    public void CmdContactAndWhiffBoundaries(int state, int max)
    {
        var source = Probe.FindMoveById(Source(state))!;
        var motion = Recognize();
        var six = Recognize(false);
        string? Cancel(int tick, int? age, bool block = false, int projectiles = 0, bool simple = false)
        {
            int first = source.StartupFrames, end = first + source.ActiveFrames;
            var phase = tick <= first ? FighterLogicState.Startup :
                tick <= end ? FighterLogicState.Active : FighterLogicState.Recovery;
            int remaining = (tick <= first ? first : tick <= end ? end : source.TotalFrames) - tick + 1;
            return FighterStateMachine.Tick(phase, source.MoveId, remaining, DirectionResolver.Resolve(F|A, Facing.Right),
                simple ? six : motion, Probe, 40, moveStartedFrame: 40-tick, moveElapsedFrames: tick,
                hitConfirmFrame: !block && age.HasValue ? 40-age.Value : -1,
                blockConfirmFrame: block && age.HasValue ? 40-age.Value : -1,
                lastContactMoveTick: tick-age, activeProjectiles: projectiles).MoveId;
        }
        int lo = source.StartupFrames, hi = lo + source.ActiveFrames-1;
        Assert.NotEqual(Special, Cancel(lo-1, null));
        Assert.Equal(Special, Cancel(lo, null));
        Assert.Equal(Special, Cancel(hi, null));
        Assert.NotEqual(Special, Cancel(hi+1, null));
        Assert.NotEqual(Special, Cancel(lo, null, projectiles: 1));
        foreach (bool block in new[] {false, true})
        {
            foreach (int age in new[] {0, 1, max, max+1})
            {
                var move = Cancel(lo+age, age, block);
                Assert.Equal(age >= 1 && age <= max, move == Special);
            }
            Assert.NotEqual(Special, Cancel(lo+1, 1, block, projectiles: 1));
            if (state != 250)
                Assert.Equal(Source(265), Cancel(lo+1, 1, block, simple: true));
        }
    }
}
