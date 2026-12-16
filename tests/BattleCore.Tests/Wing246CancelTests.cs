using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class Wing246CancelTests
{
    private static FighterDefinition Profile(bool mode2)
    {
        string mode = mode2 ? "mode2" : "default";
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "data", "characters", $"terry98-mvp-d-{mode}", $"{mode}.fighter.json"));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    private const InputBits Down = InputBits.Down;
    private const InputBits Back = InputBits.Left;
    private const InputBits Forward = InputBits.Right;
    private const InputBits A = InputBits.LightPunch;
    private const InputBits C = InputBits.HeavyPunch;
    private const string Knuckle = "TerryBackKnuckle300";
    private const string HeavyPunch = "TerryStandHeavyPunch215";
    private const string Upper = "TerryRisingUpper310";
    private const string Strong = "TerryPowerGeyserStrong3010";
    private const string Weak = "TerryPowerGeyserWeak3000";

    public static IEnumerable<object[]> CancelCases()
    {
        foreach (bool mode2 in new[] { false, true })
        foreach (bool mirror in new[] { false, true })
        foreach (bool knuckle in new[] { false, true })
        foreach (var button in new[] { A, C })
        foreach (bool overlapButton in new[] { false, true })
            yield return new object[] { mode2, mirror, knuckle, button, overlapButton };
    }

    private static InputBits Mirror(InputBits bits) => (bits & ~(Back | Forward)) |
        ((bits & Forward) != 0 ? Back : 0) | ((bits & Back) != 0 ? Forward : 0);

    [Theory]
    [MemberData(nameof(CancelCases))]
    public void Video246_CancelsAfterStrikeOrStrikeIntoSixA(bool mode2, bool mirror, bool knuckle,
        InputBits button, bool overlapButton)
    {
        FighterDefinition fighter = Profile(mode2);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var facing = mirror ? Facing.Left : Facing.Right;
        var state = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, mirror ? -255 : 255, facing) with { Power = 3000 },
            FighterState.Create(1, 1000, mirror ? -300 : 300, mirror ? Facing.Right : Facing.Left),
        }, BattleState.CurrentStateVersion);

        var seen = new List<FighterState>();
        void Step(InputBits bits)
        {
            state = sim.Step(state, new FrameInput(state.Frame, mirror ? Mirror(bits) : bits, InputBits.None)).State;
            seen.Add(state.Fighter(0));
        }

        void WaitContact(string source)
        {
            for (int i = 0; i < 32 && !(state.Fighter(0).MoveId == source &&
                     state.Fighter(0).HitConfirmFrame >= 0); ++i)
                Step(InputBits.None);
            Assert.Equal(source, state.Fighter(0).MoveId);
            Assert.True(state.Fighter(0).HitConfirmFrame >= 0, $"starter did not hit at {state.Frame}");
        }

        Step(C); Step(C); Step(C); Step(C);
        WaitContact(HeavyPunch);
        if (knuckle)
        {
            Step(Forward | A); Step(Forward | A); Step(Forward);
            WaitContact(Knuckle);
        }
        string starter = knuckle ? Knuckle : HeavyPunch;

        // The clip's input HUD shows physical Down, Down+Back, Down+Back+Forward, Forward+C.
        // The ranges overlap at 60 logic ticks even though this video only samples ~30 fps.
        foreach (InputBits bits in new[] { Down, Down, Down, Down | Back, Down | Back, Down | Back,
                     Down | Back | Forward, Down | Back | Forward,
                     overlapButton ? Down | Back | Forward | button : Forward,
                     Forward | button, Forward | button, button, button })
            Step(bits);
        for (int i = 0; i < 25; i++)
            Step(InputBits.None);
        var target = button == C ? Strong : Weak;
        int index = seen.FindIndex(f => f.MoveId == target);
        Assert.True(index > 0,
            $"Expected {starter}->{target}; observed: {string.Join(',', seen.Select(f => f.MoveId).Distinct())}");
        Assert.Equal(starter, seen[index - 1].MoveId);
        Assert.True(seen[index - 1].MoveElapsedFrames < fighter.FindMoveById(starter)!.TotalFrames - 1);
        Assert.Equal(0, seen[index].MoveElapsedFrames);
        Assert.Equal(seen[index - 1].Power - 1000, seen[index].Power);
    }

    [Theory]
    [InlineData(false, false)] [InlineData(false, true)] [InlineData(true, false)] [InlineData(true, true)]
    public void WingEdges_KeepOrderFreshButtonsAndExistingBounds(bool mode2, bool mirror)
    {
        FighterDefinition fighter = Profile(mode2);
        var facing = mirror ? Facing.Left : Facing.Right;
        RecognitionState Run(InputBits[] script, int consume = -1)
        {
            RecognitionState result = RecognitionState.Empty;
            for (int i = 0; i < script.Length; i++)
            {
                result = result.Advance(mirror ? Mirror(script[i]) : script[i], facing, i, 0,
                    fighter.Commands, useCommandPriority: true);
                if (i == consume)
                    result = result.WithResultConsumed(i);
            }
            return result;
        }

        bool Geyser(RecognitionState input, string id = "PowerGeyserStrong") =>
            input.Buffer.Any(entry => entry.Match.CommandId == id && !entry.Consumed);

        Assert.True(Geyser(Run(new[] { Down, Down | Back, Down | Back | Forward | C })));
        Assert.True(Geyser(Run(new[] { Down, Down | Back, Back, Down | Back, Down | Back | Forward | C })));
        Assert.True(Geyser(Run(new[] { Down, Down | Back, Down | Back | C, Down | Back | Forward })));
        Assert.True(Geyser(Run(new[] { Down, Down | Back, Down | Back | Forward | A | C }), "MaxPowerGeyser"));
        Assert.False(Geyser(Run(new[] { Down, Down | Back, Down | Back | Forward | A | C })));
        Assert.False(Geyser(Run(new[] { Down, Down | Back, Down | Back | C, Down | Back | Forward }, consume: 2)));
        Assert.False(Geyser(Run(new[] { Back, Back | Forward | C })));
        Assert.False(Geyser(Run(new[] { Back, Down | Back, Down | Back | Forward | C })));
        Assert.False(Geyser(Run(new[] { Down, Down | Back | Forward, Forward | C }))); // No inferred order in one tick.
        Assert.False(Geyser(Run(new[] { Forward, Down | Forward, Down | Back | Forward, Down | Forward | C })));
        Assert.False(Geyser(Run(new[] { Down }.Concat(Enumerable.Repeat(Down | Back, 13))
            .Append(Down | Back | Forward | C).ToArray())));
        Assert.False(Geyser(Run(new[] { Down, Down | Back }.Concat(Enumerable.Repeat(Down | Back | Forward, 9))
            .Append(Forward | C).ToArray())));
    }

    [Theory]
    [InlineData(false, false)] [InlineData(false, true)] [InlineData(true, false)] [InlineData(true, true)]
    public void WingEdges_DontChangeStandaloneThreeCOrOrdinaryThrow(bool mode2, bool mirror)
    {
        var fighter = Profile(mode2);
        var facing = mirror ? Facing.Left : Facing.Right;
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState Init() => new(0, new[]
        {
            FighterState.Create(0, 1000, mirror ? 17 : -17, facing) with { Power = 3000 },
            FighterState.Create(1, 1000, mirror ? -17 : 17, mirror ? Facing.Right : Facing.Left),
        }, BattleState.CurrentStateVersion);
        FighterState Invoke(InputBits bits)
        {
            var state = Init();
            var matches = new List<FighterState>();
            foreach (var keys in new[] { bits, bits, InputBits.None, InputBits.None, InputBits.None })
            {
                state = sim.Step(state, new FrameInput(state.Frame, mirror ? Mirror(keys) : keys, InputBits.None)).State;
                matches.Add(state.Fighter(0));
            }
            return matches.First(f => f.MoveId is not null);
        }

        Assert.Equal(Upper, Invoke(Down | Forward | C).MoveId);
        Assert.Equal("TerryHeavyPunchThrow800", Invoke(Forward | C).MoveId);
        Assert.Equal("TerryHeavyPunchThrow800", Invoke(Back | C).MoveId);
    }
}
