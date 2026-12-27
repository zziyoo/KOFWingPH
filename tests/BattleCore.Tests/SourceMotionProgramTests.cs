using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Simulation;
using Xunit;
using PrivateTheory = NewKOF.BattleCore.Tests.SourceMotionHelpersTests.PrivateTheoryAttribute;

namespace NewKOF.BattleCore.Tests;

public sealed class SourceMotionProgramTests
{
    private static readonly Lazy<SourceMotionProgram> Program = new(() => {
        var intro = SourceIntroProgram.Link(Read("NEWKOF_S0_PROGRAM"), true);
        var image = Read("NEWKOF_S1_PROGRAM");
        Assert.Throws<InvalidDataException>(() => SourceMotionProgram.Link(image, intro, false));
        var linked = SourceMotionProgram.Link(image, intro, true);
        image[image.Length / 2] ^= 1;
        Assert.Throws<InvalidDataException>(() => SourceMotionProgram.Link(image, intro, true));
        return linked;
    });

    private static byte[] Read(string key) => File.ReadAllBytes(Environment.GetEnvironmentVariable(key)!);

    [PrivateTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void HelperBodiesRunFromTheirBirthBeforeCommandSampling(int seat)
    {
        var opening = new List<MotionTick>();
        var run = Program.Value.Open(seat, opening.Add);
        Assert.Equal(123, opening.Count);
        var born = opening[0];
        Assert.Empty(born.Pre.Helpers);
        Assert.Equal(2, born.End.Helpers.Length);
        Assert.Equal(0, born.End.Helpers[1].Commands!.U);
        Assert.Equal(-1, opening[1].End.Helpers[1].Commands!.U);
        Assert.All(opening, f => {
            Assert.Contains(f.Sites, s => s.Id == 8000 && s.Site == "ST0@14");
            Assert.Contains(f.Sites, s => s.Id == 8000 && s.Site == "ST0@62");
            Assert.Empty(f.End.Helpers[0].Effects);
            Assert.False(f.End.Root.Ctrl);
        });
        Assert.True(run.Current.Root.Ctrl);
        Assert.Equal(opening[^1].End.Helpers, run.Current.Helpers);
        Assert.Equal(-122, run.Current.Helpers[1].Commands!.U);
    }

    [PrivateTheory]
    [InlineData(0, 8)]
    [InlineData(1, 4)]
    public void FirstControlAndBranchAtSecondTap(int seat, int forward)
    {
        var run = Program.Value.Open(seat);
        var first = run.Step(forward);
        Assert.Equal((123, 0, 7, true), (first.Pre.Frame, first.Pre.Root.Number, first.Pre.Root.Time, first.Pre.Root.Ctrl));
        Assert.Equal(20, first.End.Root.Number);
        Assert.Equal(new[] { 117, 88, 42 }, first.NegativeScans.ToArray());
        Assert.Equal(first.Pre.Random.Draws + 1, first.End.Random.Draws);
        Assert.Equal(1, first.End.Integers[8]);
        Assert.False(first.End.Integers.ContainsKey(59));
        run.Step(0);
        var cut = run.Save();
        var dash = run.Step(forward);
        Assert.Equal(new[] { 20, 100 }, dash.Requests.ToArray());
        Assert.Equal(new[] { 117, 88, 9 }, dash.NegativeScans.ToArray());
        Assert.Equal(20, Assert.Single(dash.Sites, e => e.Site == "CMD@678").State);
        Assert.False(dash.End.Root.Ctrl);
        var save = run.Save();
        run.Restore(cut);
        Assert.Equal(10, run.Step(2).End.Root.Number);
        Assert.Equal(11, run.Step(2).End.Root.Number);
        Assert.Equal(12, run.Step(0).End.Root.Number);
        Assert.Equal(0, run.Step(0).End.Root.Number);
        run.Restore(cut);
        run.Step(forward);
        Assert.Equal(save, run.Save());
        var jump = run.Step(forward | 1);
        Assert.Equal(40, jump.End.Root.Number);
        Assert.Equal(1, jump.End.Integers[3]);
        Assert.Contains(jump.Sites, e => e.Site == "CMD@688");
    }

    [PrivateTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void ReleaseDuringStartupChangesLandingAndAir47KeepsItsFifthTick(int seat)
    {
        var run = Program.Value.Open(seat);
        run.Step(1);
        var cut = run.Save();
        foreach (bool hold in new[] { false, true }) {
            run.Restore(cut);
            int landing = hold ? 37 : 29;
            for (int i = 1; i < landing; i++) {
                var end = run.Step(i < 7 && hold ? 1 : 0).End;
                if (i < 5) Assert.Equal(40, end.Root.Number);
                else {
                    Assert.Equal(50, end.Root.Number);
                    Assert.Equal(hold ? 41 : 44, end.Root.Air.Number);
                    Assert.True(end.NoAirGuard);
                }
            }
            for (int age = 0; age < 5; age++) {
                var tick = run.Step(0);
                var r = tick.End.Root;
                Assert.Equal((52, 47, age - 4, age >= 1), (r.Number, r.Air.Number, r.Air.AnimTime, r.Ctrl));
                Assert.Equal(0f, tick.End.Y);
                Assert.DoesNotContain(tick.Sites, e => e.Site == "STCOMMON@545");
            }
            Assert.Equal(0, run.Step(0).End.Root.Number);
        }
    }

    [PrivateTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void RestoreAndInputRejectionsAreAtomic(int seat)
    {
        var run = Program.Value.Open(seat);
        var m = run.Step(0).End;
        byte[] old = run.Save();
        static byte[] Encode(MotionMoment moment)
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(new { Image = SourceMotionProgram.ImageSha256,
                Moment = moment });
            return [..SHA256.HashData(payload), ..payload];
        }
        var broken = old.ToArray();
        broken[^1] ^= 2;
        foreach (var save in new[] {
            broken, old[..^1], Program.Value.Open(1 - seat).Save(),
            Encode(m with { Random = m.Random with { Draws = m.Random.Draws + 1 } }),
            Encode(m with { Root = m.Root with { Ctrl = false } }),
            Encode(m with { Root = m.Root with { Air = m.Root.Air with { Age = 0 } } }),
            Encode(m with { Integers = m.Integers.Remove(12) }),
            Encode(m with { Integers = m.Integers.Add(59, 1) }),
            Encode(m with { Facing = -m.Facing })
        }) {
            Assert.Throws<InvalidDataException>(() => run.Restore(save));
            Assert.Equal(old, run.Save());
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => run.Step(1 << 7));
        Assert.Equal(old, run.Save());
        int forward = seat == 0 ? 8 : 4;
        while (run.Current.X * run.Current.Facing < 62) run.Step(forward);
        var edge = run.Save();
        Assert.Throws<InvalidOperationException>(() => run.Step(forward));
        Assert.Equal(edge, run.Save());
    }
}
