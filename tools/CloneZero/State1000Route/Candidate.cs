using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static CloneZero.Audit.RouteFixture;
using static CloneZero.Audit.RouteTests;

namespace CloneZero.Audit;

// No character installed. The input bank owns melee/var9. After a confirmed
// entry the bounded action bank owns the sensor, never a second command tick.
internal static class Candidate
{
    internal static readonly FighterDefinition Entry = FighterDataLoader.Load(Commands().ToJsonString());
    internal static readonly FighterDefinition Action = BuildAction();
    internal static readonly string Diagonal = Source(400) + "From23A";

    // P1 advances before P2 tests near 5C. The shared step samples both
    // positions at tick start. Account for one retreat only in this probe.
    internal static readonly FighterDefinition AfterRetreat = BuildAfterRetreat();

    private static FighterDefinition BuildAfterRetreat()
    {
        var fighter = Commands();
        var near = fighter["moves"]!.AsArray().Single(m => (string?)m!["moveId"] == Source(215))!;
        var limit = near["maximumStartBodyDistance"]!;
        var speed = fighter["movement"]!["walkBackwardSpeed"]!;
        int scale = (int)limit["denominator"]!;
        int retreat = checked((int)speed["numerator"]! * scale) / (int)speed["denominator"]!;
        limit["numerator"] = (int)limit["numerator"]! - retreat;
        return FighterDataLoader.Load(fighter.ToJsonString());
    }

    internal static JsonNode Commands()
    {
        var fighter = Document(true);
        var moves = fighter["moves"]!.AsArray();
        JsonNode Move(int id) => moves.Single(m => (string?)m!["moveId"] == Source(id))!;
        // The 215 contact step consumes the first tick of the attacker's budget.
        // Leave the target budget and the recognition buffer unchanged.
        foreach (var hit in Move(215)["attacks"]!.AsArray())
        {
            var stops = hit!["hitstopByOutcome"]!;
            foreach (string kind in new[] { "hit", "block" })
                stops[kind]!["attackerFrames"] = (int)stops[kind]!["attackerFrames"]! - 1;
        }
        // Narrow motion fallback only. Do not turn all diagonals into Down.
        var commands = fighter["commands"]!.AsArray();
        var down = commands.Single(c => (string?)c!["commandId"] == "2A")!.DeepClone();
        down["commandId"] = "23A";
        down["matchHeldDirection"] = false;
        down["directions"] = new JsonArray("Neutral", "Down", "DownForward");
        down["buttonToleranceFrames"] = 0;
        // Require the observed neutral prefix. A 623A suffix is not a 23A fallback.
        down["exactButtons"] = true;
        down["maxSequenceFrames"] = 12;
        commands.Add(down);
        var diagonal = Move(400).DeepClone();
        diagonal["moveId"] = Source(400) + "From23A";
        diagonal["commandId"] = "23A";
        moves.Add(diagonal);
        return fighter;
    }

    internal static JsonNode SourceBank()
    {
        var doc = Read("Fixtures/ReflectionSource.json");
        var action = doc["moves"]![0]!;
        action["moveId"] = Special;
        action["commandId"] = "236A";
        action["requiresNoActiveProjectiles"] = true;
        doc["useCommandPriority"] = true;
        doc["commands"] = Commands()["commands"]!.DeepClone();
        return doc;
    }

    private static FighterDefinition BuildAction() => FighterDataLoader.Load(SourceBank().ToJsonString());
}

public class CandidateRoutes
{
    [Theory]
    [InlineData("623x")]
    [InlineData("236y")]
    [InlineData("236a")]
    [InlineData("236b")]
    public void NeitherMotionNorDiagonalStealsUnsupportedCommands(string label)
    {
        var sample = Control(label);
        var before = Replay(Load(enabled:true),sample,13).Fighter(0);
        var after = Replay(Candidate.Entry,sample,13).Fighter(0);
        Assert.Equal((before.MoveId,before.Power),(after.MoveId,after.Power));
        Assert.NotEqual(Candidate.Diagonal,after.MoveId);
        Assert.NotEqual(Special,after.MoveId);
    }

    [Fact]
    public void DirectSpliceViolatesVar9()
    {
        var raw = Document(true);
        raw["moves"]!.AsArray().Last()!["projectiles"] =
            Candidate.SourceBank()["moves"]![0]!["projectiles"]!.DeepClone();
        var error = Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(raw.ToJsonString()));
        Assert.Contains("var9Rule", error.ToString());
    }

    [Theory]
    [InlineData("hit", 1000)]
    [InlineData("block", 1000)]
    [InlineData("six_cancel", 265)]
    [InlineData("23x", 400)]
    [InlineData("6x", 260)]
    [InlineData("26x", 260)]
    [InlineData("36x", 260)]
    [InlineData("whiff", 1000)]
    [InlineData("cd", 1000)]
    public void CandidateEntry(string label, int native)
    {
        var sample = Control(label);
        var last = sample["changes"]!.AsArray().Last()!;
        int end = (int)last[0]!;
        Assert.Equal(native, (int)last[1]!);
        var before = Replay(Candidate.Entry, sample, end-1).Fighter(0);
        var after = Replay(Candidate.Entry, sample, end).Fighter(0);
        Assert.Equal(native switch { 1000 => Special, 260 => "CloneZero2000Special260",
            400 => Candidate.Diagonal, _ => Source(native) }, after.MoveId);
        Assert.NotEqual(after.MoveId, before.MoveId);
        Assert.Equal((int)last[2]!, after.Power);
        Assert.Single(Candidate.Action.Moves);
    }
}
