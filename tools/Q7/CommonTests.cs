using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>Entry state comes from the real actor. Every block executes in Core.</summary>
public sealed class Q7CommonTests
{
    static string Inputs => Environment.GetEnvironmentVariable("Q7_COMMON")!;
    static string Traces => Environment.GetEnvironmentVariable("Q7_COMMON_OBSERVED")!;
    static JsonElement Read(string path) => JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(path));
    static JsonElement Body(string actor) => Read(Path.Combine(Inputs, actor, "import-report.json"))
        .GetProperty("nativeCommon").GetProperty("products")[0].GetProperty("program");
    static int N(JsonElement j, string name) => j.GetProperty(name).GetInt32();
    static uint V(JsonElement j, int index) => BitConverter.SingleToUInt32Bits(j.GetProperty("vel")[index].GetSingle());
    static SourceCommonFrame Frame(JsonElement j) => new(N(j, "time"), N(j, "anim"), N(j, "animTime"),
        V(j, 0), V(j, 1), j.GetProperty("ctrl").GetBoolean(), j.GetProperty("alive").GetBoolean(), N(j, "sys1"));

    [Fact]
    public void BothSeatsExecuteTheSelectedSourceInstructions()
    {
        var info = Read(Path.Combine(Traces, "native-common.json"));
        var cases = new List<object>();
        int calls = 0, committed = 0, landing = 0, continued = 0, roundControl = 0, turns = 0, entries = 0;
        foreach (var sample in info.GetProperty("cases").EnumerateArray())
        {
            string name = sample.GetProperty("case").GetString()!;
            string actor = sample.GetProperty("actor").GetString()!;
            var program = SourceCommonStateProgram.Parse(Body(actor));
            Assert.Equal(N(sample, "state"), program.State);
            var original = Read(Path.Combine(Traces, name + ".json"));
            var results = new List<SourceCommonTick>();
            SourceCommonFrame? carry = null;
            foreach (var tick in original.EnumerateArray())
            {
                var before = Frame(tick.GetProperty("before"));
                // Feed only actual external changes. Never repair a computed clock,
                // velocity, register or animation from a later native frame.
                var input = before;
                if (before.Time == 0)
                    entries++;
                else
                {
                    input = carry ?? throw new InvalidOperationException("Unexplained mid-state entry.");
                    if (input.Control != before.Control)
                    {
                        Assert.True(program.State == 0 && before.Control && before.Time == 222);
                        input = input with { Control = true };
                        roundControl++;
                    }
                    else if (before.Animation == 5 && input.Animation != 5)
                    {
                        Assert.True(program.State == 0 && input.Animation == 0 && before.Time == 273);
                        input = input with { Animation = 5, AnimTime = -6 };
                        turns++;
                    }
                    else continued++;
                    Assert.Equal(before, input);
                }
                var result = program.Execute(input);
                Assert.Equal(Frame(tick.GetProperty("after")), result.After);
                Assert.Null(result.RequestedState);
                results.Add(result);
                calls++;
                var observed = tick.GetProperty("committed");
                if (N(observed, "state") == program.State)
                {
                    var next = program.AdvanceClock(result);
                    Assert.Equal(Frame(observed), next);
                    carry = next;
                    committed++;
                }
                else
                {
                    // The engine entered the real actor's StateDef 52 after the last air controller.
                    Assert.Equal(50, program.State);
                    Assert.Equal(52, N(observed, "state"));
                    carry = null;
                    landing++;
                }
            }
            Assert.Equal(N(sample, "executions"), results.Count);
            cases.Add(new { name, calls = results.Count,
                digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(results))).ToLowerInvariant() });
        }
        Assert.Equal(3480, calls);
        Assert.Equal(3474, committed);
        Assert.Equal(6, landing);
        Assert.Equal((3444, 24, 10, 2), (continued, entries, roundControl, turns));
        File.WriteAllText(Path.Combine(Inputs, "common-core.json"),
            JsonSerializer.Serialize(new { calls, committed, landing, continued, entries, roundControl, turns, cases }));
    }

    [Theory]
    [InlineData("Krizalid")]
    [InlineData("KyoOrochiType")]
    public void FailClosedOnChangedProgramsAndAssets(string actor)
    {
        foreach (var path in new Action<JsonNode>[] {
            p => p["sourceSha256"] = new string('0', 64),
            p => p["line"] = 0,
            p => p["blocks"]![0]![1] = true,
            p => p["blocks"]!.AsArray().RemoveAt(1),
            p => p["blocks"]![0]![2] = 1,
            p => p["movement"]!["yaccel"] = 0x7fc00000u,
            p => p["animations"]![0]!["durations"]![0] = 0,
            p => p["animations"]!.AsArray().RemoveAt(0),
            p => p["adapter"] = "Standing"
        })
        {
            var node = JsonNode.Parse(Body(actor).GetRawText())!;
            path(node);
            Assert.Throws<ArgumentException>(() => SourceCommonStateProgram.Parse(JsonSerializer.SerializeToElement(node)));
        }
    }
}
