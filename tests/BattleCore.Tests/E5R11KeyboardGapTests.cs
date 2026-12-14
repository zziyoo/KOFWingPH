using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using System.Text.Json.Nodes;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class E5R11KeyboardGapTests
{
    public static TheoryData<string, bool, bool> GeyserCases => new()
    {
        { "default", false, false }, { "default", false, true },
        { "default", true, false }, { "default", true, true },
        { "mode2", false, false }, { "mode2", false, true },
        { "mode2", true, false }, { "mode2", true, true },
    };

    private static FighterDefinition Load(string mode, bool legacyBudget)
    {
        string text = File.ReadAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "../../../../../data/characters", $"terry98-mvp-d-{mode}", $"{mode}.fighter.json")));
        if (legacyBudget)
        {
            var json = JsonNode.Parse(text)!;
            foreach (var command in json["commands"]!.AsArray())
                command!.AsObject().Remove("keyboardNeutralGapFrames");
            text = json.ToJsonString();
        }
        return FighterDataLoader.Load(text);
    }

    private static BattleState Run(string mode, bool mirror, IReadOnlyDictionary<int, InputBits> events, int last, bool legacyBudget = false)
    {
        var fighter = Load(mode, legacyBudget);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, mirror ? 60 : -60, mirror ? Facing.Left : Facing.Right) with { Power = 3000 },
            FighterState.Create(1, 1000, mirror ? -60 : 60, mirror ? Facing.Right : Facing.Left),
        }, BattleState.CurrentStateVersion);
        for (int frame = 0; frame <= last; frame++)
        {
            InputBits bits = events.GetValueOrDefault(frame);
            if (mirror)
                bits = (bits & ~(InputBits.Left | InputBits.Right)) |
                    ((bits & InputBits.Left) != 0 ? InputBits.Right : InputBits.None) |
                    ((bits & InputBits.Right) != 0 ? InputBits.Left : InputBits.None);
            state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;
        }
        return state;
    }

    [Theory, MemberData(nameof(GeyserCases))]
    public void RecordedWindows246_EachGapLegal_DoesNotLoseToForwardNormal(string mode, bool mirror, bool strong)
    {
        // Exact OS recording: Down2083..2084, N2085..2092, Back2093,
        // N2094..2100, Forward+punch2101. Both key-down intervals are <200ms.
        var state = Run(mode, mirror, new Dictionary<int, InputBits>
        {
            [0] = InputBits.Down, [1] = InputBits.Down, [10] = InputBits.Left,
            [18] = InputBits.Right | (strong ? InputBits.HeavyPunch : InputBits.LightPunch),
        }, 18);
        Assert.Equal(strong ? "TerryPowerGeyserStrong3010" : "TerryPowerGeyserWeak3000", state.Fighter(0).MoveId);
        Assert.Equal(2000, state.Fighter(0).Power);
    }

    [Theory]
    [InlineData("default", false)] [InlineData("default", true)]
    [InlineData("mode2", false)] [InlineData("mode2", true)]
    public void QuarterCircle_WithReleasedKeys_RetainsSourceReservationTimer(string mode, bool mirror)
    {
        var state = Run(mode, mirror, new Dictionary<int, InputBits>
        {
            [0] = InputBits.Down, [1] = InputBits.Down,
            [10] = InputBits.Down | InputBits.Right,
            [18] = InputBits.Right | InputBits.LightPunch,
        }, 20); // Native held-motion reservation can commit one tick after the edge.
        string expected = mode == "default" ? "TerryPowerWave1000" : "TerryPowerWave1050";
        var recognition = state.Fighter(0).RecognitionState;
        Assert.True(state.Fighter(0).MoveId == expected,
            $"Expected{expected}, got{state.Fighter(0).MoveId}; dirs={string.Join(';', recognition.KeyboardDirections)}; buffer={string.Join(';', recognition.Buffer.Select(b => b.Match.CommandId))}");
    }

    [Theory]
    [InlineData("default", false)] [InlineData("default", true)]
    [InlineData("mode2", false)] [InlineData("mode2", true)]
    public void DoubleQuarterCircle_AllFiveInternalGaps_AreIndependent(string mode, bool mirror)
    {
        var state = Run(mode, mirror, new Dictionary<int, InputBits>
        {
            [0] = InputBits.Down, [6] = InputBits.Down | InputBits.Right,
            [12] = InputBits.Right, [18] = InputBits.Down,
            [24] = InputBits.Down | InputBits.Right, [30] = InputBits.Right | InputBits.LightPunch,
        }, 30);
        Assert.Equal("TerryPowerBusterWolf3200", state.Fighter(0).MoveId);
    }

    public static TheoryData<string, bool, int> RejectedCases
    {
        get
        {
            var cases = new TheoryData<string, bool, int>();
            foreach (string mode in new[] { "default", "mode2" })
                foreach (bool mirror in new[] { false, true })
                    for (int kind = 0; kind < 4; kind++) cases.Add(mode, mirror, kind);
            return cases;
        }
    }

    [Theory, MemberData(nameof(RejectedCases))]
    public void GapTolerance_StillRejectsMissingDownWrongOrderLongGapAndTotalTimeout(string mode, bool mirror, int kind)
    {
        var input = new Dictionary<int, InputBits>();
        int last;
        switch (kind)
        {
            case 0: // Missing2, even with individually legal gaps.
                input[10] = InputBits.Left; input[18] = InputBits.Right | InputBits.LightPunch; last = 18;
                break;
            case 1:
                input[0] = InputBits.Down; input[10] = InputBits.Right;
                input[18] = InputBits.Left | InputBits.LightPunch; last = 18;
                break;
            case 2: // One13-tick neutral gap cannot borrow the next gap's spare budget.
                input[0] = InputBits.Down; input[14] = InputBits.Left;
                input[16] = InputBits.Right | InputBits.LightPunch; last = 16;
                break;
            default: // Both gaps legal, whole motion exceeds48 ticks.
                input[0] = InputBits.Down;
                for (int frame = 13; frame <= 40; frame++) input[frame] = InputBits.Left;
                input[49] = InputBits.Right | InputBits.LightPunch; last = 49;
                break;
        }
        var state = Run(mode, mirror, input, last);
        Assert.DoesNotContain("Geyser", state.Fighter(0).MoveId ?? "");
        Assert.Equal(3000, state.Fighter(0).Power);
    }

    [Theory]
    [InlineData("default", false)] [InlineData("default", true)]
    [InlineData("mode2", false)] [InlineData("mode2", true)]
    public void PolicyAbsent_RetainsHistoricalCumulativeBudget(string mode, bool mirror)
    {
        var state = Run(mode, mirror, new Dictionary<int, InputBits>
        {
            [0] = InputBits.Down, [1] = InputBits.Down, [10] = InputBits.Left,
            [18] = InputBits.Right | InputBits.LightPunch,
        }, 18, legacyBudget: true);
        Assert.DoesNotContain("Geyser", state.Fighter(0).MoveId ?? "");
    }
}
