using System.Text.Json;
using NewKOF.BattleCore.Simulation;
using Xunit;
using PrivateTheory = NewKOF.BattleCore.Tests.SourceMotionHelpersTests.PrivateTheoryAttribute;

namespace NewKOF.BattleCore.Tests;

public sealed class SourceMotionProgramBattleTests
{
    private static byte[] Read(string variable) =>
        File.ReadAllBytes(Environment.GetEnvironmentVariable(variable)!);

    private static readonly Lazy<SourceMotionProgram> Program = new(() =>
        SourceMotionProgram.Link(Read("NEWKOF_S1_PROGRAM"),
            SourceIntroProgram.Link(Read("NEWKOF_S0_PROGRAM"), true), true));

    private static BattleQuery Query(params string[] commands) =>
        new(0, 0, "S", true, 2, 0, 0, 36, 0, 0, false, new(), commands,
            Enumerable.Repeat(int.MinValue, 20).ToArray());

    private static void Expect(BattleQuery q, int state = -1, int line = 0, bool allowed = true) =>
        Assert.Equal(new BattleChoice(state, line, allowed), Program.Value.Decide(q));

    [PrivateTheory]
    [InlineData("x", 26, 200, 847, 205, 860)]
    [InlineData("y", 18, 210, 873, 215, 884)]
    [InlineData("a", 24, 220, 895, 225, 907)]
    [InlineData("b", 28, 230, 920, 235, 931)]
    public void StandingCutoffsUseBodyDistance(string key, int distance, int far, int farLine, int near, int nearLine)
    {
        foreach (int seat in new[] { 0, 1 }) {
            var q = Query(key) with { Seat = seat, Dist = distance };
            Expect(q, far, farLine);
            Expect(q with { Dist = distance - 1 }, near, nearLine);
            Expect(q with { Ctrl = false });
            Expect(q with { Ctrl = false, State = 101 }, far, farLine);
            Expect(q with { HitPause = true });
            Expect(q with { Vars = new() { [59] = 1 } });
        }
    }

    [PrivateTheory]
    [InlineData("x", 400, 942, 600, 990, 605, 1002)]
    [InlineData("y", 410, 956, 610, 1014, 615, 1026)]
    [InlineData("a", 420, 966, 620, 1038, 625, 1050)]
    [InlineData("b", 430, 980, 630, 1062, 635, 1074)]
    public void DownAndAirUseDifferentSelectors(string key, int low, int lowLine,
        int vertical, int verticalLine, int moving, int movingLine)
    {
        var down = Query(key, "holddown") with { Kind = "C", State = 11 };
        Expect(down, low, lowLine);
        var jump = down with { Kind = "A", State = 50 };
        Expect(jump, vertical, verticalLine);
        Expect(jump with { Vx = -2.7f }, moving, movingLine);
        Expect(jump with { Vx = 2.65f }, moving, movingLine);
        Expect(jump with { State = 105 });
        Expect(jump with { Ctrl = false });
    }

    [PrivateTheory]
    [InlineData(1, 2100, 477)]
    [InlineData(2, 2000, 505)]
    [InlineData(3, 1500, 533)]
    [InlineData(4, 1400, 557)]
    [InlineData(5, 1300, 581)]
    [InlineData(6, 1200, 605)]
    [InlineData(7, 1100, 629)]
    [InlineData(8, 1000, 653)]
    public void UnsupportedWinnerBlocksFallbackByNameOrLatch(int index, int target, int line)
    {
        // Keep the private byte names in the generated image.
        using var doc = JsonDocument.Parse(Read("NEWKOF_S1_PROGRAM"), new JsonDocumentOptions { MaxDepth = 256 });
        var expr = doc.RootElement.GetProperty("states").GetProperty("-1").GetProperty("rows")[index - 1]
            .GetProperty("guard");
        while (expr.GetProperty("args")[0].GetProperty("value").GetString() != "command")
            expr = expr.GetProperty("args")[0];
        string command = expr.GetProperty("args")[1].GetProperty("value").GetString()!;
        var named = Query(command, "x") with { Power = 1000 };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(named);
        Expect(JsonSerializer.Deserialize<BattleQuery>(bytes)!, target, line, false);
        Expect(named with { Commands = ["x"], Vars = new() { [2] = index } }, target, line, false);
        if (index <= 2) {
            Expect(named with { Power = 999 }, 200, 847);
            Expect(named with { Power = 0, Vars = new() { [12] = 1 } }, target, line, false);
            Expect(named with { Vars = new() { [13] = 1 } }, 200, 847);
        }
        if (index == 8) Expect(named with { NumProj = 1 }, 200, 847);
    }

    [PrivateTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void OrderedMovementThrowAndButtonConflicts(int seat)
    {
        Expect(Query("x", "holdfwd", "FF") with { Seat = seat }, 100, 678);
        Expect(Query("holdup", "x") with { Seat = seat, State = 100, Ctrl = false }, 40, 688);
        var close = Query("holdback", "y") with { Seat = seat, Dist = 24 };
        Expect(close with { Commands = ["holdback", "y", "BB"] }, 105, 698);
        Expect(close, 800, 708, false);
        Expect(close with { Dist = 25 }, 210, 873);
        Expect(close with { State = 100, Ctrl = false }, 210, 873);
        Expect(Query("b+c+d", "a+b+c", "b") with { Seat = seat, Power = 3000 }, 950, 720, false);
        Expect(Query("a+b+c", "a+b", "x") with { Seat = seat, Power = 3000 }, 900, 731, false);
        Expect(Query("a+b+c", "a+b", "x") with { Seat = seat, Power = 2999 }, 200, 847);
        var block = Query("a+b") with { Seat = seat, State = 150, Ctrl = false, Power = 1000 };
        Expect(block with { Commands = ["a+b", "holdback"] }, 750, 742, false);
        Expect(block, 700, 755, false);
        Expect(block with { Power = 999 });
        Expect(block with { State = 152, Commands = ["c+d"] }, 255, 815, false);
        Expect(Query("c+d", "b") with { Seat = seat }, 250, 826, false);
        Expect(Query("c+d", "b") with { Seat = seat, State = 50, Kind = "A" }, 640, 836, false);
        Expect(Query("x", "start") with { Seat = seat }, 200, 847);
        Expect(Query("start") with { Seat = seat }, 195, 1086);
        Expect(Query("X", "ff") with { Seat = seat });
        // CMD@895 has no RoundState predicate. The adjacent close version does.
        Expect(Query("a") with { Seat = seat, RoundState = 1 }, 220, 895);
        Expect(Query("a") with { Seat = seat, RoundState = 1, Dist = 23 });
    }

    [PrivateTheory]
    [InlineData(200, 3)]
    [InlineData(215, 5)]
    public void ContactAndAnimationWindowsAreDistinct(int prior, int last)
    {
        var q = Query("x", "holdfwd") with { Ctrl = false, State = prior };
        Expect(q with { Contact = 1 }, 265, 768);
        Expect(q with { Contact = last }, 265, 768);
        Expect(q with { Contact = last + 1 });
        Expect(q with { Ctrl = true }, 260, 791);
        int first = prior == 200 ? 3 : 5;
        q.ElemTimes[first] = 0;
        Expect(q); // The upper endpoint is undefined, not a negative time.
        q.ElemTimes[first + 2] = -1;
        Expect(q, 260, 791);
        q.ElemTimes[first + 2] = 0;
        // A whiffed 200 may now re-enter 200. A 215 may not.
        if (prior == 200) Expect(q, 200, 847);
        else Expect(q);
        var repeat = Query("x") with { Ctrl = false, State = 205, Contact = 5 };
        Expect(repeat, 200, 847);
        Expect(repeat with { Contact = 8 }, 200, 847);
        Expect(repeat with { Contact = 9 });
    }

    [PrivateTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void IncompleteQueriesCannotDispatch(int seat)
    {
        var q = Query("x") with { Seat = seat };
        foreach (var invalid in new[] {
            q with { Seat = 2 }, q with { Vx = float.NaN }, q with { Dist = float.PositiveInfinity },
            q with { Commands = ["\uFFFD", "x"] }, q with { ElemTimes = new int[19] },
            q with { Vars = null! }, q with { Commands = null! }
        }) Assert.Throws<ArgumentException>(() => Program.Value.Decide(invalid));
    }
}
