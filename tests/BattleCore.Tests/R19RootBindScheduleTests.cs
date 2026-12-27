using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.Numerics;
using Xunit;
using System.Text.Json;

namespace NewKOF.BattleCore.Tests;

public sealed class R19RootBindScheduleTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void AllFiniteWindowsAndGapsStayOrdered(int direction)
    {
        // Original synthetic coordinate list, including negative X and Y.
        var schedule=new RootBindSchedule(10,20,12,
            [new(0,0,3,5,0),new(1,3,7,7,-8),new(2,9,10,-2,-5)]);
        for(int t=0;t<12;t++)
        {
            var op=schedule.At(10,20,t);
            if(t is 7 or 8 or 10 or 11) { Assert.Null(op);continue; }
            Assert.NotNull(op);
            Assert.Null(schedule.At(10,21,t));
            int dx=t<3?5:t<7?7:-2,dy=t<3?0:t<7?-8:-5;
            var point=RootBindSchedule.Position(op!,direction*40,FixedPoint.Zero,direction);
            Assert.Equal((FixedPoint)(direction*(40+dx)),point.X);
            Assert.Equal((FixedPoint)dy,point.Y);
        }
        Assert.Throws<ArgumentException>(()=>new RootBindSchedule(10,20,5,[new(1,0,3,0,0),new(2,2,4,0,0)]));
        Assert.Throws<ArgumentException>(()=>new RootBindSchedule(10,20,5,[new(1,0,6,0,0)]));
        Assert.Throws<InvalidDataException>(()=>RootBindSchedule.LinkNormal("{}"u8));
    }

    public sealed class PrivateImageFactAttribute : FactAttribute
    {
        public PrivateImageFactAttribute()
        {
            if(Environment.GetEnvironmentVariable("R19_NORMAL_BIND_IMAGE")==null)
                Skip="Compile the authorized 800 binding image.";
        }
    }

    [PrivateImageFact]
    public void AuthorizedCompiledNormalBindings()
    {
        var image=Environment.GetEnvironmentVariable("R19_NORMAL_BIND_IMAGE")!;
        var schedule=RootBindSchedule.LinkNormal(File.ReadAllBytes(image));
        Assert.Equal(78,schedule.Duration);
        var counts=new int[7];
        var evidence=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../docs/r19-root-throw-1500"));
        foreach(int seat in new[]{0,1})
        {
            var trace=File.ReadLines(Path.Combine(evidence,$"nt{seat}.jsonl"))
                .Select(l=>JsonSerializer.Deserialize<JsonElement[]>(l)!).ToArray();
            var binds=trace.Where(r=>r[1].GetString()=="bind").ToDictionary(r=>r[6].GetInt32());
            for(int t=0;t<schedule.Duration;t++)
            {
                var op=schedule.At(810,820,t);
                Assert.Equal(binds.ContainsKey(t),op is not null);
                if(op is null)continue;
                var row=binds[t];
                var end=trace.Single(r=>r[1].GetString()=="end"&&r[0].GetInt32()==row[0].GetInt32()&&r[2].GetInt32()==1-seat);
                var point=RootBindSchedule.Position(op,FixedPoint.FromRaw((long)Math.Round(row[11].GetDouble()*FixedPoint.Scale)),
                    FixedPoint.FromRaw((long)Math.Round(row[12].GetDouble()*FixedPoint.Scale)),row[13].GetInt32());
                Assert.Equal(end[11].GetDouble(),point.X.ToDouble());
                Assert.Equal(end[12].GetDouble(),point.Y.ToDouble());
                counts[op.Ordinal-6]++;
            }
        }
        Assert.Equal(new[]{10,50,2,2,2,2,2},counts);
    }
}
