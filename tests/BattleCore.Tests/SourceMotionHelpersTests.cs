using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Simulation;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class SourceMotionHelpersTests
{
    public sealed class PrivateTheoryAttribute : TheoryAttribute
    {
        public PrivateTheoryAttribute()
        {
            if (Environment.GetEnvironmentVariable("NEWKOF_S0_PROGRAM") == null ||
                Environment.GetEnvironmentVariable("NEWKOF_S1_PROGRAM") == null)
                Skip = "Compile the private S0 and S1 images from the authorized package.";
        }
    }

    private static SourceMotionProgram Program()
    {
        var intro = SourceIntroProgram.Link(File.ReadAllBytes(
            Environment.GetEnvironmentVariable("NEWKOF_S0_PROGRAM")!), hidden: true);
        return SourceMotionProgram.Link(File.ReadAllBytes(
            Environment.GetEnvironmentVariable("NEWKOF_S1_PROGRAM")!), intro, true);
    }

    [PrivateTheory]
    [InlineData(0, 4000, "ST0@20", "ST0@130")]
    [InlineData(1, 4100, "ST0@41", "ST0@150")]
    public void GaugeCreatesOnceOnItsOwnInstance(int seat, int id, string baseSite, string meterSite)
    {
        var run = Program().Open(seat);
        var ready = run.Save();
        var first = run.Step(0);
        Assert.All(first.Pre.Helpers, h => Assert.Empty(h.Effects));
        var gauge = Assert.Single(first.End.Helpers, h => h.Id == 8000);
        Assert.True(gauge.NoShadow && gauge.Invisible);
        Assert.Null(gauge.Commands);
        Assert.Equal((58, 124, 8500, 0), (gauge.Instance, gauge.Time, gauge.Air.Number, gauge.Air.Age));
        Assert.Collection(gauge.Effects,
            e => Assert.Equal(new MotionExplod(id, 58, BitConverter.SingleToInt32Bits(1f), 1), e),
            e => Assert.Equal(new MotionExplod(id + 2, 58, 0, 1), e));
        Assert.Single(first.Sites, e => e.Id == 8000 && e.Site == baseSite);
        Assert.Single(first.Sites, e => e.Id == 8000 && e.Site == meterSite);
        var next = run.Step(0);
        Assert.DoesNotContain(next.Sites, e => e.Site == baseSite || e.Site == meterSite);
        Assert.All(Assert.Single(next.End.Helpers, h => h.Id == 8000).Effects, e => Assert.Equal(2, e.Time));
        var after = run.Save();
        run.Restore(ready);
        run.Step(0);
        run.Step(0);
        Assert.Equal(after, run.Save());
    }

    [PrivateTheory]
    [InlineData(0, 8)]
    [InlineData(1, 4)]
    [InlineData(0, 1024)]
    [InlineData(1, 1024)]
    public void LocalWritePrecedesDestroyAndCannotLeakToRoot(int seat, int mask)
    {
        var run = Program().Open(seat);
        for (int i = 0; i < 8; i++) run.Step(0);
        var cut = run.Save();
        var tick = run.Step(mask);
        var ai = Assert.Single(tick.Pre.Helpers, h => h.Id == 20000);
        Assert.Equal((59, 131, 9999, 131, 132), (ai.Instance, ai.Time, ai.Air.Number, ai.Air.Age, ai.Air.AnimTime));
        Assert.Null(ai.V59);
        Assert.Collection(tick.Sites.Where(e => e.Id == 20000),
            e => { Assert.Equal("ST0@1414", e.Site); Assert.Null(e.V59); },
            e => { Assert.Equal("ST0@1429", e.Site); Assert.Equal(-1, e.V59); });
        Assert.Equal(8000, Assert.Single(tick.End.Helpers).Id);
        Assert.False(tick.End.Integers.ContainsKey(59));
        var after = run.Save();
        run.Restore(cut);
        Assert.Equal(2, run.Step(0).End.Helpers.Length);
        run.Restore(cut);
        run.Step(mask);
        Assert.Equal(after, run.Save());
    }

    [PrivateTheory]
    [InlineData(0, 9)]
    [InlineData(1, 5)]
    public void DiagonalHoldDoesNotSatisfyTheStrictCardinalCommand(int seat, int upForward)
    {
        var run = Program().Open(seat);
        for (int i = 0; i < 8; i++) run.Step(0);
        var tick = run.Step(upForward);
        var ai = Assert.Single(tick.End.Helpers, h => h.Id == 20000);
        Assert.NotSame(tick.End.Commands, ai.Commands);
        Assert.True(ai.Commands!.Active("holdup") && ai.Commands.Active("holdfwd"));
        Assert.False(ai.Commands.Active("up") || ai.Commands.Active("fwd"));
        Assert.DoesNotContain(tick.Sites, e => e.Id == 20000);
        var cut = run.Save();
        var release = run.Step(upForward & ~1);
        Assert.Single(release.Sites, e => e.Id == 20000 && e.Site == "ST0@1429");
        run.Restore(cut);
        Assert.Equal(2, run.Step(upForward).End.Helpers.Length);
    }

    [PrivateTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void ChecksumDoesNotAuthorizeAForeignGaugeOrSwitch(int seat)
    {
        var run = Program().Open(seat);
        var m = run.Step(0).End;
        var gauge = m.Helpers[0];
        var ai = m.Helpers[1];
        static byte[] Encode(MotionMoment moment)
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(new { Image = SourceMotionProgram.ImageSha256,
                                                                   Moment = moment });
            return [..SHA256.HashData(payload), ..payload];
        }
        var valid = run.Save();
        Assert.Equal(valid, Encode(m));
        var effect = gauge.Effects[1];
        foreach (var corrupted in new[] {
            m with { Helpers = [gauge] },
            m with { Helpers = [gauge, ai with { Commands = m.Commands }] },
            m with { Helpers = [gauge, ai with { V59 = -1 }] },
            m with { Helpers = [gauge, ai with { Time = ai.Time - 1 }] },
            m with { Helpers = [gauge with { Effects = gauge.Effects.SetItem(1,
                effect with { OwnerId = ai.Instance }) }, ai] },
            m with { Helpers = [gauge with { Effects = gauge.Effects.SetItem(1,
                effect with { Time = 0 }) }, ai] },
        }) {
            Assert.Throws<InvalidDataException>(() => run.Restore(Encode(corrupted)));
            Assert.Equal(valid, run.Save());
        }
    }
}
