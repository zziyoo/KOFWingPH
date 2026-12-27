using static NewKOF.BattleCore.Combat.SourceRootLiteralDispatch;
using System.Diagnostics;
using System.Text.Json;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19LiteralDispatchTests
{
    private static readonly string Repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
    private static JsonElement Compile(bool enable)
    {
        var start = new ProcessStartInfo("python") {
            WorkingDirectory=Repo, RedirectStandardOutput=true, RedirectStandardError=true
        };
        start.ArgumentList.Add("-B");
        start.ArgumentList.Add("tools/R19E/literal_dispatch/lower.py");
        if(enable) start.ArgumentList.Add("--experimental-literal-dispatch");
        using var p = Process.Start(start)!;
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        Assert.True(p.WaitForExit(120000) && p.ExitCode == 0, stderr.GetAwaiter().GetResult());
        using var doc = JsonDocument.Parse(stdout.GetAwaiter().GetResult());
        return doc.RootElement.Clone();
    }

    private static readonly Lazy<JsonElement> Programs = new(() => Compile(
        Environment.GetEnvironmentVariable("R19_DISPATCH_RED") != "1"));

    [Fact]
    public void D2RegistrationAloneHasNoExecutableRows()
    {
        var old = Compile(false).GetProperty("first");
        Assert.Equal(new[]{17,18}, old.GetProperty("Registered").Deserialize<int[]>());
        Assert.Empty(old.GetProperty("Linked").EnumerateArray());
        Assert.Empty(old.GetProperty("Blocks").GetProperty("-2").EnumerateArray());
    }

    [Fact]
    public void SimultaneousSourceHasTwoExecutableChoices()
    {
        var block = Programs.Value.GetProperty("first").GetProperty("Blocks").GetProperty("-2");
        Assert.Equal(new[]{17,18}, block.EnumerateArray().Where(r => r.TryGetProperty("Target", out _))
            .Select(r => r.GetProperty("Target").GetInt32()).ToArray());
    }

    private static Host Ordinary => new(Engine, "1.0", "single", true, true, 1000, 0, 0, 0, false);
    private static Slice ProgramFor(string name) => Programs.Value.GetProperty(name).Deserialize<Slice>()!;
    private static Root Start(int seat) => new(seat, 410, 1, false, new Dictionary<string,int>());

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PostLaunchTicksMatchNativeSelectionInitBodyAndBank(int seat)
    {
        var lines = File.ReadAllLines(Path.Combine(Repo,"docs/r19-global-literal-dispatch/frames.csv"));
        var header = lines[0].Split(',');
        foreach (var name in new[]{"first","reverse","fallback","miss","override"})
        {
            var program = ProgramFor(name);
            var seats = new[]{Start(0),Start(1)};
            var frames = lines.Skip(1).Select(l=>l.Split(','))
                .Where(r=>r[0]==name && int.Parse(r[1])==seat+1 && int.Parse(r[2])>8).ToArray();
            Assert.Equal(10,frames.Length);
            foreach (var fields in frames)
            {
                var before = seats[seat];
                var row = header.Zip(fields).ToDictionary(p=>p.First,p=>p.Second);
                Assert.Equal(int.Parse(row["start"]),before.State);
                Assert.Equal(int.Parse(row["time"]),before.Time);
                var result = Step(true, Ordinary, program, before);
                var restored = JsonSerializer.Deserialize<Root>(JsonSerializer.Serialize(before))!;
                Assert.Equal(JsonSerializer.Serialize(result),JsonSerializer.Serialize(Step(true,Ordinary,program,restored)));
                var next = seats[seat] = result.Next;
                Assert.Equal(seat,next.Seat);
                Assert.Empty(seats[1-seat].Bank);
                Assert.Equal(int.Parse(row["end"]),next.State);
                Assert.Equal(int.Parse(row["endTime"]),next.Time);
                var path = row["path"].Split('|');
                int? Number(string token) => token.Length==0 ? null : int.Parse(token[1..]);
                var choices = path.Where(p=>p.StartsWith('S') && !p.StartsWith("ST@")).ToArray();
                Assert.Equal(Number(choices.FirstOrDefault()??""),result.MinusTwo);
                Assert.Equal(Number(choices.Skip(1).SingleOrDefault()??""),result.MinusOne);
                Assert.Equal(Number(path.SingleOrDefault(p=>p.StartsWith('I'))??""),result.Initialized);
                Assert.Equal(next.State!=410,next.Ctrl);
                foreach (var key in header.Where(k=>k.StartsWith("v2")))
                    Assert.Equal(row[key],next.Bank.TryGetValue(key,out int n)?n.ToString():"");
                if (result.MinusTwo is int win)
                    Assert.Contains($"-1({win}/0/1/1)",path);
            }
        }
    }

    [Fact]
    public void RejectUnprovedHostAndTargetBeforeAnyWrite()
    {
        var root = Start(1);
        var plan = ProgramFor("first");
        var h = Ordinary;
        Assert.Throws<ArgumentException>(()=>Step(false,h,plan,root));
        foreach (var bad in new[]{h with {Revision="other"},h with {Version="1.1"},h with {Team="turns"},
            h with {KeyControl=false},h with {OwnPlayerRoot=false},h with {Life=0},h with {HitPause=1},
            h with {Pause=1},h with {SuperPause=1},h with {Pending=true}})
            Assert.Throws<ArgumentException>(()=>Step(true,bad,plan,root));
        var choices = plan.Blocks[-2];
        var first = choices[1];
        choices[1] = first with {Target=18};
        Assert.Throws<ArgumentException>(()=>Step(true,h,plan,root));
        choices[1] = first with {When=first.When.Where(t=>t.Key!="alive").ToArray()};
        Assert.Throws<ArgumentException>(()=>Step(true,h,plan,root));
        choices[1] = first;
        var second = plan.Blocks[18];
        plan.Blocks.Remove(18);
        Assert.Throws<ArgumentException>(()=>Step(true,h,plan,root));
        plan.Blocks[18]=[second[0] with {Target=19}];
        Assert.Throws<ArgumentException>(()=>Step(true,h,plan,root));
        Assert.Empty(root.Bank);
    }
}
