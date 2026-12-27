using System.IO.Compression;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

// The live simulation stops at the proved branch boundary. From that real
// checkpoint onward these are isolated slot tests, not later fighter ticks.
public sealed partial class R19CommandProjectileTailTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void RemovalChecksTheIncomingPositionStrictly(int sign)
    {
        FixedPoint limit = sign * 210;
        Assert.True(CommandProjectileTail.InsideScreenBound(limit));
        Assert.False(CommandProjectileTail.InsideScreenBound(limit + FixedPoint.FromRaw(sign)));
    }

    [Theory]
    [InlineData(0, "near")]
    [InlineData(1, "near")]
    [InlineData(0, "nearGuard")]
    [InlineData(1, "nearGuard")]
    [InlineData(0, "control")]
    [InlineData(1, "control")]
    [InlineData(0, "pause")]
    [InlineData(1, "pause")]
    [InlineData(0, "super")]
    [InlineData(1, "super")]
    [InlineData(0, "miss")]
    [InlineData(1, "miss")]
    public void SlotFromLiveCheckpointRetiresOnceOnTheDrawClock(int seat, string name)
    {
        var wire = BattleCheckpoint.Write(R19CommandBranchTests.Through(seat, name));
        var state = BattleCheckpoint.Read(wire);
        var cmd = state.Fighter(seat).RootReversal!.SourceCommands!;
        var flight = cmd.Launch!;
        var tail = cmd.Impact!.Branch!.Tail!;
        using var proof = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,
            "../../../../../docs/r19-root-command-impact/native.json")));
        var row = proof.RootElement.GetProperty("results").EnumerateArray().Single(r =>
            r.GetProperty("case").GetString() == name && r.GetProperty("seat").GetInt32() == seat + 1);
        int start = state.Frame - 1 - CommandImpactState.Opening;
        int retired = row.GetProperty("retirement").GetInt32();
        int duration = row.GetProperty("releasedAtCursor").GetInt32();
        Assert.Equal(row.GetProperty("launch").GetInt32(), flight.Projectile.Born - CommandImpactState.Opening);
        Assert.Equal(state.Frame - flight.Projectile.Born, flight.Age);
        CheckClocks(name, seat, start, retired, flight, tail);

        if (name == "miss")
        {
            Assert.Null(cmd.Impact.Receipt);
            Assert.True(tail.CanCollide);
            Assert.Equal(60, start);
            int sign = (int)flight.Projectile.Facing;
            for (int tick = start + 1; tick <= retired; tick++)
            {
                var before = flight;
                tail = tail.Advance(flight, out flight);
                Assert.Equal(before.Age + 1, flight.Age);
                Assert.Equal(before.Projectile.X + (tick == retired ? 0 : sign * 4), flight.Projectile.X);
                Assert.Equal(tick < retired, tail.CanCollide);
            }
            Assert.Equal((seat == 0 ? 105 : 95, sign * 212, 1),
                (retired, flight.Projectile.X.ToIntTruncated(), flight.Projectile.RemainingHits));
        }
        else
        {
            Assert.Equal(retired, start);
            Assert.Equal(row.GetProperty("contact").GetInt32(),
                cmd.Impact.Receipt!.Frame - CommandImpactState.Opening);
            Assert.Equal(0, flight.Projectile.RemainingHits);
        }
        Assert.Equal((row.GetProperty("retiredStatus").GetInt32(), 8111, 0, false),
            (tail.Status, tail.Action, tail.Cursor, tail.Released));
        Assert.False(tail.CanCollide);
        Assert.Throws<InvalidOperationException>(() => tail.Contact());

        // A long run of physics-only updates must not spend any draw time.
        var stationary = flight.Projectile;
        for (int i = 0; i < duration * 2; ++i)
        {
            tail = tail.Advance(flight, out flight);
            Assert.Equal(stationary, flight.Projectile);
            Assert.Equal(0, tail.Cursor);
        }
        for (int i = 1; i <= duration; ++i)
        {
            var drawn = tail.Draw();
            Assert.False(drawn.Released);
            Assert.Equal(i, drawn.Cursor);
            var replay = JsonSerializer.Deserialize<CommandProjectileTail>(JsonSerializer.Serialize(drawn))!;
            var prior = flight;
            tail = drawn.Advance(flight, out flight);
            Assert.Equal(replay.Advance(prior, out var again), tail);
            Assert.Equal(again, flight);
            Assert.Equal(i == duration, tail.Released);
            Assert.Equal(prior.Age + (tail.Released ? 0 : 1), flight.Age);
            Assert.Equal(tail.Released ? stationary with { Id = int.MinValue } : stationary, flight.Projectile);
        }
        Assert.Throws<InvalidOperationException>(() => tail.Advance(flight, out _));
        Assert.Throws<InvalidOperationException>(() => tail.Contact());
    }

    // D12 stores rendering-dependent free ticks privately. Observe the
    // optional draw between successive physics ticks from the two independent
    // native clock samples. Never set the simulated cursor from the recording.
    private static string CompareNative(string folder, string name, int seat, int start, int retired,
        CommandLaunchState flight, CommandProjectileTail tail)
    {
        using var schedule = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "release.json")));
        string run = name + (seat + 1);
        var release = schedule.RootElement.GetProperty(run);
        Assert.Equal(retired, release.GetProperty("retire").GetInt32());
        int free = release.GetProperty("free").GetInt32();
        if (release.TryGetProperty("extra", out var extra))
            run = $"{name}-tail{extra.GetInt32()}-{seat+1}";
        using var gzip = new GZipStream(File.OpenRead(Path.Combine(folder, "..", run, "trace.gz")), CompressionMode.Decompress);
        using var lines = new StreamReader(gzip);
        string Line() => lines.ReadLine() ?? throw new EndOfStreamException(run);
        Line(); // Native metadata, then paired begin/end records.
        var intervals = new System.Text.StringBuilder();
        int previousCursor = -1;
        for (int t = -CommandImpactState.Opening; t <= free; ++t)
        {
            Line();
            var end = Line();
            if (t < start) continue;
            using var doc = JsonDocument.Parse(end);
            var row = doc.RootElement;
            Assert.Equal(t + CommandImpactState.Opening, row.GetProperty("end").GetInt32());
            var ev = row.GetProperty("events").EnumerateArray().ToArray();
            bool Has(string kind) => ev.Any(e => e[0].GetString() == kind);
            var phases = ev.Where(e => e[0].GetString() == "projectile").ToArray();
            Assert.Equal(t == retired, Has("spent"));
            Assert.Equal(t == free, Has("free"));
            Assert.False(Has("impact") || Has("overlap"));
            if (t > start)
            {
                if (tail.Action == 8111)
                {
                    int draws = phases[0][9][0].GetInt32() - previousCursor;
                    Assert.InRange(draws, 0, 1);
                    intervals.Append(draws == 1 ? '1' : '0');
                    if (draws == 1) tail = tail.Draw();
                }
                int age = flight.Age;
                Observe(phases[0], "initial", age, flight.Projectile, tail);
                tail = tail.Advance(flight, out flight);
                Observe(phases[1], "updated", age, flight.Projectile, tail);
                Assert.Equal(t == free, tail.Released);
                if (tail.Released)
                {
                    Assert.Equal(2, phases.Length);
                    break;
                }
                Observe(phases[2], "preTick", age, flight.Projectile, tail);
                Observe(phases[3], "postTick", flight.Age, flight.Projectile, tail);
            }
            Assert.Equal(5, phases.Length);
            Observe(phases[4], "end", flight.Age, flight.Projectile, tail);
            previousCursor = phases[4][9][0].GetInt32();

            // Ineligibility while airborne, disjoint boxes on landing, then
            // a live candidate without attack boxes during offscreen removal.
            Assert.Equal(name == "miss", Has("candidate"));
            Assert.Equal(name == "miss" && t >= 80, Has("eligible"));
            Assert.Equal(name == "miss" && t >= 80 && tail.CanCollide, Has("boxes"));
        }
        Assert.True(tail.Released);
        Assert.Equal(28, tail.Cursor);
        Assert.Equal(free - retired, intervals.Length);
        return intervals.ToString();
    }

    private static void Observe(JsonElement e, string phase, int age,
        LaunchProjectile p, CommandProjectileTail tail)
    {
        Assert.Equal(phase, e[1].GetString());
        Assert.Equal((p.Owner, 56 + p.Owner, p.Id, age),
            (e[2].GetInt32(), e[3].GetInt32(), e[4].GetInt32(), e[5].GetInt32()));
        Assert.Equal((p.X.ToIntTruncated(), p.Y, 0, (int)p.Facing, p.Animation),
            (e[6][0].GetInt32(), e[6][1].GetInt32(), e[6][2].GetInt32(), e[7].GetInt32(), e[8].GetInt32()));
        Assert.Equal((p.RemainingHits, tail.Status, 0, false, false),
            (e[10].GetInt32(), e[11].GetInt32(), e[12].GetInt32(), e[13].GetBoolean(), e[14].GetBoolean()));
        Assert.Equal((tail.CanCollide ? 4 : 0, 0, 0),
            (e[15][0].GetInt32(), e[15][1].GetInt32(), e[15][2].GetInt32()));
        if (tail.Released)
            Assert.Equal(JsonValueKind.Null, e[9].ValueKind);
        else if (tail.Action == 8111)
        {
            ReadOnlySpan<int> ticks = [1, 2, 2, 3, 3, 7, 10];
            int element = 0, offset = tail.Cursor % 28;
            while (offset >= ticks[element]) offset -= ticks[element++];
            Assert.Equal((tail.Cursor, element, offset),
                (e[9][0].GetInt32(), e[9][1].GetInt32(), e[9][2].GetInt32()));
        }
    }
}
