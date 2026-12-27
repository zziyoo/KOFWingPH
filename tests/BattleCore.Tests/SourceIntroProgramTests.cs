using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class SourceIntroProgramTests
{
    private const string Variable = "NEWKOF_S0_PROGRAM";

    public sealed class PrivateTheoryAttribute : TheoryAttribute
    {
        public PrivateTheoryAttribute()
        {
            if (Environment.GetEnvironmentVariable(Variable) == null)
                Skip = "Compile the authorized package with tools/CloneZeroS0/program.py.";
        }
    }

    [Fact]
    public void NoDefaultOrTraceFallback()
    {
        Assert.Throws<InvalidDataException>(() => SourceIntroProgram.Link([], true));
        Assert.Throws<InvalidDataException>(() => SourceIntroProgram.Link("{\"hidden\":true}"u8, true));
    }

    [PrivateTheory]
    [InlineData(0, "Peer", 4, 190, 116, 123)]
    [InlineData(1, "Peer", 4, 190, 116, 123)]
    [InlineData(0, "Peer", 5, 190, 116, 124)]
    [InlineData(1, "Peer", 5, 190, 116, 124)]
    [InlineData(0, "Maxima", 4, 191, 214, 221)]
    [InlineData(1, "Maxima", 4, 191, 214, 221)]
    public void OwnStateZeroInheritsAirBeforeChangingIt(int seat, string peer, int clock,
        int intro, int seam, int firstCtrl)
    {
        var image = File.ReadAllBytes(Environment.GetEnvironmentVariable(Variable)!);
        Assert.Throws<InvalidDataException>(() => SourceIntroProgram.Link(image, false));
        var program = SourceIntroProgram.Link(image, true);
        var host = new SourceIntroHost(seat, SourceRandomState.Begin(191702), clock, peer);
        var run = program.Open(host);
        Assert.Equal(5900, run.Current.Root.Number);
        var first = run.Step();
        Assert.Equal(intro, first.End.Root.Number);
        Assert.Equal(1 - 2 * seat, first.End.Facing);
        Assert.Equal(intro == 190 ? 2 : 0, first.End.Helpers.Length);
        Assert.Empty(first.End.Integers);
        Assert.Empty(first.End.Floats);
        for (int i = 1; i < seam; i++) {
            var tick = run.Step();
            Assert.False(tick.End.Root.Ctrl);
            Assert.Equal(intro, tick.End.Root.Number);
        }
        var checkpoint = run.Save();
        var exit = run.Step();
        var inherited = Assert.Single(exit.Events, e => e.Site == "STCOMMON@16").Before;
        Assert.Equal((0, 0, intro, 0, 1), (inherited.Number, inherited.Time, inherited.Air.Number,
            inherited.Air.AnimTime, inherited.Air.Element));
        Assert.False(inherited.Ctrl);
        Assert.Equal((0, 1, -102), (exit.End.Root.Air.Number, exit.End.Root.Time, exit.End.Root.Air.AnimTime));
        while (!run.Current.Root.Ctrl) run.Step();
        Assert.Equal(firstCtrl, run.Current.Frame);
        Assert.Equal(firstCtrl - seam, run.Current.Root.Time);
        var ready = run.Save();
        run.Restore(checkpoint);
        while (!run.Current.Root.Ctrl) run.Step();
        Assert.Equal(ready, run.Save());
        Assert.Throws<InvalidDataException>(() => program.Open(host with { Seat = 1 - seat }).Restore(ready));
        run.Step();
        Assert.True(run.Complete);
        Assert.Throws<InvalidOperationException>(() => run.Step());
    }
}
